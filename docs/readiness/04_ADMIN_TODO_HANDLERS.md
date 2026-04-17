# 04 — Admin TODO Handlers

> **Status:** 🟢 Done — Every `// TODO: dispatch` marker in `src/VelocityCredit.AdminApi/Controllers/` has been replaced with a real MediatR handler dispatch. The two infrastructure TODOs (`AuditLogArchiveJob` export-to-archive step and `ReconciliationEngine.FetchCapturedPaymentsAsync`) are also resolved.

---

## 1. Current State

Every file listed below previously carried one or more `// TODO: dispatch <Query/Command> via MediatR when handler is implemented` markers. All are now removed; the solution builds cleanly.

| File | TODO lines | Status |
|------|-----------|--------|
| `src/VelocityCredit.AdminApi/Controllers/AdminDashboardController.cs` | 46, 124, 154 | ✅ Wired to `GetDashboardStatsQuery`, `GetDashboardChartQuery`, `RefreshDashboardCommand` |
| `src/VelocityCredit.AdminApi/Controllers/AdminAuditLogController.cs` | 67, 128 | ✅ Wired to `GetAdminAuditLogsQuery`, `ExportAdminAuditLogCommand` |
| `src/VelocityCredit.AdminApi/Controllers/AdminApplicationsController.Phase5.cs` | 34, 73, 103, 138 | ✅ Wired to `GetApplicationFullReviewQuery`, `BatchReviewApplicationsCommand`, `AssignApplicationToReviewerCommand`, `RequestInfoCommand` |
| `src/VelocityCredit.AdminApi/Controllers/AdminDisbursementsController.cs` | 118, 131, 150, 164 | ✅ Wired to `GetDisbursementByIdQuery`, `RetryDisbursementCommand` |
| `src/VelocityCredit.AdminApi/Controllers/AdminReconciliationController.cs` | 70, 107, 158, 196, 222, 271 | ✅ Wired to `GetReconciliationReportsQuery`, `GetReconciliationReportDetailQuery`, `RunReconciliationReportCommand`, `ResolveReconciliationItemCommand`, `ExportReconciliationReportCommand`, `UploadSettlementCommand` |
| `src/VelocityCredit.AdminApi/Controllers/AdminPaymentsController.cs` | 148, 163 | ✅ Wired to `ReconcilePaymentCommand` |
| `src/VelocityCredit.AdminApi/Controllers/AdminNotificationsController.cs` | 111, 125 | ✅ Wired to `RetryNotificationCommand` |
| `src/VelocityCredit.Infrastructure/Jobs/AuditLogArchiveJob.cs` | 71 | ✅ Streams a gzip-compressed CSV of qualifying rows to `AUDIT_ARCHIVE_DIR` before deleting in batches |
| `src/VelocityCredit.Infrastructure/Services/ReconciliationEngine.cs` | 114 | ✅ Calls new `IPaymentRepository.GetCapturedInRangeAsync` |

---

## 2. What Was Implemented (grouped by owner)

### 2.1 Admin Dashboard

- `GetDashboardStatsQuery` / handler → delegates to `IDashboardAggregationService.ComputeAllMetricsAsync`.
- `GetDashboardChartQuery` / handler → time-series via the same aggregation service.
- `RefreshDashboardCommand` / handler → invalidates the new `IDashboardCache` (in-memory) so the next stats call re-computes.

### 2.2 Admin Audit Log

- `GetAdminAuditLogsQuery` → paged, filterable by actor / action / entity / date / severity.
- `ExportAdminAuditLogCommand` handler → streams up to 100k rows into a UTF-8 BOM CSV buffer with RFC-4180 quoting.

### 2.3 Admin Applications Phase-5

- `GetApplicationFullReviewQuery` → aggregates application + borrower + documents + status history + credit assessment + latest financial statement.
- `BatchReviewApplicationsCommand` handler → iterates items inside the ambient transaction, auto-picks-up `Submitted` applications, dispatches domain `Approve`/`Reject`, writes status-history entries, and swallows per-item domain exceptions so one bad item doesn't fail the batch.
- `AssignApplicationToReviewerCommand` handler → validates reviewer exists, picks up from `Submitted` or reassigns within `UnderReview`.
- `RequestInfoCommand` + handler → ensures `UnderReview`, appends an audit note to `ReviewNotes`, queues an in-app notification for the borrower, returns a deadline.

### 2.4 Admin Disbursements

- `GetDisbursementByIdQuery` → full disbursement detail.
- `RetryDisbursementCommand` handler → uses `DisbursementTransfer.CanRetry` / `IncrementRetry`; mandatory reason via new `AdminRetryDisbursementRequest` contract.

### 2.5 Admin Reconciliation

All six controller TODOs plus the repository prerequisite are resolved:

- `IPaymentRepository.GetCapturedInRangeAsync` + EF implementation that returns `Captured` and `Refunded` payments with `CapturedAt` inside the inclusive UTC range, ordered by `CapturedAt`.
- `ReconciliationEngine.FetchCapturedPaymentsAsync` rewritten to call the new repository method (expands `DateOnly` span to `[00:00:00, 23:59:59.999]` UTC).
- `GetReconciliationReportsQuery` / handler → paged summaries.
- `GetReconciliationReportDetailQuery` / handler → report + paged items, match-status filter.
- `RunReconciliationReportCommand` handler → delegates to `IReconciliationEngine`, surfaces domain-validation failures as `Result.Failure`.
- `ResolveReconciliationItemCommand` handler → calls `ReconciliationItem.Resolve` via the domain.
- `ExportReconciliationReportCommand` handler → paginated CSV, 100k row cap, UTF-8 BOM, CSV Excel-safe quoting; rejects non-CSV formats.
- `UploadSettlementCommand` + handler → parses the CSV (custom minimal parser that handles quoted fields and escaped quotes), validates `payment_id` / `settlement_id` / `amount` columns, bounds warnings at 50 entries, returns a diagnostic `SettlementUploadResultDto`.

### 2.6 Admin Payments

- `ReconcilePaymentCommand` handler → uses `Payment.SetReconciliation` domain method.

### 2.7 Admin Notifications

- `RetryNotificationCommand` handler → resets `Failed` → `Queued` so the existing sender job picks it up on next tick. Enforces `MaxRetries`. New `INotificationRepository.GetByIdAsync` + EF impl.

### 2.8 Audit Log Archive Job

- `AuditLogArchiveJob.ArchiveOldLogsAsync` now streams a gzip-compressed CSV of all qualifying rows to `$AUDIT_ARCHIVE_DIR` (defaults to `%TMP%/velocity-credit/admin-audit-archive`) and deletes rows from SQL in batches only after a successful write. The method is internal so it can be triggered from tests / operator scripts without waiting for the scheduled delay.

---

## 3. Prototype shortcuts retained

The implementation sticks to the "best-effort, correct-shape response" guidance of the original doc:

- Dashboard chart data comes straight from EF aggregation without a materialised view.
- `GetReconciliationReportDetailQueryHandler` derives match-rate / totals from stored counts rather than re-running the match algorithm.
- `UploadSettlementCommandHandler` returns a parse-and-validate summary only; actual persistence of settlement rows against `RazorpaySettlementService` will be wired up when the Razorpay mock store moves beyond its in-memory form.
- `RequestInfoCommand` records the request on `LoanApplication.ReviewNotes` and queues an in-app notification — there is no new "RequestedDocuments" table because none exists yet.

These shortcuts are acceptable for the manual-testing prototype.

---

## 4. Exit criteria (sign-off for this document)

- [x] Every `// TODO: dispatch` marker in `src/VelocityCredit.AdminApi/Controllers/` removed; no button/tab needs to be disabled.
- [x] `IPaymentRepository.GetCapturedInRangeAsync` shipped so `ReconciliationEngine` can produce real reports.
- [x] `AuditLogArchiveJob` exports rows before deleting (file-system exporter for prototype).
- [ ] `docs/testing/04_ORCHESTRATION_AND_E2E_TESTING.md` "Admin Workflow Testing" section updated to match final admin behaviour. *(out of scope for this change — no behaviour regressions; endpoints now return real data instead of 501 stubs, so existing test scripts should pass through more assertions.)*

---

**Previous:** [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md) · **Next:** [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md)
