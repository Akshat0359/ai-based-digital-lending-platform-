# Phase 5: Cross-Cutting Concerns

> **Part 4 of 4** — Covers Security, Database Seeding, Testing Strategy, Performance & Scalability, Observability & Monitoring, Implementation Order, Corner Cases & Known Risks, Recommendations, and Glossary.
>
> **Prerequisite:** Read Parts 1–3 first.

---

## Table of Contents

18. [Security Considerations](#18-security-considerations)
19. [Database Seeding & Initial Data](#19-database-seeding--initial-data)
20. [Testing Strategy](#20-testing-strategy)
21. [Performance & Scalability](#21-performance--scalability)
22. [Observability & Monitoring](#22-observability--monitoring)
23. [Implementation Order & Dependencies](#23-implementation-order--dependencies)
24. [Corner Cases & Known Risks](#24-corner-cases--known-risks)
25. [Recommendations](#25-recommendations)
26. [Glossary](#26-glossary)

---

## 18. Security Considerations

### 18.1 Admin Audit Log Security

The `AdminAuditLog` entity is the cornerstone of Phase 5 compliance. It **must** remain append-only and immutable.

| Requirement | Implementation |
|---|---|
| **No soft-delete** | `AdminAuditLog` must **not** implement `ISoftDeletable` and should inherit from `AuditLogEntity` (the existing non-soft-delete base class used by `PaymentStatusHistory`, `ApplicationStatusHistory`, `LoanStatusHistory`). Because the EF Core global `IsDeleted` query filter is only applied to entities implementing `ISoftDeletable` (see `ApplicationDbContext` lines 97–113), no `HasQueryFilter` override is needed for this entity. |
| **No updates** | EF Core configuration: map only an `INSERT` stored procedure or rely on code discipline + integration tests that assert `UPDATE` throws. In production, the database user should have **INSERT-only** permission on the `AdminAuditLog` table (no `UPDATE`, no `DELETE`). |
| **IP address capture** | `AdminAuditBehaviour` resolves `IHttpContextAccessor` to capture `HttpContext.Connection.RemoteIpAddress` and `HttpContext.Request.Headers["User-Agent"]`. These are stored for forensic analysis. |
| **PII handling** | Admin user names and IDs are stored in audit records for queryability. This is acceptable because these are **internal admin users**, not public borrower data. Borrower PII (Aadhaar, PAN, account numbers) must NEVER appear in `PreviousState` or `NewState` JSON fields — sanitise before serialisation. |
| **Retention** | Audit records are kept in the primary `AdminAuditLog` table for 12 months as hot/queryable storage. Records older than 12 months are archived to immutable cold storage (blob storage or equivalent) and retained there indefinitely. Once archival has completed successfully and integrity/restore checks have passed, the archived records may be removed from the primary table to manage table size; they must never be permanently deleted from the system of record (cold storage). |

### 18.2 Reconciliation Data Security

| Concern | Mitigation |
|---|---|
| **Razorpay settlement data** contains financial details (payment amounts, fees, UTRs) | Never cache in client-side storage (localStorage, sessionStorage). All reconciliation data is fetched server-side and served via authenticated API endpoints. |
| **Settlement CSV uploads** (future) | Validate `Content-Type` (`text/csv` or `application/vnd.ms-excel`). Scan for injection patterns (formula injection: cells starting with `=`, `+`, `-`, `@`). Reject files > 10 MB. Strip BOM characters. |
| **ReconciliationItem amounts** | Derived from authoritative sources (Razorpay API + database). Never trust user-provided amounts. The `Resolve` action changes resolution status only — it cannot modify financial amounts. |
| **Export files** | Generated server-side. Serve via time-limited download URLs (signed URL with 15-minute expiry) or stream directly via authenticated endpoint. Never generate CSV on the client side (data could be intercepted or cached in browser). |
| **Razorpay API credentials** | Settlement API uses the same `KeyId`/`KeySecret` pair from Phase 3. Already stored in User Secrets (dev) / Key Vault (prod). No additional secrets needed. |

### 18.3 Dashboard Data Security

| Concern | Mitigation |
|---|---|
| **Business metric exposure** | Dashboard endpoints restricted to admin roles only (`Admin.Dashboard.View` policy). KPI data reveals total loan portfolio, disbursement volumes, default rates — highly sensitive business intelligence. |
| **DashboardSnapshot JSON fields** | Must contain **only aggregated counts and amounts**. No borrower names, IDs, account numbers, or any PII. Validate this invariant in integration tests. |
| **Chart data parameter injection** | The `metric` path parameter in `GET /charts/{metric}` is validated against the `DashboardChartMetric` enum. Any value not in the enum returns `400 Bad Request`. Raw string values are NEVER interpolated into SQL — use parameterised queries exclusively. |
| **Rate-limit dashboard refresh** | `POST /refresh` is rate-limited to **1 request per 5 minutes per admin user**. Implemented via a distributed rate-limiting store: persist `(adminUserId, lastRefreshAt)` in the database or distributed cache (e.g., `IDistributedCache`), and reject requests where `lastRefreshAt` is less than 5 minutes ago. Additionally, use `SemaphoreSlim(1, 1)` in the handler to serialise concurrent in-process refresh operations (prevents parallel expensive queries within a single instance). This two-layer approach handles both per-admin throttling and multi-instance deployments. |
| **Snapshot staleness** | If snapshot is > 24 hours old, the API response includes `isStale = true` as a warning flag, but still returns data (graceful degradation). |

### 18.4 Authorization Matrix (Phase 5 Additions)

All Phase 5 endpoints require at minimum the `Manager` role. User and Guest roles have **no access** to any Phase 5 functionality. The matrix below shows granular permission checks within admin roles:

| Resource | Action | Manager | Administrator | SuperAdmin |
|---|---|---|---|---|
| Dashboard Stats | View | ✅ | ✅ | ✅ |
| Dashboard | Force Refresh | ❌ | ✅ | ✅ |
| Application Queue | View | ✅ | ✅ | ✅ |
| Application | Batch Review (Approve/Reject) | ❌ | ✅ | ✅ |
| Application | Assign Reviewer | ✅ | ✅ | ✅ |
| Application | Full Detail View | ✅ | ✅ | ✅ |
| Reconciliation Report | View List | ✅ | ✅ | ✅ |
| Reconciliation Report | Run New Report | ❌ | ✅ | ✅ |
| Reconciliation Item | Resolve | ❌ | ✅ | ✅ |
| Reconciliation Report | Export CSV | ✅ | ✅ | ✅ |
| User | View / Search | ✅ | ✅ | ✅ |
| User | Toggle Status (Enable/Disable) | ❌ | ✅ | ✅ |
| Disbursement | Retry Failed | ❌ | ✅ | ✅ |
| Notification | Retry Failed | ❌ | ✅ | ✅ |
| Audit Log | View / Filter | ✅ | ✅ | ✅ |
| Audit Log | Export | ❌ | ❌ | ✅ |
| Admin Preferences | View Own | ✅ (own) | ✅ (own) | ✅ (any) |
| Admin Preferences | Update Own | ✅ (own) | ✅ (own) | ✅ (any) |
| AI Dashboard | View Model Metrics | ✅ | ✅ | ✅ |

**Key Rules:**
- **Manager** is read-mostly: can view all data but cannot modify, run, or resolve anything except assign reviewers and update own preferences
- **Administrator** can perform all operational actions (reconcile, resolve, batch review, retry, toggle users) but cannot export audit logs
- **SuperAdmin** has unrestricted access including audit log export and managing any admin's preferences
- **Self-protection:** Admins cannot disable their own account (`ToggleUserStatus` returns error if `targetUserId == currentUserId`)
- **Last SuperAdmin protection:** Cannot disable the last active SuperAdmin user

### 18.5 New Authorization Policies

```
New Permissions (continuing from Phase 3/4 bitwise flags):
    ManageReconciliation  = 1048576   // (1 << 20) Run reconciliation, resolve items
    ViewAuditLog          = 2097152   // (1 << 21) View audit log entries
    ExportAuditLog        = 4194304   // (1 << 22) Export audit log (SuperAdmin only)
    ManageDashboard       = 8388608   // (1 << 23) Force dashboard refresh
    BatchReviewApplications = 16777216 // (1 << 24) Batch approve/reject applications

Policy Mappings (in AdminAuthorizationPolicyExtensions.cs):
    "Admin.Reconciliation.View"    → ManagePayments (existing from Phase 3)
    "Admin.Reconciliation.Run"     → ManageReconciliation
    "Admin.Reconciliation.Resolve" → ManageReconciliation
    "Admin.Reconciliation.Export"  → ManagePayments (existing — read-level access)
    "Admin.AuditLog.View"          → ViewAuditLog
    "Admin.AuditLog.Export"        → ExportAuditLog
    "Admin.Dashboard.View"         → ManageAnalytics (existing from Phase 3)
    "Admin.Dashboard.Refresh"      → ManageDashboard
    "Admin.Applications.BatchReview" → BatchReviewApplications
    "Admin.Users.ToggleStatus"     → ManageUsers (existing from Phase 2)
    "Admin.Disbursement.Retry"     → ManageDisbursements (existing from Phase 3)
    "Admin.Notification.Retry"     → ManageNotifications (existing from Phase 3)

Role-Permission Mappings (in RolePermissions.cs):
    SuperAdmin    → all new permissions (ManageReconciliation | ViewAuditLog | ExportAuditLog | ManageDashboard | BatchReviewApplications)
    Administrator → ManageReconciliation | ViewAuditLog | ManageDashboard | BatchReviewApplications
    Manager       → ViewAuditLog (read-only audit access)
    User          → (none — no admin panel access)
    Guest         → (none)
```

### 18.6 Input Sanitisation

| Input | Validation | Rationale |
|---|---|---|
| Settlement CSV filenames | Strip path separators (`/`, `\`), null bytes, control characters. Truncate to 255 chars. | Prevent directory traversal and filesystem attacks |
| Reconciliation date ranges | `PeriodEnd >= PeriodStart`, range ≤ 90 days, `PeriodEnd <= DateOnly.FromDateTime(DateTime.UtcNow)` | Prevent unbounded queries and future-date abuse |
| Batch review `ApplicationIds` | Each validated as `Guid.TryParse()`. Max 50 IDs per batch. Deduplicated before processing. | Prevent SQL injection, limit blast radius |
| Batch review `Decision` | Validated against `ApplicationReviewDecision` enum (`Approved`, `Rejected`, `RequestMoreInfo`). | Prevent invalid state transitions |
| Audit log export filters | Date ranges validated (max 365 days). `AdminUserId` validated as GUID. `Action` validated against `AdminAction` enum. | Prevent unbounded exports and parameter injection |
| Dashboard chart `metric` | Validated against `DashboardChartMetric` enum. | Prevent SQL injection via raw parameter |
| Reconciliation item `Notes` | Max 2000 chars, HTML-encoded, trimmed. | Prevent XSS in audit trail display |
| User search `searchTerm` | Max 200 chars, HTML-encoded, parameterised in SQL (`LIKE @term`). | Prevent SQL injection via search |
| All search/filter inputs | HTML-encoded and parameterised. No raw string concatenation in SQL. All queries use `@parameter` syntax. | Defence in depth against injection |

---

## 19. Database Seeding & Initial Data

### 19.1 AdminNotificationPreference

**Strategy:** Lazy initialization (NOT seeded). Created on first admin login via the `GetOrCreateAdminPreferencesQuery` handler. Default values:

```csharp
public static AdminNotificationPreference CreateDefault(Guid adminUserId)
{
    return new AdminNotificationPreference
    {
        AdminUserId = adminUserId,
        NotifyOnHighRiskApplication = true,
        NotifyOnReconciliationMismatch = true,
        NotifyOnNpaThresholdBreach = true,
        NotifyOnModelPerformanceDrop = true,
        NotifyOnDisbursementFailure = true,
        NotifyOnAnomalyDetected = true,
        NpaThresholdPercent = 5.00m,            // Alert when NPA rate exceeds 5%
        ModelAccuracyThresholdPercent = 70.00m,  // Alert when model AUC drops below 70%
        AlertChannel = AdminAlertChannel.InApp   // Default to in-app notifications
    };
}
```

### 19.2 DashboardSnapshot

**Strategy:** No seed data. First snapshot is created by the `DashboardSnapshotJob` on its next scheduled run (daily at 01:00 IST). Until the first snapshot exists, the `GET /stats` endpoint performs a **live aggregation** query and returns `isCachedData = false`.

### 19.3 ReconciliationReport & Items

**Strategy:** No seed data. Reports are created on-demand via `RunReconciliationReportCommand`. Items are generated by the reconciliation engine during report execution.

### 19.4 AdminAuditLog

**Strategy:** No seed data. First entries are created automatically when admin users perform any auditable action after Phase 5 deployment.

### 19.5 New Permission Seed Data

The following permissions must be added to the existing permission seeding mechanism:

```csharp
// In PermissionSeedData or equivalent migration/seeder
new ApplicationPermission { Name = "ManageReconciliation", Value = 1048576, Description = "Run reconciliation reports and resolve items" },
new ApplicationPermission { Name = "ViewAuditLog", Value = 2097152, Description = "View admin audit log entries" },
new ApplicationPermission { Name = "ExportAuditLog", Value = 4194304, Description = "Export admin audit log (SuperAdmin only)" },
new ApplicationPermission { Name = "ManageDashboard", Value = 8388608, Description = "Force dashboard snapshot refresh" },
new ApplicationPermission { Name = "BatchReviewApplications", Value = 16777216, Description = "Batch approve/reject loan applications" }
```

### 19.6 Role-Permission Seed Data

Update existing role-permission mappings:

```csharp
// SuperAdmin gets all new permissions
RolePermission.Create("SuperAdmin", "ManageReconciliation"),
RolePermission.Create("SuperAdmin", "ViewAuditLog"),
RolePermission.Create("SuperAdmin", "ExportAuditLog"),
RolePermission.Create("SuperAdmin", "ManageDashboard"),
RolePermission.Create("SuperAdmin", "BatchReviewApplications"),

// Administrator gets all except ExportAuditLog
RolePermission.Create("Administrator", "ManageReconciliation"),
RolePermission.Create("Administrator", "ViewAuditLog"),
RolePermission.Create("Administrator", "ManageDashboard"),
RolePermission.Create("Administrator", "BatchReviewApplications"),

// Manager gets read-only audit access
RolePermission.Create("Manager", "ViewAuditLog")
```

### 19.7 Migration Order (8 Migrations)

```
1. AddAdminAuditLogTable
   - Creates: AdminAuditLog table
   - NO soft-delete columns (IsDeleted, DeletedAt excluded)
   - Indexes: IX_AdminAuditLog_CreatedAtUtc (DESC)
              IX_AdminAuditLog_AdminUserId_CreatedAtUtc (DESC)
              IX_AdminAuditLog_Action
              IX_AdminAuditLog_TargetEntityType_TargetEntityId

2. AddReconciliationReportTable
   - Creates: ReconciliationReport table
   - Indexes: IX_ReconciliationReport_Status
              IX_ReconciliationReport_CreatedAtUtc (DESC)
              IX_ReconciliationReport_PeriodStart_PeriodEnd

3. AddReconciliationItemTable
   - Creates: ReconciliationItem table
   - FK → ReconciliationReport (required, cascade delete)
   - FK → Payment (optional/nullable, no cascade)
   - Indexes: IX_ReconciliationItem_ReportId_MatchStatus
              IX_ReconciliationItem_PaymentId
              IX_ReconciliationItem_RazorpayPaymentId

4. AddDashboardSnapshotTable
   - Creates: DashboardSnapshot table
   - Unique index: UX_DashboardSnapshot_SnapshotDate (one per day)
   - Index: IX_DashboardSnapshot_GeneratedAt (DESC)

5. AddAdminNotificationPreferenceTable
   - Creates: AdminNotificationPreference table
   - Unique index: UX_AdminNotificationPreference_AdminUserId (one per admin)

6. EnhancePaymentForReconciliation
   - Adds to Payment: ReconciliationStatus (enum, nullable)
                       ReconciliationReportId (Guid, nullable FK → ReconciliationReport)
                       ReconciledAt (DateTime?, nullable)
                       ReconciledBy (string, nullable)
   - Index: IX_Payment_ReconciliationStatus

7. EnhanceDisbursementForRetry
   - Adds to DisbursementTransfer: RetryCount (int, default 0)
                                    MaxRetries (int, default 3)
                                    LastRetryAt (DateTime?, nullable)
                                    LastRetryBy (string, nullable)
                                    RetryReason (string, nullable, max 500)

8. EnhanceNotificationForRetry
   - Adds to Notification: RetryInitiatedBy (string, nullable)
                            RetryReason (string, nullable, max 500)
```

---

## 20. Testing Strategy

### 20.1 Unit Tests

All unit tests use the established stack: **xUnit + Moq + FluentAssertions + AutoFixture**. Domain entity tests do NOT mock — they test pure domain logic directly.

#### AdminAuditLog Domain Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `AdminAuditLogTests` | Create valid entry with all fields | All fields set correctly, `IsSuccess = true`, `CreatedAtUtc` ≈ now |
| `AdminAuditLogTests` | Create failure entry | `IsSuccess = false`, `ErrorMessage` is non-null and non-empty |
| `AdminAuditLogTests` | Create with PreviousState and NewState | JSON serialised states stored correctly |
| `AdminAuditLogTests` | Immutability enforcement — cannot modify after creation | Properties are `init`-only; assert no public setters via reflection |
| `AdminAuditLogTests` | Null AdminUserId throws | `ArgumentException` on null/empty admin user ID |
| `AdminAuditLogTests` | Null Action throws | `ArgumentException` on null/empty action |
| `AdminAuditLogTests` | IpAddress and UserAgent stored | Values match input parameters |

#### ReconciliationReport Domain Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `ReconciliationReportTests` | Create with valid date range | Status = Pending, PeriodStart/End set, all counts = 0 |
| `ReconciliationReportTests` | State: Pending → InProgress | Status = InProgress, StartedAt set to UtcNow |
| `ReconciliationReportTests` | State: InProgress → Completed | Status = Completed, CompletedAt set, all summary stats populated |
| `ReconciliationReportTests` | State: InProgress → Failed | Status = Failed, ErrorMessage set, CompletedAt set |
| `ReconciliationReportTests` | Invalid: Completed → InProgress | Throws `InvalidOperationException` |
| `ReconciliationReportTests` | Invalid: Pending → Completed (skip InProgress) | Throws `InvalidOperationException` |
| `ReconciliationReportTests` | Invalid: Failed → Completed | Throws `InvalidOperationException` |
| `ReconciliationReportTests` | Date range > 90 days | `Create()` throws `ArgumentException` |
| `ReconciliationReportTests` | PeriodEnd > today | `Create()` throws `ArgumentException` |
| `ReconciliationReportTests` | PeriodStart > PeriodEnd | `Create()` throws `ArgumentException` |
| `ReconciliationReportTests` | Summary stats have correct totals | TotalMatched + TotalUnmatched + TotalMissing = TotalProcessed |

#### ReconciliationItem Domain Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `ReconciliationItemTests` | CreateMatched — amounts equal | MatchStatus = Matched, DifferenceAmount = 0 |
| `ReconciliationItemTests` | CreateMatched — amount mismatch detected | MatchStatus = AmountMismatch, DifferenceAmount = correct delta |
| `ReconciliationItemTests` | CreateMatched — within ₹1 tolerance | MatchStatus = Matched (₹0.99 diff is OK) |
| `ReconciliationItemTests` | CreateUnmatchedInRazorpay | MatchStatus = UnmatchedInRazorpay, PaymentId = null |
| `ReconciliationItemTests` | CreateMissingInRazorpay | MatchStatus = MissingInRazorpay, RazorpayPaymentId = null |
| `ReconciliationItemTests` | Resolve Pending item | Resolution set, ResolvedAt set, ResolvedBy set |
| `ReconciliationItemTests` | Resolve already resolved item | Throws `InvalidOperationException` |
| `ReconciliationItemTests` | Resolve with empty notes — OK for ManuallyVerified | No exception |
| `ReconciliationItemTests` | Resolve RefundInitiated requires notes | Throws if notes are empty |
| `ReconciliationItemTests` | Amount difference uses MoneyConstants.Round() | Decimal precision is 2 places |

#### DashboardSnapshot Domain Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `DashboardSnapshotTests` | Create with valid date | SnapshotDate set, all metrics = 0, GeneratedAt ≈ now |
| `DashboardSnapshotTests` | UpdateMetrics — all fields updated | Every metric property reflects new values, GeneratedAt refreshed |
| `DashboardSnapshotTests` | Collection efficiency when EmiExpected = 0 | Returns 0.0m, NOT `NaN` or `Infinity` |
| `DashboardSnapshotTests` | Default rate when TotalLoans = 0 | Returns 0.0m, NOT `NaN` or `Infinity` |
| `DashboardSnapshotTests` | India FY calculation — April 2026 | FY = April 2026 – March 2027 |
| `DashboardSnapshotTests` | India FY calculation — January 2027 | FY = April 2026 – March 2027 |
| `DashboardSnapshotTests` | India FY calculation — March 2027 | FY = April 2026 – March 2027 |
| `DashboardSnapshotTests` | Duplicate snapshot date | Factory enforces uniqueness via constructor (DB enforces via unique index) |

#### DisbursementTransfer Retry Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `DisbursementTransferRetryTests` | CanRetry when Failed and RetryCount < MaxRetries | Returns `true` |
| `DisbursementTransferRetryTests` | CanRetry when MaxRetries exceeded | Returns `false` |
| `DisbursementTransferRetryTests` | CanRetry when status is not Failed | Returns `false` |
| `DisbursementTransferRetryTests` | IncrementRetry | RetryCount increases by 1, Status → Initiated, LastRetryAt set |
| `DisbursementTransferRetryTests` | IncrementRetry when max exceeded | Throws `InvalidOperationException` |
| `DisbursementTransferRetryTests` | IncrementRetry records reason and admin | LastRetryBy and RetryReason set |

#### Notification Retry Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `NotificationRetryTests` | RetryNotification when Failed | Status → Queued, RetryInitiatedBy set |
| `NotificationRetryTests` | RetryNotification when not Failed | Throws `InvalidOperationException` |
| `NotificationRetryTests` | RetryNotification records reason | RetryReason set |

#### Command Handler Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| **RunReconciliationReportHandlerTests** | | |
| | Happy path — all payments matched | Report.Status = Completed, MatchedCount = total, UnmatchedCount = 0, MissingCount = 0 |
| | Razorpay API failure mid-run | Report.Status = Failed, ErrorMessage contains exception, partial items preserved |
| | All payments matched (zero mismatches) | Report completes with 0 unmatched, 0 missing |
| | Empty period — no payments in DB or Razorpay | Report.Status = Completed, all counts = 0 |
| | Amount mismatch detected (>₹1 difference) | AmountMismatch items created with correct DifferenceAmount |
| | Ghost payment (in Razorpay, not in DB) | UnmatchedInRazorpay item created |
| | Missing payment (in DB, not in Razorpay) | MissingInRazorpay item created |
| | Large dataset (1000+ payments) | Processed in batches, report completes successfully |
| | Concurrent report runs | Both reports complete independently (no shared state) |
| **ResolveReconciliationItemHandlerTests** | | |
| | Resolve as ManuallyVerified | Item resolution updated, audit log entry created |
| | Resolve as RefundInitiated | Triggers `InitiateRefundCommand`, item resolved, audit log created |
| | Resolve as RefundInitiated — refund fails | Resolution rolled back, error returned |
| | Resolve already resolved item | Returns 409 Conflict |
| | Resolve item from incomplete report | Returns error (report must be Completed) |
| **RetryDisbursementHandlerTests** | | |
| | Happy path — retry failed disbursement | Status reset to Initiated, Razorpay service called, audit log |
| | Max retries exceeded | Returns error "Maximum retry attempts exceeded" |
| | Disbursement already completed on Razorpay | Idempotent — marks as Completed without re-initiating |
| | Disbursement not in Failed status | Returns error "Only failed disbursements can be retried" |
| **RetryNotificationHandlerTests** | | |
| | Happy path — retry failed notification | Status reset to Queued, re-queued for processing, audit log |
| | Notification not in Failed status | Returns error |
| | Notification already succeeded | Returns error "Notification has already been sent" |
| **RefreshDashboardSnapshotHandlerTests** | | |
| | First snapshot (none exists today) | Creates new DashboardSnapshot with all metrics |
| | Existing snapshot today | Updates existing snapshot in place (upsert) |
| | Aggregation query failure | Returns error, existing snapshot (if any) preserved |
| | Rate-limited (refresh within 5 minutes) | Returns error "Dashboard was recently refreshed" (checked via distributed store) |
| **BatchReviewApplicationsHandlerTests** | | |
| | Approve 5 applications | All 5 approved, 5 audit log entries, 5 notifications queued |
| | Reject 3 applications with reason | All 3 rejected, rejection reasons stored |
| | Batch size > 50 | Validation error "Maximum batch size is 50" |
| | Some applications already processed | Skips processed apps, processes rest, returns partial result |
| | Duplicate ApplicationIds in batch | Deduplicated before processing |
| | Application not found | Skipped with error in result set |
| **AssignApplicationToReviewerHandlerTests** | | |
| | Assign to valid reviewer | Assignment recorded, audit log created |
| | Assign to non-existent admin | Returns error |
| | Reassign (already assigned) | Updated, audit log records previous assignee |
| **ToggleUserStatusHandlerTests** | | |
| | Disable user | `LockoutEnd` set to `DateTimeOffset.MaxValue`, audit log |
| | Enable user | `LockoutEnd` set to `null`, audit log |
| | Disable self | Returns error "Cannot disable your own account" |
| | Disable last active SuperAdmin | Returns error "Cannot disable the last SuperAdmin" |
| | User not found | Returns 404 error |

#### AdminAuditBehaviour Pipeline Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `AdminAuditBehaviourTests` | Successful command (implements IAuditableAdminCommand) | AdminAuditLog entry created with IsSuccess = true, PreviousState and NewState captured |
| `AdminAuditBehaviourTests` | Failed command (exception thrown) | AdminAuditLog entry created with IsSuccess = false, ErrorMessage = exception message. Exception is **re-thrown** (not swallowed). |
| `AdminAuditBehaviourTests` | Non-auditable command (does NOT implement IAuditableAdminCommand) | Passes through without creating audit entry |
| `AdminAuditBehaviourTests` | Captures IP address and User-Agent | Values from `IHttpContextAccessor` stored in audit entry |
| `AdminAuditBehaviourTests` | PreviousState serialisation excludes navigation properties | JSON does not contain circular references |
| `AdminAuditBehaviourTests` | Concurrent commands create separate audit entries | No cross-contamination between requests |

#### ReconciliationEngine Unit Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `ReconciliationEngineTests` | All matched — 10 payments, all in Razorpay | 10 items, all MatchStatus = Matched, difference = 0 |
| `ReconciliationEngineTests` | Ghost payment — in Razorpay but not in DB | 1 UnmatchedInRazorpay item created, RazorpayPaymentId set, PaymentId = null |
| `ReconciliationEngineTests` | Missing payment — in DB but not in Razorpay | 1 MissingInRazorpay item created, PaymentId set, RazorpayPaymentId = null |
| `ReconciliationEngineTests` | Amount mismatch — >₹1 difference | MatchStatus = AmountMismatch, DifferenceAmount = exact delta |
| `ReconciliationEngineTests` | Amount within tolerance — ₹0.50 difference | MatchStatus = Matched (within ₹1 tolerance) |
| `ReconciliationEngineTests` | Razorpay fee handling | Match comparison uses `Settlement.Amount + Settlement.Fee + Settlement.Tax` vs `Payment.Amount` |
| `ReconciliationEngineTests` | Empty Razorpay settlements (API returns 0) | All DB payments → MissingInRazorpay items |
| `ReconciliationEngineTests` | Empty DB payments (no captures in period) | All Razorpay settlements → UnmatchedInRazorpay items |
| `ReconciliationEngineTests` | Both empty (no payments anywhere) | 0 items, report completes with all counts = 0 |
| `ReconciliationEngineTests` | Large dataset (5000 payments) | Completes without timeout, correct item counts |
| `ReconciliationEngineTests` | Duplicate RazorpayPaymentId in settlements | Logs warning, uses first occurrence |
| `ReconciliationEngineTests` | Paise vs rupee conversion | All comparisons use `MoneyConstants.Round()` on amounts in rupees |

#### DashboardAggregationService Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `DashboardAggregationServiceTests` | All metrics computed — normal portfolio | All values non-null, non-negative |
| `DashboardAggregationServiceTests` | Empty portfolio — zero loans, zero users | All counts = 0, all amounts = 0m, no exceptions |
| `DashboardAggregationServiceTests` | India FY boundaries — April 1 start | FY query uses April 1 as start date |
| `DashboardAggregationServiceTests` | India FY boundaries — March 31 end | FY query uses March 31 as end date |
| `DashboardAggregationServiceTests` | Collection efficiency calculation | `(EmiCollected / EmiExpected) * 100` with zero-safe division |
| `DashboardAggregationServiceTests` | Default rate calculation | `(NpaLoans / TotalLoans) * 100` with zero-safe division |
| `DashboardAggregationServiceTests` | Monthly disbursement — current month only | Uses current month boundaries in IST |
| `DashboardAggregationServiceTests` | Application pipeline counts | Correct counts per status: Submitted, UnderReview, Approved, Rejected, Disbursed |
| `DashboardAggregationServiceTests` | Revenue computation | Sum of interest collected (captured payments with PaymentType = EmiPayment) |

### 20.2 Integration Tests

All integration tests use the established stack: **Testcontainers (SQL Server) + Respawn + WebApplicationFactory + custom `IntegrationTestBase`**.

#### Reconciliation Flow Integration Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `ReconciliationFlowTests` | Run report → all payments matched | `POST /reconciliation/run` → 200; Report.Status = Completed; all items MatchStatus = Matched |
| `ReconciliationFlowTests` | Run report → detect mismatch → resolve | Run → item with AmountMismatch → `POST /reconciliation/items/{id}/resolve` → item resolution updated |
| `ReconciliationFlowTests` | Run report → resolve as RefundInitiated | Resolve triggers refund → payment status changes → audit log created |
| `ReconciliationFlowTests` | Export report to CSV | `GET /reconciliation/{id}/export` → valid CSV response; Content-Type = `text/csv`; correct column headers |
| `ReconciliationFlowTests` | Re-run reconciliation for same period | Second report created independently; first report unchanged |
| `ReconciliationFlowTests` | Get reconciliation report list with filters | `GET /reconciliation` → correct pagination, status filter, date range filter |

#### Dashboard Flow Integration Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `DashboardFlowTests` | Get stats — no snapshot exists | `GET /dashboard/stats` → 200; live aggregation returned; `isCachedData = false` |
| `DashboardFlowTests` | Get stats — cached snapshot exists | Pre-create snapshot → `GET /dashboard/stats` → 200; snapshot data returned; `isCachedData = true` |
| `DashboardFlowTests` | Force refresh dashboard | `POST /dashboard/refresh` → 200; new snapshot created with current data |
| `DashboardFlowTests` | Force refresh rate limited | Two `POST /dashboard/refresh` within 5 min → second returns 429 |
| `DashboardFlowTests` | Get chart data — valid metric | `GET /dashboard/charts/ApplicationFunnel` → 200; chart data returned |
| `DashboardFlowTests` | Get chart data — invalid metric | `GET /dashboard/charts/Invalid` → 400 Bad Request |

#### Batch Operations Integration Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `BatchReviewFlowTests` | Batch approve 3 applications | `POST /applications/batch-review` → 200; all 3 applications approved; 3 audit entries in DB |
| `BatchReviewFlowTests` | Batch reject 2 applications with reasons | All rejected; rejection reasons stored in each application |
| `BatchReviewFlowTests` | Mixed batch — some already processed | Returns partial success with details of skipped items |
| `BatchReviewFlowTests` | Batch size exceeds 50 | Returns 400 validation error |

#### Retry Flow Integration Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `DisbursementRetryFlowTests` | Retry failed disbursement | `POST /disbursements/{id}/retry` → 200; status reset to Initiated; Razorpay called |
| `DisbursementRetryFlowTests` | Retry non-failed disbursement | → 400 "Only failed disbursements can be retried" |
| `DisbursementRetryFlowTests` | Retry exceeds max | → 400 "Maximum retry attempts exceeded" |
| `NotificationRetryFlowTests` | Retry failed notification | `POST /notifications/{id}/retry` → 200; status reset to Queued |
| `NotificationRetryFlowTests` | Retry non-failed notification | → 400 error |

#### Authorization Integration Tests

| Test Class | Test | Key Assertions |
|---|---|---|
| `AdminAuthorizationTests` | Manager views dashboard → 200 | Success — Manager has `Admin.Dashboard.View` |
| `AdminAuthorizationTests` | Manager runs reconciliation → 403 | Forbidden — Manager lacks `ManageReconciliation` |
| `AdminAuthorizationTests` | Manager exports audit log → 403 | Forbidden — Manager lacks `ExportAuditLog` |
| `AdminAuthorizationTests` | Manager views audit log → 200 | Success — Manager has `ViewAuditLog` |
| `AdminAuthorizationTests` | Admin batch reviews applications → 200 | Success — Administrator has `BatchReviewApplications` |
| `AdminAuthorizationTests` | Admin exports audit log → 403 | Forbidden — only SuperAdmin has `ExportAuditLog` |
| `AdminAuthorizationTests` | SuperAdmin exports audit log → 200 | Success — SuperAdmin has all permissions |
| `AdminAuthorizationTests` | Non-admin accesses any admin endpoint → 403 | Forbidden — User role has no admin permissions |
| `AdminAuthorizationTests` | Unauthenticated request → 401 | Unauthorized — no JWT token |
| `AdminAuthorizationTests` | Admin refreshes dashboard → 200 | Administrator has `ManageDashboard` |
| `AdminAuthorizationTests` | Manager refreshes dashboard → 403 | Forbidden — Manager lacks `ManageDashboard` |

### 20.3 API Client Tests

Extend `VelocityCredit.ApiClient` test suite:

| Test Class | Test | Description |
|---|---|---|
| `DashboardApiClientTests` | `GetStatsAsync()` | Correct HTTP GET call, deserialisation of `DashboardStatsDto` |
| `DashboardApiClientTests` | `GetChartDataAsync(metric)` | Correct path parameter interpolation, valid response |
| `DashboardApiClientTests` | `RefreshDashboardAsync()` | Correct HTTP POST, handles 429 rate-limit response |
| `ReconciliationApiClientTests` | `RunReportAsync(periodStart, periodEnd)` | Correct HTTP POST body, deserialisation of `ReconciliationReportDto` |
| `ReconciliationApiClientTests` | `GetReportsAsync(filters)` | Correct query string parameters, pagination handling |
| `ReconciliationApiClientTests` | `ResolveItemAsync(itemId, resolution, notes)` | Correct HTTP POST body, handles 409 Conflict |
| `ReconciliationApiClientTests` | `ExportReportAsync(reportId)` | Correct Accept header (`text/csv`), stream response handling |
| `AuditLogApiClientTests` | `GetAuditLogAsync(filters)` | Correct query parameters, pagination, deserialisation |
| `AuditLogApiClientTests` | `ExportAuditLogAsync(filters)` | Correct Accept header, stream response, handles 403 |

### 20.4 UI Tests

Blazor component tests using **bUnit** with the existing test infrastructure:

| Test Class | Test | Description |
|---|---|---|
| **AdminDashboardTests** | KPI cards render with correct values | 6 KPI `MudCard` components display formatted numbers |
| **AdminDashboardTests** | Charts render without errors | `MudChart` components mount successfully |
| **AdminDashboardTests** | Refresh button triggers API call | Click refresh → `RefreshDashboardAsync()` called → loading spinner shown |
| **AdminDashboardTests** | Stale data warning displayed | When `isStale = true`, `MudAlert` with warning shown |
| **ApplicationsQueueTests** | Filter bar renders all filter options | Status, date range, amount range, risk score filters present |
| **ApplicationsQueueTests** | Data grid renders application rows | `MudDataGrid` with correct columns and data |
| **ApplicationsQueueTests** | Batch select and review button | Checkbox selection → "Batch Review" button enabled with count |
| **ApplicationsQueueTests** | Pagination works | Next/Previous page buttons navigate correctly |
| **ApplicationReviewTests** | Two-panel layout renders | Left panel: applicant info + AI assessment; Right panel: documents + financials |
| **ApplicationReviewTests** | Approve dialog confirms action | Approve button → confirmation dialog → success notification |
| **ApplicationReviewTests** | Reject dialog requires reason | Reject button → dialog with required reason textarea |
| **UserManagementTests** | Search filters users | Type in search → debounced API call → filtered results |
| **UserManagementTests** | Status toggle shows confirmation | Click toggle → `MudDialog` confirmation → API call |
| **UserManagementTests** | Disable self shows error | Toggle own status → error snackbar "Cannot disable your own account" |
| **ReconciliationTests** | Report list renders with status chips | `MudChip` shows Completed (green), Failed (red), InProgress (blue) |
| **ReconciliationTests** | Run report date picker validation | PeriodEnd < PeriodStart → validation error shown |
| **ReconciliationTests** | Item resolution dialog | Click resolve → dialog with resolution dropdown + notes → save |
| **LogAnalyzerAdminTests** | Aggregate cards render | Total anomalies, severity breakdown, top affected borrowers |
| **LogAnalyzerAdminTests** | Anomaly alert table renders | `MudDataGrid` with columns: Borrower, Type, Severity, Date, Status |
| **LogAnalyzerAdminTests** | Drill-down to borrower | Click borrower name → navigate to borrower detail |

### 20.5 Test Data Fixtures

**AdminTestFixture:**
```
Pre-seeded admin users:
  - SuperAdmin user (Id = well-known GUID, all permissions)
  - Administrator user (Id = well-known GUID, admin-level permissions)
  - Manager user (Id = well-known GUID, manager-level permissions)
  - Regular User (Id = well-known GUID, no admin permissions)

Helpers:
  - GetAuthenticatedClient(role) → HttpClient with JWT for specified role
  - GetAdminUserId(role) → GUID for the pre-seeded admin of that role
```

**ReconciliationTestFixture:**
```
Pre-seeded payments:
  - 10 Captured payments with known RazorpayPaymentIds ("pay_test_001" through "pay_test_010")
  - 2 Failed payments (should not appear in reconciliation)
  - Known Razorpay settlement mock data matching 8 of 10 payments (2 missing, 1 ghost, 1 amount mismatch)

Helpers:
  - SeedPaymentsForPeriod(start, end, count) → creates payments with predictable IDs
  - GetMockRazorpaySettlements(matchCount, ghostCount, mismatchCount) → generates matching settlement data
```

**DashboardTestFixture:**
```
Pre-seeded data for metric computation:
  - 50 Borrowers (30 KYC verified, 20 pending)
  - 20 LoanApplications (5 Submitted, 5 UnderReview, 5 Approved, 3 Rejected, 2 Disbursed)
  - 10 Active Loans with varying disbursement amounts
  - 60 EMIs (20 Paid, 20 Due, 10 Overdue, 10 Upcoming)
  - 30 Captured Payments for the current month
  - 2 NPA loans (90+ DPD)

Helpers:
  - GetExpectedDashboardStats() → computed expected values for assertion
  - SeedLoansWithNpa(count) → creates loans in NPA status
```

### 20.6 Test Coverage Targets

| Area | Target | Rationale |
|---|---|---|
| Domain entities (Phase 5) | ≥ 95% line coverage | Core business logic must be thoroughly tested |
| Command handlers | ≥ 90% line coverage | All happy paths + error paths covered |
| Query handlers | ≥ 85% line coverage | Read operations with less branching |
| ReconciliationEngine | ≥ 95% line coverage | Financial matching algorithm must be bullet-proof |
| DashboardAggregationService | ≥ 90% line coverage | Aggregation edge cases (zero division, empty data) |
| AdminAuditBehaviour | ≥ 95% line coverage | Audit trail is compliance-critical |
| API endpoints (integration) | 100% endpoint coverage | Every endpoint must have at least one integration test |
| Authorization policies | 100% policy coverage | Every policy must be tested for both grant and deny |

---

## 21. Performance & Scalability

### 21.1 Query Performance

| Query | Expected Volume | Optimization | Index Required |
|---|---|---|---|
| Dashboard stats (snapshot lookup) | Every admin page load (~100/day) | Single-row lookup by `SnapshotDate = today` | `UX_DashboardSnapshot_SnapshotDate` |
| Dashboard live aggregation (fallback) | Rare (only when no snapshot) | Raw SQL with pre-computed aggregates | Existing indexes on Loan.Status, Emi.Status, Payment.Status |
| Chart data — application funnel | Per dashboard load | `GROUP BY Status` on LoanApplication | Existing `IX_LoanApplication_Status` |
| Chart data — monthly disbursement | Per chart render | `GROUP BY MONTH(DisbursedAt)` on DisbursementTransfer | `IX_DisbursementTransfer_CompletedAt` (existing) |
| Chart data — collection efficiency | Per chart render | Monthly EMI collected vs expected | `IX_Emi_DueDate_Status` (existing from Phase 2) |
| Reconciliation report list | Per admin visit (~50/day) | Paginated, sorted by CreatedAtUtc DESC | `IX_ReconciliationReport_CreatedAtUtc` |
| Reconciliation items by report | Per report detail view | Filtered by ReportId + MatchStatus | `IX_ReconciliationItem_ReportId_MatchStatus` |
| Audit log — recent entries | Frequent (admin viewing ~200/day) | Paginated, sorted by CreatedAtUtc DESC | `IX_AdminAuditLog_CreatedAtUtc` |
| Audit log — per admin filter | Occasional (~50/day) | Filtered by AdminUserId, sorted by CreatedAtUtc | `IX_AdminAuditLog_AdminUserId_CreatedAtUtc` |
| Audit log — entity lookup | Occasional (~30/day) | Filtered by TargetEntityType + TargetEntityId | `IX_AdminAuditLog_TargetEntityType_TargetEntityId` |
| Audit log export | Rare (~5/day, SuperAdmin only) | Streamed CSV generation, no full materialisation | Same indexes + streaming |
| Application queue — filtered list | Frequent (~300/day) | Server-side filtering + pagination | Existing `IX_LoanApplication_Status`, new composite for multi-filter |
| User search | Frequent (~200/day) | `LIKE @term%` (prefix search) | Existing `IX_User_Email`, `IX_User_UserName` |

### 21.2 Dashboard Performance

| Technique | Impact | Details |
|---|---|---|
| **DashboardSnapshot cache** | Eliminates 6 expensive aggregation queries per page load | Single-row lookup vs. SUM/COUNT across Loans, EMIs, Payments, Applications, Users, DisbursementTransfers |
| **Snapshot refresh rate-limiting** | Max 1 refresh per 5 minutes | Prevents DoS via repeated expensive aggregations |
| **Raw SQL for aggregation** | 3–5× faster than EF Core LINQ for complex GROUP BY | Use `FromSqlRaw` or Dapper for read-only dashboard queries. Avoid N+1 by computing all metrics in a single SQL batch. |
| **Background pre-computation** | Zero-latency page load | `DashboardSnapshotJob` runs daily at 01:00 IST. Dashboard page always reads from snapshot. Admins can force refresh via `POST /refresh` (rate-limited to 1 per 5 minutes per admin). |
| **Incremental update (future)** | Reduce refresh cost | Instead of recomputing all metrics, update only changed values. Not needed for Phase 5 (full recompute is fast enough for expected data volumes). |

**Expected Performance:**
- Dashboard page load (cached): < 50ms (single row SELECT)
- Dashboard page load (live fallback): < 2 seconds (6 aggregation queries)
- Dashboard refresh: < 5 seconds (recompute all metrics)

### 21.3 Reconciliation Performance

| Technique | Impact | Details |
|---|---|---|
| **Batch processing** | Handles 10,000+ payments | Process in chunks of 1,000 payments per batch |
| **Dictionary-based matching** | O(1) lookup per payment | Build `Dictionary<string, RazorpaySettlementEntry>` from Razorpay data and `Dictionary<string, Payment>` from DB data — O(n) build, O(1) per match |
| **Razorpay API pagination** | Handles large settlement lists | Fetch 100 settlements per page, accumulate in-memory |
| **Bulk insert for items** | Fast DB writes | Use `AddRangeAsync()` for batch insert of ReconciliationItems (1000 at a time) |
| **Timeout protection** | Prevent runaway reconciliation | 5-minute timeout on entire reconciliation operation. If exceeded, mark report as Failed with partial results. |

**Expected Performance:**
- 1,000 payments: < 5 seconds (including Razorpay API calls)
- 10,000 payments: < 30 seconds
- 50,000 payments: < 3 minutes (consider background job for large periods)

### 21.4 Admin Audit Log Performance

| Concern | Strategy |
|---|---|
| **Append-only table grows continuously** | Plan for archival after 12 months. Current projection: ~500 entries/day = ~180K entries/year = ~50MB/year (manageable). |
| **Index on `(CreatedAtUtc DESC)`** | Optimises "recent entries" query — the most common access pattern |
| **Index on `(AdminUserId, CreatedAtUtc DESC)`** | Optimises per-admin queries — second most common pattern |
| **Index on `(TargetEntityType, TargetEntityId)`** | Optimises entity-specific lookups (e.g., "all actions on Loan X") |
| **Index on `(Action)`** | Optimises filtering by action type (e.g., "all reconciliation actions") |
| **Table partitioning (future)** | Consider monthly partitioning when table exceeds 1M rows. Not needed for Phase 5 launch. |
| **PreviousState / NewState JSON size** | JSON fields can be large (complex entities). Limit to 8KB per field. Use `System.Text.Json` with `JsonIgnore` on navigation properties. |
| **Export performance** | Stream CSV rows directly to response (don't buffer entire result set in memory). Use `IAsyncEnumerable<AdminAuditLogDto>` from repository. |

### 21.5 Caching Strategy

| Data | Cache Type | TTL | Invalidation Trigger |
|---|---|---|---|
| Dashboard snapshot | Database (DashboardSnapshot table) | Until next refresh (daily at 01:00 IST) | `POST /dashboard/refresh` or `DashboardSnapshotJob` |
| Dashboard chart data | No cache (computed from snapshot) | — | Snapshot refresh |
| Reconciliation reports | No cache (DB read) | — | Changes on every new report |
| Audit log entries | No cache (append-only, always fresh) | — | N/A |
| Application queue list | No cache (real-time data needed) | — | N/A |
| User search results | No cache (real-time data needed) | — | N/A |
| Admin notification preferences | In-memory per request | Request lifetime | Updated on save |
| Permission claims | JWT token (token lifetime) | JWT expiry (60 min) | Re-login or token refresh |

---

## 22. Observability & Monitoring

### 22.1 Structured Logging

Use the existing structured logging patterns (Serilog / ASP.NET `ILogger`). All Phase 5 events follow the established `LoggerMessage.Define` pattern for high-performance logging.

| Event | Level | Data Fields |
|---|---|---|
| Dashboard stats requested | Information | `AdminUserId`, `IsCachedData`, `SnapshotAge` |
| Dashboard snapshot refreshed | Information | `AdminUserId`, `RefreshDurationMs`, `MetricCount` |
| Dashboard snapshot job completed | Information | `JobRunId`, `DurationMs`, `SnapshotDate` |
| Dashboard snapshot job failed | Error | `JobRunId`, `Exception`, `SnapshotDate` |
| Reconciliation report started | Information | `ReportId`, `AdminUserId`, `PeriodStart`, `PeriodEnd` |
| Reconciliation report completed | Information | `ReportId`, `DurationMs`, `TotalMatched`, `TotalUnmatched`, `TotalMissing`, `TotalAmountMismatch` |
| Reconciliation report failed | Error | `ReportId`, `DurationMs`, `ErrorMessage`, `PartialItemCount` |
| Reconciliation item resolved | Information | `ItemId`, `ReportId`, `AdminUserId`, `Resolution`, `MatchStatus` |
| Reconciliation export generated | Information | `ReportId`, `AdminUserId`, `RowCount`, `FileSizeBytes` |
| Batch review completed | Information | `AdminUserId`, `BatchSize`, `ApprovedCount`, `RejectedCount`, `SkippedCount` |
| Batch review partial failure | Warning | `AdminUserId`, `BatchSize`, `SuccessCount`, `ErrorCount`, `ErrorDetails` |
| Application assigned to reviewer | Information | `ApplicationId`, `ReviewerId`, `AssignedBy` |
| User status toggled | Warning | `TargetUserId`, `AdminUserId`, `NewStatus`, `Reason` |
| User status toggle blocked (self) | Warning | `AdminUserId`, `Reason` |
| User status toggle blocked (last SuperAdmin) | Warning | `TargetUserId`, `AdminUserId`, `Reason` |
| Disbursement retry initiated | Information | `DisbursementId`, `AdminUserId`, `RetryCount`, `Reason` |
| Disbursement retry failed (max exceeded) | Warning | `DisbursementId`, `AdminUserId`, `RetryCount`, `MaxRetries` |
| Notification retry initiated | Information | `NotificationId`, `AdminUserId`, `Reason` |
| Audit log entry created | Debug | `AuditLogId`, `AdminUserId`, `Action`, `TargetEntityType`, `IsSuccess` |
| Audit log export initiated | Information | `AdminUserId`, `FilterDateFrom`, `FilterDateTo`, `ExpectedRowCount` |
| Admin preferences updated | Information | `AdminUserId`, `ChangedFields` |
| NPA classification job completed | Information | `JobRunId`, `DurationMs`, `NewNpaCount`, `RevertedCount` |
| Alert generation job completed | Information | `JobRunId`, `AlertsGenerated`, `CriticalCount` |
| Archive job completed | Information | `JobRunId`, `ArchivedRecords`, `TableName` |
| Razorpay settlement API call | Information | `PeriodStart`, `PeriodEnd`, `SettlementCount`, `DurationMs` |
| Razorpay settlement API failure | Error | `PeriodStart`, `PeriodEnd`, `StatusCode`, `ErrorMessage` |

**NEVER log:** Borrower PII (Aadhaar, PAN, account numbers), raw settlement amounts for individual borrowers, full JSON state (use truncated summaries for large states), Razorpay API credentials.

### 22.2 Health Checks

Extend existing health checks in `app.MapHealthChecks()`:

| Check | Type | Description | Severity |
|---|---|---|---|
| `RazorpaySettlementApiHealthCheck` | HTTP | Verify connectivity to Razorpay Settlements API. Call `GET /v1/settlements?count=1` with basic auth → 200 OK | Degraded (reconciliation unavailable, other features work) |
| `DashboardSnapshotFreshnessCheck` | Custom | Check `DashboardSnapshot.GeneratedAt` for today's snapshot. Alert if > 24 hours old. | Degraded (stale dashboard data, not critical) |
| `AuditLogTableGrowthCheck` | Custom | Check row count in `AdminAuditLog`. Alert if > 500K rows without archival configured. | Degraded (performance may degrade) |
| `ReconciliationJobHealthCheck` | Custom | Check last successful reconciliation job run. Alert if > 48 hours since last run (when enabled). | Degraded (reconciliation may be stale) |

### 22.3 OpenTelemetry Metrics

Add to the existing `Meter` instance from Aspire ServiceDefaults:

```
velocity.admin.dashboard.requests                  — Counter
    Tags: cached=true|false
    Description: Total dashboard stat requests

velocity.admin.dashboard.snapshot_age_hours         — Gauge
    Description: Hours since last dashboard snapshot refresh

velocity.admin.dashboard.refresh_duration_ms        — Histogram
    Description: Time to refresh dashboard snapshot

velocity.admin.reconciliation.runs                  — Counter
    Tags: status=Completed|Failed
    Description: Reconciliation reports executed

velocity.admin.reconciliation.duration_ms           — Histogram
    Description: End-to-end reconciliation duration

velocity.admin.reconciliation.items_processed       — Counter
    Tags: match_status=Matched|AmountMismatch|UnmatchedInRazorpay|MissingInRazorpay
    Description: Reconciliation items by match status

velocity.admin.reconciliation.unmatched_current     — Gauge
    Description: Current count of unresolved unmatched items

velocity.admin.reconciliation.missing_current       — Gauge
    Description: Current count of unresolved missing items

velocity.admin.audit.entries                        — Counter
    Tags: action={AdminAction}, success=true|false
    Description: Admin audit log entries created

velocity.admin.batch_review.size                    — Histogram
    Description: Number of applications per batch review

velocity.admin.batch_review.duration_ms             — Histogram
    Description: Batch review processing time

velocity.admin.retry.disbursement                   — Counter
    Tags: outcome=Success|Failed|MaxExceeded
    Description: Disbursement retry attempts

velocity.admin.retry.notification                   — Counter
    Tags: outcome=Success|Failed
    Description: Notification retry attempts

velocity.admin.user.status_toggle                   — Counter
    Tags: action=Enabled|Disabled
    Description: User enable/disable actions

velocity.admin.npa.classification                   — Counter
    Tags: direction=NewNpa|Reverted
    Description: NPA classification changes

velocity.admin.export.generated                     — Counter
    Tags: type=Reconciliation|AuditLog
    Description: Export files generated
```

### 22.4 Alerts (Production)

| Alert | Condition | Severity | Action |
|---|---|---|---|
| Reconciliation mismatches | Unmatched + Missing items > 10 in a single report | High | Investigate Razorpay settlement data; check for webhook processing failures |
| Reconciliation report failure | Report status = Failed | Medium | Check Razorpay API connectivity; review error logs |
| Dashboard snapshot stale | No snapshot generated in > 24 hours | Medium | Check DashboardSnapshotJob execution; verify SQL Server connectivity |
| NPA spike | New NPA classifications > 5 in a single job run | High (business) | Alert risk management team; review affected loans |
| Audit log growth | AdminAuditLog table > 500K rows | Low | Plan archival; consider table partitioning |
| Admin account disabled | Any admin account disabled | High | Verify action was intentional; check audit log for context |
| Batch review large batch | Batch size > 30 (approaching limit of 50) | Low | Monitor for potential automation abuse |
| Disbursement retry max exceeded | Disbursement reaches MaxRetries (3) | High | Manual intervention required; contact Razorpay support |
| Notification retry failures | > 10 notification retries in 1 hour | Medium | Check notification service (SendGrid) connectivity |
| Reconciliation duration | Reconciliation takes > 5 minutes | Medium | Investigate data volume; consider period splitting |
| Export file size | Export file > 50MB | Low | Consider date range reduction; implement streaming if not already |
| Razorpay settlement API errors | > 3 consecutive API failures | High | Check Razorpay API status; verify credentials |

---

## 23. Implementation Order & Dependencies

### 23.1 Recommended Implementation Sequence

```
Week 1: Foundation — Domain & Data Access
  1.  Domain entities: AdminAuditLog, ReconciliationReport, ReconciliationItem,
      DashboardSnapshot, AdminNotificationPreference
  2.  Enums: AdminAction, ReconciliationReportStatus, ReconciliationMatchStatus,
      ReconciliationResolution, AdminAlertChannel, ChartPeriod, DashboardChartMetric
  3.  Enhanced domain methods: Payment.SetReconciliation(), DisbursementTransfer.CanRetry(),
      DisbursementTransfer.IncrementRetry(), Notification.RetryNotification()
  4.  EF Core entity configurations (5 new + 3 enhanced)
  5.  Database migrations (8 migrations in order per §19.7)
  6.  Repository interfaces: IAdminAuditLogRepository, IReconciliationReportRepository,
      IReconciliationItemRepository, IDashboardSnapshotRepository, IAdminNotificationPreferenceRepository
  7.  Repository implementations
  8.  Update IUnitOfWork with 5 new repository properties
  9.  Seed new permissions and role-permission mappings
  10. Unit tests for ALL domain entities (state transitions, validations, immutability)

Week 2: Core Services & Pipeline
  11. AdminAuditBehaviour MediatR pipeline behaviour
      — IAuditableAdminCommand marker interface
      — IPipelineBehavior<TRequest, TResponse> implementation
      — Register in DI container after TransactionBehavior so the success audit entry participates in the same transaction as the handler (order: ValidationBehavior → IdempotencyBehavior → TransactionBehavior → AdminAuditBehaviour → PerformanceBehavior)
  12. IReconciliationEngine interface + ReconciliationEngine implementation
      — Dictionary-based matching algorithm
      — Tolerance-based amount comparison
      — Batch processing for large datasets
  13. IDashboardAggregationService interface + DashboardAggregationService implementation
      — Raw SQL aggregation queries
      — India FY date boundary handling
      — Zero-safe division for rates/percentages
  14. IRazorpaySettlementService interface + implementation (extends existing Razorpay infrastructure)
      — GetSettlementsAsync(periodStart, periodEnd) → List<RazorpaySettlementEntry>
      — Pagination handling (100 per page)
  15. Unit tests for AdminAuditBehaviour, ReconciliationEngine, DashboardAggregationService

Week 3: Command & Query Handlers
  16. Reconciliation commands:
      — RunReconciliationReportCommand + Handler + Validator
      — ResolveReconciliationItemCommand + Handler + Validator
      — ExportReconciliationReportCommand + Handler
  17. Dashboard commands & queries:
      — RefreshDashboardSnapshotCommand + Handler
      — GetDashboardStatsQuery + Handler
      — GetDashboardChartDataQuery + Handler
  18. Application enhancement commands:
      — BatchReviewApplicationsCommand + Handler + Validator
      — AssignApplicationToReviewerCommand + Handler + Validator
      — GetApplicationQueueQuery + Handler (enhanced with filters)
  19. User management commands:
      — ToggleUserStatusCommand + Handler + Validator
  20. Retry commands:
      — RetryDisbursementCommand + Handler + Validator
      — RetryNotificationCommand + Handler + Validator
  21. Audit log queries:
      — GetAuditLogQuery + Handler (paginated, filtered)
      — ExportAuditLogQuery + Handler (streaming CSV)
  22. Admin preference commands & queries:
      — GetOrCreateAdminPreferencesQuery + Handler
      — UpdateAdminPreferencesCommand + Handler + Validator
  23. Unit tests for ALL handlers (happy path + error paths + edge cases)

Week 4: API Layer & Background Jobs
  24. AdminDashboardController (3 endpoints: GET /stats, GET /charts/{metric}, POST /refresh)
  25. AdminReconciliationController (5 endpoints: GET list, POST run, GET detail, POST resolve, GET export)
  26. AdminAuditLogController (2 endpoints: GET list, GET export)
  27. Enhanced AdminApplicationsController (batch review, assign reviewer, enhanced queue)
  28. Enhanced UsersController (toggle status, enhanced search)
  29. Enhanced NotificationsController (retry endpoint)
  30. Enhanced DisbursementsController (retry endpoint)
  31. Enhanced AdminAiController (model metrics)
  32. Authorization policies: register 5 new policies in AdminAuthorizationPolicyExtensions.cs
  33. Background job: DashboardSnapshotJob (daily at 01:00 IST)
  34. Background job: ReconciliationScheduleJob (daily at 2 AM IST, configurable)
  35. Background job: NpaClassificationJob (daily at 1 AM IST)
  36. Background job: AdminAlertGenerationJob (every 4 hours)
  37. Background job: AuditLogArchiveJob (monthly, archives > 12 months to cold storage)
  38. Integration tests for ALL API endpoints + authorization matrix

Week 5: Frontend — Admin Screens
  39. Admin Dashboard screen (KPI cards, 4 charts, refresh button, last-updated timestamp)
  40. Application Queue screen (filter bar, data grid, batch select, batch review dialog)
  41. Application Review screen (two-panel layout, approve/reject/request-more-info actions)
  42. User Management Console screen (search bar, user grid, status toggle with confirmation)
  43. Reconciliation screen (report list, run report dialog, item detail with resolution)
  44. Log Analyzer Admin screen (aggregate cards, anomaly alerts table, severity breakdown)
  45. AI Dashboard Enhancement (model accuracy charts, prediction volume, alert counts)
  46. Admin notification preferences panel (accessible from admin profile)
  47. UI tests for all 7 screens

Week 6: Testing, Performance & Polish
  48. Complete unit test coverage (target: per §20.6)
  49. Complete integration test coverage (all flows, all authorization paths)
  50. Performance testing: dashboard aggregation (< 5 sec), reconciliation (< 30 sec for 10K payments)
  51. Load testing: concurrent admin users (20 simultaneous), batch operations
  52. Security review: audit log immutability, PII in JSON fields, authorization bypass attempts
  53. Documentation updates (API docs, admin user guide)
  54. Code review and PR merge
```

### 23.2 Dependency Graph

```
Phase 2-4 entities (Loan, Emi, Payment, DisbursementTransfer, Notification, CreditAssessment, etc.)
    │
    ├─── New Domain Entities ──┬── EF Core Configurations ──→ Migrations (8 in sequence)
    │    (§1-3)                │
    │                          ├── Repository Interfaces ──→ Repository Implementations ──→ IUnitOfWork update
    │                          │
    │                          └── Enhanced Entity Methods (Payment.SetReconciliation, etc.)
    │
    ├─── Permission Seed Data ──→ Role-Permission Seed Data
    │
    ├─── AdminAuditBehaviour ──→ All admin command handlers (dependency)
    │    (must be first)
    │
    ├─── ReconciliationEngine ──→ RunReconciliationReportHandler
    │    + IRazorpaySettlementService
    │
    ├─── DashboardAggregationService ──→ RefreshDashboardSnapshotHandler ──→ DashboardSnapshotJob
    │
    ├─── Command Handlers ──→ API Controllers ──→ Frontend Screens
    │
    ├─── Query Handlers ──→ API Controllers ──→ Frontend Screens
    │
    └─── Background Jobs (depend on: Repositories, Services, UoW)
         ├── DashboardSnapshotJob
         ├── ReconciliationScheduleJob
         ├── NpaClassificationJob
         ├── AdminAlertGenerationJob
         └── AuditLogArchiveJob
```

### 23.3 Critical Path

```
Domain Entities → EF Configs → Migrations → Repositories → UoW
    → AdminAuditBehaviour (foundation for all admin commands)
    → ReconciliationEngine → RunReconciliationReportHandler
    → AdminReconciliationController → Reconciliation Screen

This is the highest-complexity flow and should be the first priority after foundation work.
The Dashboard flow is high-value but lower-risk (read-only aggregation).
```

---

## 24. Corner Cases & Known Risks

### 24.1 Critical Corner Cases

| # | Scenario | Risk | Mitigation |
|---|---|---|---|
| 1 | **Concurrent dashboard refresh requests** | Multiple expensive aggregation queries simultaneously | Rate-limit `POST /refresh` to 1 per 5 minutes per admin via a distributed rate-limiting store (DB or `IDistributedCache`): persist `(adminUserId, lastRefreshAt)` and reject if within 5-minute window. Use `SemaphoreSlim(1, 1)` in the handler to serialise concurrent in-process refresh operations within a single instance. Second request returns "Dashboard was recently refreshed" with the existing snapshot. |
| 2 | **Reconciliation with Razorpay API timeout mid-run** | Partial reconciliation results, report stuck in InProgress | Wrap Razorpay API call in `try-catch`. On timeout, call `report.MarkFailed("Razorpay API timeout after X seconds")`. Preserve any items created before failure. Admin can re-run for the same period. |
| 3 | **Settlement CSV with unexpected format/encoding** | Parser failure, potential injection | Validate BOM, encoding (UTF-8 expected), column headers before parsing. Reject with descriptive error. Sanitise formula-injection patterns (`=`, `+`, `-`, `@` at cell start). |
| 4 | **Batch review: apps processed between load and submit** | Stale data — reviewing already-processed applications | Handler checks each application's current status before processing. Skips already-processed apps with a per-item status in the response: `{ applicationId, result: "Skipped", reason: "Already approved" }`. |
| 5 | **Admin disabling user with active auto-debit mandates** | Mandates continue to charge disabled user | `ToggleUserStatusCommand` does NOT cancel mandates (that requires Razorpay API call). Show warning in UI: "This user has active auto-debit mandates that will continue." Consider adding optional mandate cancellation in future phase. |
| 6 | **NPA reclassification after partial payment** | Loan classified as NPA but partial payment received (< full EMI) | NPA classification checks DPD (Days Past Due). If a partial payment brings the oldest overdue EMI's DPD below 90, the loan should revert from NPA to Overdue status. `NpaClassificationJob` re-evaluates all NPA loans daily. |
| 7 | **Audit log table growing unbounded** | Performance degradation over years | `AuditLogArchiveJob` archives records > 12 months to immutable cold storage (blob storage or equivalent). Archived records are retained indefinitely in cold storage and are still queryable via explicit archive query endpoints (future). Once archive integrity is verified, archived records are removed from the primary table. Alert at 500K rows in the primary table. |
| 8 | **Timezone mismatch: Razorpay IST vs DB UTC vs Dashboard IST** | Reconciliation mismatches at day boundaries | All date comparisons convert to UTC boundaries. `PeriodStart at 00:00 IST = PeriodStart at 18:30 UTC (previous day)`. Dashboard displays in IST using `TimeZoneInfo.ConvertTimeFromUtc()`. All internal storage remains UTC. |
| 9 | **Empty portfolio (zero loans/users)** | Division by zero in metrics, NaN in dashboard | All percentage calculations use zero-safe division: `totalLoans == 0 ? 0m : (npaLoans / totalLoans) * 100m`. Every aggregation query returns 0 for empty datasets, never `null` or `NaN`. |
| 10 | **ReconciliationItem for a refunded payment** | Payment was captured then refunded — Razorpay settlement may include the original capture | Match by `RazorpayPaymentId`. If payment status in DB is Refunded but appears in settlement as captured, create item with MatchStatus = **Matched** and add note: "Payment refunded after capture — settlement amount represents original capture". The settlement correctly reflects the capture; the refund is a separate transaction. This is informational, not an error. |
| 11 | **Multiple reconciliation runs covering overlapping periods** | Items may reference same payments across reports | Each report creates its own items independently. `Payment.ReconciliationReportId` tracks the **latest** reconciliation. Previous report's items are historical snapshots and are not updated. |
| 12 | **Chart data for periods with no data points** | Empty chart, confusing UX | Return empty data array with `{ labels: ["Jan", "Feb", ...], data: [0, 0, ...] }`. Frontend renders chart with zero-value bars/lines rather than empty state. |
| 13 | **Export files exceeding memory limits** | Large reconciliation reports (10K+ items) or audit log exports (100K+ rows) | Stream CSV rows directly to `HttpResponse.Body` using `IAsyncEnumerable`. Never materialise entire result set in memory. Use `Response.ContentType = "text/csv"` + `StreamWriter`. |
| 14 | **Admin notification preferences for deleted admin users** | Orphaned preferences in DB | Preferences are lazy-created (§19.1). If an admin user is soft-deleted, their preferences remain but are inert (no code references them). Cleanup job can be added in future. Foreign key is NOT cascading to avoid accidental data loss. |
| 15 | **Reviewer assignment to admin without review permission** | Manager assigned as reviewer but cannot approve/reject | Validate that assigned reviewer has `BatchReviewApplications` permission OR is an Administrator/SuperAdmin. Return error if target admin lacks required permissions. |
| 16 | **Batch review with duplicate ApplicationIds in request** | Same application processed twice in one batch | Deduplicate `ApplicationIds` before processing: `command.ApplicationIds.Distinct().ToList()`. Log warning if duplicates detected. |
| 17 | **Dashboard snapshot job failure — stale data shown** | Admin sees outdated metrics without realising | If snapshot is > 24 hours old, include `isStale = true` and `lastRefreshedAt` in API response. Frontend shows `MudAlert` warning: "Dashboard data is stale (last updated: {time}). Refresh recommended." |
| 18 | **Razorpay settlement amounts in paise vs rupees** | Mismatch in comparison (100× off) | Razorpay APIs (including settlements) return integer amounts in the smallest currency unit (**paise**), consistent with the existing `RazorpayService` which parses `amount` as `Int64` (paise) and uses `RupeesToPaise()` for outbound calls. The `IRazorpaySettlementService` must convert settlement amounts from paise to rupees (`amount / 100m`) before comparing with DB amounts stored in rupees. Always use `MoneyConstants.Round()` after conversion. Verify with integration test using known Razorpay test data. |
| 19 | **Financial Year boundary: March 31 → April 1 transition** | Dashboard metrics for "this FY" shift at midnight April 1 IST | `DashboardAggregationService` computes FY dynamically: `if (now.Month >= 4) FYStart = April 1 of current year; else FYStart = April 1 of previous year; FYEnd = FYStart.AddYears(1).AddDays(-1)`. Snapshot stores FY boundaries for consistency. |
| 20 | **Admin audit log for system-initiated actions (background jobs)** | Background jobs have no `HttpContext`, no admin user | System actions use a well-known `SYSTEM_USER_ID` constant (e.g., `Guid.Empty` or a seeded system user). `AdminAuditBehaviour` detects missing `HttpContext` and uses system user. IP = "system", UserAgent = "BackgroundJob/{JobName}". |
| 21 | **Browser tab refresh during batch operation submission** | Double submission of batch review | `IdempotencyBehavior` in MediatR pipeline prevents double processing. `BatchReviewCommand` includes client-generated `IdempotencyKey`. Second submission with same key returns cached result. |
| 22 | **Reconciliation for payments that were later refunded** | Captured payment appears in Razorpay settlement, but DB shows Refunded status | ReconciliationEngine checks `Payment.Status`. If Refunded, creates item with MatchStatus = Matched but adds note: "Payment refunded after capture — settlement amount represents original capture". This is informational, not an error. |

### 24.2 Known Risks

| Risk | Probability | Impact | Mitigation |
|---|---|---|---|
| **Razorpay Settlements API rate limits** | Medium | Medium | Razorpay imposes rate limits (varies by plan). Implement exponential backoff with jitter. Cache settlement data for re-runs within the same day. |
| **Dashboard aggregation performance degrades with data growth** | Medium | Medium | Raw SQL aggregations are efficient but will slow as loan portfolio grows beyond 100K loans. Monitor query duration. Consider materialised views or pre-computed tables for Phase 6. |
| **AdminAuditLog table size** | High (certain) | Low (with mitigation) | Table WILL grow continuously. Archival job mitigates impact. Partitioning can be added later. 500 entries/day is manageable for years. |
| **Batch review blast radius** | Low | High | An admin batch-approving 50 loans incorrectly could cause significant financial exposure. Mitigation: confirmation dialog with summary, audit trail, max batch size of 50, require reason for batch reject. |
| **Reconciliation false positives** | Medium | Medium | Razorpay settlement timing (T+2 for settlements) may cause "missing in Razorpay" items that are simply not yet settled. Admin education: run reconciliation for periods T+3 or later. Document in admin user guide. |
| **Background job conflicts on multi-instance deployment** | Medium | High | Use database-level distributed locks (`sp_getapplock` in SQL Server) for all background jobs. Ensure only one instance runs each job at a time. |
| **Stale permission cache after role change** | Low | Medium | Permission changes require re-login (JWT contains permission claims). If an admin's permissions are changed, their current JWT remains valid until expiry (60 min). Consider implementing token revocation for Phase 6. |
| **Razorpay API version changes** | Low | Medium | Pin Razorpay API version (`v1`) in base URL. Monitor Razorpay changelog. Test against new versions before upgrading. |

---

## 25. Recommendations

### 25.1 Architecture Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 1 | **Implement AdminAuditBehaviour first** — it is the foundation for all admin commands | Must | Every admin command depends on automatic audit capture. Building this first establishes the pattern and ensures no admin action goes unaudited from day one. |
| 2 | **Use raw SQL for dashboard aggregation** — avoid EF Core LINQ for complex GROUP BY queries | Must | Dashboard queries span 6+ tables with SUM, COUNT, CASE WHEN, GROUP BY. Raw SQL via `FromSqlRaw` or Dapper is 3–5× faster and far more readable for complex aggregations. |
| 3 | **Stream CSV exports** — never buffer entire export in memory | Must | Reconciliation reports and audit logs can have 10K–100K+ rows. Use `IAsyncEnumerable<T>` + `StreamWriter` to write CSV rows directly to `HttpResponse.Body`. |
| 4 | **Consider SignalR for real-time dashboard updates** (future phase) | Should (Phase 6) | Currently, dashboard refresh is manual (button click) or scheduled (background job). Real-time push via SignalR would eliminate polling and improve admin experience. Not needed for Phase 5 MVP. |
| 5 | **Add data export scheduling** — auto-generate monthly reconciliation reports | Should (Phase 6) | Finance teams need regular reconciliation reports. A configurable schedule (e.g., "run reconciliation on 3rd of every month for previous month") would eliminate manual work. |

### 25.2 Data & Performance Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 6 | **Consider table partitioning for AdminAuditLog** after 1M+ records | Should (future) | SQL Server table partitioning by month enables efficient archival and improves query performance for recent data. Not needed for initial launch but plan the partition scheme now. |
| 7 | **Add full-text index on AdminAuditLog Notes/Reason fields** | Should | Enables efficient free-text search across audit entries. Without this, `LIKE '%term%'` scans are expensive. Consider SQL Server Full-Text Search or Lucene-based indexing. |
| 8 | **Implement an admin approval workflow for high-value actions** | Should (Phase 6) | Batch approvals > ₹50L total, refunds > ₹10L, or user disablements could require two-admin approval (maker-checker pattern). Phase 5 captures the audit trail; Phase 6 can add the workflow. |
| 9 | **Consider generating PDF reconciliation reports** for finance team | Nice-to-have | Finance teams often need formal PDF reports with headers, summaries, and signatures for compliance. Use QuestPDF or similar library. CSV is sufficient for Phase 5. |
| 10 | **Add "undo" capability for user status toggle** within 5-minute window | Nice-to-have | Allow admins to quickly reverse an accidental disable. After 5 minutes, require full re-enable flow. Reduces operational friction. |

### 25.3 Security Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 11 | **Add admin session timeout** — separate from user session | Should | Admin sessions should have shorter timeout (30 min idle) compared to regular user sessions (60 min). Reduces risk of unattended admin sessions. |
| 12 | **Implement admin two-factor authentication** before Phase 6 | Must (Phase 6 pre-req) | Admin accounts have elevated access to financial data and user management. 2FA adds critical security layer. Phase 5 captures audit trail; Phase 6 should require 2FA for all admin accounts. |
| 13 | **Add rate limiting per admin user** (not just per IP) | Should | Prevents automation abuse where a single admin account makes thousands of requests. Implement per-user rate limits: 100 req/min for read operations, 20 req/min for write operations. |
| 14 | **Consider adding email notifications for reconciliation mismatch alerts** | Should | When a reconciliation report has > 5 mismatches, automatically email the configured admin users. Uses existing notification infrastructure + AdminNotificationPreference settings. |

### 25.4 Frontend Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 15 | **Add dashboard widget customisation** — admin can reorder/hide KPI cards | Nice-to-have | Different admin roles care about different metrics. Managers may want application pipeline; finance team wants collection efficiency. Store preferences in `AdminNotificationPreference` (extend with `DashboardLayout` JSON). |
| 16 | **Add keyboard shortcuts for batch operations** | Nice-to-have | Power users reviewing many applications benefit from keyboard shortcuts: `A` = approve, `R` = reject, `N` = next, `P` = previous. Improves throughput for high-volume review. |
| 17 | **Implement skeleton loaders for all admin screens** | Should | Admin screens fetch data from multiple endpoints. Show `MudSkeleton` placeholders for each section while data loads. Perceived performance improvement. |
| 18 | **Add print-friendly reconciliation report view** | Should | Finance teams often print reconciliation reports for physical records. Add a print stylesheet that hides navigation and formats data in a compact layout. |

### 25.5 Operational Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 19 | **Schedule reconciliation for T+3** (3 days after period end) | Should | Razorpay settlements follow T+2 cycle (captured payments are settled to merchant bank account after 2 business days). Running reconciliation for a period before settlements are complete causes false "missing in Razorpay" items. Document this in admin user guide and set default schedule to T+3. |
| 20 | **Monitor background job execution** — log start/end/duration for every run | Must | All 5 background jobs must log execution metadata. Alert if any job hasn't run in > 2× its expected interval. Use existing Aspire health check infrastructure. |
| 21 | **Set up admin user onboarding documentation** | Should | Create a "Phase 5 Admin Guide" covering: dashboard interpretation, reconciliation workflow, batch review best practices, audit log searching, and user management procedures. |
| 22 | **Plan for multi-tenant admin isolation** (future) | Nice-to-have (future) | If VelocityCredit scales to multiple lending partners, admin users should only see data for their assigned partner. Phase 5 assumes single-tenant; Phase 7+ may need tenant isolation. |

---

## 26. Glossary

| Term | Definition |
|---|---|
| **NPA** | Non-Performing Asset — loan where EMI payments are overdue by 90+ days. RBI classification requires NBFCs to mark such loans as NPA. |
| **DPD** | Days Past Due — number of calendar days since the EMI due date without payment. Used for NPA classification: 30 DPD (SMA-0), 31–60 DPD (SMA-1), 61–90 DPD (SMA-2), 90+ DPD (NPA). |
| **Collection Efficiency** | Percentage of expected EMI amount actually collected in a given period. Formula: `(Total EMI Collected / Total EMI Expected) × 100`. Target: > 95%. |
| **Reconciliation** | Process of matching internal payment records against Razorpay settlement data to detect discrepancies (missing payments, amount mismatches, ghost payments). |
| **Settlement** | Razorpay's transfer of collected payment amounts to the merchant's (VelocityCredit's) bank account. Follows T+2 settlement cycle (2 business days after capture). |
| **Ghost Payment** | Payment appearing in Razorpay settlement but NOT found in the application database. Indicates a payment was captured by Razorpay but the webhook was missed or processing failed. |
| **Missing Payment** | Payment found in the application database (Status = Captured) but NOT appearing in the Razorpay settlement data for the expected period. May indicate settlement delay or Razorpay data issue. |
| **Amount Mismatch** | Payment found in both DB and Razorpay settlement but with a difference exceeding the tolerance threshold (₹1.00). Often caused by fee/tax discrepancies or partial settlements. |
| **RBAC** | Role-Based Access Control — security model where access permissions are assigned to roles (SuperAdmin, Administrator, Manager, User, Guest) and users inherit permissions via their assigned role(s). |
| **IST** | India Standard Time — UTC+5:30. Razorpay operates in IST. All user-facing dates in VelocityCredit are displayed in IST. Internal storage uses UTC. |
| **FY** | Financial Year — In India, the financial year runs from April 1 to March 31 of the following year. FY 2026–27 = April 1, 2026 to March 31, 2027. |
| **UTR** | Unique Transaction Reference — unique identifier assigned by the bank to a fund transfer (NEFT/RTGS/IMPS). Used as proof of disbursement. |
| **KPI** | Key Performance Indicator — quantifiable metrics used to evaluate business performance. Phase 5 dashboard tracks: total users, active loans, EMI collection rate, default rate, disbursement volume, application pipeline. |
| **SHAP** | SHapley Additive exPlanations — game-theory-based method for explaining individual ML model predictions. Shows each feature's contribution to a prediction. Used in VelocityCredit's AI credit assessment (Phase 4). |
| **SMA** | Special Mention Account — RBI classification for stressed loans: SMA-0 (1–30 DPD), SMA-1 (31–60 DPD), SMA-2 (61–90 DPD). Precursor to NPA classification. |
| **Append-Only** | Data access pattern where records can only be inserted, never updated or deleted. Used for AdminAuditLog to ensure immutable audit trail for regulatory compliance. |
| **Maker-Checker** | Workflow pattern where one person initiates an action (maker) and another authorises it (checker). Recommended for high-value admin operations in Phase 6. |
| **T+2 Settlement** | Razorpay's settlement cycle — payments captured on day T are settled (transferred to merchant bank) on day T+2 (2 business days later). Weekends and bank holidays extend the cycle. |
| **IdempotencyKey** | Client-generated unique identifier included in write requests to prevent duplicate processing. Used in batch review and other admin commands via the existing `IdempotencyBehavior` pipeline. |
| **IAuditableAdminCommand** | MediatR marker interface that signals the `AdminAuditBehaviour` pipeline to capture audit log entries before and after command execution. All admin write commands implement this interface. |

---

## End of Phase 5 Implementation Guide

This four-document plan covers every aspect needed to implement Phase 5: Admin Panel Enhancement. The documents should be read in order (01 → 04) and referenced during implementation.

**Key implementation file counts:**
- Domain entities: 5 new (AdminAuditLog, ReconciliationReport, ReconciliationItem, DashboardSnapshot, AdminNotificationPreference)
- Enhanced entities: 3 (Payment, DisbursementTransfer, Notification)
- Enums: 7 new (AdminAction, ReconciliationReportStatus, ReconciliationMatchStatus, ReconciliationResolution, AdminAlertChannel, ChartPeriod, DashboardChartMetric)
- Permissions: 5 new (ManageReconciliation, ViewAuditLog, ExportAuditLog, ManageDashboard, BatchReviewApplications)
- MediatR pipeline: 1 new (AdminAuditBehaviour)
- Service interfaces: 3 new (IReconciliationEngine, IDashboardAggregationService, IRazorpaySettlementService)
- Infrastructure services: 3 new
- CQRS handlers: 12 commands + 12 queries = 24 new handlers
- Repositories: 5 new
- API controllers: 3 new + 5 enhanced = 8 total
- Frontend screens: 7 new admin screens
- Background jobs: 5 new (DashboardSnapshot, ReconciliationSchedule, NpaClassification, AlertGeneration, AuditLogArchive)
- EF migrations: 8 new
- Database indexes: 12+ new

*Return to [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) for the document index.*
