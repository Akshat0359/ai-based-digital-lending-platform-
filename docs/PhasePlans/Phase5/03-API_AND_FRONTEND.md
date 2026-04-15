# Phase 5: API & Frontend Layer

> **Part 3 of 4** — Covers API Endpoints & Contracts, Error Handling & Edge Cases, and all 7 Admin Frontend Screens with Detailed UX Layouts.
>
> **Prerequisite:** Read [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) and [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) first.

---

## Table of Contents

| § | Title | What You Will Find |
|---|---|---|
| 14 | [API Layer — New Endpoints & Contracts](#14-api-layer--new-endpoints--contracts) | AdminDashboardController, AdminReconciliationController, AdminAuditLogController |
| 15 | [API Layer — Enhanced Endpoints](#15-api-layer--enhanced-endpoints) | AdminApplicationsController, UsersController, AdminAiController enhancements |
| 16 | [API Layer — Error Handling & Edge Cases](#16-api-layer--error-handling--edge-cases) | Phase 5 error response catalogue, idempotency, rate limiting |
| 17 | [Frontend — Admin Screens & UX Flows](#17-frontend--admin-screens--ux-flows) | 7 admin screens with wireframes, components, interactions, corner cases |

---

## 14. API Layer — New Endpoints & Contracts

Phase 5 introduces **three new controllers** in the AdminApi project. All follow the established
patterns: `[ApiController]`, versioned routes, `ApiResponse<T>` wrapper, JWT Bearer auth with
policy-based authorization, and MediatR command/query dispatch.

### 14.1 AdminDashboardController

**Route prefix:** `api/v{version:apiVersion}/admin/dashboard`

```csharp
[ApiController]
[Route("api/v{version:apiVersion}/admin/dashboard")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminDashboardController : ControllerBase
```

#### Endpoint Matrix

| # | Method | Route | Policy | Description |
|---|--------|-------|--------|-------------|
| 1 | GET | `/stats` | `Admin.Dashboard.View` | Dashboard KPI statistics |
| 2 | GET | `/charts/{metric}` | `Admin.Dashboard.View` | Chart data for a specific metric |
| 3 | POST | `/refresh` | `Admin.Dashboard.Refresh` | Force dashboard snapshot refresh |

---

#### 14.1.1 GET `/stats` — Dashboard KPI Statistics

Returns the latest `DashboardSnapshot` aggregated metrics. If the newest snapshot is less than
24 hours old (aligned with the daily `DashboardSnapshotJob` cadence at 01:00 IST), it is returned
as the current snapshot. If the newest snapshot is older than 24 hours, the endpoint returns that
snapshot with `isStale = true`. If no snapshot exists at all, the endpoint falls back to live
aggregation for the response (this only occurs on initial deployment before the first job run).

**Query Parameters:** None.

**Response — `ApiResponse<DashboardStatsDto>`**

```csharp
public record DashboardStatsDto
{
    // ── User Metrics ──────────────────────────────────────────
    public int TotalRegisteredUsers { get; init; }
    public int TotalKycVerifiedUsers { get; init; }

    // ── Application Pipeline ──────────────────────────────────
    public ApplicationPipelineDto ApplicationsPipeline { get; init; } = null!;

    // ── Loan Portfolio ────────────────────────────────────────
    public int ActiveLoansCount { get; init; }
    public decimal TotalDisbursedAmount { get; init; }
    public decimal MonthlyDisbursedAmount { get; init; }

    // ── EMI & Collection ──────────────────────────────────────
    public decimal EmiExpectedThisMonth { get; init; }
    public decimal EmiCollectedThisMonth { get; init; }
    public decimal EmiOverdueAmount { get; init; }

    // ── Risk Metrics ──────────────────────────────────────────
    public decimal DefaultRate { get; init; }             // NPA % — (NPA loans / total loans) × 100
    public decimal CollectionEfficiency { get; init; }    // (Collected / Expected) × 100

    // ── Revenue ───────────────────────────────────────────────
    public decimal RevenueThisMonth { get; init; }
    public decimal RevenueThisQuarter { get; init; }
    public decimal RevenueThisYear { get; init; }

    // ── Portfolio Breakdown ───────────────────────────────────
    public PortfolioBreakdownDto PortfolioBreakdown { get; init; } = null!;

    // ── AI Metrics ────────────────────────────────────────────
    public int HighRiskApplicationsCount { get; init; }
    public int AiPredictionsToday { get; init; }

    // ── Metadata ──────────────────────────────────────────────
    public DateTime SnapshotGeneratedAt { get; init; }
    public bool IsCachedData { get; init; }
}

public record ApplicationPipelineDto
{
    public int Submitted { get; init; }
    public int UnderReview { get; init; }
    public int Approved { get; init; }
    public int Rejected { get; init; }
    public int Disbursed { get; init; }
}

public record PortfolioBreakdownDto
{
    public PortfolioSegmentDto Active { get; init; } = null!;
    public PortfolioSegmentDto Overdue { get; init; } = null!;
    public PortfolioSegmentDto Npa { get; init; } = null!;
    public PortfolioSegmentDto Closed { get; init; } = null!;
}

public record PortfolioSegmentDto
{
    public int Count { get; init; }
    public decimal Amount { get; init; }
}
```

**Response example (HTTP 200):**

```json
{
  "success": true,
  "data": {
    "totalRegisteredUsers": 4520,
    "totalKycVerifiedUsers": 3187,
    "applicationsPipeline": {
      "submitted": 142, "underReview": 38, "approved": 67,
      "rejected": 23, "disbursed": 812
    },
    "activeLoansCount": 389,
    "totalDisbursedAmount": 23450000.00,
    "monthlyDisbursedAmount": 3120000.00,
    "emiExpectedThisMonth": 1850000.00,
    "emiCollectedThisMonth": 1739000.00,
    "emiOverdueAmount": 111000.00,
    "defaultRate": 2.31,
    "collectionEfficiency": 94.0,
    "revenueThisMonth": 485000.00,
    "revenueThisQuarter": 1320000.00,
    "revenueThisYear": 4870000.00,
    "portfolioBreakdown": {
      "active": { "count": 350, "amount": 18500000.00 },
      "overdue": { "count": 30, "amount": 3200000.00 },
      "npa": { "count": 9, "amount": 1750000.00 },
      "closed": { "count": 423, "amount": 0.00 }
    },
    "highRiskApplicationsCount": 12,
    "aiPredictionsToday": 87,
    "snapshotGeneratedAt": "2026-04-15T10:32:00Z",
    "isCachedData": false
  },
  "message": "Dashboard statistics retrieved successfully",
  "timestamp": "2026-04-15T10:32:01Z"
}
```

---

#### 14.1.2 GET `/charts/{metric}` — Chart Data

Returns pre-aggregated chart data for a specific metric, formatted for direct consumption by
MudChart / Chart.js.

**Route Parameters:**

| Param | Type | Validation |
|-------|------|------------|
| `metric` | `DashboardChartMetric` (enum) | Required. See enum below. |

**Query Parameters:**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `period` | `ChartPeriod` | `Monthly` | `Daily`, `Weekly`, `Monthly`, `Quarterly` |
| `from` | `DateOnly` | 6 months ago | Must be ≤ `to` |
| `to` | `DateOnly` | today | Must be ≥ `from`; range ≤ 2 years |

**DashboardChartMetric Enum:**

```csharp
public enum DashboardChartMetric
{
    ApplicationFunnel,       // Bar chart — applications by status
    MonthlyDisbursement,     // Line chart — disbursement amounts over time
    PortfolioQuality,        // Pie chart — active / overdue / NPA / closed
    CollectionEfficiency,    // Line chart — collection % over time
    RevenueBreakdown,        // Bar chart — interest / fees / penalties
    NpaTrend                 // Line chart — NPA % over time
}
```

**Response — `ApiResponse<ChartDataDto>`**

```csharp
public record ChartDataDto
{
    public string ChartType { get; init; } = null!;      // "bar" | "line" | "pie"
    public string Title { get; init; } = null!;
    public string[] Labels { get; init; } = [];
    public ChartDatasetDto[] Datasets { get; init; } = [];
}

public record ChartDatasetDto
{
    public string Label { get; init; } = null!;
    public decimal[] Data { get; init; } = [];
    public string? BackgroundColor { get; init; }
    public string? BorderColor { get; init; }
}
```

**Response example — `GET /charts/MonthlyDisbursement?period=Monthly&from=2026-01-01&to=2026-04-15`:**

```json
{
  "success": true,
  "data": {
    "chartType": "line",
    "title": "Monthly Disbursement Volume",
    "labels": ["Jan 2026", "Feb 2026", "Mar 2026", "Apr 2026"],
    "datasets": [
      {
        "label": "Disbursed Amount (₹)",
        "data": [2850000.00, 3100000.00, 3450000.00, 3120000.00],
        "borderColor": "#1976D2",
        "backgroundColor": "rgba(25, 118, 210, 0.1)"
      }
    ]
  },
  "message": "Chart data retrieved successfully",
  "timestamp": "2026-04-15T10:34:00Z"
}
```

---

#### 14.1.3 POST `/refresh` — Force Dashboard Snapshot Refresh

Enqueues a `RefreshDashboardSnapshotCommand` via MediatR. Throttled to once per 5 minutes.

**Request Body:** None.

**Response — `ApiResponse<DashboardRefreshResultDto>`**

```csharp
public record DashboardRefreshResultDto
{
    public bool Accepted { get; init; }
    public DateTime? PreviousRefreshAt { get; init; }
    public DateTime EstimatedCompletionAt { get; init; }
}
```

**Success response (HTTP 202):**

```json
{
  "success": true,
  "data": {
    "accepted": true,
    "previousRefreshAt": "2026-04-15T10:27:00Z",
    "estimatedCompletionAt": "2026-04-15T10:33:30Z"
  },
  "message": "Dashboard refresh has been queued",
  "timestamp": "2026-04-15T10:32:01Z"
}
```

**Throttled response (HTTP 429):**

```json
{
  "success": false,
  "message": "Dashboard was refreshed less than 5 minutes ago",
  "errors": ["Next refresh available at 2026-04-15T10:37:00Z"],
  "timestamp": "2026-04-15T10:33:00Z"
}
```

---

### 14.2 AdminReconciliationController

**Route prefix:** `api/v{version:apiVersion}/admin/reconciliation`

```csharp
[ApiController]
[Route("api/v{version:apiVersion}/admin/reconciliation")]
[ApiVersion("1.0")]
[Authorize(Policy = AdminPolicyNames.Reconciliation.Manage)]
[Produces("application/json")]
public partial class AdminReconciliationController : ControllerBase
```

#### Endpoint Matrix

| # | Method | Route | Policy | Description |
|---|--------|-------|--------|-------------|
| 1 | GET | `/reports` | `Admin.Reconciliation.View` | List reconciliation reports |
| 2 | GET | `/reports/{id}` | `Admin.Reconciliation.View` | Report detail with line items |
| 3 | POST | `/reports/run` | `Admin.Reconciliation.Run` | Run new reconciliation |
| 4 | PUT | `/items/{id}/resolve` | `Admin.Reconciliation.Resolve` | Resolve a reconciliation item |
| 5 | GET | `/reports/{id}/export` | `Admin.Reconciliation.View` | Export report to CSV |
| 6 | POST | `/reports/upload-settlement` | `Admin.Reconciliation.Run` | Upload Razorpay settlement CSV |

---

#### 14.2.1 GET `/reports` — List Reconciliation Reports

**Query Parameters:**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `page` | int | 1 | ≥ 1 |
| `pageSize` | int | 20 | 1–100 |
| `status` | `ReconciliationReportStatus?` | null | `InProgress`, `Completed`, `Failed` |
| `from` | DateOnly? | null | Must be ≤ `to` |
| `to` | DateOnly? | null | Must be ≥ `from` |

**Response — `ApiResponse<PagedResult<ReconciliationReportSummaryDto>>`**

```csharp
public record ReconciliationReportSummaryDto
{
    public Guid Id { get; init; }
    public DateOnly PeriodStart { get; init; }
    public DateOnly PeriodEnd { get; init; }
    public ReconciliationReportStatus Status { get; init; }
    public int TotalPayments { get; init; }
    public int MatchedCount { get; init; }
    public int UnmatchedCount { get; init; }
    public int MissingCount { get; init; }
    public int MismatchedCount { get; init; }
    public decimal MatchRate { get; init; }              // (Matched / Total) × 100
    public string InitiatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
}
```

---

#### 14.2.2 GET `/reports/{id}` — Report Detail with Items

Returns the full reconciliation report including all line items with pagination.

**Route Parameters:**

| Param | Type | Validation |
|-------|------|------------|
| `id` | Guid | Required |

**Query Parameters:**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `itemPage` | int | 1 | ≥ 1 |
| `itemPageSize` | int | 50 | 1–100 |
| `matchStatus` | `MatchStatus?` | null | Filter items by status |

**Response — `ApiResponse<ReconciliationReportDetailDto>`**

```csharp
public record ReconciliationReportDetailDto
{
    public Guid Id { get; init; }
    public DateOnly PeriodStart { get; init; }
    public DateOnly PeriodEnd { get; init; }
    public ReconciliationReportStatus Status { get; init; }
    public string InitiatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }

    // ── Summary Counts ────────────────────────────────────────
    public int TotalPayments { get; init; }
    public int MatchedCount { get; init; }
    public int UnmatchedCount { get; init; }
    public int MissingCount { get; init; }
    public int MismatchedCount { get; init; }
    public decimal TotalAmountProcessed { get; init; }
    public decimal TotalAmountMismatched { get; init; }
    public decimal MatchRate { get; init; }

    // ── Line Items (paginated) ────────────────────────────────
    public PagedResult<ReconciliationItemDto> Items { get; init; } = null!;
}

public record ReconciliationItemDto
{
    public Guid Id { get; init; }
    public Guid? PaymentId { get; init; }
    public string? RazorpayPaymentId { get; init; }
    public string? RazorpayOrderId { get; init; }
    public MatchStatus MatchStatus { get; init; }
    public decimal? InternalAmount { get; init; }
    public decimal? RazorpayAmount { get; init; }
    public decimal? AmountDifference { get; init; }
    public string? MismatchReason { get; init; }
    public ReconciliationResolution? Resolution { get; init; }
    public string? ResolvedBy { get; init; }
    public DateTime? ResolvedAt { get; init; }
    public string? ResolutionNotes { get; init; }
}
```

---

#### 14.2.3 POST `/reports/run` — Run New Reconciliation

Dispatches `RunReconciliationReportCommand`. Only one reconciliation may run at a time.
Maximum period span is 90 days.

**Request — `RunReconciliationRequest`**

```csharp
public record RunReconciliationRequest
{
    [Required]
    public DateOnly PeriodStart { get; init; }

    [Required]
    public DateOnly PeriodEnd { get; init; }

    public bool IncludeSettlementData { get; init; } = true;
}
```

**Validation Rules:**
- `PeriodStart` ≤ `PeriodEnd`
- `PeriodEnd` ≤ today
- Span ≤ 90 days → 422 if exceeded
- No other reconciliation currently `InProgress` → 409 if violated

**Response — `ApiResponse<ReconciliationRunResultDto>`**

```csharp
public record ReconciliationRunResultDto
{
    public Guid ReportId { get; init; }
    public ReconciliationReportStatus Status { get; init; }     // InProgress
    public DateTime EstimatedCompletionAt { get; init; }
}
```

**Success response (HTTP 202):**

```json
{
  "success": true,
  "data": {
    "reportId": "a1b2c3d4-...",
    "status": "InProgress",
    "estimatedCompletionAt": "2026-04-15T10:40:00Z"
  },
  "message": "Reconciliation report has been queued",
  "timestamp": "2026-04-15T10:35:00Z"
}
```

---

#### 14.2.4 PUT `/items/{id}/resolve` — Resolve a Reconciliation Item

Allows an admin to manually resolve an unmatched or mismatched reconciliation item.

**Route Parameters:**

| Param | Type | Validation |
|-------|------|------------|
| `id` | Guid | Required — must reference an existing ReconciliationItem |

**Request — `ResolveReconciliationItemRequest`**

```csharp
public record ResolveReconciliationItemRequest
{
    [Required]
    public ReconciliationResolution Resolution { get; init; }

    [MaxLength(1000)]
    public string? Notes { get; init; }
}
```

**ReconciliationResolution Enum:**

```csharp
public enum ReconciliationResolution
{
    ManuallyVerified,        // Admin verified the payment is correct
    RefundInitiated,         // Admin initiated a refund for this item
    Ignored,                 // Admin chose to ignore this discrepancy
    Escalated,               // Escalated to finance team
    DuplicatePayment,        // Identified as duplicate — refund in progress
    PartialMatch             // Partial amount match accepted
}
```

**Validation Rules:**
- Item must not already be resolved → 409 if violated
- Item must belong to a `Completed` report (not `InProgress`)
- `Resolution` must be a valid enum value

**Success response (HTTP 200):**

```json
{
  "success": true,
  "data": {
    "id": "item-guid-...",
    "matchStatus": "AmountMismatch",
    "resolution": "ManuallyVerified",
    "resolvedBy": "admin@velocitycredit.in",
    "resolvedAt": "2026-04-15T10:45:00Z",
    "notes": "Verified with Razorpay support — rounding difference"
  },
  "message": "Reconciliation item resolved successfully",
  "timestamp": "2026-04-15T10:45:01Z"
}
```

---

#### 14.2.5 GET `/reports/{id}/export` — Export Report to CSV

Streams the reconciliation report as a CSV file. Large reports (> 100,000 rows) are rejected.

**Route Parameters:**

| Param | Type | Validation |
|-------|------|------------|
| `id` | Guid | Required |

**Query Parameters:**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `format` | string | `csv` | Only `csv` supported in Phase 5 |

**Response:** `Content-Type: text/csv` file download with `Content-Disposition: attachment`.

**CSV Columns:**

```
PaymentId, RazorpayPaymentId, RazorpayOrderId, MatchStatus,
InternalAmount, RazorpayAmount, AmountDifference, MismatchReason,
Resolution, ResolvedBy, ResolvedAt, ResolutionNotes
```

**Error — report too large (HTTP 422):**

```json
{
  "success": false,
  "message": "Export exceeds maximum row limit of 100,000",
  "timestamp": "2026-04-15T10:46:00Z"
}
```

---

#### 14.2.6 POST `/reports/upload-settlement` — Upload Razorpay Settlement CSV

Accepts a Razorpay settlement CSV file for offline reconciliation. The file is validated,
parsed, and stored for use by subsequent reconciliation runs.

**Request:** `multipart/form-data`

| Field | Type | Validation |
|-------|------|------------|
| `file` | `IFormFile` | Required, `.csv` only, max 10 MB |
| `settlementDate` | `DateOnly` | Required |

**Response — `ApiResponse<SettlementUploadResultDto>`**

```csharp
public record SettlementUploadResultDto
{
    public Guid UploadId { get; init; }
    public int TotalRows { get; init; }
    public int ValidRows { get; init; }
    public int SkippedRows { get; init; }
    public string[] Warnings { get; init; } = [];
}
```

**Success response (HTTP 200):**

```json
{
  "success": true,
  "data": {
    "uploadId": "upload-guid-...",
    "totalRows": 1542,
    "validRows": 1538,
    "skippedRows": 4,
    "warnings": [
      "Row 234: Invalid payment ID format — skipped",
      "Row 891: Duplicate entry — skipped"
    ]
  },
  "message": "Settlement file uploaded and parsed successfully",
  "timestamp": "2026-04-15T10:50:00Z"
}
```

---

### 14.3 AdminAuditLogController

**Route prefix:** `api/v{version:apiVersion}/admin/audit-log`

```csharp
[ApiController]
[Route("api/v{version:apiVersion}/admin/audit-log")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminAuditLogController : ControllerBase
```

#### Endpoint Matrix

| # | Method | Route | Policy | Description |
|---|--------|-------|--------|-------------|
| 1 | GET | `/` | `Admin.AuditLog.View` | Paginated audit log with filters |
| 2 | GET | `/export` | `Admin.AuditLog.Export` | Export audit log (SuperAdmin only) |

---

#### 14.3.1 GET `/` — Paginated Audit Log

Returns the immutable admin audit trail with comprehensive filtering. All admin actions
captured by the `AdminAuditBehaviour` pipeline are queryable here.

**Query Parameters:**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `page` | int | 1 | ≥ 1 |
| `pageSize` | int | 50 | 1–100 |
| `adminUserId` | Guid? | null | Filter by performing admin |
| `action` | string? | null | Filter by action name (e.g. `ReviewApplication`) |
| `entityType` | string? | null | Filter by entity (e.g. `Application`, `Payment`) |
| `entityId` | Guid? | null | Filter by specific entity |
| `from` | DateTime? | null | UTC — inclusive |
| `to` | DateTime? | null | UTC — inclusive |
| `severity` | `AuditSeverity?` | null | `Info`, `Warning`, `Critical` |

**Response — `ApiResponse<PagedResult<AdminAuditLogDto>>`**

```csharp
public record AdminAuditLogDto
{
    public Guid Id { get; init; }
    public DateTime Timestamp { get; init; }
    public string AdminUserId { get; init; } = null!;
    public string AdminUserName { get; init; } = null!;
    public string AdminEmail { get; init; } = null!;
    public string Action { get; init; } = null!;           // Command name
    public string EntityType { get; init; } = null!;        // e.g. "Application"
    public Guid? EntityId { get; init; }
    public AuditSeverity Severity { get; init; }
    public string? OldValue { get; init; }                  // JSON snapshot before
    public string? NewValue { get; init; }                  // JSON snapshot after
    public string? IpAddress { get; init; }
    public string? UserAgent { get; init; }
    public string? Notes { get; init; }
}

public enum AuditSeverity
{
    Info,        // Standard operations (view, list)
    Warning,     // State-changing operations (approve, reject)
    Critical     // Security-sensitive (user disable, role change, export)
}
```

**Response example (HTTP 200):**

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "audit-guid-...",
        "timestamp": "2026-04-15T10:30:00Z",
        "adminUserId": "admin-guid-...",
        "adminUserName": "Priya Sharma",
        "adminEmail": "priya@velocitycredit.in",
        "action": "ReviewApplication",
        "entityType": "Application",
        "entityId": "app-guid-...",
        "severity": "Warning",
        "oldValue": "{\"status\":\"UnderReview\"}",
        "newValue": "{\"status\":\"Approved\",\"conditions\":[\"Salary slip required\"]}",
        "ipAddress": "203.0.113.42",
        "userAgent": "Mozilla/5.0 ...",
        "notes": null
      }
    ],
    "page": 1,
    "pageSize": 50,
    "totalCount": 1247,
    "totalPages": 25
  },
  "message": "Audit log retrieved successfully",
  "timestamp": "2026-04-15T10:51:00Z"
}
```

---

#### 14.3.2 GET `/export` — Export Audit Log (SuperAdmin Only)

Exports the filtered audit log as a CSV file. Restricted to `SuperAdmin` role.
Maximum export size is 100,000 rows.

**Query Parameters:** Same filters as GET `/` (excluding pagination), plus:

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `format` | string | `csv` | Only `csv` in Phase 5 |

**Response:** `Content-Type: text/csv` file download.

**CSV Columns:**

```
Timestamp, AdminUserName, AdminEmail, Action, EntityType, EntityId,
Severity, OldValue, NewValue, IpAddress, Notes
```

**Validation:**
- Caller must have `SuperAdmin` role — 403 if not
- Date range required for export (no unbounded exports)
- Result set ≤ 100,000 rows — 422 if exceeded

---

## 15. API Layer — Enhanced Endpoints

Phase 5 enhances several existing controllers with new endpoints, richer DTOs, and
additional query capabilities.

### 15.1 AdminApplicationsController — Enhancements

**Existing route prefix:** `api/v{version:apiVersion}/admin/applications`

#### New & Enhanced Endpoints

| # | Method | Route | Policy | Status | Description |
|---|--------|-------|--------|--------|-------------|
| 1 | GET | `/` | `Admin.Applications.View` | **Enhanced** | Advanced filtering & sorting |
| 2 | GET | `/{id}/full` | `Admin.Applications.View` | **New** | Complete application review data |
| 3 | POST | `/batch-review` | `Admin.Applications.Review` | **New** | Batch approve/reject |
| 4 | POST | `/{id}/assign` | `Admin.Applications.Assign` | **New** | Assign to reviewer |
| 5 | POST | `/{id}/request-info` | `Admin.Applications.Review` | **New** | Request more documents |

---

#### 15.1.1 GET `/` — Enhanced Application Queue

**New Query Parameters (added to existing):**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `riskLevel` | `RiskLevel?` | null | `Low`, `Medium`, `High`, `Critical` |
| `amountMin` | decimal? | null | ≥ 0 |
| `amountMax` | decimal? | null | ≥ `amountMin` |
| `assignedTo` | Guid? | null | Filter by assigned reviewer |
| `sortBy` | string | `submittedAt` | `submittedAt`, `amount`, `riskScore` |
| `sortDirection` | string | `desc` | `asc`, `desc` |
| `search` | string? | null | Searches borrower name, email, application ID |

**Enhanced Response Item — `ApplicationQueueItemDto`:**

```csharp
public record ApplicationQueueItemDto
{
    public Guid Id { get; init; }
    public Guid BorrowerId { get; init; }
    public string BorrowerName { get; init; } = null!;
    public string BorrowerEmail { get; init; } = null!;
    public string LoanProductName { get; init; } = null!;
    public decimal RequestedAmount { get; init; }
    public int TenureMonths { get; init; }
    public ApplicationStatus Status { get; init; }
    public RiskLevel? RiskLevel { get; init; }
    public decimal? VelocityScore { get; init; }
    public DateTime SubmittedAt { get; init; }
    public Guid? AssignedToAdminId { get; init; }
    public string? AssignedToAdminName { get; init; }
    public DateTime? AssignedAt { get; init; }
    public int DaysSinceSubmission { get; init; }
}
```

---

#### 15.1.2 GET `/{id}/full` — Complete Application Review Data

Returns all data needed by the Application Review screen in a single API call,
eliminating the need for multiple round-trips.

**Route Parameters:**

| Param | Type | Validation |
|-------|------|------------|
| `id` | Guid | Required — must reference an existing application |

**Response — `ApiResponse<ApplicationReviewDto>`**

```csharp
public record ApplicationReviewDto
{
    // ── Applicant Information ─────────────────────────────────
    public ApplicantInfoDto Applicant { get; init; } = null!;

    // ── Financial Analysis ────────────────────────────────────
    public FinancialInfoDto Financial { get; init; } = null!;

    // ── AI Assessment ─────────────────────────────────────────
    public AiAssessmentDto AiAssessment { get; init; } = null!;

    // ── Application Details ───────────────────────────────────
    public ApplicationDetailsDto Application { get; init; } = null!;

    // ── Documents ─────────────────────────────────────────────
    public List<ApplicationDocumentDto> Documents { get; init; } = [];

    // ── Status History ────────────────────────────────────────
    public List<StatusHistoryEntryDto> StatusHistory { get; init; } = [];

    // ── Assignment ────────────────────────────────────────────
    public ReviewerAssignmentDto? AssignedTo { get; init; }
}

public record ApplicantInfoDto
{
    public Guid BorrowerId { get; init; }
    public string FullName { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string Phone { get; init; } = null!;
    public string? PanNumber { get; init; }
    public KycStatus KycStatus { get; init; }
    public List<KycDocumentSummaryDto> KycDocuments { get; init; } = [];
    public DateTime RegisteredAt { get; init; }
}

public record FinancialInfoDto
{
    public FinancialStatementDto? FinancialStatement { get; init; }
    public IncomeAnalysisDto? IncomeAnalysis { get; init; }
    public bool BankStatementUploaded { get; init; }
    public decimal? DeclaredMonthlyIncome { get; init; }
    public decimal? VerifiedMonthlyIncome { get; init; }
    public decimal? DebtToIncomeRatio { get; init; }
}

public record AiAssessmentDto
{
    public CreditAssessmentSummaryDto? CreditAssessment { get; init; }
    public decimal? VelocityScore { get; init; }
    public RiskLevel? RiskLevel { get; init; }
    public List<string> RiskFactors { get; init; } = [];
    public List<string> ImprovementSuggestions { get; init; } = [];
    public decimal? PredictedDefaultProbability { get; init; }
    public DateTime? AssessedAt { get; init; }
}

public record ApplicationDetailsDto
{
    public Guid ApplicationId { get; init; }
    public string LoanProductName { get; init; } = null!;
    public decimal RequestedAmount { get; init; }
    public int TenureMonths { get; init; }
    public decimal? ProposedEmi { get; init; }
    public decimal? InterestRate { get; init; }
    public DateTime SubmittedAt { get; init; }
    public ApplicationStatus CurrentStatus { get; init; }
}

public record ApplicationDocumentDto
{
    public Guid Id { get; init; }
    public string DocumentType { get; init; } = null!;
    public DocumentVerificationStatus Status { get; init; }
    public DateTime UploadedAt { get; init; }
    public DateTime? VerifiedAt { get; init; }
    public string? VerifiedBy { get; init; }
    public string? RejectionReason { get; init; }
}

public record StatusHistoryEntryDto
{
    public ApplicationStatus FromStatus { get; init; }
    public ApplicationStatus ToStatus { get; init; }
    public string ChangedBy { get; init; } = null!;
    public DateTime ChangedAt { get; init; }
    public string? Notes { get; init; }
}

public record ReviewerAssignmentDto
{
    public Guid? AdminUserId { get; init; }
    public string? AdminUserName { get; init; }
    public DateTime? AssignedAt { get; init; }
}
```

---

#### 15.1.3 POST `/batch-review` — Batch Approve/Reject

Allows an admin to approve or reject multiple applications in a single request.
Maximum batch size is 50.

**Request — `BatchReviewRequest`**

```csharp
public record BatchReviewRequest
{
    [Required]
    [MaxLength(50)]
    public List<Guid> ApplicationIds { get; init; } = [];

    [Required]
    public ApplicationReviewDecision Decision { get; init; }

    [MaxLength(500)]
    public string? Notes { get; init; }

    public List<string>? Conditions { get; init; }     // For approvals with conditions
}

public enum ApplicationReviewDecision
{
    Approve,
    ApproveWithConditions,
    Reject
}
```

**Validation Rules:**
- `ApplicationIds` count ≤ 50 → 422 if exceeded
- All applications must be in `UnderReview` status
- `Conditions` required when `Decision` is `ApproveWithConditions`

**Response — `ApiResponse<BatchReviewResultDto>`**

```csharp
public record BatchReviewResultDto
{
    public int TotalRequested { get; init; }
    public int Succeeded { get; init; }
    public int Failed { get; init; }
    public List<BatchReviewItemResultDto> Results { get; init; } = [];
}

public record BatchReviewItemResultDto
{
    public Guid ApplicationId { get; init; }
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
}
```

---

#### 15.1.4 POST `/{id}/assign` — Assign to Reviewer

**Request — `AssignApplicationRequest`**

```csharp
public record AssignApplicationRequest
{
    [Required]
    public Guid AdminUserId { get; init; }

    [MaxLength(250)]
    public string? Notes { get; init; }
}
```

**Response — `ApiResponse<ApplicationAssignmentDto>`**

```csharp
public record ApplicationAssignmentDto
{
    public Guid ApplicationId { get; init; }
    public Guid AssignedToAdminId { get; init; }
    public string AssignedToAdminName { get; init; } = null!;
    public DateTime AssignedAt { get; init; }
    public Guid? PreviousAssigneeId { get; init; }
}
```

---

#### 15.1.5 POST `/{id}/request-info` — Request More Documents

Sends a notification to the borrower requesting additional documents. Transitions the
application status to `MoreInfoRequested`.

**Request — `RequestInfoRequest`**

```csharp
public record RequestInfoRequest
{
    [Required]
    [MinLength(1)]
    public List<string> RequestedDocumentTypes { get; init; } = [];

    [MaxLength(1000)]
    public string? Message { get; init; }

    public int ResponseDeadlineDays { get; init; } = 7;    // Default 7 days
}
```

**Response — `ApiResponse<RequestInfoResultDto>`**

```csharp
public record RequestInfoResultDto
{
    public Guid ApplicationId { get; init; }
    public ApplicationStatus NewStatus { get; init; }       // MoreInfoRequested
    public List<string> RequestedDocuments { get; init; } = [];
    public DateTime ResponseDeadline { get; init; }
    public bool NotificationSent { get; init; }
}
```

---

### 15.2 UsersController — Enhancements

**Existing route prefix:** `api/v{version:apiVersion}/admin/users`

#### 15.2.1 GET `/` — Enhanced User Listing

**New Query Parameters (added to existing `page`, `pageSize`):**

| Param | Type | Default | Validation |
|-------|------|---------|------------|
| `search` | string? | null | Searches name, email, phone |
| `kycStatus` | `KycStatus?` | null | `NotStarted`, `Pending`, `Verified`, `Rejected` |
| `hasActiveLoans` | bool? | null | Filter users with/without active loans |
| `riskLevel` | `RiskLevel?` | null | Based on latest AI assessment |
| `isActive` | bool? | null | Account enabled/disabled filter |
| `sortBy` | string | `registeredAt` | `registeredAt`, `name`, `totalOutstanding` |
| `sortDirection` | string | `desc` | `asc`, `desc` |

**Enhanced Response Item — `UserDetailDto`:**

```csharp
public record UserDetailDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string? Phone { get; init; }
    public KycStatus KycStatus { get; init; }
    public bool IsActive { get; init; }
    public DateTime RegisteredAt { get; init; }
    public DateTime? LastLoginAt { get; init; }

    // ── Phase 5 Additions ─────────────────────────────────────
    public int LoanCount { get; init; }
    public int ActiveLoanCount { get; init; }
    public decimal TotalOutstanding { get; init; }
    public RiskLevel? LatestRiskLevel { get; init; }
    public decimal? LatestVelocityScore { get; init; }
}
```

---

### 15.3 AdminAiController — Enhancements

**Existing route prefix:** `api/v{version:apiVersion}/admin/ai`

#### 15.3.1 GET `/dashboard` — Enhanced AI Dashboard

The existing endpoint is enhanced to return richer per-model metrics.

**Enhanced Response — `ApiResponse<AiDashboardDto>`**

```csharp
public record AiDashboardDto
{
    public List<AiModelMetricsDto> Models { get; init; } = [];
    public AiPredictionVolumeDto PredictionVolume { get; init; } = null!;
    public List<AiAlertDto> Alerts { get; init; } = [];
    public DateTime GeneratedAt { get; init; }
}

public record AiModelMetricsDto
{
    public string ModelName { get; init; } = null!;         // e.g. "CreditScoring"
    public string ModelVersion { get; init; } = null!;      // e.g. "v2.3.1"
    public string Status { get; init; } = null!;            // Active, Degraded, Inactive
    public DateTime LastRetrainedAt { get; init; }
    public DateTime? NextScheduledRetrain { get; init; }

    // ── Accuracy Metrics ──────────────────────────────────────
    public decimal Auc { get; init; }                       // Area Under Curve (0–1)
    public decimal Precision { get; init; }                 // True Positives / Predicted Positives
    public decimal Recall { get; init; }                    // True Positives / Actual Positives
    public decimal F1Score { get; init; }                   // Harmonic mean of Precision & Recall
    public decimal Threshold { get; init; }                 // Decision threshold

    // ── Volume ────────────────────────────────────────────────
    public int PredictionsLast24h { get; init; }
    public int PredictionsLast7d { get; init; }
    public int PredictionsLast30d { get; init; }
}

public record AiPredictionVolumeDto
{
    public int Last24Hours { get; init; }
    public int Last7Days { get; init; }
    public int Last30Days { get; init; }
}

public record AiAlertDto
{
    public Guid Id { get; init; }
    public string ModelName { get; init; } = null!;
    public AiAlertSeverity Severity { get; init; }          // Low, Medium, High, Critical
    public string Message { get; init; } = null!;
    public DateTime DetectedAt { get; init; }
    public bool IsAcknowledged { get; init; }
}

public enum AiAlertSeverity
{
    Low,
    Medium,
    High,
    Critical
}
```

---

### 15.4 Stubbed Endpoints — Completion

Phase 3 introduced three stubbed endpoints. Phase 5 completes their implementation:

| Controller | Endpoint | Stub Status | Phase 5 Action |
|---|---|---|---|
| `AdminPaymentsController` | `POST /{id}/reconcile` | Returns 501 | Wire to `ReconcilePaymentCommand` |
| `AdminDisbursementsController` | `POST /{id}/retry` | Returns 501 | Wire to `RetryDisbursementCommand` — validate: only `Failed` status, max 3 retries |
| `AdminNotificationsController` | `POST /{id}/retry` | Returns 501 | Wire to `RetryNotificationCommand` — validate: only `Failed` status, max 5 retries |

#### 15.4.1 POST `/payments/{id}/reconcile` — Complete Implementation

**Existing stub** returns `501 Not Implemented`. Phase 5 wires it to `ReconcilePaymentCommand`
from the reconciliation engine.

**Request — `ReconcilePaymentRequest`**

```csharp
public record ReconcilePaymentRequest
{
    public string? RazorpayPaymentId { get; init; }     // Optional override
    public string? Notes { get; init; }
}
```

**Response — `ApiResponse<PaymentReconciliationResultDto>`**

```csharp
public record PaymentReconciliationResultDto
{
    public Guid PaymentId { get; init; }
    public MatchStatus MatchStatus { get; init; }
    public decimal? AmountDifference { get; init; }
    public bool IsReconciled { get; init; }
}
```

#### 15.4.2 POST `/disbursements/{id}/retry` — Complete Implementation

**Validation Rules:**
- Disbursement must be in `Failed` status → 422 otherwise
- Retry count must be < 3 → 422 if max retries exceeded
- Audit log entry created automatically via `AdminAuditBehaviour`

**Response — `ApiResponse<DisbursementRetryResultDto>`**

```csharp
public record DisbursementRetryResultDto
{
    public Guid DisbursementId { get; init; }
    public string Status { get; init; } = null!;          // "Retrying"
    public int RetryAttempt { get; init; }
    public int MaxRetries { get; init; }
}
```

#### 15.4.3 POST `/notifications/{id}/retry` — Complete Implementation

**Validation Rules:**
- Notification must be in `Failed` status → 422 otherwise
- Retry count must be < 5 → 422 if max retries exceeded

**Response — `ApiResponse<NotificationRetryResultDto>`**

```csharp
public record NotificationRetryResultDto
{
    public Guid NotificationId { get; init; }
    public string Status { get; init; } = null!;          // "Retrying"
    public int RetryAttempt { get; init; }
    public int MaxRetries { get; init; }
}
```

---

## 16. API Layer — Error Handling & Edge Cases

### 16.1 Phase 5 Error Response Catalogue

All error responses follow the established `ApiResponse<T>` pattern with `Success = false`.

| # | Scenario | HTTP Status | Error Code | Error Message |
|---|----------|-------------|------------|---------------|
| 1 | Reconciliation period exceeds 90 days | 422 | `RECON_PERIOD_TOO_LONG` | "Reconciliation period cannot exceed 90 days" |
| 2 | Reconciliation already in progress | 409 | `RECON_IN_PROGRESS` | "A reconciliation is already in progress for this period" |
| 3 | Batch review size exceeds 50 | 422 | `BATCH_TOO_LARGE` | "Batch size cannot exceed 50 items" |
| 4 | Retry on non-failed disbursement | 422 | `INVALID_RETRY_STATE` | "Only failed disbursements can be retried" |
| 5 | Retry on non-failed notification | 422 | `INVALID_RETRY_STATE` | "Only failed notifications can be retried" |
| 6 | Maximum disbursement retries exceeded | 422 | `MAX_RETRIES_EXCEEDED` | "Maximum retry attempts (3) exceeded for this disbursement" |
| 7 | Maximum notification retries exceeded | 422 | `MAX_RETRIES_EXCEEDED` | "Maximum retry attempts (5) exceeded for this notification" |
| 8 | Admin attempts to disable own account | 422 | `SELF_DISABLE_FORBIDDEN` | "Cannot disable your own account" |
| 9 | Disabling last SuperAdmin | 422 | `LAST_SUPERADMIN` | "Cannot disable the last SuperAdmin" |
| 10 | Reconciliation item already resolved | 409 | `ITEM_ALREADY_RESOLVED` | "This reconciliation item has already been resolved" |
| 11 | Export exceeds row limit | 422 | `EXPORT_TOO_LARGE` | "Export exceeds maximum row limit of 100,000" |
| 12 | Dashboard refresh too frequent | 429 | `REFRESH_THROTTLED` | "Dashboard was refreshed less than 5 minutes ago" |
| 13 | Application not in reviewable state | 422 | `INVALID_APP_STATE` | "Application must be in 'UnderReview' status for this action" |
| 14 | Invalid settlement CSV format | 422 | `INVALID_CSV_FORMAT` | "Settlement file format is invalid — expected Razorpay CSV format" |
| 15 | Settlement file too large | 422 | `FILE_TOO_LARGE` | "Settlement file exceeds maximum size of 10 MB" |
| 16 | Chart date range exceeds 2 years | 422 | `CHART_RANGE_TOO_LONG` | "Chart date range cannot exceed 2 years" |
| 17 | Audit log export without date range | 422 | `DATE_RANGE_REQUIRED` | "Date range is required for audit log export" |
| 18 | Application already assigned | 409 | `ALREADY_ASSIGNED` | "Application is already assigned to this reviewer" |

### 16.2 Error Response Format

All errors follow the standard envelope:

```json
{
  "success": false,
  "data": null,
  "message": "Human-readable error description",
  "errors": [
    "RECON_PERIOD_TOO_LONG",
    "Additional context if applicable"
  ],
  "timestamp": "2026-04-15T10:32:00Z"
}
```

### 16.3 Concurrency & Race Conditions

| Scenario | Mitigation |
|---|---|
| Two admins start reconciliation simultaneously | Database-level advisory lock on `ReconciliationReport` table; second request receives 409 |
| Batch review with concurrent single review | Optimistic concurrency on `Application.RowVersion`; conflicting items reported in `BatchReviewResultDto.Results` with error messages |
| Dashboard refresh during snapshot generation | Queue-based deduplication; subsequent refresh requests receive 429 until current completes |
| Settlement upload during active reconciliation | Upload is accepted and stored; active reconciliation uses previous settlement data; new data available for next run |

### 16.4 Rate Limiting

| Endpoint | Limit | Window | Response |
|---|---|---|---|
| POST `/dashboard/refresh` | 1 request | 5 minutes | 429 with `Retry-After` header |
| POST `/reconciliation/reports/run` | 1 concurrent | Global | 409 with running report ID |
| GET `/audit-log/export` | 5 requests | 1 hour | 429 with `Retry-After` header |
| POST `/reports/upload-settlement` | 10 uploads | 1 hour | 429 |

### 16.5 Idempotency

| Endpoint | Idempotency Key | Behaviour |
|---|---|---|
| POST `/reconciliation/reports/run` | `PeriodStart + PeriodEnd` | If a completed report exists for the exact same period, return existing report ID with 200 instead of creating duplicate |
| POST `/applications/batch-review` | `ApplicationId + Decision` | Each application processed independently; already-reviewed items return success with no-op |
| PUT `/items/{id}/resolve` | `ItemId` | Already-resolved items return 409 |

---

## 17. Frontend — Admin Screens & UX Flows

Phase 5 delivers **7 admin screens** built with Blazor WebAssembly and MudBlazor. Each screen
follows the established patterns from `AdminAiDashboard.razor` — `MudContainer` layout, loading
skeletons, error alerts, and responsive grid.

### 17.0 Screen Inventory

| # | Screen | Route | New/Enhanced | Primary Data Source |
|---|--------|-------|-------------|---------------------|
| 1 | Admin Dashboard | `/admin` | **New** | `GET /admin/dashboard/stats`, `/charts/{metric}` |
| 2 | Applications Queue | `/admin/applications` | **Enhanced** | `GET /admin/applications` |
| 3 | Application Review | `/admin/applications/{id}` | **New** | `GET /admin/applications/{id}/full` |
| 4 | User Management | `/admin/users` | **Enhanced** | `GET /admin/users` |
| 5 | AI Model Dashboard | `/admin/ai-dashboard` | **Enhanced** | `GET /admin/ai/dashboard` |
| 6 | Razorpay Reconciliation | `/admin/payments` | **New** | `GET /admin/reconciliation/reports` |
| 7 | Log Analyzer Admin | `/admin/log-analysis` | **New** | `GET /admin/analytics/...` |

---

### 17.1 Admin Dashboard

**Route:** `/admin`
**File:** `Pages/AdminDashboard.razor`
**Auth:** `@attribute [Authorize(Policy = "Admin.Dashboard.View")]`

#### 17.1.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  Admin Dashboard — Velocity Credit                    [↻ Refresh]  │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  KPI Cards (6 across, responsive wrap)                              │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐ │
│  │👤 Users  │ │📋 Active │ │💰 Monthly│ │📊 Coll.  │ │⚠️ Default│ │
│  │          │ │  Loans   │ │  Disb.   │ │  Rate    │ │  Rate    │ │
│  │  4,520   │ │   389    │ │ ₹31.2L   │ │  94.0%   │ │  2.31%   │ │
│  │  ↑ 12%   │ │  ↑ 5%    │ │  ↑ 18%   │ │  ↓ 2%    │ │  ↑ 0.3%  │ │
│  └──────────┘ └──────────┘ └──────────┘ └──────────┘ └──────────┘ │
│  ┌──────────┐                                                       │
│  │💵 Revenue│                                                       │
│  │          │                                                       │
│  │ ₹4.85L   │                                                       │
│  │  ↑ 8%    │                                                       │
│  └──────────┘                                                       │
│                                                                     │
│  Charts (2×2 grid)                                                  │
│  ┌────────────────────────────┐ ┌────────────────────────────┐     │
│  │ Application Funnel (bar)   │ │ Disbursement Trend (line)  │     │
│  │                            │ │                            │     │
│  │  █ 142   Submitted         │ │     ___                    │     │
│  │  █  38   Under Review      │ │    /   \    /\             │     │
│  │  █  67   Approved          │ │ __/     \__/  \___         │     │
│  │  █  23   Rejected          │ │                            │     │
│  │  █ 812   Disbursed         │ │ Jan  Feb  Mar  Apr         │     │
│  └────────────────────────────┘ └────────────────────────────┘     │
│  ┌────────────────────────────┐ ┌────────────────────────────┐     │
│  │ Portfolio Breakdown (pie)  │ │ Collection Efficiency (ln) │     │
│  │                            │ │                            │     │
│  │      ████████              │ │ 100% ─────────────         │     │
│  │    ██ Active ██            │ │  95% ──/──────\──          │     │
│  │   █  Overdue  █           │ │  90% ─/────────\─          │     │
│  │    ██  NPA  ██            │ │  85% /──────────\          │     │
│  │      ████████              │ │                            │     │
│  └────────────────────────────┘ └────────────────────────────┘     │
│                                                                     │
│  Quick Actions Panel                                                │
│  ┌──────────────────┐ ┌──────────────────┐ ┌──────────────────┐   │
│  │ 🔔 Pending Apps  │ │ ❌ Failed Disb.  │ │ ⏰ Overdue EMIs  │   │
│  │    38 awaiting    │ │    3 need retry   │ │   30 accounts    │   │
│  │  [View Queue →]   │ │  [View List →]    │ │  [View List →]   │   │
│  └──────────────────┘ └──────────────────┘ └──────────────────┘   │
│                                                                     │
│  Last updated: 15 Apr 2026, 10:32 AM IST   Auto-refresh: 5 min    │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.1.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| KPI Card | `MudPaper` + `MudText` + `MudIcon` | Display stat with trend indicator |
| Chart Container | `MudPaper` + `MudChart` | Wrap chart in elevation card |
| Application Funnel | `MudChart ChartType="Bar"` | Horizontal bar chart |
| Disbursement Trend | `MudChart ChartType="Line"` | Time series line chart |
| Portfolio Breakdown | `MudChart ChartType="Pie"` | Pie/doughnut breakdown |
| Collection Efficiency | `MudChart ChartType="Line"` | % trend line chart |
| Quick Action Card | `MudPaper` + `MudButton` | Alert count with navigation |
| Refresh Button | `MudIconButton` | Manual refresh trigger |
| Loading Skeleton | `MudSkeleton` | 6 skeleton cards + 4 chart placeholders |
| Auto-refresh Timer | `System.Threading.Timer` | 5-minute interval refresh |

#### 17.1.3 Data Loading Flow

```
1. OnInitializedAsync()
   ├── Call GET /admin/dashboard/stats
   ├── Call GET /admin/dashboard/charts/ApplicationFunnel     ─┐
   ├── Call GET /admin/dashboard/charts/MonthlyDisbursement    │ Parallel
   ├── Call GET /admin/dashboard/charts/PortfolioQuality       │
   └── Call GET /admin/dashboard/charts/CollectionEfficiency  ─┘
2. Render KPI cards from DashboardStatsDto
3. Render charts from ChartDataDto[]
4. Start 5-minute auto-refresh timer
5. On refresh: re-fetch stats + charts, update UI
```

#### 17.1.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Click Refresh button | POST `/dashboard/refresh` → re-fetch stats; show spinner during load |
| Click Quick Action card | `NavigationManager.NavigateTo()` to relevant screen |
| Chart hover | MudChart tooltip shows data point value |
| Auto-refresh tick | Silent background fetch; update only changed KPI values with animation |

#### 17.1.5 Corner Cases

| Case | Handling |
|------|----------|
| First load with no snapshot | Show "Generating dashboard data..." with progress indicator; auto-refresh in 30s |
| API timeout on chart endpoint | Show `MudAlert Severity.Warning` in chart area: "Chart data temporarily unavailable" |
| All KPIs are zero (new system) | Show KPI cards normally with 0 values; no trend arrows |
| Refresh throttled (429) | Show `MudSnackbar` warning: "Dashboard was refreshed recently. Try again in X minutes." |

#### 17.1.6 Accessibility

- KPI cards include `aria-label` with full description (e.g. "Active Loans: 389, up 5 percent")
- Charts provide `MudChart` built-in keyboard navigation
- Refresh button has `aria-label="Refresh dashboard data"`
- Quick action cards are keyboard-focusable with Enter/Space activation
- Color-blind safe palette for all charts (patterns + colors)

---

### 17.2 Applications Queue

**Route:** `/admin/applications`
**File:** `Pages/AdminApplicationsQueue.razor`
**Auth:** `@attribute [Authorize(Policy = "Admin.Applications.View")]`

#### 17.2.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  Applications Queue                                                 │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  Filter Bar                                                         │
│  ┌────────────┐ ┌───────────────┐ ┌──────────────┐ ┌────────────┐ │
│  │Status ▼    │ │Date Range 📅  │ │Amount Range  │ │Risk Level ▼│ │
│  │[All      ] │ │[01/01]-[04/15]│ │[──●────────] │ │[All      ] │ │
│  └────────────┘ └───────────────┘ │ ₹50K — ₹10L  │ └────────────┘ │
│  ┌────────────┐ ┌────────────────┐└──────────────┘                  │
│  │Assigned ▼  │ │🔍 Search...    │  [Clear Filters]                │
│  │[All      ] │ └────────────────┘                                  │
│  └────────────┘                                                     │
│                                                                     │
│  Batch Actions: [☑ Select All] [✓ Approve Selected] [✗ Reject]    │
│                                                                     │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ ☐ │ ID      │ Borrower    │ Amount  │ Product │ Risk │ St. │   │
│  ├───┼─────────┼─────────────┼─────────┼─────────┼──────┼─────┤   │
│  │ ☐ │ APP-142 │ Rahul K.    │ ₹5,00,000│ Personal│ 🟢 72│ UR  │   │
│  │ ☐ │ APP-141 │ Priya S.    │ ₹3,50,000│ Business│ 🟡 58│ SUB │   │
│  │ ☐ │ APP-140 │ Amit P.     │ ₹8,00,000│ Personal│ 🔴 35│ UR  │   │
│  │ ☐ │ APP-139 │ Neha G.     │ ₹2,00,000│ Personal│ 🟢 81│ APP │   │
│  │ ☐ │ APP-138 │ Vikram R.   │ ₹10,00,000│Business│ 🟡 45│ UR  │   │
│  ├───┴─────────┴─────────────┴─────────┴─────────┴──────┴─────┤   │
│  │ ◀ 1  2  3  4  5 ... 12 ▶    Showing 1-20 of 234            │   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Assign Reviewer: [Reviewer dropdown ▼] [Assign to Selected]      │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.2.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| Status Filter | `MudSelect<ApplicationStatus>` | Dropdown with status options |
| Date Range | `MudDateRangePicker` | From/To date selection |
| Amount Range | `MudRangeSlider<decimal>` | Min/Max loan amount |
| Risk Level Filter | `MudSelect<RiskLevel>` | Dropdown with risk levels |
| Search Box | `MudTextField` with debounce | Real-time search (300ms debounce) |
| Data Grid | `MudDataGrid<ApplicationQueueItemDto>` | Sortable, selectable, paginated |
| Risk Badge | `MudChip` with color | Green (≥70), Yellow (40–69), Red (<40) |
| Status Badge | `MudChip` with color | Color-coded status indicator |
| Batch Approve | `MudButton Color.Success` | Triggers batch review dialog |
| Batch Reject | `MudButton Color.Error` | Triggers batch reject dialog |
| Confirmation Dialog | `MudDialog` | "Are you sure?" with item count |
| Assign Dropdown | `MudSelect<Guid>` | Admin user picker |
| Pagination | `MudDataGrid` built-in | Server-side pagination |

#### 17.2.3 Data Loading Flow

```
1. OnInitializedAsync()
   ├── Load filter defaults from URL query string (deep-link support)
   └── Call GET /admin/applications with default filters
2. On filter change → debounce 300ms → re-fetch with updated query params
3. On sort header click → re-fetch with sortBy + sortDirection
4. On page change → re-fetch with new page number
5. URL updated via NavigationManager to support browser back/forward
```

#### 17.2.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Click row | Navigate to `/admin/applications/{id}` (Application Review) |
| Check rows + Approve | Open `MudDialog`: "Approve X applications?" → POST `/batch-review` |
| Check rows + Reject | Open `MudDialog`: "Reject X applications? Reason:" (required textarea) → POST `/batch-review` |
| Click Assign | POST `/{id}/assign` with selected admin → show `MudSnackbar` success |
| Change any filter | Debounced re-fetch; URL query string updated |
| Click Clear Filters | Reset all filters to defaults; re-fetch |

#### 17.2.5 Corner Cases

| Case | Handling |
|------|----------|
| No applications match filters | Show `MudAlert` Info: "No applications found matching your criteria" |
| Batch review partial failure | Show dialog listing succeeded/failed items with per-item error messages |
| Application status changed by another admin | On batch review conflict, show warning and refresh list |
| Search with < 2 characters | Show helper text: "Enter at least 2 characters to search" |
| Deep-link with invalid filter values | Ignore invalid params; use defaults; no error shown |

#### 17.2.6 Accessibility

- All filter controls have associated `label` attributes
- `MudDataGrid` provides built-in keyboard navigation (arrow keys, Enter to select)
- Batch action buttons disabled when no rows selected; `aria-disabled` communicated
- Risk level colors paired with numeric score for color-blind users
- Screen reader announces "X applications selected" on selection change

---

### 17.3 Application Review

**Route:** `/admin/applications/{id:guid}`
**File:** `Pages/AdminApplicationReview.razor`
**Auth:** `@attribute [Authorize(Policy = "Admin.Applications.View")]`

#### 17.3.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  ← Back to Queue          Application Review — APP-142             │
├──────────────────────────────────┬──────────────────────────────────┤
│  LEFT PANEL — Applicant Info     │  RIGHT PANEL — AI Assessment    │
│                                  │                                  │
│  ┌─ Tabs ──────────────────────┐ │  ┌───────────────────────────┐  │
│  │[Personal][Financial][Docs]  │ │  │   AI Credit Score         │  │
│  │[History]                    │ │  │                           │  │
│  └─────────────────────────────┘ │  │      ┌─────┐             │  │
│                                  │  │      │ 72  │             │  │
│  ── Personal Info Tab ──         │  │      │/100 │             │  │
│  Name:      Rahul Kumar          │  │      └─────┘             │  │
│  Email:     rahul@example.com    │  │   Risk Level: 🟢 Low     │  │
│  Phone:     +91 98765 43210      │  │                           │  │
│  PAN:       ABCDE1234F           │  │   Default Prob: 4.2%     │  │
│  KYC:       ✅ Verified          │  │                           │  │
│  Registered: 12 Jan 2026         │  └───────────────────────────┘  │
│                                  │                                  │
│  Loan Details                    │  Risk Factors                    │
│  Product:   Personal Loan        │  ┌───────────────────────────┐  │
│  Amount:    ₹5,00,000            │  │ ⚠ High debt-to-income    │  │
│  Tenure:    24 months            │  │ ⚠ Short credit history   │  │
│  EMI:       ₹23,456              │  │ ✓ Stable employment      │  │
│  Rate:      12.5% p.a.           │  │ ✓ No existing defaults   │  │
│                                  │  └───────────────────────────┘  │
│  ── Financial Analysis Tab ──    │                                  │
│  (hidden until tab clicked)      │  Improvement Suggestions         │
│  Monthly Income: ₹85,000         │  ┌───────────────────────────┐  │
│  Verified Income: ₹82,000        │  │ • Reduce credit card debt│  │
│  DTI Ratio: 38%                  │  │ • Build 6-month savings  │  │
│  Bank Statement: ✅ Uploaded     │  │ • Close unused accounts  │  │
│                                  │  └───────────────────────────┘  │
│  ── Documents Tab ──             │                                  │
│  (hidden until tab clicked)      │  Assessed: 14 Apr 2026, 3:22 PM│
│  ┌──────────────────────────┐    │                                  │
│  │ PAN Card     ✅ Verified │    │                                  │
│  │ Aadhaar      ✅ Verified │    │                                  │
│  │ Salary Slip  ⏳ Pending  │    │                                  │
│  │ Bank Stmt    ✅ Verified │    │                                  │
│  └──────────────────────────┘    │                                  │
│                                  │                                  │
│  ── History Tab ──               │                                  │
│  (hidden until tab clicked)      │                                  │
│  14 Apr → Submitted              │                                  │
│  14 Apr → Under Review (Auto)    │                                  │
│  15 Apr → Picked up by Priya     │                                  │
├──────────────────────────────────┴──────────────────────────────────┤
│  Action Bar                                                         │
│  ┌────────────┐  ┌────────────┐  ┌──────────────────┐             │
│  │ ✓ Approve  │  │ ✗ Reject   │  │ 📄 Request Info  │             │
│  └────────────┘  └────────────┘  └──────────────────┘             │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.3.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| Back Button | `MudIconButton` + `MudText` | Navigate back to queue |
| Left Panel | `MudPaper` with `MudTabs` | Tabbed applicant information |
| Tab - Personal | `MudTabPanel` | Borrower profile & KYC |
| Tab - Financial | `MudTabPanel` | Income, DTI, bank statement analysis |
| Tab - Documents | `MudTabPanel` | Document list with status badges |
| Tab - History | `MudTabPanel` + `MudTimeline` | Status change timeline |
| Right Panel | `MudPaper` | AI assessment (always visible) |
| Credit Score Gauge | `MudProgressCircular` or custom SVG | Score visualization (0–100) |
| Risk Level Badge | `MudChip` with color | Green/Yellow/Red based on level |
| Risk Factors List | `MudList` + `MudListItem` | Warning/success icons per factor |
| Suggestions List | `MudList` + `MudListItem` | Bullet-pointed improvement tips |
| Approve Button | `MudButton Color.Success` | Opens approval dialog |
| Reject Button | `MudButton Color.Error` | Opens rejection dialog |
| Request Info Button | `MudButton Color.Warning` | Opens document request dialog |
| Approval Dialog | `MudDialog` | Optional conditions text + confirm |
| Rejection Dialog | `MudDialog` | Required reason textarea + confirm |
| Request Info Dialog | `MudDialog` | Document type checklist + message |

#### 17.3.3 Data Loading Flow

```
1. OnParametersSetAsync()
   └── Call GET /admin/applications/{id}/full
2. Populate all panel sections from ApplicationReviewDto
3. Left panel defaults to "Personal" tab
4. Right panel renders immediately (no tab switching needed)
```

#### 17.3.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Click Approve | Open dialog: optional conditions textarea, confirm → POST `/{id}/review` with `Approve` |
| Click Reject | Open dialog: required reason textarea, confirm → POST `/{id}/review` with `Reject` |
| Click Request Info | Open dialog: checkboxes for document types, optional message → POST `/{id}/request-info` |
| Switch tabs (left panel) | Client-side tab switch; no API call |
| Click document row | Future: open document viewer (Phase 6) |
| Click Back | Navigate to `/admin/applications` preserving filters via query string |

#### 17.3.5 Corner Cases

| Case | Handling |
|------|----------|
| Application not found (404) | Show `MudAlert` Error + Back button |
| AI assessment not available | Right panel shows "AI assessment pending — check back later" |
| Application already reviewed | Action bar disabled; show "This application has been {status}" banner |
| Documents still uploading | Show progress indicator on document row |
| Concurrent review by another admin | On submit, if 409 received, show warning: "Application was reviewed by {name} at {time}" |

#### 17.3.6 Accessibility

- Two-panel layout uses CSS Grid; collapses to single column on mobile
- Tab panels have `role="tabpanel"` and `aria-labelledby`
- Credit score gauge has `aria-label="Credit score: 72 out of 100, Low risk"`
- Action buttons have descriptive `aria-label` including application ID
- Timeline items in History tab use `MudTimeline` with semantic markup

---

### 17.4 User Management

**Route:** `/admin/users`
**File:** `Pages/AdminUserManagement.razor`
**Auth:** `@attribute [Authorize(Policy = "Admin.Users.View")]`

#### 17.4.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  User Management                                                    │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  ┌─────────────────────────────────────────┐                       │
│  │ 🔍 Search users by name, email, phone...│  ← Autocomplete      │
│  └─────────────────────────────────────────┘                       │
│                                                                     │
│  Filters                                                            │
│  ┌────────────┐ ┌───────────────┐ ┌────────────┐ ┌─────────────┐  │
│  │KYC Status ▼│ │Active Loans ▼ │ │Risk Level ▼│ │Acct Status ▼│  │
│  │[All      ] │ │[All         ] │ │[All      ] │ │[All       ] │  │
│  └────────────┘ └───────────────┘ └────────────┘ └─────────────┘  │
│                                                                     │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ Name          │ Email          │ KYC    │ Loans │Risk│ St. │   │
│  ├───────────────┼────────────────┼────────┼───────┼────┼─────┤   │
│  │ Rahul Kumar   │ rahul@ex.com   │ ✅ Ver │   2   │ 🟢 │ 🟢  │   │
│  │  ↳ Loans: 2 active (₹8.5L outstanding), Score: 72          │   │
│  ├───────────────┼────────────────┼────────┼───────┼────┼─────┤   │
│  │ Priya Singh   │ priya@ex.com   │ ⏳ Pend│   0   │ — │ 🟢  │   │
│  ├───────────────┼────────────────┼────────┼───────┼────┼─────┤   │
│  │ Amit Patel    │ amit@ex.com    │ ✅ Ver │   1   │ 🔴 │ 🟢  │   │
│  │  ↳ Loans: 1 active (₹3.2L outstanding), Score: 35          │   │
│  ├───────────────┼────────────────┼────────┼───────┼────┼─────┤   │
│  │ Neha Gupta    │ neha@ex.com    │ ❌ Rej │   0   │ — │ 🔴  │   │
│  ├───────────────┴────────────────┴────────┴───────┴────┴─────┤   │
│  │ ◀ 1  2  3  4  5 ... 45 ▶    Showing 1-20 of 892           │   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Row Actions: [👁 View Details] [🔄 Toggle Status] [📋 Audit]    │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.4.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| Search Bar | `MudAutocomplete<UserDetailDto>` | Real-time search with suggestions (300ms debounce) |
| KYC Filter | `MudSelect<KycStatus>` | Filter by KYC status |
| Loan Filter | `MudSelect<bool?>` | Has Active Loans (Yes/No/All) |
| Risk Filter | `MudSelect<RiskLevel>` | Filter by risk level |
| Status Filter | `MudSelect<bool?>` | Account active/disabled |
| Data Grid | `MudDataGrid<UserDetailDto>` | Sortable, expandable rows |
| Expandable Detail | `MudDataGrid ChildRowContent` | Loan summary, credit score in collapsed row |
| KYC Badge | `MudChip` | Green (Verified), Orange (Pending), Red (Rejected) |
| Status Toggle | `MudSwitch<bool>` | Enable/disable account |
| Confirmation Dialog | `MudDialog` | "Disable user {name}? They will lose access." |
| View Details Button | `MudIconButton` | Navigate to borrower detail |
| Audit Trail Button | `MudIconButton` | Navigate to audit log filtered by user |

#### 17.4.3 Data Loading Flow

```
1. OnInitializedAsync()
   └── Call GET /admin/users with default params (page=1, pageSize=20)
2. On search input → debounce 300ms → re-fetch with search param
3. On filter change → re-fetch with updated filters
4. On expand row → no additional API call (data included in UserDetailDto)
5. On page change → re-fetch with new page number
```

#### 17.4.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Type in search | Autocomplete dropdown after 2+ chars; select to filter grid |
| Click expand arrow | Toggle expanded row showing loan/credit summary |
| Click Status toggle | Open `MudDialog` confirmation → POST toggle-user-status |
| Click View Details | Navigate to borrower detail page |
| Click Audit Trail | Navigate to `/admin/audit-log?entityType=User&entityId={id}` |

#### 17.4.5 Corner Cases

| Case | Handling |
|------|----------|
| Admin toggles own account | POST returns 422 → show `MudSnackbar` error: "Cannot disable your own account" |
| Disabling last SuperAdmin | POST returns 422 → show `MudSnackbar` error: "Cannot disable the last SuperAdmin" |
| Search returns no results | Show "No users found matching '{query}'" with suggestion to adjust filters |
| User has no AI assessment | Risk column shows "—"; expandable row shows "No credit assessment yet" |
| Rapid status toggle clicks | Debounce toggle; disable switch during API call |

#### 17.4.6 Accessibility

- Search autocomplete announces result count to screen readers
- Expandable rows use `aria-expanded` attribute
- Status toggle has `aria-label="Toggle account status for {name}"` 
- Filter controls grouped in `fieldset` with `legend`
- KYC badge colors paired with icon (✅/⏳/❌) for color-blind users

---

### 17.5 AI Model Dashboard

**Route:** `/admin/ai-dashboard`
**File:** `Pages/AdminAiDashboard.razor` (existing — enhanced)
**Auth:** `@attribute [Authorize(Policy = "Admin.AI.View")]`

#### 17.5.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  AI Model Dashboard                                                 │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  Model Cards (4 across)                                             │
│  ┌───────────────┐ ┌───────────────┐ ┌───────────────┐ ┌────────┐ │
│  │ Credit Scoring│ │ Loan Recom.   │ │ Anomaly Det.  │ │Fin.Hlth│ │
│  │ v2.3.1       │ │ v1.8.0        │ │ v3.1.2        │ │ v1.2.0 │ │
│  │              │ │               │ │               │ │        │ │
│  │  AUC: 0.89   │ │  AUC: 0.82    │ │  AUC: 0.91    │ │AUC:0.85│ │
│  │  ┌──────┐    │ │  ┌──────┐     │ │  ┌──────┐     │ │┌──────┐│ │
│  │  │ 0.89 │    │ │  │ 0.82 │     │ │  │ 0.91 │     │ ││ 0.85 ││ │
│  │  └──────┘    │ │  └──────┘     │ │  └──────┘     │ │└──────┘│ │
│  │              │ │               │ │               │ │        │ │
│  │ 24h: 87     │ │ 24h: 45       │ │ 24h: 12       │ │ 24h: 23│ │
│  │  7d: 612    │ │  7d: 315      │ │  7d: 84       │ │  7d:161│ │
│  │ 30d: 2,450   │ │ 30d: 1,260    │ │ 30d: 340      │ │30d:640 │ │
│  │              │ │               │ │               │ │        │ │
│  │ ● Active     │ │ ● Active      │ │ ● Active      │ │● Active│ │
│  └───────────────┘ └───────────────┘ └───────────────┘ └────────┘ │
│                                                                     │
│  Detailed Metrics Table                                             │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ Model           │ Precision│ Recall │  F1  │Threshold│Retrain│  │
│  ├─────────────────┼──────────┼────────┼──────┼─────────┼───────┤  │
│  │ Credit Scoring   │  0.87    │  0.91  │ 0.89 │  0.50   │ 7 Apr│  │
│  │ Loan Recommend.  │  0.80    │  0.84  │ 0.82 │  0.45   │ 1 Apr│  │
│  │ Anomaly Detection│  0.93    │  0.89  │ 0.91 │  0.60   │10 Apr│  │
│  │ Financial Health │  0.83    │  0.87  │ 0.85 │  0.50   │ 5 Apr│  │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Alert Panel                                              [Filter ▼]│
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ 🔴 CRITICAL │ Credit Scoring │ AUC dropped below 0.85      │   │
│  │              │                │ Detected: 14 Apr 2026 3:00PM│   │
│  │ 🟡 MEDIUM   │ Anomaly Det.   │ 3 low-confidence predictions │   │
│  │              │                │ Detected: 15 Apr 2026 9:15AM│   │
│  │ 🟢 LOW      │ Loan Recommend.│ Retrain overdue by 2 days   │   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Prediction Accuracy Trend                                          │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ 1.0 ─────────────────────────────────────                   │   │
│  │ 0.9 ──●──●──●──●──●──●──●──●──●──●── Credit Scoring       │   │
│  │ 0.8 ──○──○──○──○──○──○──○──○──○──○── Anomaly Detection     │   │
│  │ 0.7 ────────────────────────────────── (more models)        │   │
│  │     Week1 Week2 Week3 Week4 Week5                           │   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Last retrained: varies per model    Prediction window: 30 days    │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.5.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| Model Card | `MudPaper` + `MudText` | Model name, version, AUC gauge, volume stats |
| AUC Gauge | `MudProgressCircular` | Circular gauge showing AUC (0–1) |
| Status Indicator | `MudIcon` + `MudText` | Green dot (Active), Yellow (Degraded), Red (Inactive) |
| Metrics Table | `MudSimpleTable` | Precision, Recall, F1, Threshold, Last Retrained |
| Alert Panel | `MudPaper` + `MudList` | Alert severity icon + model + description |
| Alert Filter | `MudSelect<AiAlertSeverity>` | Filter alerts by severity |
| Accuracy Chart | `MudChart ChartType="Line"` | Multi-series AUC trend over time |
| Loading Skeleton | `MudSkeleton` | 4 card skeletons + table placeholder |

#### 17.5.3 Data Loading Flow

```
1. OnInitializedAsync()
   └── Call GET /admin/ai/dashboard
2. Populate model cards from AiDashboardDto.Models
3. Build metrics table rows from same data
4. Render alerts sorted by severity (Critical first)
5. Build accuracy trend chart from historical data
```

#### 17.5.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Click model card | Scroll to detailed metrics row for that model (anchor link) |
| Click alert row | Expand to show full alert details + acknowledge button |
| Acknowledge alert | POST to mark alert acknowledged; remove from active list |
| Filter alerts | Client-side filter by severity |
| Hover chart point | Tooltip shows exact AUC value and date |

#### 17.5.5 Corner Cases

| Case | Handling |
|------|----------|
| Model metrics unavailable | Card shows "Metrics unavailable" with grey indicator |
| No alerts | Alert panel shows "No active alerts — all models performing normally" ✅ |
| AUC drops below threshold | Card border turns red; critical alert auto-generated |
| Model retraining in progress | Status shows "Retraining..." with spinner |
| Historical data < 4 weeks | Chart shows available data points with note |

#### 17.5.6 Accessibility

- AUC gauge has `aria-label="AUC score: 0.89 out of 1.0"` 
- Model status indicators use both color and text (Active/Degraded/Inactive)
- Alert severity uses icon + text + color for triple redundancy
- Metrics table has proper `<th>` headers for screen readers
- Chart provides tabular fallback for screen readers

---

### 17.6 Razorpay Reconciliation

**Route:** `/admin/payments`
**File:** `Pages/AdminReconciliation.razor`
**Auth:** `@attribute [Authorize(Policy = "Admin.Reconciliation.Manage")]`

#### 17.6.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  Razorpay Reconciliation                                            │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  Summary Cards                                                      │
│  ┌───────────┐ ┌───────────┐ ┌───────────┐ ┌──────────┐ ┌───────┐│
│  │📊 Total   │ │✅ Matched │ │❌Unmatched│ │⚠️ Missing│ │🔶Mism.││
│  │ Processed │ │           │ │           │ │          │ │       ││
│  │   1,542   │ │   1,498   │ │     22    │ │    14    │ │    8  ││
│  │           │ │   97.1%   │ │   1.4%    │ │  0.9%   │ │ 0.5%  ││
│  └───────────┘ └───────────┘ └───────────┘ └──────────┘ └───────┘│
│                                                                     │
│  Actions Bar                                                        │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ [▶ Run Reconciliation]  [📤 Upload Settlement]  [📥 Export] │  │
│  └──────────────────────────────────────────────────────────────┘  │
│                                                                     │
│  Reconciliation Reports                                             │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ Period           │ Status    │ Match Rate│ Items │ Run By   │   │
│  ├──────────────────┼───────────┼───────────┼───────┼──────────┤   │
│  │ 01 Mar–31 Mar    │ ✅ Done   │   97.1%   │ 1,542 │ Priya S. │   │
│  │ 01 Feb–28 Feb    │ ✅ Done   │   98.3%   │ 1,280 │ Admin    │   │
│  │ 15 Jan–31 Jan    │ ✅ Done   │   95.8%   │   640 │ Priya S. │   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Report Detail (expanded on row click)                              │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ [All] [🟢Matched] [🔴Unmatched] [🟠Missing] [🟡Mismatch]  │   │
│  ├─────────────────────────────────────────────────────────────┤   │
│  │ PaymentID │ Razorpay ID    │ Status    │ Internal│ Rzp Amt │   │
│  ├───────────┼────────────────┼───────────┼─────────┼─────────┤   │
│  │ PAY-001   │ pay_ABC123     │ 🟢 Match  │ ₹5,000  │ ₹5,000  │   │
│  │ PAY-002   │ pay_DEF456     │ 🟡 Mism.  │ ₹3,000  │ ₹2,999  │   │
│  │ PAY-003   │ —              │ 🟠 Missing│ ₹8,000  │    —    │   │
│  │ PAY-004   │ pay_GHI789     │ 🔴 Unmatched│  —    │ ₹4,500  │   │
│  ├───────────┴────────────────┴───────────┴─────────┴─────────┤   │
│  │ Item Actions: [✓ Verify] [– Ignore] [⬆ Escalate] [↩ Refund]│   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.6.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| Summary Card | `MudPaper` + `MudText` | Count + percentage for each match status |
| Run Button | `MudButton Color.Primary` | Opens date range picker dialog |
| Upload Button | `MudButton` + `MudFileUpload` | Opens file picker for CSV |
| Export Button | `MudButton Color.Default` | Triggers CSV download |
| Reports Grid | `MudDataGrid<ReconciliationReportSummaryDto>` | Report list with click-to-expand |
| Status Filter Chips | `MudChipSet` | Filter items by match status |
| Items Grid | `MudDataGrid<ReconciliationItemDto>` | Color-coded items within report |
| Match Status Color | `MudChip` with color | Green/Red/Orange/Yellow per status |
| Run Dialog | `MudDialog` + `MudDateRangePicker` | Date range selection for new run |
| Upload Dialog | `MudDialog` + `MudFileUpload` | CSV file upload with validation |
| Action Buttons | `MudButtonGroup` | Verify, Ignore, Escalate, Refund per item |
| Resolve Dialog | `MudDialog` | Resolution type + notes for item resolution |

#### 17.6.3 Data Loading Flow

```
1. OnInitializedAsync()
   ├── Call GET /admin/reconciliation/reports (latest 10)
   └── If reports exist, load summary from latest completed report
2. Summary cards populated from latest report's counts
3. On report row click → Call GET /admin/reconciliation/reports/{id}
4. Items grid populated with paginated ReconciliationItemDto[]
5. On filter chip click → client-side filter or re-fetch with matchStatus param
```

#### 17.6.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Click Run Reconciliation | Open `MudDialog` with date range picker → POST `/reports/run` → show progress |
| Click Upload Settlement | Open `MudDialog` with file upload → POST `/reports/upload-settlement` |
| Click Export | GET `/reports/{id}/export?format=csv` → browser download |
| Click report row | Expand detail view; load items grid |
| Click status filter chip | Filter items by selected match status |
| Click Verify on item | PUT `/items/{id}/resolve` with `ManuallyVerified` |
| Click Ignore on item | Open `MudDialog` for notes → PUT `/items/{id}/resolve` with `Ignored` |
| Click Escalate on item | PUT `/items/{id}/resolve` with `Escalated` |
| Click Refund on item | Open `MudDialog` confirmation → PUT `/items/{id}/resolve` with `RefundInitiated` |

#### 17.6.5 Corner Cases

| Case | Handling |
|------|----------|
| No reports exist yet | Show "No reconciliation reports found. Run your first reconciliation." with prominent button |
| Reconciliation in progress | Disable Run button; show progress bar with polling (every 10s) |
| Upload invalid CSV | Show `MudSnackbar` error with validation details |
| Export > 100K rows | Show `MudSnackbar` error: "Report too large to export" |
| Period > 90 days selected | Disable Run button; show validation error below date picker |
| Item already resolved | Disable action buttons for that row; show resolution details |
| Concurrent reconciliation attempt | Show `MudSnackbar` warning with in-progress report ID |

#### 17.6.6 Accessibility

- Summary cards have `aria-label` with full stat description
- Color-coded match status includes text label (not color-only)
- Action buttons have descriptive `aria-label` (e.g. "Verify payment PAY-001")
- File upload includes `accept=".csv"` attribute
- Date range picker has `aria-label` for start and end fields
- Reports grid is keyboard-navigable with Enter to expand

---

### 17.7 Log Analyzer Admin

**Route:** `/admin/log-analysis`
**File:** `Pages/AdminLogAnalyzer.razor`
**Auth:** `@attribute [Authorize(Policy = "Admin.Analytics.View")]`

#### 17.7.1 Wireframe

```
┌─────────────────────────────────────────────────────────────────────┐
│  Log Analyzer — Financial Insights Admin                            │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  Aggregate KPI Cards                                                │
│  ┌───────────────┐ ┌───────────────┐ ┌───────────────┐ ┌────────┐ │
│  │ 💰 Avg Income │ │ 📈 Avg Savings│ │ 🔍 Anomalies  │ │🚨 Crit.│ │
│  │               │ │    Rate       │ │   Detected    │ │ Alerts │ │
│  │   ₹65,400     │ │    18.3%      │ │     47        │ │    5   │ │
│  │   across 892  │ │   across 892  │ │   last 30d    │ │ need   │ │
│  │   borrowers   │ │   borrowers   │ │               │ │ review │ │
│  └───────────────┘ └───────────────┘ └───────────────┘ └────────┘ │
│                                                                     │
│  Financial Distribution Charts                                      │
│  ┌────────────────────────────┐ ┌────────────────────────────┐     │
│  │ Income Distribution (hist) │ │ Expense Categories (pie)   │     │
│  │                            │ │                            │     │
│  │  █                         │ │      ████████              │     │
│  │  █ █                       │ │    ██ Rent  ██            │     │
│  │  █ █ █                     │ │   █  Food    █           │     │
│  │  █ █ █ █ █                 │ │    ██ Util  ██            │     │
│  │ 20K 40K 60K 80K 1L+       │ │      ████████              │     │
│  └────────────────────────────┘ └────────────────────────────┘     │
│  ┌────────────────────────────┐                                     │
│  │ Savings Rate Dist. (hist)  │                                     │
│  │                            │                                     │
│  │     █ █                    │                                     │
│  │   █ █ █ █                  │                                     │
│  │ █ █ █ █ █ █                │                                     │
│  │ 0%  10%  20%  30%  40%+    │                                     │
│  └────────────────────────────┘                                     │
│                                                                     │
│  Anomaly Alerts Table                                               │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ Sev. │ Borrower      │ Amount   │ Type          │Date│ Act. │   │
│  ├──────┼───────────────┼──────────┼───────────────┼────┼──────┤   │
│  │ 🔴   │ Amit Patel    │ ₹2,50,000│ Unusual Txn   │ 14A│Review│   │
│  │ 🟡   │ Priya Singh   │ ₹85,000  │ Income Spike  │ 13A│Review│   │
│  │ 🟡   │ Vikram R.     │ ₹1,20,000│ Spending Spike│ 12A│ Done │   │
│  │ 🟢   │ Neha Gupta    │ ₹30,000  │ New Creditor  │ 11A│Review│   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  Fraud Indicators Panel                                             │
│  ┌─────────────────────────────────────────────────────────────┐   │
│  │ 🚩 Suspicious Patterns Detected                              │   │
│  │                                                               │   │
│  │ • 3 borrowers with income declared > 2× verified income     │   │
│  │ • 2 borrowers with sudden large cash deposits               │   │
│  │ • 1 borrower with circular transaction pattern              │   │
│  │                                                               │   │
│  │ [View Affected Borrowers →]                                  │   │
│  └─────────────────────────────────────────────────────────────┘   │
│                                                                     │
└─────────────────────────────────────────────────────────────────────┘
```

#### 17.7.2 Components

| Component | MudBlazor | Purpose |
|-----------|-----------|---------|
| KPI Card | `MudPaper` + `MudText` + `MudIcon` | Aggregate stats (income, savings, anomalies, alerts) |
| Income Histogram | `MudChart ChartType="Bar"` | Income distribution across borrowers |
| Expense Pie | `MudChart ChartType="Pie"` | Expense category breakdown |
| Savings Histogram | `MudChart ChartType="Bar"` | Savings rate distribution |
| Anomaly Table | `MudDataGrid<AnomalyAlertDto>` | Severity, borrower, amount, type, date, status |
| Severity Badge | `MudChip` with color | Red (Critical), Yellow (Medium), Green (Low) |
| Status Badge | `MudChip` | Review/Done/Escalated |
| Fraud Panel | `MudPaper` + `MudList` | Bulleted list of suspicious patterns |
| View Borrowers Link | `MudButton` variant `Text` | Navigate to filtered user management |
| Drill-down Click | Row click handler | Navigate to borrower detail |

#### 17.7.3 Data Loading Flow

```
1. OnInitializedAsync()
   ├── Call GET /admin/analytics/aggregate-stats (KPI data)
   ├── Call GET /admin/analytics/distributions (chart data)         ─┐
   ├── Call GET /admin/ai/anomalies (anomaly alerts)                │ Parallel
   └── Call GET /admin/analytics/fraud-indicators (suspicious items)─┘
2. Populate KPI cards from aggregate response
3. Render distribution charts from histogram/pie data
4. Populate anomaly table sorted by severity (Critical first)
5. Render fraud indicators panel
```

#### 17.7.4 User Interactions

| Action | Behaviour |
|--------|-----------|
| Click anomaly row | Navigate to `/admin/users?search={borrowerName}` (drill-down) |
| Click Review on anomaly | Open `MudDialog` for notes → mark as reviewed |
| Click View Affected Borrowers | Navigate to `/admin/users` with fraud indicator filter |
| Hover chart bar/slice | Tooltip with exact count and percentage |
| Click chart segment | Future: drill-down to filtered borrower list (Phase 6) |

#### 17.7.5 Corner Cases

| Case | Handling |
|------|----------|
| No financial logs analyzed yet | Show "No financial analysis data available. Upload bank statements to begin." |
| No anomalies detected | Anomaly table shows "No anomalies detected — all transactions appear normal" ✅ |
| No fraud indicators | Fraud panel shows "No suspicious patterns detected" with green checkmark |
| Distribution data sparse (< 10 borrowers) | Show warning: "Limited data — charts may not be representative" |
| Anomaly detection service unavailable | Show `MudAlert` Warning: "Anomaly detection service is temporarily unavailable" |

#### 17.7.6 Accessibility

- KPI cards include `aria-label` with context (e.g. "Average income: ₹65,400 across 892 borrowers")
- Anomaly severity uses icon + text + color for triple redundancy
- Charts provide screen-reader-friendly `aria-label` summarizing the data
- Fraud indicators panel uses semantic list markup
- Drill-down navigation announced via `aria-live` region
- All interactive elements keyboard-accessible

---

### 17.8 MudBlazor Component Summary

Comprehensive inventory of MudBlazor components used across all 7 admin screens:

| Component | Screens Used | Purpose |
|-----------|-------------|---------|
| `MudContainer` | All 7 | Root layout container with `MaxWidth.Large` |
| `MudGrid` / `MudItem` | All 7 | Responsive grid layout (xs, sm, md, lg breakpoints) |
| `MudPaper` | All 7 | Elevated card containers for content sections |
| `MudText` | All 7 | Typography (h4, h5, subtitle1, body1, caption) |
| `MudIcon` | All 7 | Material Design icons for visual indicators |
| `MudButton` | All 7 | Primary actions, navigation, form submission |
| `MudIconButton` | 1, 3, 4 | Compact icon-only buttons (back, refresh) |
| `MudDataGrid<T>` | 2, 4, 6, 7 | Sortable, paginated, selectable data tables |
| `MudSimpleTable` | 5 | Static metrics display table |
| `MudChart` | 1, 5, 7 | Bar, Line, Pie charts (MudBlazor native) |
| `MudSelect<T>` | 2, 4, 5 | Dropdown filter controls |
| `MudDateRangePicker` | 2, 6 | Date range selection for filters and queries |
| `MudTextField` | 2, 4 | Search input with debounce |
| `MudAutocomplete<T>` | 4 | Real-time search with suggestions |
| `MudTabs` / `MudTabPanel` | 3 | Tabbed content panels |
| `MudTimeline` | 3 | Status history timeline visualization |
| `MudDialog` | 2, 3, 4, 6, 7 | Confirmation dialogs, form dialogs |
| `MudChip` | 2, 3, 4, 5, 6, 7 | Status badges, filter chips, severity indicators |
| `MudChipSet` | 6 | Filter chip group for match status |
| `MudSwitch<bool>` | 4 | Toggle account status |
| `MudAlert` | All 7 | Error, warning, info messages |
| `MudSnackbar` | All 7 | Transient success/error notifications |
| `MudSkeleton` | All 7 | Loading placeholders (cards, tables, charts) |
| `MudProgressCircular` | 3, 5 | Score gauges, loading spinners |
| `MudFileUpload` | 6 | CSV file upload component |
| `MudOverlay` | 2, 3 | Modal overlay for dialogs |
| `MudButtonGroup` | 6 | Grouped action buttons per reconciliation item |
| `MudList` / `MudListItem` | 3, 7 | Risk factors, suggestions, fraud indicators |
| `MudRangeSlider<T>` | 2 | Amount range filter slider |
| `MudStack` | 1, 5 | Vertical/horizontal spacing |

---

### 17.9 Navigation Updates

Phase 5 adds entries to the admin navigation sidebar:

```
Admin Navigation (MudNavMenu)
├── 📊 Dashboard                → /admin              [NEW]
├── 📋 Applications
│   ├── Queue                   → /admin/applications  [ENHANCED]
│   └── (Review via row click)  → /admin/applications/{id} [NEW]
├── 👥 Users                    → /admin/users         [ENHANCED]
├── 🤖 AI Dashboard             → /admin/ai-dashboard  [ENHANCED]
├── 💳 Reconciliation           → /admin/payments      [NEW]
├── 📈 Log Analysis             → /admin/log-analysis  [NEW]
└── 📋 Audit Log                → /admin/audit-log     [NEW — future screen]
```

**Navigation component updates:**
- `NavMenu.razor` — Add new `MudNavLink` entries with icons
- Badge counts on nav items: Applications (pending count), Reconciliation (unresolved count)
- Active link highlighting via `MudNavLink Match="NavLinkMatch.Prefix"`

---

### 17.10 Shared Admin Layout Patterns

All 7 screens share these common patterns established by the existing `AdminAiDashboard.razor`:

```razor
@page "/admin/{route}"
@attribute [Authorize(Policy = "Admin.{Feature}.View")]

<MudContainer MaxWidth="MaxWidth.Large" Class="mt-6 mb-8">
    <!-- Page Header -->
    <MudText Typo="Typo.h4" Class="mb-2">@PageTitle</MudText>
    <MudText Typo="Typo.subtitle1" Class="mb-6">@PageDescription</MudText>

    <!-- Loading State -->
    @if (_isLoading)
    {
        <MudGrid>
            @for (var i = 0; i < _skeletonCount; i++)
            {
                <MudItem xs="12" sm="6" md="3">
                    <MudSkeleton SkeletonType="SkeletonType.Rectangle"
                                 Height="120px" />
                </MudItem>
            }
        </MudGrid>
    }

    <!-- Error State -->
    @if (!string.IsNullOrEmpty(_errorMessage) && _data is null)
    {
        <MudAlert Severity="Severity.Error" Class="mb-4">
            @_errorMessage
        </MudAlert>
    }

    <!-- Content (when loaded) -->
    @if (_data is not null)
    {
        <!-- Screen-specific content -->
    }
</MudContainer>
```

**Shared services injected via DI:**

| Service | Purpose |
|---------|---------|
| `IApiClient` | HTTP calls to AdminApi with JWT token handling |
| `NavigationManager` | Client-side routing |
| `ISnackbar` | MudBlazor snackbar notifications |
| `IDialogService` | MudBlazor dialog management |
| `AuthenticationStateProvider` | Current admin user info |

---

> **Next:** [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) — Security, testing strategy, performance, observability, corner cases, implementation order, recommendations, and glossary.
