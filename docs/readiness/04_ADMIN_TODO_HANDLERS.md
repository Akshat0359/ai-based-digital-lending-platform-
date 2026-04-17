# 04 — Admin TODO Handlers

> **Status:** 🟡 P1 — Several Admin-UI pages render fine, but the buttons on them hit controllers that carry `TODO: dispatch … via MediatR`. Testers who exercise those pages will see empty data or placeholder errors.

---

## 1. Current State

Every file below contains at least one `// TODO: dispatch <Query/Command> via MediatR when handler is implemented` marker. The controllers return either static/empty responses or `NotImplemented`.

| File | TODO lines | Surface impact |
|------|-----------|----------------|
| `src/VelocityCredit.AdminApi/Controllers/AdminDashboardController.cs` | 46, 124, 154 | `AdminDashboard.razor` charts & "Refresh" button |
| `src/VelocityCredit.AdminApi/Controllers/AdminAuditLogController.cs` | 67, 128 | Admin audit log viewer + CSV export |
| `src/VelocityCredit.AdminApi/Controllers/AdminApplicationsController.Phase5.cs` | 34, 73, 103, 138 | Full-review view, batch approve, assign, "request info" dialog on `AdminApplicationReview.razor` |
| `src/VelocityCredit.AdminApi/Controllers/AdminDisbursementsController.cs` | 118, 131, 150, 164 | `AdminDisbursements.razor` detail view + retry button |
| `src/VelocityCredit.AdminApi/Controllers/AdminReconciliationController.cs` | 70, 107, 158, 196, 222, 271 | All of `AdminReconciliation.razor` (list, detail, run, resolve item, export, upload settlement) |
| `src/VelocityCredit.AdminApi/Controllers/AdminPaymentsController.cs` | 148, 163 | "Reconcile payment" action in admin payment list |
| `src/VelocityCredit.AdminApi/Controllers/AdminNotificationsController.cs` | 111, 125 | Retry failed notification button |
| `src/VelocityCredit.Infrastructure/Jobs/AuditLogArchiveJob.cs` | 71 | Audit log retention job exports nothing before delete |
| `src/VelocityCredit.Infrastructure/Services/ReconciliationEngine.cs` | 114 | `IPaymentRepository.GetCapturedInRangeAsync` not yet on the repository contract |

---

## 2. What Remains to Implement (grouped by owner)

### 2.1 Admin Dashboard (P1)

- `GetDashboardStatsQuery` / handler → aggregate loan counts, active EMIs, disbursed amount, NPA count, collections today.
- `GetDashboardChartQuery` / handler → time-bucketed series for loans disbursed, collections, application funnel.
- `RefreshDashboardCommand` / handler → force-refresh any cached materialised view (or simply invalidate an in-memory cache).

> Leverage the existing `DashboardAggregationService` called out in the gap analysis — wire it into the MediatR handlers.

### 2.2 Admin Audit Log (P1)

- `GetAdminAuditLogsQuery` → paginated, filterable (actor, action type, date range).
- `ExportAdminAuditLogsQuery` → CSV stream (use `CsvHelper`, already a transitive dependency).

### 2.3 Admin Applications Phase-5 endpoints (P1)

- `GetApplicationFullReviewQuery` — full borrower + KYC + financial-statement + AI credit assessment snapshot.
- `BatchReviewApplicationsCommand` — admin bulk-approve/reject.
- `AssignApplicationCommand` — assign to a specific reviewer.
- `RequestInfoCommand` — emit a notification + leave the application in `UnderReview` with an outstanding request.

### 2.4 Admin Disbursements (P1)

- `GetDisbursementByIdQuery` — full disbursement detail incl. Razorpay transfer id & UTR.
- `RetryDisbursementCommand` — re-invoke the (to be implemented) `InitiateDisbursementCommand` for a failed transfer. Depends on [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md).

### 2.5 Admin Reconciliation (P1)

Six TODOs, all in one page:

- `GetReconciliationReportsQuery` + `GetReconciliationReportDetailQuery`
- `RunReconciliationCommand` — invokes the existing `ReconciliationEngine` service (which itself has one remaining TODO on repository contract).
- `ResolveReconciliationItemCommand`
- `ExportReconciliationReportQuery`
- `UploadSettlementCommand` (multipart)

First prerequisite: add `IPaymentRepository.GetCapturedInRangeAsync(DateTime from, DateTime to, CancellationToken ct)` and its EF implementation — currently a TODO in `ReconciliationEngine.cs:114`.

### 2.6 Admin Payments (P1)

- `ReconcilePaymentCommand` — mark a single payment as reconciled against a settlement.

### 2.7 Admin Notifications (P2)

- `RetryNotificationCommand` — push a failed in-app/email notification back onto the queue.

### 2.8 Audit Log Archive Job (P2)

- `AuditLogArchiveJob.RunAsync` — step 1 "export to archive storage" is a TODO; before deleting rows, the job must write them to blob / file storage (add a simple file-system exporter for prototype).

---

## 3. Prototype shortcut

For the manual-testing prototype, each stubbed handler can return **read-only "best-effort" data** instead of the full production implementation, as long as the shape of the response is correct:

- Dashboard stats can return `COUNT(*)` / `SUM(Amount)` queries directly from EF without a materialised view.
- Audit log queries can return raw `AdminAuditLog` rows without role/permission enrichment.
- `BatchReviewApplicationsCommand` can loop over `ReviewLoanApplicationCommand` internally.

This keeps the UI working for testers without blocking on a full ledger/reconciliation build-out.

---

## 4. Exit criteria (sign-off for this document)

- [ ] Every `// TODO: dispatch` marker in `src/VelocityCredit.AdminApi/Controllers/` removed **or** the corresponding button/tab disabled in the admin UI with a "Coming soon" badge and a note in the testing doc.
- [ ] `IPaymentRepository.GetCapturedInRangeAsync` shipped so `ReconciliationEngine` can produce real reports.
- [ ] `docs/testing/04_ORCHESTRATION_AND_E2E_TESTING.md` "Admin Workflow Testing" section updated to match final admin behaviour.

---

**Previous:** [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md) · **Next:** [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md)
