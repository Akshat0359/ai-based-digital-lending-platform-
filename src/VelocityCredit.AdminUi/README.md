# VelocityCredit.AdminUi

Blazor component library hosting the admin-facing pages rendered by
[`VelocityCredit.AdminWeb`](../VelocityCredit.AdminWeb/README.md). Pages talk
to the backend through the typed clients in
[`VelocityCredit.AdminApiClient`](../VelocityCredit.AdminApiClient/README.md).

## Layout

```
src/VelocityCredit.AdminUi/
├── Components/            ← Small shared UI helpers (pure functions / static mappings)
├── Pages/                 ← Route components (.razor + .razor.cs split)
└── _Imports.razor         ← Common @using directives for markup
```

## Pages

| Route | Component | Purpose |
|-------|-----------|---------|
| `/admin` | `AdminDashboard` | Admin home dashboard |
| `/admin/kyc` | `AdminKycQueue` | KYC verification queue — filter by status, search by name / email / phone / PAN |
| `/admin/kyc/{borrowerId}` | `AdminKycReview` | Borrower profile + Verify / Reject actions |
| `/admin/financial-statements` | `AdminFinancialStatements` | Borrower picker → list of uploaded bank statements |
| `/admin/financial-statements/{logId}` | `AdminFinancialStatementDetail` | Parsed income / expense / savings breakdown for a single log |
| `/admin/disbursements` | `AdminDisbursements` | Loan-ID lookup → view disbursement status, initiate transfer, retry failed sends |
| `/admin/disbursements/loan/{loanId}` | `AdminDisbursements` | Deep link to the disbursement workspace for a specific loan |
| `/admin/notifications` | `AdminNotifications` | Paginated notification inbox with unread stats and per-row retry |
| `/admin/applications`, `/admin/users`, `/admin/roles`, … | *(existing pages)* | See source for the full list |

## Conventions

### 1. Do not import one page's code-behind from another page

Page components are **route endpoints**, not shared services. If multiple pages
need the same helper (e.g. a status-to-colour mapping), put it in
`Components/` as a plain `internal static` class and reference it from both.

Current shared helpers:

- `Components/KycStatusDisplay.cs` — `KycStatus → (Color, Icon)` mappings and
  the rupee `FormatAmount` helper used in borrower tables.
- `Components/ParseStatusDisplay.cs` — `ParseStatus → (Color, Icon)` mappings
  and `HasStatement(status)` predicate (true for `Parsed` / `PartiallyParsed`).
- `Components/DisbursementStatusDisplay.cs` — `DisbursementStatus → (Color, Icon)`
  mappings and the `CanRetry(status)` predicate (true for `Failed`).
- `Components/NotificationDisplay.cs` — `NotificationChannel / NotificationType`
  colour + icon mappings and a body-text `Truncate(text, maxLength)` helper.

Both are registered in `_Imports.razor` so they're directly usable from
markup; add `using VelocityCredit.AdminUi.Components;` to any `.razor.cs`
code-behind that needs them.

### 2. Cancel and dispose CTS chains in components that fire requests off user input

Pages that issue HTTP requests on every keystroke or row-click (for example
`AdminFinancialStatements` for the borrower search and log list) implement
`IDisposable` and keep a `CancellationTokenSource` field per independent
request stream. The pattern:

```csharp
var previous = _cts;
var cts = new CancellationTokenSource();
_cts = cts;
previous?.Cancel();
previous?.Dispose();
// …await the request with cts.Token…
```

This avoids three classes of bugs:

- **Timer leaks** — never replacing a CTS without disposing the prior one.
- **Stale responses overwriting fresh state** — guard by checking
  `cts.IsCancellationRequested` before committing the result to fields.
- **Stale responses for a different entity** — additionally capture the
  entity identifier (e.g. `targetBorrowerId`) before `await` and ignore the
  response if the current selection no longer matches.

### 3. Reload data in `OnParametersSetAsync` when the page is keyed by a route parameter

Blazor reuses a component instance when only route-parameter values change
(e.g. `/admin/financial-statements/{A}` → `{B}`), so
`OnInitializedAsync` will **not** fire again. Pages keyed by route parameters
(`AdminFinancialStatementDetail`, `AdminKycReview`, …) trigger their load in
`OnParametersSetAsync` and compare the incoming parameter to the last-loaded
value to avoid duplicate work:

```csharp
private Guid _loadedLogId;

protected override async Task OnParametersSetAsync()
{
    if (LogId == Guid.Empty || LogId == _loadedLogId) return;
    await LoadAsync();
}
```

For pages that accept the route parameter as **optional** (e.g.
`AdminDisbursements` served at both `/admin/disbursements` and
`/admin/disbursements/loan/{LoanIdRoute}`), additionally clear the loaded-entity
state when the parameter transitions from a value back to null. Without this,
navigating from the deep-link to the base route continues to render data for
the previously selected entity and lets admins act on stale context.

## Building / running

This library has no runnable entry point; build the host project:

```bash
dotnet build src/VelocityCredit.AdminWeb
```

Unit tests for the controllers backing these pages live in
`tests/VelocityCredit.UnitTests` (see `Api/Controllers/Admin/`).
