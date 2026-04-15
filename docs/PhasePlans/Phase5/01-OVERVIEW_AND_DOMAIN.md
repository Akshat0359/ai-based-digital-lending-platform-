# Phase 5: Admin Panel Enhancement — Detailed Implementation Guide

> **Purpose:** This document expands Phase 5 of the PROJECT_ROADMAP into an exhaustive, implementation-ready specification. It covers every new domain entity, business rule, reconciliation algorithm, admin audit trail, and dashboard metric — providing enough detail for a developer to implement the entire Admin Panel Enhancement module without ambiguity.
>
> **Audience:** Developers, architects, and code reviewers working on Velocity Credit.
>
> **Prerequisite:** Phases 2–4 must be complete. This document assumes the domain entities from Phase 2 (`Loan`, `Emi`, `Borrower`, `LoanApplication`, `Document`), Phase 3 (`Payment`, `DisbursementTransfer`, `AutoDebitMandate`, `TransactionLog`, `FinancialStatement`, `Notification`), and Phase 4 (`CreditAssessment`, `LoanRecommendation`, `AnomalyAlert`, `FinancialHealthAssessment`, `ChatConversation`) are in place, along with the existing AdminApi (16 controllers, 41+ endpoints, RBAC system).

---

## Document Index

| # | File | Contents |
|---|------|----------|
| 1 | **01-OVERVIEW_AND_DOMAIN.md** (this file) | Executive Summary, Sub-Phase Breakdown, Phase Dependencies, Existing Infrastructure Audit, Domain Entities, Enums & Value Objects, Domain Rules & Business Logic |
| 2 | [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) | CQRS Handlers, Validators, AdminAuditBehaviour, Repositories, EF Core Configuration, Reconciliation Engine, Dashboard Aggregation, Background Jobs |
| 3 | [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) | API Endpoints & Contracts, Error Handling, 7 Admin Screens with Detailed UX Layouts |
| 4 | [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) | Security, Testing Strategy, Performance, Observability, Corner Cases, Implementation Order, Recommendations, Glossary |

---

## Table of Contents (This File)

1. [Executive Summary](#1-executive-summary)
2. [Sub-Phase Breakdown](#2-sub-phase-breakdown)
3. [Phase Dependencies on Phases 2–4](#3-phase-dependencies-on-phases-24)
4. [Existing Infrastructure Audit](#4-existing-infrastructure-audit)
5. [Domain Model — New Entities](#5-domain-model--new-entities)
6. [Domain Model — Enhanced Entities](#6-domain-model--enhanced-entities)
7. [Domain Model — Enums & Value Objects](#7-domain-model--enums--value-objects)
8. [Domain Rules & Business Logic](#8-domain-rules--business-logic)

---

## 1. Executive Summary

Phase 5 transforms Velocity Credit's back-office from a collection of basic admin endpoints into a **comprehensive administration platform** with real-time dashboards, intelligent reconciliation, immutable audit trails, and a full suite of management tools for loan officers and administrators. It builds on the existing AdminApi (16 controllers, 41+ endpoints) and fills the gaps identified during Phase 2–4 implementation.

### What Phase 5 Delivers

| Capability | Description |
|---|---|
| **Admin Dashboard with KPIs** | Real-time metrics: total users, application pipeline, active loans, EMI collection, default rate, revenue. Cached via DashboardSnapshot for performance. |
| **Dashboard Charts** | Application funnel (bar), monthly disbursement volume (line), portfolio quality breakdown (pie), collection efficiency trend (line) |
| **Application Queue Enhancement** | Advanced filtering (status, date range, amount, AI risk score), sorting, batch operations (bulk approve/reject with confirmation), reviewer assignment |
| **Application Review Enhancement** | Side-by-side applicant info + AI credit assessment + documents + financial analysis, with action bar for approve/reject/request-more-info |
| **User Management Console** | Search users, KYC status management, account enable/disable, loan summary per user, risk level from AI |
| **Razorpay Reconciliation System** | Automated settlement matching, mismatch detection, manual verification, refund initiation, CSV export for finance team |
| **Log Analyzer Admin View** | Aggregate financial insights across all users, fraud detection flags, anomaly alerts with severity, drill-down to borrower |
| **AI Model Dashboard Enhancement** | Model accuracy metrics (AUC, precision, recall, F1), prediction volume, alert counts, model versions, retraining status |
| **Admin Audit Trail** | Immutable, append-only log of every admin action (approve, reject, disburse, refund, reconcile, override, etc.) with full context |
| **7 Admin UI Screens** | Dashboard, Applications Queue, Application Review, User Management, AI Model Dashboard, Reconciliation, Log Analyzer Admin |

### What Phase 5 Does NOT Include

- New user-facing features (this is admin-only)
- User profile management or 2FA (Phase 6)
- Real-time model retraining pipeline (future)
- SMS/push notification channels (future)
- Advanced fraud detection algorithms (future — Phase 5 surfaces existing anomaly alerts to admin)

### Key Architectural Decisions

| Decision | Rationale |
|---|---|
| **DashboardSnapshot (cached metrics)** over real-time aggregation | Dashboard queries aggregate across entire loan portfolio — too expensive to run on every page load. Pre-compute daily (background job) with on-demand refresh. |
| **AdminAuditBehaviour (MediatR pipeline)** over manual logging | Automatic, consistent audit capture for all admin commands. Cannot be forgotten or bypassed. |
| **ReconciliationReport entity** over in-memory reconciliation | Stored results enable historical comparison, export, and compliance audit. Results must survive server restarts. |
| **Append-only AdminAuditLog** (no soft-delete) | Audit records must be immutable for regulatory compliance. Use `AuditLogEntity` base class (same pattern as `PaymentStatusHistory`). |
| **Admin-specific Blazor pages** in existing `VelocityCredit.Ui` | Single Blazor WebAssembly app with route-based access control. Admin pages at `/admin/*` routes, protected by `[Authorize(Roles = "SuperAdmin,Administrator,Manager")]`. |
| **Raw SQL for dashboard aggregation** over EF Core LINQ | Complex aggregation queries (SUM, GROUP BY, CASE WHEN) are more readable and performant in raw SQL. Use Dapper or `FromSqlRaw` for read-only dashboard queries. |

---

## 2. Sub-Phase Breakdown

```
Phase 5: Admin Panel Enhancement
├── 5.1  Admin Dashboard & KPI Engine
│        (DashboardSnapshot entity, aggregation service, chart data queries)
├── 5.2  Application Queue & Review Enhancement
│        (Advanced filtering, batch operations, reviewer assignment, full detail view)
├── 5.3  User Management Console
│        (Search, KYC management, account status, user detail view with loan/AI summary)
├── 5.4  Razorpay Reconciliation System
│        (ReconciliationReport + ReconciliationItem entities, matching engine, settlement import)
├── 5.5  Log Analyzer Admin View
│        (Aggregate analytics, fraud flag surfacing, anomaly alert management)
├── 5.6  Admin Audit Trail & Compliance
│        (AdminAuditLog entity, AdminAuditBehaviour, export, retention)
└── 5.7  AI Model Dashboard Enhancement
│        (Extended model metrics, accuracy monitoring, retraining alerts)
```

### Dependency Graph

```
Phase 2–4 (prerequisite)
    │
    ├── Borrower, LoanApplication, Loan, Emi (Phase 2)
    ├── Payment, DisbursementTransfer, Notification, FinancialStatement (Phase 3)
    ├── CreditAssessment, AnomalyAlert, FinancialHealthAssessment (Phase 4)
    └── Existing AdminApi (16 controllers, RBAC, permissions)
         │
         ▼
Phase 5.6 (Admin Audit Trail) ←── Foundation — all other sub-phases depend on audit logging
Phase 5.1 (Dashboard & KPIs) ←── depends on: Loan, Emi, Payment, LoanApplication aggregation
Phase 5.2 (Application Queue) ←── depends on: LoanApplication, CreditAssessment, Document
Phase 5.3 (User Management) ←── depends on: ApplicationUser, Borrower, Loan, CreditAssessment
Phase 5.4 (Reconciliation) ←── depends on: Payment, IRazorpayService (settlements API)
Phase 5.5 (Log Analyzer Admin) ←── depends on: TransactionLog, AnomalyAlert, FinancialHealthAssessment
Phase 5.7 (AI Model Dashboard) ←── depends on: CreditAssessment, LoanRecommendation, AnomalyAlert
```

### Recommended Implementation Order

1. **5.6 Admin Audit Trail** — Foundation (other sub-phases produce audit entries)
2. **5.1 Admin Dashboard** — Most visible, drives stakeholder confidence
3. **5.4 Reconciliation** — Highest business value (money accuracy)
4. **5.2 Application Queue & Review** — Core admin workflow improvement
5. **5.3 User Management** — Essential admin tool
6. **5.7 AI Model Dashboard** — Enhances existing screen
7. **5.5 Log Analyzer Admin** — Aggregate insights

---

## 3. Phase Dependencies on Phases 2–4

Phase 5 relies on these artifacts from earlier phases being complete and tested:

| Phase | Artifact | How Phase 5 Uses It |
|---|---|---|
| 2 | `Borrower` entity with KYC fields | User Management screen displays KYC status, admin verifies/rejects KYC |
| 2 | `LoanApplication` with status workflow | Application Queue lists pending applications, Review screen shows full detail |
| 2 | `Loan` entity with status, EMI schedule | Dashboard aggregates active loans, disbursed amounts, overdue counts |
| 2 | `Emi` entity with status, due dates | Dashboard computes EMI collection metrics (expected vs collected vs overdue) |
| 2 | `Document` entity with verification status | Application Review screen shows uploaded documents |
| 2 | `ApplicationStatusHistory` | Application Review screen shows audit trail of status changes |
| 2 | `IUnitOfWork` with repositories | All new handlers use UoW pattern |
| 2 | RBAC system (roles, permissions, policies) | All admin endpoints use existing authorization policies |
| 3 | `Payment` entity with Razorpay fields | Reconciliation matches Razorpay settlements to Payment records |
| 3 | `DisbursementTransfer` entity | Dashboard tracks disbursement volume, retry stubbed endpoint needs implementation |
| 3 | `Notification` entity | Notification retry stubbed endpoint needs implementation |
| 3 | `FinancialStatement` entity | Application Review shows borrower financial analysis |
| 3 | `IRazorpayService` | Reconciliation fetches Razorpay settlements, refund initiation |
| 3 | Background jobs infrastructure | New scheduled jobs for dashboard snapshot, reconciliation, NPA classification |
| 4 | `CreditAssessment` entity | Application Queue shows AI risk score, Review shows full assessment |
| 4 | `AnomalyAlert` entity | Log Analyzer Admin shows anomaly alerts across all users |
| 4 | `FinancialHealthAssessment` entity | Log Analyzer Admin shows health classifications, AI Dashboard shows prediction counts |
| 4 | `LoanRecommendation` entity | AI Dashboard shows recommendation accuracy metrics |
| 4 | ONNX model infrastructure | AI Dashboard shows model versions, performance metrics, retraining status |

### Existing Patterns to Follow

All new code must follow the established conventions from Phases 1–4:

| Pattern | Convention | Reference |
|---|---|---|
| Entity base class | Extend `BaseEntity` (inherits `IAuditable`, `ISoftDeletable`, `RowVersion`) | `Domain/Common/BaseEntity.cs` |
| Audit log entity | Extend `AuditLogEntity` for append-only tables | `Domain/Common/AuditLogEntity.cs` |
| Repository | Interface in `Application/Abstractions/Repositories/`, implementation in `Infrastructure/Repositories/` | `ILoanRepository`, `LoanRepository` |
| Unit of Work | Add new repositories to `IUnitOfWork` and `UnitOfWork` | `IUnitOfWork.cs`, `UnitOfWork.cs` |
| CQRS | Commands return `Result<T>`; Queries return DTOs | `Lending/Commands/`, `Lending/Queries/` |
| Validation | `AbstractValidator<TCommand>` per command, auto-discovered | `CreateBorrowerCommandValidator.cs` |
| Admin Controller | `[ApiController]` + `[Route("api/v{version:apiVersion}/admin/...")]` + `IMediator` | `AdminPaymentsController.cs` |
| DTOs | Separate request/response classes in `VelocityCredit.Contracts` | `LoanContracts.cs` |
| API Response | Wrap all responses in `ApiResponse<T>` | `ApiResponse.cs` |
| Tests | Unit: Moq + FluentAssertions + AutoFixture. Integration: Testcontainers + Respawn | `tests/` |
| Money rounding | Use `MoneyConstants.Round()` for all monetary calculations | `Domain/Common/MoneyConstants.cs` |

---

## 4. Existing Infrastructure Audit

Phase 5 builds on an existing admin infrastructure. This audit identifies what's complete, what's stubbed, what needs enhancement, and what's entirely new.

### 4.1 Existing Admin Controllers — Status

| Controller | Endpoints | Status | Phase 5 Action |
|---|---|---|---|
| `InitializationController` | POST /initialize | ✅ Complete | No changes |
| `UsersController` | GET (list), POST (create), DELETE (soft-delete) | ✅ Complete | **Enhance**: Add search, KYC filter, active loans filter, risk level filter |
| `RolesController` | GET (list), POST (create) | ✅ Complete | No changes |
| `UserRolesController` | GET, POST /assign, DELETE | ✅ Complete | No changes |
| `RolePermissionsController` | GET, POST /assign, DELETE /remove | ✅ Complete | No changes |
| `UserPermissionsController` | GET (view), POST (assign), DELETE (remove) | ✅ Complete | No changes |
| `PermissionsController` | GET (catalog) | ✅ Complete | No changes |
| `AdminApplicationsController` | GET (queue), GET /{id}, POST /pick-up, POST /review | ✅ Complete | **Enhance**: Advanced filtering, batch operations, full detail endpoint |
| `AdminBorrowersController` | POST /kyc/verify, POST /kyc/reject | ✅ Complete | No changes (used by User Management screen) |
| `AdminLoansController` | POST /disburse, POST /documents/verify/reject | ✅ Complete | No changes |
| `AdminPaymentsController` | GET (list), GET /{id}, POST /refund, POST /reconcile | ⚠️ Partial | **Complete**: Reconcile endpoint is stubbed. Add reconciliation report endpoints. |
| `AdminDisbursementsController` | POST /disburse, GET /by-loan, GET /{id}, POST /retry | ⚠️ Partial | **Complete**: Retry endpoint is stubbed. |
| `AdminAnalyticsController` | GET /financial-statements, GET /logs/{logId}/statement | ✅ Complete | **Enhance**: Add aggregate analytics endpoint for Log Analyzer Admin |
| `AdminNotificationsController` | GET (list), GET /stats, POST /retry | ⚠️ Partial | **Complete**: Retry endpoint is stubbed. |
| `AdminAiController` | GET /dashboard, GET /credit-scores, GET /{id}, PUT /override, POST /anomalies/run | ✅ Complete | **Enhance**: Add per-model metrics, retraining status, model version info |

### 4.2 New Controllers Needed

| Controller | Purpose | Endpoints |
|---|---|---|
| `AdminDashboardController` | Dashboard KPIs and chart data | GET /stats, GET /charts/{metric}, POST /refresh |
| `AdminReconciliationController` | Reconciliation reports and resolution | GET /reports, GET /reports/{id}, POST /reports/run, PUT /items/{id}/resolve, GET /reports/{id}/export |
| `AdminAuditLogController` | Audit trail viewing and export | GET /audit-log, GET /audit-log/export |

### 4.3 Existing Blazor Admin Pages

| Page | Status | Notes |
|---|---|---|
| `AdminAiDashboard.razor` | ✅ Exists | Phase 5 enhances with per-model metrics and charts |
| Admin Dashboard | ❌ New | `/admin` route — KPI cards + charts |
| Applications Queue | ❌ New | `/admin/applications` route |
| Application Review | ❌ New | `/admin/applications/{id}` route |
| User Management | ❌ New | `/admin/users` route |
| Reconciliation | ❌ New | `/admin/payments` route |
| Log Analyzer Admin | ❌ New | `/admin/log-analysis` route |

---

## 5. Domain Model — New Entities

All new entities reside in `VelocityCredit.Domain/Entities/`. Admin entities go in `Entities/Admin/`.

### 5.1 AdminAuditLog

**Purpose:** Immutable, append-only record of every significant admin action. This is the **core compliance entity** of Phase 5. Every admin command that modifies data must produce an audit log entry — either directly in the handler or via the `AdminAuditBehaviour` pipeline.

**File:** `Domain/Entities/Admin/AdminAuditLog.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `AdminUserId` | `Guid` | Required | The admin who performed the action (from JWT) |
| `AdminUserName` | `string` | Required, MaxLength(200) | Denormalized for query performance (avoid join on every audit query) |
| `Action` | `AdminAction` (enum) | Required | The type of action performed |
| `TargetEntityType` | `string` | Required, MaxLength(100) | e.g., "LoanApplication", "Payment", "Borrower", "CreditAssessment" |
| `TargetEntityId` | `Guid` | Required | The ID of the entity being acted upon |
| `PreviousState` | `string?` | MaxLength(4000), JSON | Snapshot of relevant fields before the action (null for creates) |
| `NewState` | `string?` | MaxLength(4000), JSON | Snapshot of relevant fields after the action (null for deletes) |
| `Reason` | `string?` | MaxLength(1000) | Admin-provided reason (required for reject, override, refund actions) |
| `Notes` | `string?` | MaxLength(2000) | Additional context or admin comments |
| `IpAddress` | `string?` | MaxLength(45) | IPv4 or IPv6 address of the admin (from HttpContext) |
| `UserAgent` | `string?` | MaxLength(500) | Browser/client user agent string |
| `CorrelationId` | `Guid` | Required, Default: `Guid.NewGuid()` | Links related audit entries (e.g., batch operations share the same CorrelationId) |
| `DurationMs` | `long?` | | How long the handler took (for performance auditing) |
| `IsSuccess` | `bool` | Required, Default: true | False if the handler threw an exception (audit the attempt even on failure) |
| `ErrorMessage` | `string?` | MaxLength(2000) | Exception message if IsSuccess == false |

**Base Class:** Extends `AuditLogEntity` (NOT `BaseEntity`) — inherits `Id` and `CreatedAtUtc` only. **No soft-delete, no RowVersion, no modification tracking.** This entity is append-only.

**Navigation Properties:** None — AdminAuditLog is intentionally decoupled from other entities. It stores GUIDs but does not define FK relationships (to avoid cascade issues and to remain append-only).

**Domain Methods:**

```
static AdminAuditLog Create(
    adminUserId, adminUserName, action, targetEntityType, targetEntityId,
    previousState, newState, reason, notes, ipAddress, userAgent, correlationId)
  Action: Creates a new audit log entry with IsSuccess = true
  Validation: adminUserId required, action required, targetEntityType required, targetEntityId required

static AdminAuditLog CreateFailure(
    adminUserId, adminUserName, action, targetEntityType, targetEntityId,
    errorMessage, ipAddress, userAgent, correlationId)
  Action: Creates a new audit log entry with IsSuccess = false
```

**Corner Cases:**
- **No updates allowed:** Any attempt to modify an existing AdminAuditLog must throw `InvalidOperationException("Audit log entries are immutable")`
- **No deletes allowed:** Entity configuration must NOT apply the soft-delete query filter
- **PreviousState/NewState serialization:** Use `System.Text.Json.JsonSerializer.Serialize()` with limited depth (2 levels) to prevent massive JSON for complex entities. Only serialize the fields relevant to the action.
- **Reason required for destructive actions:** Reject, Refund, Override, Disable actions must have a non-empty Reason. This is enforced in the command validators, not in the domain entity.

---

### 5.2 ReconciliationReport

**Purpose:** Stores the results of a reconciliation run — matching Razorpay settlement records against the database Payment records for a given date range. Each report is a snapshot in time, enabling historical comparison and audit.

**File:** `Domain/Entities/Admin/ReconciliationReport.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `PeriodStart` | `DateOnly` | Required | Start of reconciliation period (inclusive) |
| `PeriodEnd` | `DateOnly` | Required | End of reconciliation period (inclusive) |
| `Status` | `ReconciliationReportStatus` (enum) | Required | Pending, InProgress, Completed, Failed |
| `TotalRazorpayPayments` | `int` | Default: 0 | Count of Razorpay settlement entries in period |
| `TotalRazorpayAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of Razorpay settlement amounts |
| `TotalDbPayments` | `int` | Default: 0 | Count of captured Payment records in DB for period |
| `TotalDbAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of DB payment amounts |
| `MatchedCount` | `int` | Default: 0 | Payments matched between Razorpay and DB |
| `MatchedAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of matched payment amounts |
| `UnmatchedInRazorpayCount` | `int` | Default: 0 | In Razorpay settlement but NOT in DB ("ghost payments") |
| `UnmatchedInRazorpayAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of unmatched Razorpay amounts |
| `MissingInRazorpayCount` | `int` | Default: 0 | In DB but NOT in Razorpay settlement |
| `MissingInRazorpayAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of missing payment amounts |
| `AmountMismatchCount` | `int` | Default: 0 | Matched by ID but amounts differ beyond tolerance |
| `GeneratedBy` | `Guid` | Required | Admin user ID who initiated the reconciliation |
| `StartedAt` | `DateTimeOffset?` | | When processing started |
| `CompletedAt` | `DateTimeOffset?` | | When processing completed (or failed) |
| `ErrorMessage` | `string?` | MaxLength(2000) | Error details if Status == Failed |
| `RazorpaySettlementIds` | `string?` | MaxLength(4000), JSON | Array of Razorpay settlement IDs included in this report |

**Navigation Properties:**
- `Items` → `ICollection<ReconciliationItem>` — individual line items

**Base Class:** Extends `BaseEntity` — standard audit, soft-delete, concurrency.

**Domain Methods:**

```
static ReconciliationReport Create(periodStart, periodEnd, generatedBy)
  Precondition: periodEnd >= periodStart, range <= 90 days, periodEnd <= today
  Action: Creates report with Status = Pending

MarkInProgress()
  Precondition: Status == Pending
  Action: Status → InProgress, StartedAt = now

Complete(stats)
  Precondition: Status == InProgress
  Action: Status → Completed, sets all count/amount fields, CompletedAt = now

MarkFailed(errorMessage)
  Precondition: Status == InProgress
  Action: Status → Failed, sets ErrorMessage, CompletedAt = now
```

**State Machine:**
```
Pending → InProgress → Completed
                     → Failed
```

**Corner Cases:**
- **Overlapping reports:** Multiple reports can cover the same date range (intentional — allows re-reconciliation)
- **Very large date ranges:** Max 90 days enforced in domain. For quarterly reconciliation, run 3 monthly reports.
- **Razorpay API failure mid-reconciliation:** Mark report as Failed with error. All items created so far are preserved for partial analysis.

---

### 5.3 ReconciliationItem

**Purpose:** Individual line item in a reconciliation report — represents one payment matched (or unmatched) between Razorpay and the database.

**File:** `Domain/Entities/Admin/ReconciliationItem.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `ReportId` | `Guid` | Required, FK → `ReconciliationReport.Id` | Parent report |
| `PaymentId` | `Guid?` | Nullable, FK → `Payment.Id` | DB payment record (null if UnmatchedInRazorpay) |
| `RazorpayPaymentId` | `string?` | MaxLength(50) | Razorpay payment_id (null if MissingInRazorpay) |
| `RazorpaySettlementId` | `string?` | MaxLength(50) | Razorpay settlement_id |
| `ExpectedAmount` | `decimal` | Precision(18,2) | Amount we expected (from DB or Razorpay depending on MatchStatus) |
| `ActualAmount` | `decimal` | Precision(18,2) | Amount from the other source |
| `Difference` | `decimal` | Precision(18,2) | ActualAmount - ExpectedAmount (0 for exact matches) |
| `MatchStatus` | `ReconciliationMatchStatus` (enum) | Required | Matched, UnmatchedInRazorpay, MissingInRazorpay, AmountMismatch |
| `Resolution` | `ReconciliationResolution` (enum) | Default: Pending | Pending, ManuallyVerified, RefundInitiated, Ignored, Escalated |
| `ResolvedBy` | `Guid?` | Nullable | Admin user ID who resolved this item |
| `ResolvedAt` | `DateTimeOffset?` | | When the item was resolved |
| `ResolutionNotes` | `string?` | MaxLength(1000) | Reason for resolution decision |
| `PaymentNumber` | `string?` | MaxLength(30) | Denormalized from Payment for display (avoids join in list queries) |
| `LoanNumber` | `string?` | MaxLength(30) | Denormalized from Loan for display |
| `BorrowerName` | `string?` | MaxLength(200) | Denormalized from Borrower for display |
| `RazorpayFee` | `decimal?` | Precision(18,4) | Razorpay processing fee from settlement |
| `RazorpayTax` | `decimal?` | Precision(18,4) | GST on Razorpay fee |

**Base Class:** Extends `BaseEntity` — standard audit, soft-delete, concurrency.

**Navigation Properties:**
- `Report` → `ReconciliationReport` (parent)
- `Payment` → `Payment?` (nullable)

**Domain Methods:**

```
static ReconciliationItem CreateMatched(reportId, paymentId, razorpayPaymentId, settlementId, dbAmount, razorpayAmount, fee, tax, paymentNumber, loanNumber, borrowerName)
  Action: Creates item with MatchStatus = Matched (or AmountMismatch if |difference| > 1.00)

static ReconciliationItem CreateUnmatchedInRazorpay(reportId, razorpayPaymentId, settlementId, amount, fee, tax)
  Action: Creates item with MatchStatus = UnmatchedInRazorpay, PaymentId = null

static ReconciliationItem CreateMissingInRazorpay(reportId, paymentId, dbAmount, paymentNumber, loanNumber, borrowerName)
  Action: Creates item with MatchStatus = MissingInRazorpay, RazorpayPaymentId = null

Resolve(resolution, resolvedBy, notes)
  Precondition: Resolution == Pending
  Validation: notes required when resolution is not ManuallyVerified
  Action: Sets Resolution, ResolvedBy, ResolvedAt, ResolutionNotes
```

**Corner Cases:**
- **Amount mismatch tolerance:** Razorpay settlements subtract processing fees. The matching engine must account for this: `DB Payment Amount ≈ Razorpay Settlement Amount + Fee + Tax`. Tolerance: ₹1.00 (configurable).
- **Re-resolution:** Once resolved, an item cannot be re-resolved. Create a new reconciliation report to re-evaluate.

---

### 5.4 DashboardSnapshot

**Purpose:** Pre-computed dashboard metrics for a specific date. Avoids expensive aggregation queries on every admin dashboard page load. Regenerated daily by a background job, with on-demand refresh capability.

**File:** `Domain/Entities/Admin/DashboardSnapshot.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `SnapshotDate` | `DateOnly` | Required, Unique | The date this snapshot represents |
| `TotalRegisteredUsers` | `int` | Default: 0 | Total registered users (non-deleted) |
| `TotalKycVerifiedUsers` | `int` | Default: 0 | Users with KYC status = Verified |
| `ApplicationsPipeline` | `string` | Required, JSON, MaxLength(2000) | `{"submitted":N,"underReview":N,"approved":N,"rejected":N,"disbursed":N}` |
| `ActiveLoansCount` | `int` | Default: 0 | Loans with Status ∈ {Active, Overdue} |
| `TotalDisbursedAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of all disbursed loan amounts (lifetime) |
| `MonthlyDisbursedAmount` | `decimal` | Precision(18,2), Default: 0 | Disbursed amount in current month |
| `EmiExpectedThisMonth` | `decimal` | Precision(18,2), Default: 0 | Sum of EMI amounts due this month |
| `EmiCollectedThisMonth` | `decimal` | Precision(18,2), Default: 0 | Sum of EMI payments captured this month |
| `EmiOverdueAmount` | `decimal` | Precision(18,2), Default: 0 | Sum of all overdue EMI amounts |
| `DefaultRate` | `decimal` | Precision(5,2), Default: 0 | NPA loans / Total active loans × 100 |
| `RevenueThisMonth` | `decimal` | Precision(18,2), Default: 0 | Interest collected this month |
| `RevenueThisQuarter` | `decimal` | Precision(18,2), Default: 0 | Interest collected this quarter |
| `RevenueThisYear` | `decimal` | Precision(18,2), Default: 0 | Interest collected this year (FY) |
| `PortfolioBreakdown` | `string` | Required, JSON, MaxLength(2000) | `{"active":{"count":N,"amount":X},"overdue":{"count":N,"amount":X},"npa":{"count":N,"amount":X},"closed":{"count":N,"amount":X}}` |
| `CollectionEfficiency` | `decimal` | Precision(5,2), Default: 0 | EmiCollectedThisMonth / EmiExpectedThisMonth × 100 |
| `AiPredictionsToday` | `int` | Default: 0 | Total AI predictions made today (credit score + recommendations + anomaly + health) |
| `HighRiskApplicationsCount` | `int` | Default: 0 | Applications with AI risk level = High or VeryHigh in current pipeline |
| `GeneratedAt` | `DateTimeOffset` | Required | When this snapshot was computed |

**Base Class:** Extends `BaseEntity` — standard audit, soft-delete, concurrency.

**Domain Methods:**

```
static DashboardSnapshot Create(snapshotDate)
  Action: Creates empty snapshot for the given date

UpdateMetrics(metrics)
  Action: Replaces all metric values and sets GeneratedAt = now
  Note: Uses a value object or parameter object for the 20+ fields
```

**Corner Cases:**
- **Same-day refresh:** If a snapshot already exists for today, update it in place (upsert pattern). Only one snapshot per date.
- **India Financial Year:** Revenue calculations use India FY (April 1 – March 31). `RevenueThisYear` for April 2026 covers April 2026 – March 2027.
- **MoneyConstants.Round():** All monetary values in the snapshot must use `MoneyConstants.Round()` for consistency.
- **Empty portfolio:** If no loans exist, all metrics are 0. CollectionEfficiency should be 0 (not NaN or Infinity) when EmiExpectedThisMonth is 0.

---

### 5.5 AdminNotificationPreference

**Purpose:** Per-admin-user configuration for alert thresholds and notification preferences. Determines which admin alerts are sent and at what thresholds.

**File:** `Domain/Entities/Admin/AdminNotificationPreference.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `AdminUserId` | `Guid` | Required, Unique | The admin user this preference belongs to |
| `NotifyOnHighRiskApplication` | `bool` | Default: true | Alert when a new application has AI risk = High/VeryHigh |
| `NotifyOnReconciliationMismatch` | `bool` | Default: true | Alert when reconciliation finds unmatched/missing payments |
| `NotifyOnNpaThresholdBreach` | `bool` | Default: true | Alert when NPA rate exceeds threshold |
| `NotifyOnModelPerformanceDrop` | `bool` | Default: true | Alert when AI model accuracy drops below threshold |
| `NotifyOnDisbursementFailure` | `bool` | Default: true | Alert when a disbursement transfer fails |
| `NotifyOnAnomalyDetected` | `bool` | Default: true | Alert when high-severity spending anomalies are detected |
| `NpaThresholdPercent` | `decimal` | Precision(5,2), Default: 5.00 | NPA rate threshold for alert (%) |
| `ModelAccuracyThresholdPercent` | `decimal` | Precision(5,2), Default: 70.00 | Minimum acceptable model accuracy (AUC × 100) |
| `AlertChannel` | `AdminAlertChannel` (enum) | Default: InApp | InApp, Email, Both |

**Base Class:** Extends `BaseEntity` — standard audit, soft-delete, concurrency.

**Domain Methods:**

```
static AdminNotificationPreference CreateDefault(adminUserId)
  Action: Creates preference with all defaults

Update(...)
  Action: Updates preference fields
  Validation: NpaThresholdPercent in [0, 100], ModelAccuracyThresholdPercent in [0, 100]
```

---

## 6. Domain Model — Enhanced Entities

These are modifications to existing entities from Phases 2–4. All changes are backward-compatible (new nullable columns or columns with defaults).

### 6.1 Payment — Add Reconciliation Fields

**File:** `Domain/Entities/Payments/Payment.cs` (existing)

**Existing Fields to Note:** The Payment entity already has `ReconciliationStatus` (enum) and `ReconciliationNotes` from Phase 3 definition. Phase 5 adds:

| New Property | Type | Constraints | Notes |
|---|---|---|---|
| `ReconciliationReportId` | `Guid?` | Nullable, FK → `ReconciliationReport.Id` | Links payment to the reconciliation report that last processed it |
| `ReconciledAt` | `DateTimeOffset?` | | When the payment was last reconciled |
| `ReconciledBy` | `Guid?` | | Admin user who performed/confirmed reconciliation |

**Domain Method Updates:**

```
SetReconciliation(status, reportId, reconciledBy, notes)  // Updated signature
  Action: Update ReconciliationStatus, ReconciliationReportId, ReconciledBy, ReconciledAt, ReconciliationNotes
  Precondition: Status == Captured or Status == Refunded
```

### 6.2 DisbursementTransfer — Add Retry Fields

**File:** `Domain/Entities/Payments/DisbursementTransfer.cs` (existing)

| New Property | Type | Constraints | Notes |
|---|---|---|---|
| `RetryCount` | `int` | Default: 0 | Number of retry attempts |
| `MaxRetries` | `int` | Default: 3 | Maximum allowed retries |
| `LastRetryAt` | `DateTimeOffset?` | | When the last retry was attempted |
| `LastRetryBy` | `Guid?` | | Admin user who initiated the retry |
| `RetryReason` | `string?` | MaxLength(500) | Admin-provided reason for retry |

**Domain Method Additions:**

```
CanRetry()
  Returns: bool — Status == Failed AND RetryCount < MaxRetries

IncrementRetry(adminUserId, reason)
  Precondition: CanRetry() == true
  Action: RetryCount++, LastRetryAt = now, LastRetryBy = adminUserId, RetryReason = reason, Status → Initiated
  Throws: InvalidOperationException if CanRetry() == false
```

### 6.3 Notification — Add Retry Fields

**File:** `Domain/Entities/Notifications/Notification.cs` (existing)

| New Property | Type | Constraints | Notes |
|---|---|---|---|
| `RetryInitiatedBy` | `Guid?` | | Admin user who triggered the manual retry |
| `RetryReason` | `string?` | MaxLength(500) | Admin-provided reason for retry |

---

## 7. Domain Model — Enums & Value Objects

### 7.1 New Enums

**File:** `Domain/Enums/AdminAction.cs`

```
AdminAction:
    // Application Review
    ApplicationApproved = 1
    ApplicationRejected = 2
    ApplicationRequestedMoreInfo = 3
    ApplicationAssignedToReviewer = 4
    ApplicationBatchApproved = 5
    ApplicationBatchRejected = 6

    // KYC
    KycVerified = 10
    KycRejected = 11

    // Documents
    DocumentVerified = 20
    DocumentRejected = 21

    // Loan
    LoanDisbursed = 30
    DisbursementRetried = 31

    // Payments
    RefundInitiated = 40
    PaymentReconciled = 41
    ReconciliationReportGenerated = 42
    ReconciliationItemResolved = 43

    // Credit Assessment
    CreditScoreOverridden = 50

    // User Management
    UserDisabled = 60
    UserEnabled = 61

    // Roles & Permissions
    RoleAssigned = 70
    RoleRemoved = 71
    PermissionAssigned = 72
    PermissionRemoved = 73

    // Notifications
    NotificationRetried = 80

    // Anomaly
    AnomalyAlertDismissed = 90
    AnomalyDetectionTriggered = 91

    // Dashboard
    DashboardSnapshotRefreshed = 100
```

**File:** `Domain/Enums/ReconciliationReportStatus.cs`

```
ReconciliationReportStatus:
    Pending = 0
    InProgress = 1
    Completed = 2
    Failed = 3
```

**File:** `Domain/Enums/ReconciliationMatchStatus.cs`

```
ReconciliationMatchStatus:
    Matched = 0               // Found in both Razorpay and DB, amounts match
    AmountMismatch = 1        // Found in both but amounts differ beyond tolerance
    UnmatchedInRazorpay = 2   // In Razorpay settlement but not in DB
    MissingInRazorpay = 3     // In DB but not in Razorpay settlement
```

**File:** `Domain/Enums/ReconciliationResolution.cs`

```
ReconciliationResolution:
    Pending = 0
    ManuallyVerified = 1      // Admin confirmed the mismatch is expected
    RefundInitiated = 2       // Admin initiated a refund for this payment
    Ignored = 3               // Admin decided to ignore this mismatch (with reason)
    Escalated = 4             // Escalated to finance team / Razorpay support
```

**File:** `Domain/Enums/AdminAlertChannel.cs`

```
AdminAlertChannel:
    InApp = 0
    Email = 1
    Both = 2
```

**File:** `Domain/Enums/ChartPeriod.cs`

```
ChartPeriod:
    Daily = 0
    Weekly = 1
    Monthly = 2
    Quarterly = 3
    Yearly = 4
```

**File:** `Domain/Enums/DashboardChartMetric.cs`

```
DashboardChartMetric:
    ApplicationFunnel = 0
    MonthlyDisbursement = 1
    PortfolioQuality = 2
    CollectionEfficiency = 3
    RevenueBreakdown = 4
    NpaTrend = 5
```

### 7.2 Value Objects

**File:** `Domain/Common/DateRange.cs`

```
DateRange (record struct):
    Start: DateOnly
    End: DateOnly

    Validation: End >= Start
    Method: Contains(DateOnly date) → bool
    Method: OverlapsWith(DateRange other) → bool
    Method: DurationDays → int
    Static: ThisMonth() → DateRange
    Static: ThisQuarter() → DateRange
    Static: ThisFinancialYear() → DateRange  // India FY: April 1 - March 31
```

**File:** `Domain/Common/ChartDataPoint.cs`

```
ChartDataPoint (record):
    Label: string      // e.g., "Jan 2026", "Q1 FY26", "Personal Loan"
    Value: decimal      // The metric value
    SecondaryValue: decimal?  // Optional second axis (e.g., count vs amount)
```

---

## 8. Domain Rules & Business Logic

### 8.1 Admin Audit Rules

1. **Immutability:** AdminAuditLog records MUST NOT be updated or deleted. The entity configuration must:
   - NOT apply the global soft-delete query filter
   - NOT configure the `IAuditableEntityInterceptor` (it IS the audit)
   - Throw if `Update()` is called on the entity

2. **Mandatory Reason:** The following AdminActions require a non-empty `Reason` field:
   - `ApplicationRejected`, `KycRejected`, `DocumentRejected`, `RefundInitiated`, `CreditScoreOverridden`, `UserDisabled`, `ReconciliationItemResolved` (when resolution is Ignored or Escalated)

3. **Batch Operations:** When performing batch approve/reject, each individual item gets its own AdminAuditLog entry, all sharing the same `CorrelationId`. Maximum batch size: 50 items.

4. **Failure Logging:** If a handler throws, the `AdminAuditBehaviour` still creates an audit entry with `IsSuccess = false` and the exception message. The exception is then re-thrown.

### 8.2 Reconciliation Rules

1. **Date Range:** Maximum reconciliation period is 90 days. Enforced in domain and validator.

2. **Matching Algorithm:**
   ```
   Step 1: Fetch Razorpay settlements for period (via IRazorpayService.GetSettlementsAsync or CSV upload)
   Step 2: Build dictionary: RazorpayPaymentId → SettlementEntry
   Step 3: Fetch all Payment records with Status = Captured AND CapturedAt in [PeriodStart, PeriodEnd]
   Step 4: Build dictionary: RazorpayPaymentId → Payment

   Step 5: For each Razorpay settlement entry:
     - Look up in DB dictionary by RazorpayPaymentId
     - If found:
       - Compare amounts: DB Amount vs (Settlement Amount + Fee + Tax)
       - If |difference| <= ₹1.00 → Matched
       - If |difference| > ₹1.00 → AmountMismatch
     - If NOT found → UnmatchedInRazorpay

   Step 6: For each DB payment NOT matched in Step 5:
     → MissingInRazorpay

   Step 7: Update ReconciliationReport with summary stats
   Step 8: Update Payment.ReconciliationStatus for all matched payments
   ```

3. **Amount Comparison:** Razorpay settlement amount = payment amount MINUS processing fee MINUS tax. The formula is:
   ```
   Expected: DB_Payment.Amount
   Actual: RazorpaySettlement.Amount + RazorpaySettlement.Fee + RazorpaySettlement.Tax
   Match if: |Expected - Actual| <= configurable tolerance (default ₹1.00)
   ```

4. **Separation of Duties:** An admin cannot resolve a reconciliation item for a payment they initiated (applicable for refunds).

### 8.3 Dashboard Metrics Rules

1. **India Financial Year:** All "This Year" metrics use India FY (April 1 – March 31).
   - Example: In April 2026, "This Year" = April 2026 – March 2027

2. **Default Rate (NPA %):**
   ```
   NPA Rate = (Loans with Status = DefaultedNPA) / (Loans with Status IN {Active, Overdue, DefaultedNPA}) × 100
   ```
   If denominator is 0, NPA Rate = 0 (not NaN).

3. **Collection Efficiency:**
   ```
   Collection Efficiency = (EMIs Paid This Month Amount) / (EMIs Due This Month Amount) × 100
   ```
   If denominator is 0, Collection Efficiency = 0.

4. **Revenue:** Revenue = interest component of paid EMIs:
   ```
   Revenue = SUM(Emi.InterestComponent) WHERE Emi.Status = Paid AND Emi.PaidAt IN period
   ```

5. **Snapshot Freshness:** Dashboard queries use the latest `DashboardSnapshot` whenever one is available. A snapshot is considered current if it was generated within the last 24 hours (aligned with the daily `DashboardSnapshotJob` cadence at 01:00 IST). If the latest snapshot is older than 24 hours, return it with `isStale = true` and show a warning that the dashboard data may be outdated. Fall back to live aggregation **only** when no snapshot exists yet (e.g., initial deployment), because live aggregation is expensive and should not be the default path.

### 8.4 Application Queue Rules

1. **Assignment:** An application can be assigned to exactly one reviewer at a time. Re-assignment is allowed (with audit log).
2. **Batch Operations:** Maximum 50 items per batch. All items must have the same target status (all approve or all reject, not mixed).
3. **AI Risk Score Display:** If a CreditAssessment exists for the application's borrower, display the VelocityScore and RiskLevel. If no AI assessment, display "N/A".

### 8.5 User Management Rules

1. **Self-Protection:** Admin cannot disable their own account.
2. **SuperAdmin Protection:** Cannot disable the last active SuperAdmin.
3. **Account Status Toggle:** Disabling a user sets `LockoutEnd = DateTimeOffset.MaxValue` (permanent lockout). Enabling clears lockout. Both actions produce an audit log entry.

### 8.6 Retry Rules

1. **Disbursement Retry:**
   - Maximum 3 retries (configurable via `DisbursementTransfer.MaxRetries`)
   - Only Failed disbursements can be retried
   - Before retry, verify the disbursement hasn't actually completed on Razorpay's side (idempotency check)

2. **Notification Retry:**
   - Maximum retries controlled by existing `Notification.MaxRetries` field
   - Only Failed notifications can be retried
   - Admin provides a reason for retry
