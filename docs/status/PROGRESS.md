# VelocityCredit — Implementation Progress

> **Last updated:** Focus shifted to C# backend (Phase 3 planning); frontend (Blazor) UI tests deprioritised
> **Test count:** 888 / 888 passing (C# unit tests)
> **Build status:** ✅ 0 errors (VelocityCredit.Ui — 18 pre-existing warnings)

---

## 🎯 Current Focus

**C# backend work is the priority.** The Blazor UI is functionally complete (Sub-Phases 2H-1 through 2H-7). Frontend (bUnit) tests have been **deprioritised** — they require significant bUnit/NavigationManager/SupplyParameterFromQuery plumbing that yields low ROI compared to backend coverage. They remain in the backlog but will not block backend progress.

**Next up:** Phase 3 — Payment Processing (Razorpay integration, EMI collection, payment history, late fees).

---

## Phase 1 — Foundation ✅ COMPLETE

All auth, RBAC, admin user management, product management, and infrastructure plumbing.

---

## Phase 2 — Core Lending System

### Sub-Phase 2A — Domain Entities ✅ COMPLETE
- `Borrower`, `LoanProduct`, `LoanApplication`, `Loan`, `Emi`, `Guarantor`, `Document` entities
- All domain business rules, state-machine transitions, and value objects

### Sub-Phase 2B — Application Layer ✅ COMPLETE
- All CQRS command/query handlers for borrower, loan product, loan application, loan, document
- Validators (FluentValidation) for all commands
- Pipeline behaviors (validation, performance logging)

### Sub-Phase 2C — Infrastructure Layer ✅ COMPLETE
- EF Core entity configurations and migrations
- Repository implementations and Unit of Work
- Local file document storage service

### Sub-Phase 2D — API Layer ✅ COMPLETE
- `VelocityCredit.Api` controllers: `BorrowerController`, `LoanProductsController`, `LoanApplicationsController`, `LoansController`, `DocumentsController`
- `VelocityCredit.AdminApi` controllers: `AdminBorrowersController`, `AdminApplicationsController`, `AdminLoansController`
- Authorization policies: `RequireAuthenticatedUser`, `AdminRoleRequirement`
- Anonymous endpoints: `GET /loan-products`, `GET /loan-products/{id}`, `GET /loan-products/calculator`
- Page clamping: `Math.Max(1, pageNumber)` + `Math.Clamp(pageSize, 1, 100)`
- Error routing: `"not found"` (case-insensitive) → 404; otherwise 400
- Document upload: 5 MB limit (`>` check), `"not allowed"` → 415

### Sub-Phase 2E — Controller Unit Tests ✅ COMPLETE
**+89 tests (799 → 888)**

| File | Tests | Coverage |
|---|---|---|
| `BorrowerControllerTests.cs` | 8 | GetProfile (200/404), CreateProfile (201/400), UpdateProfile (200/400), SubmitKyc (200/400) |
| `LoanProductsControllerTests.cs` | 7 | GetProducts (200, pageNumber clamp, pageSize clamp), GetProduct (200/404), CalculateEmi (200), CheckEligibility (200) |
| `LoanApplicationsControllerTests.cs` | 14 | GetMyApplications (200, clamp), GetApplication (200/404), CreateApplication (201/400), SaveStep (200/400), SubmitApplication (200/400), CancelApplication (200/400), AddGuarantor (201/400), RemoveGuarantor (200/400) |
| `LoansControllerTests.cs` | 9 | GetMyLoans (200, pageNumber clamp, pageSize clamp), GetLoan (200/404), GetRepaymentSchedule (200/404), GetDashboard (200) |
| `DocumentsControllerTests.cs` | 8 | null file→400, empty file→400, size>5MB→413, exact 5MB→not 413, success→201, "not allowed"→415 (Theory), generic error→400, command property assertion |
| `AdminBorrowersControllerTests.cs` | 8 | VerifyKyc (200/404/400, Theory), RejectKyc (200/404/400, command property assertion) |
| `AdminApplicationsControllerTests.cs` | 10 | GetQueue (200, pageNumber clamp Theory, pageSize clamp Theory), GetDetail (200/404), PickUp (200/400), Review (approve→200, reject→200, fail→400) |
| `AdminLoansControllerTests.cs` | 13 | Disburse (200/404/400, Theory not-found, DisbursedAt=UtcNow), VerifyDocument (200/404/400), RejectDocument (200/404/400, command property assertion) |

---

### Sub-Phase 2F — Application Handler Tests (Lending) ✅ COMPLETE (pre-existing)
- `CreateLoanApplicationCommandHandlerTests`, `ReviewApplicationCommandHandlerTests`, `UploadDocumentCommandHandlerTests`
- Validator tests for all lending commands
- Domain entity tests: `BorrowerTests`, `EmiTests`, `LoanApplicationTests`, `LoanProductTests`, `LoanTests`

---

### Sub-Phase 2F-1 — Lending API Clients ✅ COMPLETE

| Client | Interface | Base Path |
|---|---|---|
| `BorrowerApiClient` | `IBorrowerApiClient` | `api/v1/borrower` |
| `LoanProductsApiClient` | `ILoanProductsApiClient` | `api/v1/loan-products` |
| `LoanApplicationsApiClient` | `ILoanApplicationsApiClient` | `api/v1/loan-applications` |
| `LoansApiClient` | `ILoansApiClient` | `api/v1/loans` |
| `DocumentsApiClient` | `IDocumentsApiClient` | `api/v1/documents` |

- `ApiClientServiceBase.PostMultipartAsync<TResponse>` added for file upload support
- All clients registered in `ServiceCollectionExtensions.ConfigureHttpClients`
- `ILoanProductsApiClient` uses `useAuthHandler: false` (anonymous catalogue endpoints)

---

### Sub-Phase 2F-2 — UI Prep ✅ COMPLETE
- `_Imports.razor` — added `VelocityCredit.Contracts.Lending`, `VelocityCredit.Domain.Enums`
- `Register.razor` — added T&C checkbox (`MudCheckBox`)
- `Register.razor.cs` — added `AcceptTerms` validation + `RegisterModel.AcceptTerms` property

---

### Sub-Phase 2H-1 — Auth Screens ✅ COMPLETE

| Page | Route | Description |
|---|---|---|
| `ForgotPassword.razor` + `.cs` | `/forgot-password` | Email field → `IAuthenticationApiClient.ForgotPasswordAsync`; always shows success (prevents user enumeration) |
| `ResetPassword.razor` + `.cs` | `/reset-password?token=&email=` | Reads token+email from query string; password + confirm fields; calls `ResetPasswordAsync`; handles missing token |
| `EmailVerification.razor` + `.cs` | `/verify-email?userId=&token=` | Auto-verifies on `OnInitializedAsync`; spinner → success/error icon |

**NavMenu updated** — authenticated users see: Dashboard, Loans group, KYC, Products (permission-gated), Admin (permission-gated)

**Build:** ✅ 0 errors, 18 pre-existing warnings (CA1063 + MUD0002)

---

### Sub-Phase 2H-3 — Dashboard ✅ COMPLETE

**`Dashboard.razor` + `Dashboard.razor.cs`** — `/dashboard` (`[Authorize]`)
- Calls `ILoansApiClient.GetDashboardAsync()`
- KYC status alert banner (Pending/Submitted/Rejected/Verified states with appropriate severity + CTA)
- 4 summary cards: KYC Status, Active Loans (count + outstanding), Next EMI (amount + due date), Overdue (count + amount)
- Quick action buttons: Apply for Loan, View My Loans, EMI Calculator
- Recent applications table with status chips and `GetApplicationStatusColor()` helper
- Empty state with "Browse Loan Products" CTA

---

### Sub-Phase 2H-4 — Loan Products Catalogue ✅ COMPLETE

**`LoanProducts.razor` + `LoanProducts.razor.cs`** — `/loans` (anonymous, no `[Authorize]`)
- Calls `ILoanProductsApiClient.GetProductsAsync(page, 20)`
- Card grid with product avatar (icon + color by `LoanProductType`), interest rate, amount range, tenure range, processing fee
- "Apply Now" button per card → `/loans/apply?productId={id}` (pre-selects product in wizard)
- Pagination via `MudPagination`
- Skeleton loading (4 placeholder cards)
- EMI Calculator CTA banner at bottom

---

### Sub-Phase 2H-5 — EMI Calculator ✅ COMPLETE

**`EmiCalculator.razor` + `EmiCalculator.razor.cs`** — `/loans/calculator` (anonymous)
- Calls `ILoanProductsApiClient.CalculateEmiAsync(principal, rate, tenure)`
- 3 sliders: Loan Amount (₹10K–₹50L), Interest Rate (6%–36%), Tenure (3–84 months)
- Uses `@bind-Value:after` pattern (not `ValueChanged`) to avoid MudBlazor duplicate-parameter error
- Auto-calculates on page load with defaults (₹5L, 12%, 24 months)
- Result panel: Monthly EMI hero, Principal/Interest/Total breakdown, interest-ratio progress bar
- "Browse Loan Products" CTA in result panel

---

### Sub-Phase 2H-6 — Loan Application Wizard ✅ COMPLETE

**`LoanApply.razor` + `LoanApply.razor.cs`** — `/loans/apply` (`[Authorize]`)
- 4-step wizard driven by `currentStep` int (0=Choose Product, 1=Loan Details, 2=Review, 3=Done)
- Custom step progress indicator (MudAvatar circles with connectors, no `MudStepper` dependency)
- Supports `?productId=` query param to pre-select a product (used by "Apply Now" on catalogue)
- Step 0: Product selection cards (click to select, highlighted border + check icon)
- Step 1: Loan Details form (`MudNumericField` for amount/tenure, `MudTextField` for purpose); live EMI preview panel calls `CalculateEmiAsync` on submit
- Step 2: Review table (product, amount, tenure, EMI, interest, total, purpose) + T&C acknowledgement
- Step 3: Success state with application number + navigation buttons
- Flow: `CreateApplicationAsync` → `SubmitApplicationAsync` (no draft save step for simplicity)
- `LoanDetailsModel` inner sealed class with DataAnnotations validation

---

### Sub-Phase 2H-7 — Loan Management ✅ COMPLETE

**`MyLoans.razor` + `MyLoans.razor.cs`** — `/my-loans` (`[Authorize]`)
- Calls `ILoansApiClient.GetMyLoansAsync(page, 10)`
- Loan cards showing: Loan Number, Product Name, Principal, Monthly EMI, Outstanding, Status chip, Overdue EMI count
- Click card → navigates to `/my-loans/{loanId}`
- Pagination; empty state with "Browse Loan Products" CTA

**`LoanDetail.razor` + `LoanDetail.razor.cs`** — `/my-loans/{LoanId:guid}` (`[Authorize]`)
- Calls `ILoansApiClient.GetLoanAsync(LoanId)`
- Breadcrumb: My Loans → Loan Number
- Header: Loan Number, Product, Status chip, "View Schedule" button
- 6 metric cards: Principal, Monthly EMI, Interest Rate, Outstanding, EMIs Paid, Overdue count
- Repayment progress bar (`PaidEmiCount / TenureMonths * 100`)
- 3 tabs: **Loan Details** (key facts table) | **Upcoming EMIs** (next 6 installments table, link to full schedule) | **Status History** (MudTimeline)
- `GetProgressPct()` helper in code-behind (avoids Razor `@{` inside `@if` parser issue)

**`RepaymentSchedule.razor` + `RepaymentSchedule.razor.cs`** — `/my-loans/{LoanId:guid}/schedule` (`[Authorize]`)
- Calls `ILoansApiClient.GetRepaymentScheduleAsync(LoanId)`
- Breadcrumb: My Loans → Loan Detail → Schedule
- Summary chips: Paid / Upcoming / Overdue / Due counts
- Full MudTable with: #, Due Date, Total Amount, Principal, Interest, Late Fee, Balance After, Status chip, Paid On
- Footer row with column totals (Principal, Interest, Late Fees)
- Row background tinting by status (green=Paid, orange=Due, red=Overdue)
- `RowStyleFunc` in code-behind

---

## Backlog / Pending

### ⏸️ Frontend (Blazor) Tests — DEPRIORITISED
bUnit tests for the UI pages (`LoanApplyPageTests`, `LoanDetailPageTests`, accessibility tests) have been deprioritised in favour of C# backend work. Known blockers to resolve later:
- `[SupplyParameterFromQuery]` params require `_ctx.Navigation.NavigateTo(uri)` — `GetUriWithQueryParameter` not available in the current bUnit/ASP.NET version
- `IUiAuthorizationService` must be registered in `UiTestContextFactory.Create()` (stub `AllowAllUiAuthorizationService` added)
- `LoanDetail_OnInit_CallsGetLoanAsync` → change `Times.Once` → `Times.AtLeastOnce` (Blazor lifecycle calls both `OnInitializedAsync` + `OnParametersSetAsync`)
- These fixes are partially applied; full green run deferred

### ⏸️ Sub-Phase 2H-2 — KYC Onboarding Wizard (OPTIONAL — deferred)
- `/onboarding/kyc` — multi-step: Personal Info → ID Upload → Address Proof → Selfie
- Uses `IBorrowerApiClient` and `IDocumentsApiClient`
- Deferred due to file upload complexity in bUnit tests

### ⏸️ Sub-Phase 2G — Integration Tests (optional)
- End-to-end API tests using `WebApplicationFactory`
- Database integration tests with in-memory or SQLite

### 🚀 Phase 3 — Payment Processing (NEXT)
- Razorpay integration for EMI collection
- Payment history, receipts, late fee calculation
- Domain entities: `Payment`, `PaymentReceipt`
- Infrastructure: Razorpay webhook handler, idempotency keys
- API endpoints: `POST /payments/initiate`, `POST /payments/webhook`, `GET /payments/{id}`

