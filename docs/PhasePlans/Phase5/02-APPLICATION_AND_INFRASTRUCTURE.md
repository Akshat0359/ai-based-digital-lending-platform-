# Phase 5: Application & Infrastructure Layer

> **Part 2 of 4** — Covers CQRS Handlers (Commands & Queries), Validators, AdminAuditBehaviour Pipeline, Repository Interfaces & Implementations, EF Core Configuration & Migrations, Reconciliation Engine, Dashboard Aggregation Service, and Background Jobs.
>
> **Prerequisite:** Read [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) first for entity definitions and domain rules.

---

## Table of Contents

5. [Application Layer — CQRS Command Handlers](#5-application-layer--cqrs-command-handlers)
6. [Application Layer — CQRS Query Handlers](#6-application-layer--cqrs-query-handlers)
7. [Application Layer — Validators](#7-application-layer--validators)
8. [Application Layer — AdminAuditBehaviour Pipeline](#8-application-layer--adminauditbehaviour-pipeline)
9. [Infrastructure — Repository Interfaces & Implementations](#9-infrastructure--repository-interfaces--implementations)
10. [Infrastructure — EF Core Configuration & Migrations](#10-infrastructure--ef-core-configuration--migrations)
11. [Infrastructure — Reconciliation Engine](#11-infrastructure--reconciliation-engine)
12. [Infrastructure — Dashboard Aggregation Service](#12-infrastructure--dashboard-aggregation-service)
13. [Infrastructure — Background Jobs & Scheduled Tasks](#13-infrastructure--background-jobs--scheduled-tasks)

---

## 5. Application Layer — CQRS Command Handlers

All new handlers reside in `VelocityCredit.Application/`. Admin-specific handlers go in `Admin/Commands/` and `Admin/Queries/`. Reconciliation handlers go in `Admin/Commands/Reconciliation/`. Dashboard handlers go in `Admin/Commands/Dashboard/`.

All commands that modify admin-controlled data implement the `IAuditableAdminCommand` marker interface (see §8) so the `AdminAuditBehaviour` pipeline captures audit logs automatically.

### 5.1 Reconciliation Commands

#### RunReconciliationReportCommand

- **Input:** `PeriodStart` (DateOnly), `PeriodEnd` (DateOnly)
- **Action:**
  1. Validates date range: PeriodEnd >= PeriodStart, range ≤ 90 days, PeriodEnd ≤ today
  2. Creates `ReconciliationReport` entity via `ReconciliationReport.Create(periodStart, periodEnd, currentUser.Id)` — Status = Pending
  3. Calls `report.MarkInProgress()` — Status → InProgress, StartedAt = now
  4. Fetches Razorpay settlements for the period via `IRazorpaySettlementService.GetSettlementsAsync(periodStart, periodEnd)` — returns list of `RazorpaySettlementEntry` (PaymentId, SettlementId, Amount, Fee, Tax, CapturedAt)
  5. Fetches all DB Payment records with Status = Captured AND CapturedAt in [PeriodStart 00:00 IST, PeriodEnd 23:59 IST] (converted to UTC)
  6. Builds two dictionaries: `razorpayByPaymentId` (string → SettlementEntry) and `dbByRazorpayPaymentId` (string → Payment)
  7. **Pass 1 — Match by RazorpayPaymentId:** For each Razorpay settlement entry, look up in DB dictionary:
     - If found: Compare amounts using `|Payment.Amount - (Settlement.Amount + Settlement.Fee + Settlement.Tax)| <= tolerance (₹1.00)`
       - If within tolerance → `ReconciliationItem.CreateMatched(...)` with MatchStatus = Matched
       - If outside tolerance → `ReconciliationItem.CreateMatched(...)` with MatchStatus = AmountMismatch (the factory method auto-detects this)
     - If NOT found → `ReconciliationItem.CreateUnmatchedInRazorpay(...)` — payment exists in Razorpay but not in DB ("ghost payment")
  8. **Pass 2 — Detect missing in Razorpay:** For each DB payment whose RazorpayPaymentId was NOT matched in Pass 1, create `ReconciliationItem.CreateMissingInRazorpay(...)` — payment exists in DB but not in Razorpay settlement
  9. **Pass 3 — Compute summary statistics:** Count and sum for each category (Matched, AmountMismatch, UnmatchedInRazorpay, MissingInRazorpay)
  10. Calls `report.Complete(stats)` — updates all count/amount fields, Status → Completed, CompletedAt = now
  11. Updates `Payment.ReconciliationStatus` for all matched payments via `payment.SetReconciliation(Matched, report.Id, currentUser.Id, null)`
  12. Saves all entities via UoW transaction
  13. Creates AdminAuditLog entry via `IAuditableAdminCommand` (Action = ReconciliationReportGenerated)
- **Returns:** `Result<ReconciliationReportDto>` containing report ID, all summary stats, and item count per category
- **Authorization:** Admin role required — policy `AdminPermissions.ManageReconciliation`
- **Transaction:** Yes — `ITransactionalCommand` marker. Report + all items + payment updates are atomic.
- **Corner Cases:**
  - **Razorpay API failure mid-run:** If `GetSettlementsAsync` throws after report is created, catch the exception, call `report.MarkFailed(ex.Message)`, save the partial report, re-throw wrapped in `Result.Failure("Razorpay API error: ...")`. Items created before failure are preserved for partial analysis.
  - **Timezone handling:** Razorpay timestamps are in IST (UTC+5:30). All date comparisons must convert PeriodStart/PeriodEnd to UTC boundaries: `PeriodStart at 00:00 IST = PeriodStart at 18:30 UTC (previous day)`. Use `TimeZoneInfo.FindSystemTimeZoneById("India Standard Time")`.
  - **Very large datasets (10,000+ payments):** Process in batches of 1,000. Use `AddRangeAsync` for bulk insert of ReconciliationItems. Log progress every 1,000 items.
  - **Duplicate report for same period:** Allowed — enables re-reconciliation. Each run creates a new report.
  - **No Razorpay settlements for period:** Complete report with all items as MissingInRazorpay. This is valid — Razorpay may delay settlement reports.
  - **Razorpay fee rounding:** Razorpay fees are in paise internally but reported in rupees with 2-decimal precision. Use `MoneyConstants.Round()` on all amounts before comparison.

#### ResolveReconciliationItemCommand

- **Input:** `ItemId` (Guid), `Resolution` (ReconciliationResolution enum), `Notes` (string)
- **Action:**
  1. Fetches ReconciliationItem by ID (include parent Report for validation)
  2. Validates item exists and parent report Status == Completed
  3. Validates current Resolution == Pending (cannot re-resolve)
  4. Calls `item.Resolve(resolution, currentUser.Id, notes)`
  5. Creates AdminAuditLog entry (Action = ReconciliationItemResolved, PreviousState = serialized item before resolve, NewState = serialized item after)
  6. If Resolution == RefundInitiated AND item.PaymentId has value:
     - Dispatches `InitiateRefundCommand` for the associated payment (full refund)
     - If refund fails, rollback resolution and return error
  7. Saves via UoW transaction
- **Returns:** `Result<ReconciliationItemDto>` with updated resolution
- **Authorization:** Admin role required — policy `AdminPermissions.ManageReconciliation`
- **Transaction:** Yes — `ITransactionalCommand`
- **Corner Cases:**
  - **Item already resolved:** Return 409 Conflict with message "Reconciliation item has already been resolved as {currentResolution}"
  - **Refund fails:** If Razorpay refund creation fails, do NOT save the resolution change. Return `Result.Failure("Refund failed: {reason}. Item remains unresolved.")`
  - **Separation of duties:** An admin cannot resolve a reconciliation item for a payment they personally initiated/processed. Check `item.Payment.ProcessedBy != currentUser.Id`.
  - **Notes required for certain resolutions:** Ignored and Escalated resolutions require non-empty Notes (enforced in validator)

#### ReconcilePaymentCommand (Completing Existing Stub)

- **Input:** `PaymentId` (Guid), `Status` (ReconciliationStatus enum), `Notes` (string?)
- **Action:**
  1. Fetches Payment by ID
  2. Validates Payment exists and Payment.Status ∈ {Captured, Refunded} (only captured/refunded payments can be reconciled)
  3. Validates the target ReconciliationStatus is a valid transition from the current status
  4. Calls `payment.SetReconciliation(status, reportId: null, currentUser.Id, notes)` — manual reconciliation without a report
  5. Creates AdminAuditLog entry (Action = PaymentReconciled, PreviousState = previous ReconciliationStatus, NewState = new status)
  6. Saves via UoW
- **Returns:** `Result<PaymentDto>` with updated reconciliation fields
- **Authorization:** Admin role required — policy `AdminPermissions.ManagePayments`
- **Transaction:** Yes — `ITransactionalCommand`
- **Corner Cases:**
  - **Payment already reconciled:** If ReconciliationStatus is already the target status, return success immediately (idempotent)
  - **Invalid status transition:** ReconciliationStatus can go: NotReconciled → Matched/Mismatched/Missing. Matched cannot go back to NotReconciled. Return 400 with clear message.
  - **Payment not found:** Return 404
  - **Payment in non-terminal state (Initiated/Processing):** Return 400 "Payment must be in Captured or Refunded status to be reconciled"

#### RetryDisbursementCommand (Completing Existing Stub)

- **Input:** `DisbursementTransferId` (Guid), `Reason` (string)
- **Action:**
  1. Fetches DisbursementTransfer by ID (include related Loan and Borrower)
  2. Validates transfer exists
  3. Validates `transfer.CanRetry()` — Status == Failed AND RetryCount < MaxRetries
  4. **Idempotency check:** Calls `IRazorpayService.GetTransferDetailAsync(transfer.RazorpayTransferId)` to verify the transfer hasn't actually succeeded on Razorpay's side
     - If Razorpay reports Completed → update local status to Completed, set UTR, call `Loan.MarkDisbursed()`, return success without retry
     - If Razorpay reports Failed → proceed with retry
  5. Calls `transfer.IncrementRetry(currentUser.Id, reason)` — increments RetryCount, Status → Initiated
  6. Calls `IRazorpayService.CreateTransferAsync(accountNumber, ifsc, beneficiaryName, amount, referenceId)` using existing beneficiary details from the transfer
  7. Updates transfer: RazorpayTransferId = new transfer ID, Status → Processing
  8. Creates AdminAuditLog entry (Action = DisbursementRetried, includes retry count and reason)
  9. Saves via UoW transaction
- **Returns:** `Result<DisbursementTransferDto>` with updated status, retry count, new Razorpay transfer ID
- **Authorization:** Admin role required — policy `AdminPermissions.ManageDisbursements`
- **Transaction:** Yes — `ITransactionalCommand`
- **Corner Cases:**
  - **Max retries exceeded:** Return 400 "Maximum retry attempts ({MaxRetries}) reached. Escalate to engineering team."
  - **Transfer already succeeded on Razorpay side:** Return success with note "Transfer was already completed on Razorpay (UTR: {utr}). Local status updated."
  - **Razorpay API failure during retry:** Catch `RazorpayApiException`, mark transfer as Failed with the new error message (RetryCount is already incremented), return failure result
  - **Loan not in PendingDisbursement status:** If loan was cancelled between original attempt and retry, return 400 "Loan is no longer pending disbursement"
  - **Invalid bank details:** Razorpay validates IFSC. If validation fails, return clear error. Consider allowing admin to update beneficiary details before retry (future enhancement).

#### RetryNotificationCommand (Completing Existing Stub)

- **Input:** `NotificationId` (Guid), `Reason` (string)
- **Action:**
  1. Fetches Notification by ID
  2. Validates notification exists and Status == Failed
  3. Validates RetryCount < MaxRetries
  4. Sets `notification.RetryInitiatedBy = currentUser.Id` and `notification.RetryReason = reason`
  5. Resets notification Status → Queued (the NotificationProcessorJob will pick it up)
  6. Creates AdminAuditLog entry (Action = NotificationRetried)
  7. Saves via UoW
- **Returns:** `Result<NotificationDto>` with updated status
- **Authorization:** Admin role required — policy `AdminPermissions.ManageNotifications`
- **Transaction:** No — single entity update, UoW SaveChanges sufficient
- **Corner Cases:**
  - **Max retries exceeded:** Return 400 "Maximum retry attempts ({MaxRetries}) reached. Notification permanently failed."
  - **Template no longer valid:** If the notification references a template that has been removed or the related entity no longer exists (e.g., loan was closed), the NotificationProcessorJob will fail again. Log warning "Notification references entity {type}:{id} which may no longer be valid."
  - **Notification already Sent:** Return 400 "Notification has already been sent successfully"
  - **Notification still Queued:** Return 400 "Notification is already queued for delivery"

### 5.2 Dashboard Commands

#### RefreshDashboardSnapshotCommand

- **Input:** `Date` (DateOnly?, optional — defaults to today)
- **Action:**
  1. Resolves date: if null, use `DateOnly.FromDateTime(DateTime.UtcNow)`
  2. Checks if a DashboardSnapshot exists for this date via `IDashboardSnapshotRepository.GetByDate(date)`
  3. Calls `IDashboardAggregationService.ComputeAllMetricsAsync(date)` — returns a metrics object with all 20+ fields
  4. If snapshot exists: calls `snapshot.UpdateMetrics(metrics)` (upsert — updates in place)
  5. If snapshot does not exist: calls `DashboardSnapshot.Create(date)` then `snapshot.UpdateMetrics(metrics)`
  6. All monetary values are rounded via `MoneyConstants.Round()`
  7. Saves via UoW
  8. Creates AdminAuditLog entry (Action = DashboardSnapshotRefreshed)
- **Returns:** `Result<DashboardSnapshotDto>` with all computed metrics
- **Authorization:** Admin role required — policy `AdminPermissions.ManageDashboard` (refresh-specific dashboard permission; not granted by `AdminPermissions.ViewDashboard`)
- **Transaction:** No — single entity upsert. If aggregation service fails, no snapshot is saved.
- **Corner Cases:**
  - **Concurrent refresh:** Two admins click "Refresh" simultaneously. Both compute metrics (expensive) but the second save will hit optimistic concurrency on RowVersion. Catch `DbUpdateConcurrencyException`, reload snapshot, return the already-refreshed data. Log a warning.
  - **Large dataset timeout:** The aggregation service runs complex queries. Set a command timeout of 60 seconds via `context.Database.SetCommandTimeout(60)`. If still timing out, return 503 "Dashboard refresh is taking longer than expected. Please try again in a few minutes."
  - **Future date:** Reject dates in the future. Return 400 "Cannot generate snapshot for a future date."
  - **Empty portfolio:** All metrics return 0. CollectionEfficiency = 0 (not NaN). DefaultRate = 0.

### 5.3 Admin Notification Preference Commands

#### UpdateAdminNotificationPreferenceCommand

- **Input:** `AdminUserId` (Guid), `NotifyOnHighRiskApplication` (bool), `NotifyOnReconciliationMismatch` (bool), `NotifyOnNpaThresholdBreach` (bool), `NotifyOnModelPerformanceDrop` (bool), `NotifyOnDisbursementFailure` (bool), `NotifyOnAnomalyDetected` (bool), `NpaThresholdPercent` (decimal), `ModelAccuracyThresholdPercent` (decimal), `AlertChannel` (AdminAlertChannel)
- **Action:**
  1. Validates AdminUserId matches `currentUser.Id` (admins can only update their own preferences) OR current user is SuperAdmin
  2. Fetches existing preference via `IAdminNotificationPreferenceRepository.GetByAdminUserId(adminUserId)`
  3. If exists: calls `preference.Update(...)` with all input fields
  4. If not exists: creates via `AdminNotificationPreference.CreateDefault(adminUserId)` then `preference.Update(...)`
  5. Saves via UoW
- **Returns:** `Result<AdminNotificationPreferenceDto>`
- **Authorization:** Authenticated admin user. SuperAdmin can update any admin's preferences.
- **Transaction:** No — single entity upsert
- **Corner Cases:**
  - **Non-existent admin user:** Validate AdminUserId references a real user. Return 404 "Admin user not found."
  - **Threshold out of range:** NpaThresholdPercent and ModelAccuracyThresholdPercent must be in [0, 100]. Enforced in validator.

### 5.4 Application Management Commands

#### BatchReviewApplicationsCommand

- **Input:** `Items` — List of `BatchReviewItem { ApplicationId (Guid), Decision (ApplicationDecision enum — Approve/Reject), Reason (string?), Notes (string?) }`
- **Action:**
  1. Validates batch size: 1 ≤ Items.Count ≤ 50
  2. Validates all items have the same Decision type (all Approve or all Reject — no mixed batches)
  3. Generates a shared `CorrelationId` (Guid) for the entire batch
  4. For each item in the batch:
     a. Fetches LoanApplication by ApplicationId (include current status)
     b. Validates application Status == UnderReview (can only review applications that are under review)
     c. If Decision == Approve: calls `application.Approve(currentUser.Id, notes)` (existing domain method)
     d. If Decision == Reject: calls `application.Reject(currentUser.Id, reason, notes)` (reason is mandatory for reject)
     e. Creates individual AdminAuditLog entry with shared CorrelationId:
        - Action = ApplicationBatchApproved or ApplicationBatchRejected
        - TargetEntityId = ApplicationId
        - PreviousState = `{"status":"UnderReview"}`
        - NewState = `{"status":"Approved"}` or `{"status":"Rejected","reason":"..."}`
     f. Queues notification to applicant (ApplicationApproved or ApplicationRejected)
  5. Saves ALL via UoW transaction — all-or-nothing
- **Returns:** `Result<BatchReviewResultDto>` containing `{ ProcessedCount, CorrelationId, Items: [{ ApplicationId, Success, Error? }] }`
- **Authorization:** Admin role required — policy `AdminPermissions.ReviewApplications`
- **Transaction:** Yes — `ITransactionalCommand`. All items succeed or all fail (rollback on any error).
- **Corner Cases:**
  - **Some applications already processed:** If an application is not in UnderReview status, fail the ENTIRE batch. Return 400 "Application {id} is in status {status} and cannot be reviewed. Batch aborted."
  - **Batch size exceeded:** Return 400 "Batch size must not exceed 50 items. Received {count}."
  - **Mixed decisions:** Return 400 "All items in a batch must have the same decision. Found both Approve and Reject."
  - **Duplicate ApplicationId in batch:** Return 400 "Duplicate application ID found: {id}"
  - **Reason missing for reject:** Return 400 "Reason is required for reject decisions. Missing for application {id}."

#### AssignApplicationToReviewerCommand

- **Input:** `ApplicationId` (Guid), `ReviewerAdminUserId` (Guid)
- **Action:**
  1. Fetches LoanApplication by ID
  2. Validates application exists and Status ∈ {Submitted, UnderReview}
  3. Validates ReviewerAdminUserId references a valid admin user with `AdminPermissions.ReviewApplications` permission
  4. If application is in Submitted status, transition to UnderReview (assignment implies review started)
  5. Updates `application.AssignedReviewerId = ReviewerAdminUserId` (new field — add to LoanApplication entity if not present)
  6. Creates AdminAuditLog entry (Action = ApplicationAssignedToReviewer, PreviousState includes previous reviewer if any)
  7. Saves via UoW
- **Returns:** `Result<ApplicationSummaryDto>` with updated assignment
- **Authorization:** Admin role required — Manager or SuperAdmin only (policy `AdminPermissions.AssignReviewers`)
- **Transaction:** No — single entity update
- **Corner Cases:**
  - **Already assigned to same reviewer:** Return success (idempotent)
  - **Already assigned to different reviewer:** Allow re-assignment. Log both old and new reviewer in audit log.
  - **Reviewer lacks permission:** Return 400 "User {id} does not have ReviewApplications permission"
  - **Application in terminal state (Approved/Rejected/Disbursed):** Return 400 "Cannot assign reviewer to application in {status} status"

### 5.5 Export Commands

#### ExportReconciliationReportCommand

- **Input:** `ReportId` (Guid), `Format` (ExportFormat enum — CSV, Excel)
- **Action:**
  1. Fetches ReconciliationReport by ID with all ReconciliationItems (include related Payment/Loan data for denormalized fields)
  2. Validates report exists and Status == Completed (cannot export incomplete reports)
  3. Generates export file:
     - **CSV:** Header row + one row per ReconciliationItem. Columns: PaymentNumber, LoanNumber, BorrowerName, RazorpayPaymentId, ExpectedAmount, ActualAmount, Difference, MatchStatus, Resolution, ResolvedBy, ResolutionNotes
     - **Excel:** Same columns with formatting — header bold, amount columns formatted as currency (₹), colour-coded rows (green=Matched, yellow=AmountMismatch, red=Unmatched/Missing). Summary row at bottom with totals.
  4. Returns file bytes + content type + suggested filename
- **Returns:** `Result<FileExportDto>` with `{ FileName (string), ContentType (string), FileContent (byte[]) }`
- **Authorization:** Admin role required — policy `AdminPermissions.ManageReconciliation`
- **Transaction:** No — read-only operation
- **Corner Cases:**
  - **Report not found:** Return 404
  - **Report not completed:** Return 400 "Report is in {status} status. Only completed reports can be exported."
  - **Very large report (10,000+ items):** Stream generation — use `MemoryStream` with initial capacity. For CSV, use `CsvHelper` writer. For Excel, use `ClosedXML`.
  - **Currency formatting:** Use Indian number format (₹1,23,456.78 — lakhs/crores grouping)

#### ExportAdminAuditLogCommand

- **Input:** `DateRange` (DateRange value object), `AdminUserId?` (Guid?, optional filter), `Action?` (AdminAction?, optional filter), `TargetEntityType?` (string?, optional filter), `Format` (ExportFormat enum — CSV, Excel)
- **Action:**
  1. Validates date range: ≤ 365 days (max 1 year export)
  2. Fetches AdminAuditLog entries matching filters (no pagination — export all matching records)
  3. Generates export file:
     - Columns: Timestamp, AdminUserName, Action, TargetEntityType, TargetEntityId, Reason, Notes, IpAddress, IsSuccess, ErrorMessage, CorrelationId, DurationMs
  4. Returns file bytes + content type + suggested filename
- **Returns:** `Result<FileExportDto>`
- **Authorization:** **SuperAdmin only** — policy `AdminPermissions.ExportAuditLog`
- **Transaction:** No — read-only operation
- **Corner Cases:**
  - **Date range too large:** Return 400 "Export date range must not exceed 365 days"
  - **No matching records:** Return empty file with headers only
  - **PreviousState/NewState excluded from export:** These JSON fields are intentionally excluded from the standard export to keep file sizes manageable. If needed, a separate "detailed export" endpoint could include them.

### 5.6 User Management Commands

#### ToggleUserStatusCommand

- **Input:** `UserId` (Guid), `IsActive` (bool), `Reason` (string)
- **Action:**
  1. Fetches ApplicationUser by ID via `UserManager<ApplicationUser>`
  2. Validates user exists
  3. **Self-protection check:** If `UserId == currentUser.Id`, return 400 "You cannot disable your own account"
  4. **SuperAdmin protection check:** If disabling (IsActive = false) and user is SuperAdmin:
     - Count all active SuperAdmins. If count ≤ 1, return 400 "Cannot disable the last active SuperAdmin"
  5. If IsActive == false (disabling):
     - Sets `user.LockoutEnd = DateTimeOffset.MaxValue` (permanent lockout)
     - Sets `user.LockoutEnabled = true`
  6. If IsActive == true (enabling):
     - Sets `user.LockoutEnd = null` (clears lockout)
  7. Calls `UserManager.UpdateAsync(user)`
  8. Creates AdminAuditLog entry:
     - Action = UserDisabled or UserEnabled
     - TargetEntityType = "ApplicationUser"
     - TargetEntityId = UserId
     - PreviousState = `{"isActive": true/false, "lockoutEnd": "..."}`
     - NewState = `{"isActive": false/true, "lockoutEnd": "..."}`
     - Reason = input Reason
  9. If disabling, optionally invalidate all active sessions for the user (via `UserManager.UpdateSecurityStampAsync`)
- **Returns:** `Result<UserStatusDto>` with `{ UserId, IsActive, LockoutEnd }`
- **Authorization:** Admin role required — policy `AdminPermissions.ManageUsers`
- **Transaction:** No — UserManager handles its own persistence
- **Corner Cases:**
  - **User not found:** Return 404
  - **User already in desired state:** Return success (idempotent). If already locked out and IsActive=false, return 200 with current status.
  - **Cannot disable last SuperAdmin:** Return 400 with clear message
  - **Cannot disable self:** Return 400 "Administrators cannot disable their own account"
  - **Reason required:** Always required for both enable and disable. Enforced in validator.

---

## 6. Application Layer — CQRS Query Handlers

All query handlers return DTOs and use `AsNoTracking()` for read-only operations. Query handlers do NOT create audit log entries (reads are not audited).

### 6.1 Dashboard Queries

#### GetDashboardStatsQuery

- **Input:** None (implicitly uses today's date)
- **Action:**
  1. Fetches the latest DashboardSnapshot via `IDashboardSnapshotRepository.GetLatest()`
  2. Checks freshness: if `snapshot.GeneratedAt > DateTimeOffset.UtcNow.AddHours(-1)`, use cached data
  3. If no snapshot exists OR snapshot is stale (>1 hour old):
     - Falls back to live aggregation via `IDashboardAggregationService.ComputeAllMetricsAsync(today)`
     - Sets `IsFresh = false` in the response DTO to indicate live fallback
  4. Maps to `DashboardStatsDto`
- **Returns:** `DashboardStatsDto` containing:
  - `TotalRegisteredUsers`, `TotalKycVerifiedUsers`
  - `ApplicationsPipeline` (deserialized: Submitted, UnderReview, Approved, Rejected, Disbursed counts)
  - `ActiveLoansCount`, `TotalDisbursedAmount`, `MonthlyDisbursedAmount`
  - `EmiExpectedThisMonth`, `EmiCollectedThisMonth`, `EmiOverdueAmount`
  - `DefaultRate`, `CollectionEfficiency`
  - `RevenueThisMonth`, `RevenueThisQuarter`, `RevenueThisYear`
  - `PortfolioBreakdown` (deserialized: Active, Overdue, NPA, Closed with counts and amounts)
  - `AiPredictionsToday`, `HighRiskApplicationsCount`
  - `IsFresh` (bool), `GeneratedAt` (DateTimeOffset)
- **Authorization:** Admin role required — policy `AdminPermissions.ViewDashboard`
- **Performance:** Cached path completes in <10ms (single row fetch). Live fallback may take 2-5 seconds.

#### GetDashboardChartDataQuery

- **Input:** `MetricType` (DashboardChartMetric enum), `Period` (ChartPeriod enum), `DateRange?` (optional — defaults based on Period)
- **Action:**
  1. Resolves default DateRange based on Period:
     - Daily → last 30 days
     - Weekly → last 12 weeks
     - Monthly → last 12 months
     - Quarterly → last 8 quarters
     - Yearly → last 5 financial years
  2. Calls appropriate aggregation method on `IDashboardAggregationService` based on MetricType:
     - **ApplicationFunnel:** Groups applications by status for each time bucket. Returns stacked bar chart data (labels = date buckets, datasets = [Submitted, UnderReview, Approved, Rejected]).
     - **MonthlyDisbursement:** Sum of disbursed amounts per time bucket. Returns line chart data (labels = months, values = amounts).
     - **PortfolioQuality:** Current portfolio breakdown by loan status. Returns pie chart data (labels = [Active, Overdue, NPA, Closed], values = loan amounts).
     - **CollectionEfficiency:** EMI expected vs collected per time bucket. Returns dual-axis line chart (labels = months, datasets = [Expected, Collected]).
     - **RevenueBreakdown:** Revenue (interest collected) per time bucket. Returns bar chart data.
     - **NpaTrend:** NPA count and rate over time. Returns dual-axis chart (count + percentage).
  3. Maps results to `ChartDataDto`
- **Returns:** `ChartDataDto` containing:
  - `Labels` (string[]) — X-axis labels
  - `Datasets` (ChartDatasetDto[]) — each with `Name`, `Data` (decimal[]), `Color?`
  - `ChartType` (string — "bar", "line", "pie", "doughnut")
- **Authorization:** Admin role required — policy `AdminPermissions.ViewDashboard`
- **Performance:** These queries aggregate historical data. Use `IDashboardAggregationService` which uses raw SQL for performance.

### 6.2 Reconciliation Queries

#### GetReconciliationReportsQuery

- **Input:** `PageNumber` (int), `PageSize` (int), `Status?` (ReconciliationReportStatus?), `DateFrom?` (DateOnly?), `DateTo?` (DateOnly?)
- **Action:**
  1. Builds query on ReconciliationReport with optional filters:
     - If Status provided: filter by Status
     - If DateFrom provided: filter by PeriodStart >= DateFrom
     - If DateTo provided: filter by PeriodEnd <= DateTo
  2. Orders by CreatedAtUtc descending (most recent first)
  3. Applies pagination
  4. Projects to DTO (does NOT include Items — just summary)
- **Returns:** `PagedResult<ReconciliationReportSummaryDto>` with:
  - `Id`, `PeriodStart`, `PeriodEnd`, `Status`, `MatchedCount`, `UnmatchedInRazorpayCount`, `MissingInRazorpayCount`, `AmountMismatchCount`, `TotalRazorpayAmount`, `TotalDbAmount`, `GeneratedBy`, `CompletedAt`
- **Authorization:** Admin role required — policy `AdminPermissions.ManageReconciliation`

#### GetReconciliationReportDetailQuery

- **Input:** `ReportId` (Guid)
- **Action:**
  1. Fetches ReconciliationReport by ID
  2. Fetches all ReconciliationItems for this report with pagination support (default page 1, size 100)
  3. Maps report + items to detail DTO
- **Returns:** `ReconciliationReportDetailDto` containing:
  - Full report fields (all summary stats)
  - `Items` — `PagedResult<ReconciliationItemDto>` with: PaymentNumber, LoanNumber, BorrowerName, RazorpayPaymentId, ExpectedAmount, ActualAmount, Difference, MatchStatus, Resolution, ResolvedBy, ResolvedAt, ResolutionNotes, RazorpayFee, RazorpayTax
- **Authorization:** Admin role required — policy `AdminPermissions.ManageReconciliation`

### 6.3 Audit Log Queries

#### GetAdminAuditLogQuery

- **Input:** `PageNumber` (int), `PageSize` (int), `AdminUserId?` (Guid?), `Action?` (AdminAction?), `TargetEntityType?` (string?), `DateFrom?` (DateTimeOffset?), `DateTo?` (DateTimeOffset?), `CorrelationId?` (Guid?), `IsSuccess?` (bool?)
- **Action:**
  1. Builds query on AdminAuditLog with filters:
     - If AdminUserId: filter by AdminUserId
     - If Action: filter by Action
     - If TargetEntityType: filter by TargetEntityType
     - If DateFrom: filter by CreatedAtUtc >= DateFrom
     - If DateTo: filter by CreatedAtUtc <= DateTo
     - If CorrelationId: filter by CorrelationId (for viewing all entries in a batch operation)
     - If IsSuccess: filter by IsSuccess
  2. Orders by CreatedAtUtc descending
  3. Applies pagination with `AsNoTracking()`
- **Returns:** `PagedResult<AdminAuditLogDto>` with:
  - `Id`, `CreatedAtUtc`, `AdminUserName`, `Action`, `TargetEntityType`, `TargetEntityId`, `Reason`, `Notes`, `IpAddress`, `IsSuccess`, `ErrorMessage`, `CorrelationId`, `DurationMs`
  - `PreviousState` and `NewState` are **excluded** from the list view (too large). Use a separate detail endpoint if needed.
- **Authorization:** Admin role required — policy `AdminPermissions.ViewAuditLog`

### 6.4 Application Queue Queries

#### GetAdminApplicationQueueQuery (Enhanced)

- **Input:** `PageNumber` (int), `PageSize` (int), `Status?` (ApplicationStatus?), `DateFrom?` (DateOnly?), `DateTo?` (DateOnly?), `AmountMin?` (decimal?), `AmountMax?` (decimal?), `RiskLevel?` (RiskLevel?), `AssignedTo?` (Guid?), `SortBy` (string? — "date", "amount", "risk", "name"), `SortDirection` (string? — "asc", "desc")
- **Action:**
  1. Builds query on LoanApplication with filters:
     - Status filter (default: Submitted and UnderReview)
     - Date range on application CreatedAtUtc
     - Amount range on RequestedAmount
     - RiskLevel: join to CreditAssessment on BorrowerId, filter by RiskLevel
     - AssignedTo: filter by AssignedReviewerId
  2. Includes: Borrower (for name, email), latest CreditAssessment (for VelocityScore, RiskLevel)
  3. Applies sorting based on SortBy parameter
  4. Applies pagination
- **Returns:** `PagedResult<ApplicationQueueItemDto>` with:
  - `ApplicationId`, `ApplicationNumber`, `ApplicantName`, `ApplicantEmail`, `RequestedAmount`, `RequestedTenure`, `Purpose`, `Status`, `CreatedAt`
  - `VelocityScore?` (from CreditAssessment, null if no AI assessment)
  - `RiskLevel?` (from CreditAssessment)
  - `AssignedReviewerName?`
- **Authorization:** Admin role required — policy `AdminPermissions.ViewApplications`

#### GetAdminApplicationFullDetailQuery

- **Input:** `ApplicationId` (Guid)
- **Action:**
  1. Fetches LoanApplication by ID with all related data:
     - Borrower (personal info, KYC fields, address)
     - Documents (KYC documents, uploaded files with verification status)
     - Latest FinancialStatement for the borrower (income, expenses, savings analysis)
     - Latest CreditAssessment for the borrower (AI risk score, all factors, recommendation)
     - ApplicationStatusHistory (timeline of status changes)
     - Existing Loans for this borrower (if any — for repeat borrower context)
  2. Maps to comprehensive DTO
- **Returns:** `ApplicationReviewDto` containing:
  - **Applicant Profile:** Name, Email, Phone, DateOfBirth, PAN, Address, EmploymentType, EmployerName, MonthlyIncome (declared)
  - **KYC Status:** Overall KYC status, individual document statuses
  - **Documents:** List of uploaded documents with type, verification status, uploaded date, verification notes
  - **Financial Analysis:** Monthly income (from bank statements), expenses, savings rate, income stability score, recurring obligations
  - **AI Credit Assessment:** VelocityScore, RiskLevel, all scoring factors (DTI, income stability, savings, etc.), recommendation, explanation text
  - **Application Details:** RequestedAmount, RequestedTenure, Purpose, InterestRate, ProcessingFee
  - **Status History:** Timeline of all status transitions with admin names and reasons
  - **Existing Loans:** Count, total outstanding, any overdue EMIs (for repeat borrowers)
- **Authorization:** Admin role required — policy `AdminPermissions.ViewApplications`
- **Performance:** This query joins multiple tables. Use split queries (`AsSplitQuery()`) to avoid cartesian explosion.

### 6.5 User Management Queries

#### GetAdminUserListQuery (Enhanced)

- **Input:** `PageNumber` (int), `PageSize` (int), `SearchText?` (string?), `KycStatus?` (KycStatus?), `HasActiveLoans?` (bool?), `RiskLevel?` (RiskLevel?), `IsActive?` (bool?)
- **Action:**
  1. Builds query on ApplicationUser / Borrower:
     - SearchText: search across Name, Email, Phone, PAN (case-insensitive LIKE)
     - KycStatus: filter by Borrower.KycStatus
     - HasActiveLoans: left join to Loan, filter where active loan count > 0 (or == 0)
     - RiskLevel: left join to CreditAssessment, filter by RiskLevel
     - IsActive: filter by LockoutEnd (null or past = active, future/max = inactive)
  2. Projects to DTO with aggregated data per user
- **Returns:** `PagedResult<AdminUserListItemDto>` with:
  - `UserId`, `Name`, `Email`, `Phone`, `KycStatus`, `IsActive`
  - `ActiveLoanCount` (int), `TotalOutstandingAmount` (decimal?)
  - `LatestRiskLevel?` (from most recent CreditAssessment)
  - `RegisteredAt` (DateTimeOffset)
  - `LastLoginAt?` (DateTimeOffset?)
- **Authorization:** Admin role required — policy `AdminPermissions.ViewUsers`

### 6.6 Analytics Queries

#### GetLogAnalyzerAggregateQuery

- **Input:** `PageNumber` (int), `PageSize` (int), `DateFrom?` (DateOnly?), `DateTo?` (DateOnly?), `SeverityFilter?` (string?)
- **Action:**
  1. Aggregates across ALL users' FinancialStatements and AnomalyAlerts:
     - Total users analysed (count of distinct users with FinancialStatements)
     - Average monthly income, expense, savings rate across all users
     - Income distribution (buckets: <₹25K, ₹25K-₹50K, ₹50K-₹1L, ₹1L-₹2.5L, >₹2.5L)
     - Top expense categories across all users
     - Fraud/anomaly flags: count of active AnomalyAlerts by severity (High, Medium, Low)
  2. Optionally filter AnomalyAlerts by date range and severity
- **Returns:** `LogAnalyzerAggregateDto` with:
  - `TotalUsersAnalyzed`, `AverageMonthlyIncome`, `AverageMonthlyExpense`, `AverageSavingsRate`
  - `IncomeDistribution` (dictionary: bucket → count)
  - `TopExpenseCategories` (list of category → average amount)
  - `AnomalyAlerts` — `PagedResult<AnomalyAlertSummaryDto>` with BorrowerName, AlertType, Severity, Description, DetectedAt
- **Authorization:** Admin role required — policy `AdminPermissions.ViewAnalytics`

#### GetAiModelPerformanceQuery (Enhanced)

- **Input:** None (or optional `DateFrom?`, `DateTo?` for historical comparison)
- **Action:**
  1. Queries CreditAssessment records to compute per-model metrics:
     - Total predictions by model version
     - Average confidence score per model
     - Prediction distribution by RiskLevel
  2. Queries LoanRecommendation records:
     - Count of recommendations, average recommended amount vs actual disbursed
  3. Queries AnomalyAlert records:
     - Count by type and severity
     - False positive rate (dismissed / total)
  4. Reads model metadata from configuration / model registry:
     - Current model version (from ONNX model file metadata)
     - Last training date
     - Feature list
- **Returns:** `AiModelPerformanceDto` with:
  - `Models` — list of `ModelMetricDto { ModelName, Version, TotalPredictions, AverageConfidence, LastUsedAt }`
  - `PredictionDistribution` — `{ VeryLow: N, Low: N, Medium: N, High: N, VeryHigh: N }`
  - `RecommendationAccuracy` — `{ TotalRecommendations, AverageRecommendedAmount, AverageDisbursedAmount }`
  - `AnomalyStats` — `{ TotalAlerts, HighSeverity, MediumSeverity, LowSeverity, DismissedCount, FalsePositiveRate }`
  - `ModelVersions` — list of `{ Name, Version, TrainedAt, FeatureCount }`
- **Authorization:** Admin role required — policy `AdminPermissions.ViewAiDashboard`

#### GetCollectionEfficiencyQuery

- **Input:** `Period` (ChartPeriod enum — Monthly/Quarterly/Yearly), `DateRange?` (optional)
- **Action:**
  1. Resolves default DateRange if not provided (last 12 months for Monthly, last 8 quarters for Quarterly, etc.)
  2. For each time bucket in the range:
     - `ExpectedAmount` = SUM(Emi.TotalAmount) WHERE Emi.DueDate IN bucket
     - `CollectedAmount` = SUM(Emi.TotalAmount) WHERE Emi.Status = Paid AND Emi.PaidAt IN bucket
     - `Efficiency` = CollectedAmount / ExpectedAmount × 100 (0 if ExpectedAmount is 0)
  3. Uses `MoneyConstants.Round()` for all monetary calculations
- **Returns:** `CollectionEfficiencyDto` with:
  - `Periods` — list of `{ Label, ExpectedAmount, CollectedAmount, Efficiency, OverdueAmount }`
  - `OverallEfficiency` (decimal — weighted average across all periods)
- **Authorization:** Admin role required — policy `AdminPermissions.ViewDashboard`

#### GetNpaReportQuery

- **Input:** `AsOfDate?` (DateOnly?, defaults to today)
- **Action:**
  1. Fetches all loans with Status ∈ {Active, Overdue, DefaultedNPA}
  2. For each loan, calculates Days Past Due (DPD) = days since earliest overdue EMI
  3. Classifies into NPA buckets:
     - **Current (0 DPD):** No overdue EMIs
     - **SMA-0 (1-30 DPD):** Special Mention Account — early warning
     - **SMA-1 (31-60 DPD):** Special Mention Account — moderate risk
     - **SMA-2 (61-90 DPD):** Special Mention Account — high risk
     - **NPA (90+ DPD):** Non-Performing Asset per RBI guidelines
  4. Aggregates count and amount per bucket
- **Returns:** `NpaReportDto` with:
  - `AsOfDate`, `TotalPortfolioAmount`, `TotalPortfolioCount`
  - `Buckets` — list of `{ Classification, DpdRange, LoanCount, OutstandingAmount, PercentageOfPortfolio }`
  - `NpaRate` (decimal — NPA bucket amount / total portfolio amount × 100)
  - `GrossNpaAmount`, `GrossNpaCount`
- **Authorization:** Admin role required — policy `AdminPermissions.ViewDashboard`

---

## 7. Application Layer — Validators

Every command must have a corresponding `AbstractValidator<TCommand>`. Validators are auto-discovered by the existing `ValidationBehavior` pipeline.

### 7.1 Reconciliation Command Validators

| Command | Property | Rule | Error Message |
|---|---|---|---|
| `RunReconciliationReportCommand` | `PeriodStart` | Must not be empty | "Period start date is required" |
| `RunReconciliationReportCommand` | `PeriodEnd` | Must not be empty | "Period end date is required" |
| `RunReconciliationReportCommand` | `PeriodEnd` | Must be >= PeriodStart | "Period end must be on or after period start" |
| `RunReconciliationReportCommand` | Date range | Must be ≤ 90 days | "Reconciliation period must not exceed 90 days" |
| `RunReconciliationReportCommand` | `PeriodEnd` | Must be ≤ today | "Period end cannot be in the future" |
| `ResolveReconciliationItemCommand` | `ItemId` | Must not be empty | "Reconciliation item ID is required" |
| `ResolveReconciliationItemCommand` | `Resolution` | Must be valid enum value | "Invalid resolution value" |
| `ResolveReconciliationItemCommand` | `Resolution` | Must not be Pending (that's the initial state) | "Resolution cannot be set to Pending" |
| `ResolveReconciliationItemCommand` | `Notes` | Required when Resolution is Ignored or Escalated | "Notes are required when ignoring or escalating a reconciliation item" |
| `ResolveReconciliationItemCommand` | `Notes` | MaxLength(1000) | "Notes must not exceed 1000 characters" |
| `ReconcilePaymentCommand` | `PaymentId` | Must not be empty | "Payment ID is required" |
| `ReconcilePaymentCommand` | `Status` | Must be valid ReconciliationStatus | "Invalid reconciliation status" |
| `ReconcilePaymentCommand` | `Notes` | MaxLength(1000) | "Notes must not exceed 1000 characters" |

### 7.2 Retry Command Validators

| Command | Property | Rule | Error Message |
|---|---|---|---|
| `RetryDisbursementCommand` | `DisbursementTransferId` | Must not be empty | "Disbursement transfer ID is required" |
| `RetryDisbursementCommand` | `Reason` | Must not be empty | "Reason for retry is required" |
| `RetryDisbursementCommand` | `Reason` | MaxLength(500) | "Reason must not exceed 500 characters" |
| `RetryNotificationCommand` | `NotificationId` | Must not be empty | "Notification ID is required" |
| `RetryNotificationCommand` | `Reason` | Must not be empty | "Reason for retry is required" |
| `RetryNotificationCommand` | `Reason` | MaxLength(500) | "Reason must not exceed 500 characters" |

### 7.3 Dashboard Command Validators

| Command | Property | Rule | Error Message |
|---|---|---|---|
| `RefreshDashboardSnapshotCommand` | `Date` | If provided, must not be in the future | "Cannot generate snapshot for a future date" |
| `UpdateAdminNotificationPreferenceCommand` | `AdminUserId` | Must not be empty | "Admin user ID is required" |
| `UpdateAdminNotificationPreferenceCommand` | `NpaThresholdPercent` | Must be in [0, 100] | "NPA threshold must be between 0 and 100 percent" |
| `UpdateAdminNotificationPreferenceCommand` | `ModelAccuracyThresholdPercent` | Must be in [0, 100] | "Model accuracy threshold must be between 0 and 100 percent" |
| `UpdateAdminNotificationPreferenceCommand` | `AlertChannel` | Must be valid enum value | "Invalid alert channel" |

### 7.4 Application Management Command Validators

| Command | Property | Rule | Error Message |
|---|---|---|---|
| `BatchReviewApplicationsCommand` | `Items` | Must not be empty | "At least one application is required" |
| `BatchReviewApplicationsCommand` | `Items` | Count ≤ 50 | "Batch size must not exceed 50 items" |
| `BatchReviewApplicationsCommand` | `Items` | All Decisions must be the same value | "All items in a batch must have the same decision" |
| `BatchReviewApplicationsCommand` | `Items` | No duplicate ApplicationIds | "Duplicate application ID found in batch" |
| `BatchReviewApplicationsCommand` | `Items[].ApplicationId` | Must not be empty | "Application ID is required for each item" |
| `BatchReviewApplicationsCommand` | `Items[].Reason` | Required when Decision == Reject | "Reason is required for reject decisions" |
| `BatchReviewApplicationsCommand` | `Items[].Reason` | MaxLength(1000) | "Reason must not exceed 1000 characters" |
| `BatchReviewApplicationsCommand` | `Items[].Notes` | MaxLength(2000) | "Notes must not exceed 2000 characters" |
| `AssignApplicationToReviewerCommand` | `ApplicationId` | Must not be empty | "Application ID is required" |
| `AssignApplicationToReviewerCommand` | `ReviewerAdminUserId` | Must not be empty | "Reviewer admin user ID is required" |

### 7.5 Export Command Validators

| Command | Property | Rule | Error Message |
|---|---|---|---|
| `ExportReconciliationReportCommand` | `ReportId` | Must not be empty | "Report ID is required" |
| `ExportReconciliationReportCommand` | `Format` | Must be valid ExportFormat | "Invalid export format. Allowed: CSV, Excel" |
| `ExportAdminAuditLogCommand` | `DateRange.Start` | Must not be empty | "Start date is required" |
| `ExportAdminAuditLogCommand` | `DateRange.End` | Must not be empty | "End date is required" |
| `ExportAdminAuditLogCommand` | `DateRange` | End >= Start | "End date must be on or after start date" |
| `ExportAdminAuditLogCommand` | `DateRange` | Range ≤ 365 days | "Export date range must not exceed 365 days" |
| `ExportAdminAuditLogCommand` | `Format` | Must be valid ExportFormat | "Invalid export format. Allowed: CSV, Excel" |

### 7.6 User Management Command Validators

| Command | Property | Rule | Error Message |
|---|---|---|---|
| `ToggleUserStatusCommand` | `UserId` | Must not be empty | "User ID is required" |
| `ToggleUserStatusCommand` | `Reason` | Must not be empty | "Reason is required for status changes" |
| `ToggleUserStatusCommand` | `Reason` | MaxLength(1000) | "Reason must not exceed 1000 characters" |

### 7.7 Custom Validation Extensions

Add to `Application/Common/Validators/AdminValidators.cs`:

```
RuleFor(x => x.DateRange).ValidDateRange()
    → End >= Start, range ≤ max days
    → Message: varies

RuleFor(x => x.ExportFormat).ValidExportFormat()
    → Must be CSV or Excel
    → Message: "Invalid export format. Allowed: CSV, Excel"

RuleForEach(x => x.Items).SetValidator(new BatchReviewItemValidator())
    → Nested validator for batch items
```

---

## 8. Application Layer — AdminAuditBehaviour Pipeline

### 8.1 Overview

The `AdminAuditBehaviour` is a MediatR `IPipelineBehavior<TRequest, TResponse>` that automatically captures immutable audit log entries for every admin command that modifies data. It is the **backbone of Phase 5's compliance story**.

### 8.2 Marker Interface

**File:** `Application/Common/Interfaces/IAuditableAdminCommand.cs`

```csharp
public interface IAuditableAdminCommand
{
    AdminAction AuditAction { get; }
    string TargetEntityType { get; }
    Guid TargetEntityId { get; }
    string? Reason { get; }
}
```

Commands that implement this interface are automatically intercepted by the `AdminAuditBehaviour`. Commands that do NOT implement this interface are passed through unmodified.

### 8.3 State Snapshot Service

**File:** `Application/Abstractions/IStateSnapshotService.cs`

```csharp
public interface IStateSnapshotService
{
    Task<string?> CaptureStateAsync(string entityType, Guid entityId, CancellationToken ct);
}
```

**Implementation:** `Infrastructure/Services/StateSnapshotService.cs`

The service uses a dictionary of entity type → snapshot strategy:

| TargetEntityType | Snapshot Strategy |
|---|---|
| `"LoanApplication"` | Serializes: Status, AssignedReviewerId |
| `"Payment"` | Serializes: ReconciliationStatus, ReconciliationNotes |
| `"DisbursementTransfer"` | Serializes: Status, RetryCount, RazorpayTransferId |
| `"Notification"` | Serializes: Status, RetryCount |
| `"ApplicationUser"` | Serializes: LockoutEnd, LockoutEnabled |
| `"ReconciliationItem"` | Serializes: Resolution, ResolvedBy |
| `"CreditAssessment"` | Serializes: VelocityScore, RiskLevel, IsOverridden |
| `"DashboardSnapshot"` | Serializes: GeneratedAt (previous value) |

Each strategy fetches the entity from the database and serializes only the relevant fields to JSON (max depth 2, max length 4000 characters). If the entity is not found, returns null.

### 8.4 Behaviour Implementation

**File:** `Application/Common/Behaviors/AdminAuditBehaviour.cs`

**Registration:** Registered ONLY in AdminApi's MediatR pipeline (NOT in the user-facing Api). The AdminApi `Program.cs` adds it after `TransactionBehavior`:

```
ValidationBehavior → IdempotencyBehavior → TransactionBehavior → AdminAuditBehaviour → PerformanceBehavior → Handler
```

**Algorithm:**

```
Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct):

  IF request does NOT implement IAuditableAdminCommand:
    RETURN await next()   // Pass through — not an auditable command

  var command = (IAuditableAdminCommand)request
  var stopwatch = Stopwatch.StartNew()
  var adminUserId = _currentUser.Id
  var adminUserName = _currentUser.UserName
  var ipAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString()
  var userAgent = _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString()
  var correlationId = _correlationIdProvider.CorrelationId   // From existing correlation middleware

  // BEFORE: Capture previous state
  var previousState = await _stateSnapshotService.CaptureStateAsync(
      command.TargetEntityType, command.TargetEntityId, ct)

  TRY:
    var result = await next()   // Execute the actual handler

    // AFTER: Capture new state
    var newState = await _stateSnapshotService.CaptureStateAsync(
        command.TargetEntityType, command.TargetEntityId, ct)

    stopwatch.Stop()

    // Create SUCCESS audit entry
    var auditLog = AdminAuditLog.Create(
        adminUserId, adminUserName, command.AuditAction,
        command.TargetEntityType, command.TargetEntityId,
        previousState, newState, command.Reason, notes: null,
        ipAddress, userAgent, correlationId)
    auditLog.DurationMs = stopwatch.ElapsedMilliseconds

    await _unitOfWork.AdminAuditLogs.AddAsync(auditLog, ct)
    await _unitOfWork.SaveChangesAsync(ct)

    RETURN result

  CATCH Exception ex:
    stopwatch.Stop()

    // Create FAILURE audit entry
    var auditLog = AdminAuditLog.CreateFailure(
        adminUserId, adminUserName, command.AuditAction,
        command.TargetEntityType, command.TargetEntityId,
        ex.Message, ipAddress, userAgent, correlationId)
    auditLog.DurationMs = stopwatch.ElapsedMilliseconds

    // Save failure audit in a SEPARATE context to avoid transaction rollback
    using var scope = _scopeFactory.CreateScope()
    var separateUow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
    await separateUow.AdminAuditLogs.AddAsync(auditLog, ct)
    await separateUow.SaveChangesAsync(ct)

    THROW   // Re-throw the original exception
```

### 8.5 Key Design Decisions

| Decision | Rationale |
|---|---|
| **Does NOT wrap in its own transaction** | Uses the handler's transaction (via `TransactionBehavior`). The success audit entry is saved within the same transaction as the handler's changes. This ensures atomicity: if the handler fails, the success audit is also rolled back. |
| **Failure audit uses SEPARATE DbContext scope** | If the handler throws (and `TransactionBehavior` rolls back), the failure audit entry must still be saved. A new scope with a fresh `IUnitOfWork` ensures the failure log is persisted even when the main transaction is rolled back. |
| **Previous state captured BEFORE handler** | Ensures we capture the entity state before any modifications. The handler may modify the entity in-place (tracked by EF Core), so we need the snapshot before `next()` is called. |
| **New state captured AFTER handler** | Captures the entity state after the handler has made its changes and before the audit entry is saved. |
| **Registered only in AdminApi** | User-facing Api commands do not need admin audit logging. This keeps the user-facing pipeline lean and avoids unnecessary state captures. |

### 8.6 Batch Operation Handling

For `BatchReviewApplicationsCommand`, the command itself implements `IAuditableAdminCommand` with the CorrelationId. However, the handler creates INDIVIDUAL audit entries per item (not relying on the behaviour). The behaviour still captures a summary entry for the batch command itself.

Pattern for batch commands:
- The behaviour creates ONE audit entry for the batch command (TargetEntityId = Guid.Empty for batch, Notes = "Batch of {count} items")
- The handler creates INDIVIDUAL audit entries per item, all sharing the same CorrelationId

### 8.7 Commands Implementing IAuditableAdminCommand

| Command | AuditAction | TargetEntityType |
|---|---|---|
| `RunReconciliationReportCommand` | ReconciliationReportGenerated | "ReconciliationReport" |
| `ResolveReconciliationItemCommand` | ReconciliationItemResolved | "ReconciliationItem" |
| `ReconcilePaymentCommand` | PaymentReconciled | "Payment" |
| `RetryDisbursementCommand` | DisbursementRetried | "DisbursementTransfer" |
| `RetryNotificationCommand` | NotificationRetried | "Notification" |
| `RefreshDashboardSnapshotCommand` | DashboardSnapshotRefreshed | "DashboardSnapshot" |
| `BatchReviewApplicationsCommand` | ApplicationBatchApproved / Rejected | "LoanApplication" |
| `AssignApplicationToReviewerCommand` | ApplicationAssignedToReviewer | "LoanApplication" |
| `ToggleUserStatusCommand` | UserDisabled / UserEnabled | "ApplicationUser" |

---

## 9. Infrastructure — Repository Interfaces & Implementations

### 9.1 New Repository Interfaces

Add to `Application/Abstractions/Repositories/Admin/`:

#### IAdminAuditLogRepository

```csharp
public interface IAdminAuditLogRepository
{
    Task AddAsync(AdminAuditLog auditLog, CancellationToken ct = default);

    Task<(IEnumerable<AdminAuditLog> Items, int TotalCount)> GetPagedAsync(
        Guid? adminUserId,
        AdminAction? action,
        string? targetEntityType,
        DateTimeOffset? dateFrom,
        DateTimeOffset? dateTo,
        Guid? correlationId,
        bool? isSuccess,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminAuditLog>> GetByCorrelationIdAsync(
        Guid correlationId,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminAuditLog>> GetByDateRangeAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        Guid? adminUserId,
        AdminAction? action,
        string? targetEntityType,
        CancellationToken ct = default);

    // NO Update method — audit logs are immutable
    // NO Delete method — audit logs are never deleted (only archived)
}
```

**Implementation Notes:**
- `AddAsync` only — NO Update, NO Delete
- `GetPagedAsync` uses `AsNoTracking()` and builds dynamic filter expressions
- `GetByDateRangeAsync` used by ExportAdminAuditLogCommand (fetches all matching records without pagination)
- No `GetByIdAsync` — audit log entries are queried by filters, not individual IDs

#### IReconciliationReportRepository

```csharp
public interface IReconciliationReportRepository
{
    Task<ReconciliationReport?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<ReconciliationReport?> GetByIdWithItemsAsync(
        Guid id, int itemPage, int itemPageSize, CancellationToken ct = default);

    Task<(IEnumerable<ReconciliationReport> Items, int TotalCount)> GetPagedAsync(
        ReconciliationReportStatus? status,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ReconciliationReport?> GetLatestByStatusAsync(
        ReconciliationReportStatus status,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReconciliationReport>> GetByDateRangeAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default);

    Task AddAsync(ReconciliationReport report, CancellationToken ct = default);
    Task UpdateAsync(ReconciliationReport report, byte[] rowVersion, CancellationToken ct = default);
}
```

#### IReconciliationItemRepository

```csharp
public interface IReconciliationItemRepository
{
    Task<ReconciliationItem?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<(IEnumerable<ReconciliationItem> Items, int TotalCount)> GetByReportIdAsync(
        Guid reportId,
        ReconciliationMatchStatus? matchStatus,
        ReconciliationResolution? resolution,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReconciliationItem>> GetUnresolvedAsync(
        Guid? reportId, CancellationToken ct = default);

    Task<ReconciliationItem?> GetByPaymentIdAsync(
        Guid paymentId, CancellationToken ct = default);

    Task AddAsync(ReconciliationItem item, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<ReconciliationItem> items, CancellationToken ct = default);
    Task UpdateAsync(ReconciliationItem item, byte[] rowVersion, CancellationToken ct = default);
}
```

#### IDashboardSnapshotRepository

```csharp
public interface IDashboardSnapshotRepository
{
    Task<DashboardSnapshot?> GetLatestAsync(CancellationToken ct = default);

    Task<DashboardSnapshot?> GetByDateAsync(
        DateOnly date, CancellationToken ct = default);

    Task UpsertAsync(DashboardSnapshot snapshot, CancellationToken ct = default);
}
```

**Implementation Notes:**
- `GetLatestAsync` orders by SnapshotDate DESC, takes first. Uses `AsNoTracking()`.
- `UpsertAsync` checks if snapshot exists for the date. If exists, updates. If not, inserts. Uses optimistic concurrency via RowVersion.

#### IAdminNotificationPreferenceRepository

```csharp
public interface IAdminNotificationPreferenceRepository
{
    Task<AdminNotificationPreference?> GetByAdminUserIdAsync(
        Guid adminUserId, CancellationToken ct = default);

    Task UpsertAsync(AdminNotificationPreference preference, CancellationToken ct = default);
}
```

### 9.2 Update IUnitOfWork

Add new repository properties to the existing `IUnitOfWork` interface:

```csharp
// Phase 5: Admin
IAdminAuditLogRepository AdminAuditLogs { get; }
IReconciliationReportRepository ReconciliationReports { get; }
IReconciliationItemRepository ReconciliationItems { get; }
IDashboardSnapshotRepository DashboardSnapshots { get; }
IAdminNotificationPreferenceRepository AdminNotificationPreferences { get; }
```

### 9.3 Update UnitOfWork Implementation

Add lazy-initialised fields in `UnitOfWork.cs` following the existing pattern:

```csharp
private IAdminAuditLogRepository? _adminAuditLogRepository;
public IAdminAuditLogRepository AdminAuditLogs
    => _adminAuditLogRepository ??= new AdminAuditLogRepository(_context);

private IReconciliationReportRepository? _reconciliationReportRepository;
public IReconciliationReportRepository ReconciliationReports
    => _reconciliationReportRepository ??= new ReconciliationReportRepository(_context);

private IReconciliationItemRepository? _reconciliationItemRepository;
public IReconciliationItemRepository ReconciliationItems
    => _reconciliationItemRepository ??= new ReconciliationItemRepository(_context);

private IDashboardSnapshotRepository? _dashboardSnapshotRepository;
public IDashboardSnapshotRepository DashboardSnapshots
    => _dashboardSnapshotRepository ??= new DashboardSnapshotRepository(_context);

private IAdminNotificationPreferenceRepository? _adminNotificationPreferenceRepository;
public IAdminNotificationPreferenceRepository AdminNotificationPreferences
    => _adminNotificationPreferenceRepository ??= new AdminNotificationPreferenceRepository(_context);
```

### 9.4 Repository Implementation Notes

All new repositories follow the `BaseRepository<TEntity>` pattern:

- **Read queries:** Use `AsNoTracking()` for all SELECT operations
- **Concurrency:** Use `SetOriginalRowVersion()` for updates (from `BaseRepository`) — except `AdminAuditLogRepository` which has no updates
- **Pagination:** Return `(IEnumerable<T> Items, int TotalCount)` tuples
- **Special queries:**
  - `AdminAuditLogRepository` — NO `GetByIdAsync`, NO `UpdateAsync`, NO `DeleteAsync`. The repository interface intentionally omits these to enforce immutability at the API level.
  - `ReconciliationItemRepository.AddRangeAsync()` — bulk insert for reconciliation items (can be 1000+ per report). Use `_context.AddRangeAsync()`.
  - `DashboardSnapshotRepository.UpsertAsync()` — checks existence by SnapshotDate, then add or update. Must handle concurrency.
  - `DashboardSnapshotRepository.GetLatestAsync()` — orders by SnapshotDate DESC, returns first. Filtered by `GeneratedAt > DateTimeOffset.MinValue` to exclude empty snapshots.

---

## 10. Infrastructure — EF Core Configuration & Migrations

### 10.1 Entity Configurations

Create `IEntityTypeConfiguration<T>` for each new entity in `Infrastructure/Persistence/Configurations/Admin/`:

#### AdminAuditLogConfiguration (`Configurations/Admin/AdminAuditLogConfiguration.cs`)

| Rule | Detail |
|---|---|
| Table name | `"AdminAuditLogs"` |
| Base class | `AuditLogEntity` — **NO soft-delete filter**, **NO audit interceptor** |
| Index | `IX_AdminAuditLog_AdminUserId_CreatedAtUtc` on `(AdminUserId, CreatedAtUtc)` — for filtering by admin + date |
| Index | `IX_AdminAuditLog_Action` on `Action` — for filtering by action type |
| Index | `IX_AdminAuditLog_TargetEntityType_TargetEntityId` on `(TargetEntityType, TargetEntityId)` — for finding all actions on a specific entity |
| Index | `IX_AdminAuditLog_CorrelationId` on `CorrelationId` — for batch operation lookup |
| Index | `IX_AdminAuditLog_CreatedAtUtc` on `CreatedAtUtc` — for date range queries and archiving |
| No RowVersion | Append-only — no concurrency control needed |
| No FK constraints | AdminUserId and TargetEntityId are stored as plain Guids, no FK relationships |
| Enum conversion | `Action` → stored as int |
| String lengths | `AdminUserName` max 200, `TargetEntityType` max 100, `Reason` max 1000, `Notes` max 2000, `IpAddress` max 45, `UserAgent` max 500, `ErrorMessage` max 2000, `PreviousState` max 4000, `NewState` max 4000 |

**Critical:** The global soft-delete query filter (`HasQueryFilter(e => !e.IsDeleted)`) must NOT be applied to this entity. Use the same exclusion pattern as `PaymentStatusHistory` and `ApplicationStatusHistory` from Phase 2/3.

#### ReconciliationReportConfiguration (`Configurations/Admin/ReconciliationReportConfiguration.cs`)

| Rule | Detail |
|---|---|
| Table name | `"ReconciliationReports"` |
| Index | `IX_ReconciliationReport_PeriodStart_PeriodEnd` on `(PeriodStart, PeriodEnd)` — for date range search |
| Index | `IX_ReconciliationReport_Status` on `Status` — for filtering by status |
| Index | `IX_ReconciliationReport_GeneratedBy` on `GeneratedBy` — for filtering by admin |
| FK | None — `GeneratedBy` is stored as plain Guid (admin user may be deleted) |
| Precision | All `decimal` columns → `decimal(18,2)` |
| Enum conversion | `Status` → stored as int |
| Navigation | `Items` → `ICollection<ReconciliationItem>` with cascade delete |
| String lengths | `ErrorMessage` max 2000, `RazorpaySettlementIds` max 4000 |

#### ReconciliationItemConfiguration (`Configurations/Admin/ReconciliationItemConfiguration.cs`)

| Rule | Detail |
|---|---|
| Table name | `"ReconciliationItems"` |
| FK | `ReportId` → `ReconciliationReport.Id` (**Cascade** — deleting a report deletes its items) |
| FK | `PaymentId` → `Payment.Id` (Restrict, **nullable**) — null for UnmatchedInRazorpay items |
| Filtered index | `IX_ReconciliationItem_PaymentId` on `PaymentId` WHERE `PaymentId IS NOT NULL` |
| Index | `IX_ReconciliationItem_ReportId_MatchStatus` on `(ReportId, MatchStatus)` — for filtering items by status within a report |
| Index | `IX_ReconciliationItem_Resolution` on `(ReportId, Resolution)` — for finding unresolved items |
| Precision | `ExpectedAmount`, `ActualAmount`, `Difference` → `decimal(18,2)` |
| Precision | `RazorpayFee`, `RazorpayTax` → `decimal(18,4)` |
| Enum conversion | `MatchStatus`, `Resolution` → stored as int |
| String lengths | `RazorpayPaymentId` max 50, `RazorpaySettlementId` max 50, `PaymentNumber` max 30, `LoanNumber` max 30, `BorrowerName` max 200, `ResolutionNotes` max 1000 |

#### DashboardSnapshotConfiguration (`Configurations/Admin/DashboardSnapshotConfiguration.cs`)

| Rule | Detail |
|---|---|
| Table name | `"DashboardSnapshots"` |
| Unique index | `IX_DashboardSnapshot_SnapshotDate` on `SnapshotDate` — one snapshot per date |
| Precision | All monetary `decimal` columns → `decimal(18,2)` |
| Precision | `DefaultRate`, `CollectionEfficiency` → `decimal(5,2)` |
| JSON columns | `ApplicationsPipeline`, `PortfolioBreakdown` → `nvarchar(2000)` |
| No FK | Standalone entity — no foreign key relationships |

#### AdminNotificationPreferenceConfiguration (`Configurations/Admin/AdminNotificationPreferenceConfiguration.cs`)

| Rule | Detail |
|---|---|
| Table name | `"AdminNotificationPreferences"` |
| Unique index | `IX_AdminNotificationPreference_AdminUserId` on `AdminUserId` — one preference per admin |
| Precision | `NpaThresholdPercent`, `ModelAccuracyThresholdPercent` → `decimal(5,2)` |
| Enum conversion | `AlertChannel` → stored as int |
| No FK | `AdminUserId` stored as plain Guid (no FK to ApplicationUser — preference survives user deletion) |

### 10.2 Enhanced Entity Configurations

#### Payment — Add Reconciliation Fields

Update existing `PaymentConfiguration`:

| Rule | Detail |
|---|---|
| New FK | `ReconciliationReportId` → `ReconciliationReport.Id` (SetNull, **nullable**) — if report is deleted, payment keeps its reconciliation status |
| New filtered index | `IX_Payment_ReconciliationReportId` on `ReconciliationReportId` WHERE `ReconciliationReportId IS NOT NULL` |

#### DisbursementTransfer — Add Retry Fields

Update existing `DisbursementTransferConfiguration`:

| Rule | Detail |
|---|---|
| New columns | `RetryCount` (int, default 0), `MaxRetries` (int, default 3), `LastRetryAt` (DateTimeOffset?), `LastRetryBy` (Guid?), `RetryReason` (nvarchar 500) |
| No new indexes | Retry fields are not queried directly — accessed via individual transfer lookup |

#### Notification — Add Retry Fields

Update existing `NotificationConfiguration`:

| Rule | Detail |
|---|---|
| New columns | `RetryInitiatedBy` (Guid?), `RetryReason` (nvarchar 500) |

### 10.3 DbContext Updates

Add to `ApplicationDbContext`:

```csharp
// Phase 5: Admin
public DbSet<AdminAuditLog> AdminAuditLogs { get; set; } = null!;
public DbSet<ReconciliationReport> ReconciliationReports { get; set; } = null!;
public DbSet<ReconciliationItem> ReconciliationItems { get; set; } = null!;
public DbSet<DashboardSnapshot> DashboardSnapshots { get; set; } = null!;
public DbSet<AdminNotificationPreference> AdminNotificationPreferences { get; set; } = null!;
```

### 10.4 Migrations

Create these migrations in the following order:

1. **`AddAdminAuditLogTable`** — AdminAuditLog table with all indexes. No soft-delete filter. No FK constraints.
2. **`AddReconciliationEntities`** — ReconciliationReport + ReconciliationItem tables with FKs, indexes, cascade delete.
3. **`AddDashboardSnapshotTable`** — DashboardSnapshot table with unique date index.
4. **`AddAdminNotificationPreferenceTable`** — AdminNotificationPreference table with unique AdminUserId index.
5. **`AddPaymentReconciliationFields`** — Add ReconciliationReportId, ReconciledAt, ReconciledBy columns to Payment table. Add filtered index.
6. **`AddDisbursementRetryFields`** — Add RetryCount, MaxRetries, LastRetryAt, LastRetryBy, RetryReason columns to DisbursementTransfer table.
7. **`AddNotificationRetryFields`** — Add RetryInitiatedBy, RetryReason columns to Notification table.
8. **`AddApplicationAssignedReviewerField`** — Add AssignedReviewerId column to LoanApplication table (if not already present). Add filtered index.

### 10.5 Soft-Delete Exceptions

`AdminAuditLog` extends `AuditLogEntity` (following the same pattern as Phase 2's `ApplicationStatusHistory` and Phase 3's `PaymentStatusHistory`). This means:
- No `IsDeleted` column
- No global query filter for soft-delete
- No `IAuditableEntityInterceptor` — it IS the audit
- Append-only: no UPDATE or DELETE operations

### 10.6 Audit Interceptor Exclusion

The existing `IAuditableEntityInterceptor` (which sets `CreatedAtUtc`, `ModifiedAtUtc`, `CreatedBy`, `ModifiedBy` on tracked entities) must be configured to SKIP `AdminAuditLog` entities. The `AuditLogEntity` base class already sets `CreatedAtUtc` in its constructor. Modifying `CreatedAtUtc` after creation would violate immutability.

---

## 11. Infrastructure — Reconciliation Engine

### 11.1 Service Interface

**File:** `Application/Abstractions/IReconciliationEngine.cs`

```csharp
public interface IReconciliationEngine
{
    Task<ReconciliationResult> RunAsync(
        DateOnly periodStart,
        DateOnly periodEnd,
        Guid generatedBy,
        CancellationToken ct = default);
}

public record ReconciliationResult(
    Guid ReportId,
    int MatchedCount,
    int UnmatchedInRazorpayCount,
    int MissingInRazorpayCount,
    int AmountMismatchCount,
    decimal TotalRazorpayAmount,
    decimal TotalDbAmount);
```

### 11.2 Razorpay Settlement Service

**File:** `Application/Abstractions/IRazorpaySettlementService.cs`

```csharp
public interface IRazorpaySettlementService
{
    Task<IReadOnlyList<RazorpaySettlementEntry>> GetSettlementsAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<IReadOnlyList<RazorpaySettlementEntry>> ImportFromCsvAsync(
        Stream csvStream, CancellationToken ct = default);
}

public record RazorpaySettlementEntry(
    string PaymentId,
    string SettlementId,
    decimal Amount,
    decimal Fee,
    decimal Tax,
    DateTimeOffset CapturedAt,
    string? Method,
    string? OrderId);
```

**Implementation:** `Infrastructure/Services/RazorpaySettlementService.cs`

- **API mode:** Calls Razorpay Settlements API (`GET /v1/settlements?from={unix}&to={unix}&count=100`) with pagination. Razorpay returns settlements in pages of 100. Fetches all pages.
- **CSV import mode:** Parses Razorpay settlement CSV export (downloaded from Razorpay Dashboard). Columns: `payment_id`, `settlement_id`, `amount`, `fee`, `tax`, `captured_at`, `method`, `order_id`.
- **Both modes return the same `RazorpaySettlementEntry` records.**
- **Error handling:** If Razorpay API returns 4xx/5xx, throw `RazorpayApiException` with details. Retry is handled by the Polly policies configured on the HTTP client.

### 11.3 Three-Pass Matching Algorithm

**File:** `Infrastructure/Services/ReconciliationEngine.cs`

The engine implements the 3-pass algorithm defined in [01-OVERVIEW_AND_DOMAIN.md §8.2](01-OVERVIEW_AND_DOMAIN.md#82-reconciliation-rules):

```
ALGORITHM: ReconciliationEngine.RunAsync(periodStart, periodEnd, generatedBy)

  // SETUP
  report = ReconciliationReport.Create(periodStart, periodEnd, generatedBy)
  report.MarkInProgress()
  save report

  // FETCH DATA
  settlements = await _settlementService.GetSettlementsAsync(periodStart, periodEnd)
  
  // Convert period to UTC for DB query (IST 00:00 = UTC 18:30 previous day)
  utcStart = ConvertIstToUtc(periodStart, TimeOnly.MinValue)
  utcEnd = ConvertIstToUtc(periodEnd, TimeOnly.MaxValue)
  
  dbPayments = await _paymentRepository.GetCapturedInRangeAsync(utcStart, utcEnd)

  // BUILD LOOKUP DICTIONARIES
  razorpayDict = settlements.ToDictionary(s => s.PaymentId)
  dbDict = dbPayments
      .Where(p => p.RazorpayPaymentId != null)
      .ToDictionary(p => p.RazorpayPaymentId!)

  matchedRazorpayIds = new HashSet<string>()
  items = new List<ReconciliationItem>()
  tolerance = _options.AmountToleranceInRupees   // default ₹1.00

  // PASS 1: Match Razorpay → DB
  foreach settlement in settlements:
    if dbDict.TryGetValue(settlement.PaymentId, out var payment):
      // Found in both — check amount
      expectedAmount = MoneyConstants.Round(payment.Amount)
      actualAmount = MoneyConstants.Round(settlement.Amount + settlement.Fee + settlement.Tax)
      difference = MoneyConstants.Round(expectedAmount - actualAmount)
      
      item = ReconciliationItem.CreateMatched(
          report.Id, payment.Id, settlement.PaymentId, settlement.SettlementId,
          expectedAmount, actualAmount,
          settlement.Fee, settlement.Tax,
          payment.PaymentNumber, payment.Loan.LoanNumber, payment.Borrower.FullName)
      
      items.Add(item)
      matchedRazorpayIds.Add(settlement.PaymentId)
    else:
      // In Razorpay but NOT in DB — ghost payment
      item = ReconciliationItem.CreateUnmatchedInRazorpay(
          report.Id, settlement.PaymentId, settlement.SettlementId,
          settlement.Amount, settlement.Fee, settlement.Tax)
      items.Add(item)

  // PASS 2: Detect DB payments missing from Razorpay
  foreach payment in dbPayments:
    if payment.RazorpayPaymentId != null && !matchedRazorpayIds.Contains(payment.RazorpayPaymentId):
      item = ReconciliationItem.CreateMissingInRazorpay(
          report.Id, payment.Id, payment.Amount,
          payment.PaymentNumber, payment.Loan.LoanNumber, payment.Borrower.FullName)
      items.Add(item)
    elif payment.RazorpayPaymentId == null:
      // DB payment without RazorpayPaymentId — should not exist for Captured payments
      // Log warning and create MissingInRazorpay item
      item = ReconciliationItem.CreateMissingInRazorpay(
          report.Id, payment.Id, payment.Amount,
          payment.PaymentNumber, payment.Loan.LoanNumber, payment.Borrower.FullName)
      items.Add(item)

  // PASS 3: Save all items and compute summary
  await _reconciliationItemRepo.AddRangeAsync(items)
  
  stats = new ReconciliationStats(
      TotalRazorpayPayments: settlements.Count,
      TotalRazorpayAmount: MoneyConstants.Round(settlements.Sum(s => s.Amount)),
      TotalDbPayments: dbPayments.Count,
      TotalDbAmount: MoneyConstants.Round(dbPayments.Sum(p => p.Amount)),
      MatchedCount: items.Count(i => i.MatchStatus == Matched),
      MatchedAmount: MoneyConstants.Round(items.Where(i => i.MatchStatus == Matched).Sum(i => i.ExpectedAmount)),
      UnmatchedInRazorpayCount: items.Count(i => i.MatchStatus == UnmatchedInRazorpay),
      UnmatchedInRazorpayAmount: ...,
      MissingInRazorpayCount: items.Count(i => i.MatchStatus == MissingInRazorpay),
      MissingInRazorpayAmount: ...,
      AmountMismatchCount: items.Count(i => i.MatchStatus == AmountMismatch))

  report.Complete(stats)
  
  // Update Payment.ReconciliationStatus for matched items
  foreach matchedItem in items.Where(i => i.MatchStatus == Matched && i.PaymentId.HasValue):
    var payment = await _paymentRepo.GetByIdAsync(matchedItem.PaymentId.Value)
    payment.SetReconciliation(Matched, report.Id, generatedBy, null)

  save all via UoW transaction
  
  return ReconciliationResult(report.Id, ...)
```

### 11.4 Amount Tolerance Configuration

**File:** `Infrastructure/Options/ReconciliationOptions.cs`

```csharp
public class ReconciliationOptions
{
    public const string SectionName = "Reconciliation";
    public decimal AmountToleranceInRupees { get; set; } = 1.00m;
    public int MaxPeriodDays { get; set; } = 90;
    public string ScheduledTimeIst { get; set; } = "02:00";
}
```

**Configuration:**
```json
{
  "Reconciliation": {
    "AmountToleranceInRupees": 1.00,
    "MaxPeriodDays": 90,
    "ScheduledTimeIst": "02:00"
  }
}
```

**Why ₹1.00 tolerance:** Razorpay fees are calculated per transaction and may have rounding differences when converted between paise and rupees. A ₹1.00 tolerance accounts for these rounding differences without masking genuine discrepancies.

### 11.5 Razorpay Fee Handling

Razorpay deducts processing fees and GST from each payment before settlement:

```
Settlement Amount = Payment Amount - Fee - Tax (GST on fee)
```

The matching algorithm accounts for this by comparing:
```
DB Payment Amount ≈ Settlement Amount + Fee + Tax
```

This is why the `ReconciliationItem` stores `RazorpayFee` and `RazorpayTax` — they are needed to reconstruct the original payment amount from the settlement amount.

### 11.6 Daily Scheduled Reconciliation

The `ReconciliationJob` (see §13.2) runs daily at 2:00 AM IST and automatically invokes the reconciliation engine for yesterday's payments. This ensures that by the time the finance team arrives in the morning, reconciliation is complete.

---

## 12. Infrastructure — Dashboard Aggregation Service

### 12.1 Service Interface

**File:** `Application/Abstractions/IDashboardAggregationService.cs`

```csharp
public interface IDashboardAggregationService
{
    Task<DashboardMetrics> ComputeAllMetricsAsync(
        DateOnly asOfDate, CancellationToken ct = default);

    Task<IReadOnlyList<ChartDataPoint>> GetApplicationFunnelAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    Task<IReadOnlyList<ChartDataPoint>> GetMonthlyDisbursementAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    Task<IReadOnlyList<ChartDataPoint>> GetPortfolioQualityAsync(
        CancellationToken ct = default);

    Task<IReadOnlyList<ChartDataPoint>> GetCollectionEfficiencyAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    Task<IReadOnlyList<ChartDataPoint>> GetRevenueBreakdownAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    Task<IReadOnlyList<ChartDataPoint>> GetNpaTrendAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);
}

public record DashboardMetrics(
    int TotalRegisteredUsers,
    int TotalKycVerifiedUsers,
    string ApplicationsPipelineJson,
    int ActiveLoansCount,
    decimal TotalDisbursedAmount,
    decimal MonthlyDisbursedAmount,
    decimal EmiExpectedThisMonth,
    decimal EmiCollectedThisMonth,
    decimal EmiOverdueAmount,
    decimal DefaultRate,
    decimal RevenueThisMonth,
    decimal RevenueThisQuarter,
    decimal RevenueThisYear,
    string PortfolioBreakdownJson,
    decimal CollectionEfficiency,
    int AiPredictionsToday,
    int HighRiskApplicationsCount);
```

### 12.2 Implementation Using Raw SQL

**File:** `Infrastructure/Services/DashboardAggregationService.cs`

The implementation uses raw SQL (via `FromSqlRaw` or Dapper) for complex aggregation queries that would be inefficient or unreadable in EF Core LINQ.

**Why raw SQL:**
- `GROUP BY` with `CASE WHEN` for pivot-style aggregations
- Window functions for trends
- Complex date arithmetic for India Financial Year
- Performance: raw SQL aggregation runs 5-10x faster than equivalent LINQ with in-memory grouping

### 12.3 Specific SQL Query Patterns

#### Total Users and KYC Metrics

```sql
SELECT 
    COUNT(*) AS TotalRegisteredUsers,
    SUM(CASE WHEN b.KycStatus = 3 /* Verified */ THEN 1 ELSE 0 END) AS TotalKycVerifiedUsers
FROM AspNetUsers u
LEFT JOIN Borrowers b ON b.UserId = u.Id
WHERE u.IsDeleted = 0
```

#### Applications Pipeline

```sql
SELECT 
    SUM(CASE WHEN Status = 0 /* Submitted */ THEN 1 ELSE 0 END) AS Submitted,
    SUM(CASE WHEN Status = 1 /* UnderReview */ THEN 1 ELSE 0 END) AS UnderReview,
    SUM(CASE WHEN Status = 2 /* Approved */ THEN 1 ELSE 0 END) AS Approved,
    SUM(CASE WHEN Status = 3 /* Rejected */ THEN 1 ELSE 0 END) AS Rejected,
    SUM(CASE WHEN Status = 5 /* Disbursed */ THEN 1 ELSE 0 END) AS Disbursed
FROM LoanApplications
WHERE IsDeleted = 0
```

#### Active Loans and Portfolio Breakdown

```sql
SELECT 
    SUM(CASE WHEN Status IN (3 /* Active */, 4 /* Overdue */) THEN 1 ELSE 0 END) AS ActiveLoansCount,
    SUM(CASE WHEN Status = 3 THEN 1 ELSE 0 END) AS ActiveCount,
    SUM(CASE WHEN Status = 3 THEN OutstandingPrincipal ELSE 0 END) AS ActiveAmount,
    SUM(CASE WHEN Status = 4 THEN 1 ELSE 0 END) AS OverdueCount,
    SUM(CASE WHEN Status = 4 THEN OutstandingPrincipal ELSE 0 END) AS OverdueAmount,
    SUM(CASE WHEN Status = 6 /* DefaultedNPA */ THEN 1 ELSE 0 END) AS NpaCount,
    SUM(CASE WHEN Status = 6 THEN OutstandingPrincipal ELSE 0 END) AS NpaAmount,
    SUM(CASE WHEN Status = 5 /* Closed */ THEN 1 ELSE 0 END) AS ClosedCount
FROM Loans
WHERE IsDeleted = 0
```

#### EMI Collection Metrics (This Month)

```sql
DECLARE @MonthStart DATE = DATEFROMPARTS(YEAR(GETUTCDATE()), MONTH(GETUTCDATE()), 1)
DECLARE @MonthEnd DATE = EOMONTH(GETUTCDATE())

SELECT
    SUM(TotalAmount) AS EmiExpectedThisMonth,
    SUM(CASE WHEN Status = 2 /* Paid */ THEN TotalAmount ELSE 0 END) AS EmiCollectedThisMonth,
    SUM(CASE WHEN Status IN (3 /* Overdue */, 4 /* PartiallyPaid */) THEN TotalAmount ELSE 0 END) AS EmiOverdueAmount
FROM Emis
WHERE DueDate BETWEEN @MonthStart AND @MonthEnd
  AND IsDeleted = 0
```

#### Default Rate (NPA %)

```sql
SELECT 
    CASE 
        WHEN COUNT(*) = 0 THEN 0
        ELSE ROUND(
            CAST(SUM(CASE WHEN Status = 6 /* DefaultedNPA */ THEN 1 ELSE 0 END) AS DECIMAL(18,2)) 
            / CAST(COUNT(*) AS DECIMAL(18,2)) * 100, 2)
    END AS DefaultRate
FROM Loans
WHERE Status IN (3 /* Active */, 4 /* Overdue */, 6 /* DefaultedNPA */)
  AND IsDeleted = 0
```

#### Revenue (Interest Collected) — India Financial Year

```sql
-- India FY: April 1 - March 31
-- If current month >= April, FY start = April 1 of current year
-- If current month < April, FY start = April 1 of previous year
DECLARE @Now DATE = GETUTCDATE()
DECLARE @FYStart DATE = CASE 
    WHEN MONTH(@Now) >= 4 THEN DATEFROMPARTS(YEAR(@Now), 4, 1)
    ELSE DATEFROMPARTS(YEAR(@Now) - 1, 4, 1)
END
DECLARE @MonthStart DATE = DATEFROMPARTS(YEAR(@Now), MONTH(@Now), 1)
DECLARE @QuarterStart DATE = DATEADD(QUARTER, DATEDIFF(QUARTER, 0, @Now), 0)

SELECT
    SUM(CASE WHEN PaidAt >= @MonthStart THEN InterestComponent ELSE 0 END) AS RevenueThisMonth,
    SUM(CASE WHEN PaidAt >= @QuarterStart THEN InterestComponent ELSE 0 END) AS RevenueThisQuarter,
    SUM(CASE WHEN PaidAt >= @FYStart THEN InterestComponent ELSE 0 END) AS RevenueThisYear
FROM Emis
WHERE Status = 2 /* Paid */
  AND PaidAt IS NOT NULL
  AND IsDeleted = 0
```

#### Monthly Disbursement Chart

```sql
SELECT 
    FORMAT(DisbursedAt, 'MMM yyyy') AS Label,
    SUM(DisbursedAmount) AS Value,
    COUNT(*) AS SecondaryValue
FROM Loans
WHERE DisbursedAt IS NOT NULL
  AND DisbursedAt >= @StartDate
  AND DisbursedAt < @EndDate
  AND IsDeleted = 0
GROUP BY FORMAT(DisbursedAt, 'MMM yyyy'), YEAR(DisbursedAt), MONTH(DisbursedAt)
ORDER BY YEAR(DisbursedAt), MONTH(DisbursedAt)
```

#### Collection Efficiency Trend

```sql
SELECT 
    FORMAT(DueDate, 'MMM yyyy') AS Label,
    SUM(TotalAmount) AS ExpectedAmount,
    SUM(CASE WHEN Status = 2 /* Paid */ THEN TotalAmount ELSE 0 END) AS CollectedAmount,
    CASE 
        WHEN SUM(TotalAmount) = 0 THEN 0
        ELSE ROUND(
            CAST(SUM(CASE WHEN Status = 2 THEN TotalAmount ELSE 0 END) AS DECIMAL(18,2))
            / CAST(SUM(TotalAmount) AS DECIMAL(18,2)) * 100, 2)
    END AS Efficiency
FROM Emis
WHERE DueDate >= @StartDate AND DueDate < @EndDate
  AND IsDeleted = 0
GROUP BY FORMAT(DueDate, 'MMM yyyy'), YEAR(DueDate), MONTH(DueDate)
ORDER BY YEAR(DueDate), MONTH(DueDate)
```

### 12.4 India Financial Year Handling

The `DashboardAggregationService` uses a helper method for India FY calculations:

```
GetIndiaFinancialYear(DateOnly date) → (DateOnly FYStart, DateOnly FYEnd)
  If date.Month >= 4:
    FYStart = new DateOnly(date.Year, 4, 1)
    FYEnd = new DateOnly(date.Year + 1, 3, 31)
  Else:
    FYStart = new DateOnly(date.Year - 1, 4, 1)
    FYEnd = new DateOnly(date.Year, 3, 31)
```

All "This Year" labels in dashboards display as "FY 2025-26" format. Quarter labels: Q1 = Apr-Jun, Q2 = Jul-Sep, Q3 = Oct-Dec, Q4 = Jan-Mar.

### 12.5 DI Registration

```csharp
services.AddScoped<IDashboardAggregationService, DashboardAggregationService>();
```

The service receives `ApplicationDbContext` via DI and uses `context.Database.GetDbConnection()` for raw SQL queries via Dapper, or `context.Database.SqlQueryRaw<T>()` for simpler queries.

### 12.6 Performance Considerations

| Concern | Mitigation |
|---|---|
| Full table scans on Loans, Emis | Existing indexes on Status, DueDate, PaidAt support these aggregations |
| Multiple queries per dashboard load | `ComputeAllMetricsAsync` runs all queries in a single DB round-trip using `SqlMapper.QueryMultipleAsync` (Dapper) |
| Large loan portfolio (100K+ loans) | Aggregation queries use indexed columns; no row-level processing. Expected <2s on 100K rows. |
| Concurrent dashboard refreshes | Optimistic concurrency on DashboardSnapshot handles this. Second refresh gets concurrency exception, returns cached data. |
| Command timeout | Set to 60 seconds for aggregation queries via `CommandTimeout` on the connection |

---

## 13. Infrastructure — Background Jobs & Scheduled Tasks

### 13.1 Job Summary

| Job | Schedule | Description |
|-----|----------|-------------|
| `DashboardSnapshotJob` | Daily 1:00 AM IST (19:30 UTC prev day) | Compute all dashboard metrics, store in DashboardSnapshot |
| `ReconciliationJob` | Daily 2:00 AM IST (20:30 UTC prev day) | Fetch yesterday's Razorpay settlements, run matching engine |
| `NpaClassificationJob` | Daily 3:00 AM IST (21:30 UTC prev day) | Update loans with 90+ days overdue EMIs to DefaultedNPA status |
| `AdminAlertJob` | Every 15 minutes | Check alert thresholds, send notifications based on AdminNotificationPreference |
| `AuditLogArchiveJob` | Monthly 1st, 5:00 AM IST (23:30 UTC prev day) | Archive audit logs older than 7 years to cold storage |

### 13.2 DashboardSnapshotJob

**File:** `Infrastructure/Jobs/DashboardSnapshotJob.cs`

**Schedule:** Runs daily at 1:00 AM IST (19:30 UTC previous day)

**Implementation:**

```csharp
public class DashboardSnapshotJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DashboardSnapshotJob> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitUntilScheduledTimeAsync(hour: 19, minute: 30, stoppingToken); // 19:30 UTC = 01:00 IST

        using var timer = new PeriodicTimer(_interval);
        do
        {
            await RunSnapshotAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunSnapshotAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var aggregationService = scope.ServiceProvider
            .GetRequiredService<IDashboardAggregationService>();
        var snapshotRepo = scope.ServiceProvider
            .GetRequiredService<IUnitOfWork>().DashboardSnapshots;
        var unitOfWork = scope.ServiceProvider
            .GetRequiredService<IUnitOfWork>();

        try
        {
            _logger.LogInformation("Starting daily dashboard snapshot computation");
            var istNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5));
            var today = DateOnly.FromDateTime(istNow.DateTime);
            var metrics = await aggregationService.ComputeAllMetricsAsync(today, ct);

            var existing = await snapshotRepo.GetByDateAsync(today, ct);
            if (existing != null)
            {
                existing.UpdateMetrics(metrics);
            }
            else
            {
                var snapshot = DashboardSnapshot.Create(today);
                snapshot.UpdateMetrics(metrics);
                await snapshotRepo.UpsertAsync(snapshot, ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Dashboard snapshot completed for {Date}. ActiveLoans={ActiveLoans}, CollectionEfficiency={Efficiency}%",
                today, metrics.ActiveLoansCount, metrics.CollectionEfficiency);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dashboard snapshot job failed");
            // Do NOT re-throw — job will retry on next tick (24h later)
            // Consider: alert admin via AdminAlertJob if snapshot is stale
        }
    }
}
```

**Error Handling:**
- If aggregation queries fail (DB timeout, connection issue), the exception is caught and logged
- The job does NOT retry immediately — it waits for the next scheduled tick (24 hours)
- If the snapshot is stale (>24h old), the `GetDashboardStatsQuery` falls back to live aggregation
- If the job fails 3 consecutive days, the `AdminAlertJob` detects the stale snapshot and alerts admins

**What happens if the job fails:**
- Dashboard queries fall back to live aggregation (slower but functional)
- `AdminAlertJob` detects stale snapshot after threshold and sends alert to admins with `NotifyOnDisbursementFailure` enabled
- No data loss — the job is idempotent and will overwrite any partial data on next successful run

### 13.3 ReconciliationJob

**File:** `Infrastructure/Jobs/ReconciliationJob.cs`

**Schedule:** Runs daily at 2:00 AM IST (20:30 UTC previous day)

**Implementation:**

```csharp
public class ReconciliationJob : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitUntilScheduledTimeAsync(hour: 20, minute: 30, stoppingToken); // 20:30 UTC = 02:00 IST

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await RunReconciliationAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunReconciliationAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<IReconciliationEngine>();
        var systemUserId = Guid.Parse("00000000-0000-0000-0000-000000000001"); // System user

        try
        {
            var istNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5));
            var businessDateInIst = DateOnly.FromDateTime(istNow.DateTime);
            var yesterday = businessDateInIst.AddDays(-1);
            _logger.LogInformation("Starting daily reconciliation for {Date}", yesterday);

            var result = await engine.RunAsync(yesterday, yesterday, systemUserId, ct);

            _logger.LogInformation(
                "Reconciliation completed for {Date}. " +
                "Matched={Matched}, Unmatched={Unmatched}, Missing={Missing}, Mismatch={Mismatch}",
                yesterday, result.MatchedCount, result.UnmatchedInRazorpayCount,
                result.MissingInRazorpayCount, result.AmountMismatchCount);

            // If there are any mismatches, log a warning for admin review
            if (result.UnmatchedInRazorpayCount > 0 || result.MissingInRazorpayCount > 0 || result.AmountMismatchCount > 0)
            {
                _logger.LogWarning(
                    "Reconciliation found discrepancies for {Date}. " +
                    "Review required: {Unmatched} unmatched, {Missing} missing, {Mismatch} amount mismatches",
                    yesterday, result.UnmatchedInRazorpayCount,
                    result.MissingInRazorpayCount, result.AmountMismatchCount);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Daily reconciliation job failed for yesterday's payments");
            // The ReconciliationEngine already marks the report as Failed
            // AdminAlertJob will detect failed reports and alert admins
        }
    }
}
```

**Error Handling:**
- Razorpay API failure → `IReconciliationEngine` catches and marks report as Failed
- DB failure → exception logged, job retries next day
- Partial failure (API fails after processing some settlements) → report is marked Failed but already-created items are preserved

**Retry Strategy:**
- No immediate retry — the job runs once per day
- If yesterday's reconciliation fails, it can be manually triggered via the `RunReconciliationReportCommand` from the admin UI
- Failed reports are visible in the admin reconciliation dashboard for manual investigation

**What happens if the job fails:**
- Yesterday's payments remain unreconciled (ReconciliationStatus unchanged)
- The admin Reconciliation dashboard shows the failed report with error details
- `AdminAlertJob` detects the failure and alerts admins with `NotifyOnReconciliationMismatch` enabled
- Admins can manually re-run reconciliation for any date range from the UI

### 13.4 NpaClassificationJob

**File:** `Infrastructure/Jobs/NpaClassificationJob.cs`

**Schedule:** Runs daily at 3:00 AM IST (21:30 UTC previous day)

**Implementation:**

```csharp
private async Task RunNpaClassificationAsync(CancellationToken ct)
{
    using var scope = _scopeFactory.CreateScope();
    var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

    try
    {
        _logger.LogInformation("Starting NPA classification job");
        var istNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5));
        var today = DateOnly.FromDateTime(istNow.DateTime);

        // Find all loans with Status IN (Active, Overdue) that have at least one
        // EMI overdue by 90+ days
        var npaThresholdDate = today.AddDays(-90);

        // Use raw SQL for efficiency — avoids loading all loans and EMIs
        // UPDATE Loans SET Status = 6 /* DefaultedNPA */
        // WHERE Status IN (3 /* Active */, 4 /* Overdue */)
        //   AND Id IN (
        //     SELECT DISTINCT LoanId FROM Emis 
        //     WHERE Status IN (3 /* Overdue */, 4 /* PartiallyPaid */)
        //       AND DueDate <= @npaThresholdDate
        //       AND IsDeleted = 0
        //   )
        //   AND IsDeleted = 0
        
        var affectedLoans = await ExecuteNpaUpdateAsync(unitOfWork, npaThresholdDate, ct);
        
        await unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "NPA classification completed. {Count} loans classified as NPA (90+ DPD as of {Date})",
            affectedLoans, today);

        if (affectedLoans > 0)
        {
            _logger.LogWarning("{Count} new loans classified as NPA", affectedLoans);
        }
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "NPA classification job failed");
    }
}
```

**Action Steps:**
1. Find all loans with Status ∈ {Active, Overdue} where the earliest overdue EMI has DueDate ≤ today − 90 days
2. For each qualifying loan: call `loan.ClassifyAsNpa()` (existing domain method from Phase 2) which sets Status → DefaultedNPA
3. Update `Loan.OverdueEmiCount` denormalized field for affected loans
4. Save via UoW

**Error Handling:**
- DB failure → exception logged, job retries next day
- No partial updates — uses `ExecuteUpdateAsync` (EF Core 8+) for bulk update efficiency

**What happens if the job fails:**
- Loans that should be NPA remain in their current status (Active/Overdue)
- The NPA report query (`GetNpaReportQuery`) may show slightly optimistic numbers
- The job is idempotent — running it again will correctly classify any missed loans
- No financial impact — NPA classification is a reporting/compliance concern, not a payment flow change

### 13.5 AdminAlertJob

**File:** `Infrastructure/Jobs/AdminAlertJob.cs`

**Schedule:** Runs every 15 minutes

**Implementation:**

```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
        await CheckAndSendAlertsAsync(stoppingToken);
    }
}

private async Task CheckAndSendAlertsAsync(CancellationToken ct)
{
    using var scope = _scopeFactory.CreateScope();
    var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
    var notificationSender = scope.ServiceProvider.GetRequiredService<INotificationSender>();

    try
    {
        var preferences = await GetAllAdminPreferencesAsync(unitOfWork, ct);
        
        foreach (var pref in preferences)
        {
            await CheckHighRiskApplicationsAsync(pref, unitOfWork, ct);
            await CheckReconciliationMismatchesAsync(pref, unitOfWork, ct);
            await CheckNpaThresholdAsync(pref, unitOfWork, ct);
            await CheckModelPerformanceAsync(pref, unitOfWork, ct);
            await CheckDisbursementFailuresAsync(pref, unitOfWork, ct);
            await CheckAnomalyAlertsAsync(pref, unitOfWork, ct);
        }
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Admin alert job failed");
    }
}
```

**Alert Checks:**

| Check | Condition | Alert Sent When |
|---|---|---|
| High-Risk Applications | `NotifyOnHighRiskApplication = true` | New applications (created in last 15 min) with CreditAssessment.RiskLevel ∈ {High, VeryHigh} |
| Reconciliation Mismatches | `NotifyOnReconciliationMismatch = true` | Any ReconciliationReport completed in last 15 min with UnmatchedInRazorpayCount > 0 OR MissingInRazorpayCount > 0 |
| NPA Threshold Breach | `NotifyOnNpaThresholdBreach = true` | Current NPA rate (from latest DashboardSnapshot) exceeds `pref.NpaThresholdPercent` |
| Model Performance Drop | `NotifyOnModelPerformanceDrop = true` | Average model confidence (from recent CreditAssessments) drops below `pref.ModelAccuracyThresholdPercent` |
| Disbursement Failures | `NotifyOnDisbursementFailure = true` | Any DisbursementTransfer with Status = Failed created in last 15 min |
| Anomaly Detection | `NotifyOnAnomalyDetected = true` | Any AnomalyAlert with Severity = High created in last 15 min |

**Alert Delivery:**
- **InApp:** Creates a Notification entity with Channel = InApp, UserId = admin's UserId
- **Email:** Creates a Notification entity with Channel = Email, Recipient = admin's email address
- **Both:** Creates two Notification entities (InApp + Email)

**Deduplication:** Each alert check includes a "last alerted" timestamp check to avoid sending the same alert repeatedly. Persist `lastAlertedAt` in a shared store (a dedicated `AdminAlertDeduplication` DB table or distributed cache) keyed by `(adminUserId, alertType)`, and read/update that value atomically when an alert is sent. Alerts are only sent if the persisted `lastAlertedAt` is null or older than 1 hour. This ensures correct deduplication across multi-instance deployments and process restarts.

**Error Handling:**
- Individual alert checks are wrapped in try/catch — one failing check does not prevent other checks
- If notification creation fails, log error and continue to next preference
- The job is designed to be "best effort" — missing one cycle is acceptable

**What happens if the job fails:**
- Alerts are delayed until the next successful run (15 minutes later)
- No data loss or incorrect state — alerts are purely informational
- If the job fails repeatedly, admins can still see all metrics in the dashboard manually

### 13.6 AuditLogArchiveJob

**File:** `Infrastructure/Jobs/AuditLogArchiveJob.cs`

**Schedule:** Runs on the 1st of every month at 5:00 AM IST (23:30 UTC previous day)

**Implementation:**

```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    while (!stoppingToken.IsCancellationRequested)
    {
        var nextRun = CalculateNextFirstOfMonth(hour: 23, minute: 30); // UTC
        var delay = nextRun - DateTimeOffset.UtcNow;
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, stoppingToken);

        await ArchiveOldLogsAsync(stoppingToken);
    }
}

private async Task ArchiveOldLogsAsync(CancellationToken ct)
{
    using var scope = _scopeFactory.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    try
    {
        var archiveThreshold = DateTimeOffset.UtcNow.AddMonths(-12);
        _logger.LogInformation(
            "Starting audit log archive. Archiving records older than {Threshold}", archiveThreshold);

        // Step 1: Export old records to archive storage (JSON lines format)
        var oldRecords = await context.AdminAuditLogs
            .Where(a => a.CreatedAtUtc < archiveThreshold)
            .OrderBy(a => a.CreatedAtUtc)
            .Take(10000) // Process in batches
            .AsNoTracking()
            .ToListAsync(ct);

        if (oldRecords.Count == 0)
        {
            _logger.LogInformation("No audit logs older than 12 months found. Archive skipped.");
            return;
        }

        // Step 2: Write to immutable archive storage (blob storage, S3, or local archive)
        await WriteToArchiveStorageAsync(oldRecords, ct);

        // Step 3: Verify archive integrity before removing from primary table
        // Verification includes: (a) record count match, (b) checksum comparison of
        // serialised archive vs source records, (c) sample read-back of 10 random records
        // from archive storage to confirm deserialisation succeeds.
        var verificationPassed = await VerifyArchiveIntegrityAsync(oldRecords, ct);
        if (!verificationPassed)
        {
            _logger.LogError("Archive integrity verification failed. Skipping deletion from primary table.");
            return;
        }

        // Step 4: Remove archived records from primary table (cold storage retains them indefinitely)
        var deletedCount = await context.AdminAuditLogs
            .Where(a => a.CreatedAtUtc < archiveThreshold)
            .Take(10000)
            .ExecuteDeleteAsync(ct);

        _logger.LogInformation(
            "Audit log archive completed. {Archived} records archived to cold storage and removed from primary table. " +
            "Archived records are retained indefinitely in cold storage.",
            deletedCount);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Audit log archive job failed");
        // Safe to retry next month — records are preserved until successfully archived
    }
}
```

**Archive Strategy:**
1. Read batch of records older than 7 years (10,000 at a time)
2. Write to archive storage (configurable — blob storage in production, file system in development)
3. Delete from primary table only AFTER successful archive write
4. Repeat until no more records match the threshold

**Error Handling:**
- If archive write fails, records are NOT deleted from the primary table (safe)
- If deletion fails after archive write, records exist in both places (duplicates are acceptable — better than data loss)
- Processes in batches of 10,000 to avoid long-running transactions and memory pressure

**Retry Strategy:**
- No immediate retry — the job runs once per month
- If it fails, the records remain in the primary table until the next monthly run
- Admins are alerted if the archive job fails (via AdminAlertJob checking for stale archives)

**What happens if the job fails:**
- Audit logs older than 7 years remain in the primary table (acceptable — they are read-only and indexed)
- Table size grows slightly larger than optimal
- Next monthly run will archive the backlog
- No compliance issue — records are preserved (not lost)

### 13.7 Job Configuration

```json
{
  "BackgroundJobs": {
    "DashboardSnapshot": {
      "Enabled": true,
      "RunAtIst": "01:00"
    },
    "Reconciliation": {
      "Enabled": true,
      "RunAtIst": "02:00"
    },
    "NpaClassification": {
      "Enabled": true,
      "RunAtIst": "03:00"
    },
    "AdminAlert": {
      "Enabled": true,
      "IntervalMinutes": 15
    },
    "AuditLogArchive": {
      "Enabled": true,
      "RunDayOfMonth": 1,
      "RunAtIst": "05:00",
      "RetentionYears": 7,
      "BatchSize": 10000
    }
  }
}
```

All jobs can be disabled via configuration for testing environments.

### 13.8 Job Registration

Add to AdminApi `Program.cs`:

```csharp
builder.Services.AddHostedService<DashboardSnapshotJob>();
builder.Services.AddHostedService<ReconciliationJob>();
builder.Services.AddHostedService<NpaClassificationJob>();
builder.Services.AddHostedService<AdminAlertJob>();
builder.Services.AddHostedService<AuditLogArchiveJob>();
```

### 13.9 Job Scheduling Helper

All scheduled jobs use a common helper for calculating initial delay until the target time:

```csharp
internal static class JobSchedulingHelper
{
    private static readonly TimeZoneInfo IstTimeZone = 
        TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");

    public static TimeSpan CalculateDelayUntilIst(int hour, int minute)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var nowIst = TimeZoneInfo.ConvertTime(nowUtc, IstTimeZone);
        var targetIst = new DateTimeOffset(
            nowIst.Year, nowIst.Month, nowIst.Day, hour, minute, 0, 
            IstTimeZone.GetUtcOffset(nowIst.DateTime));

        if (targetIst <= nowUtc)
            targetIst = targetIst.AddDays(1);

        return targetIst - nowUtc;
    }
}
```

### 13.10 Observability

All background jobs follow these logging conventions:

| Event | Log Level | Template |
|---|---|---|
| Job starting | Information | `"Starting {JobName} job"` |
| Job completed successfully | Information | `"[JobName] completed. {MetricsSummary}"` |
| Job completed with warnings | Warning | `"{JobName} found issues: {Summary}"` |
| Job failed | Error | `"{JobName} failed"` (with exception) |
| Job skipped (disabled) | Debug | `"{JobName} is disabled via configuration"` |

Each job logs a structured summary on completion, enabling monitoring dashboards to track job health. Consider adding Application Insights custom metrics for:
- `dashboard_snapshot_duration_ms` — how long snapshot computation takes
- `reconciliation_mismatch_count` — trend of reconciliation issues
- `npa_classification_count` — trend of new NPA loans
- `admin_alert_sent_count` — volume of admin alerts

---

*Continue to [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) for API endpoints, error handling, and frontend screens.*
