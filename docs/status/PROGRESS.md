# VelocityCredit — Implementation Progress

> **Last updated:** Sub-Phase 2H-1 complete (Auth Screens + NavMenu)
> **Test count:** 888 / 888 passing  
> **Build status:** ✅ 0 errors (VelocityCredit.Ui — 18 pre-existing warnings)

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

**Key fixes applied during Sub-Phase 2E:**
- Added `using Xunit;` and `using FluentAssertions;` to all 8 new test files (missing from initial write)
- `DocumentType.Pan` → `DocumentType.PanCard`
- `RemoveGuarantorCommand` returns `Result<bool>` not `Result` — fixed mock setup
- Exact-5MB boundary assertion fixed: success path returns `ObjectResult(201)`, not a non-ObjectResult

---

### Sub-Phase 2F — Application Handler Tests (Lending) ✅ COMPLETE (pre-existing)
- `CreateLoanApplicationCommandHandlerTests`
- `ReviewApplicationCommandHandlerTests`
- `UploadDocumentCommandHandlerTests`
- Validator tests: `AddGuarantorCommandValidatorTests`, `CalculateEmiQueryValidatorTests`, `CreateLoanApplicationCommandValidatorTests`, `MarkLoanDisbursedCommandValidatorTests`, `ReviewApplicationCommandValidatorTests`, `UploadDocumentCommandValidatorTests`
- Domain entity tests: `BorrowerTests`, `EmiTests`, `LoanApplicationTests`, `LoanProductTests`, `LoanTests`

---

### Sub-Phase 2F-1 — Lending API Clients ✅ COMPLETE
**New API clients in `VelocityCredit.ApiClient`:**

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

**New pages in `VelocityCredit.Ui/Pages`:**

| Page | Route | Description |
|---|---|---|
| `ForgotPassword.razor` + `.cs` | `/forgot-password` | Email field → calls `IAuthenticationApiClient.ForgotPasswordAsync`; shows success state to prevent user enumeration |
| `ResetPassword.razor` + `.cs` | `/reset-password?token=&email=` | Reads token+email from query string; password + confirm fields; calls `ResetPasswordAsync`; handles missing token gracefully |
| `EmailVerification.razor` + `.cs` | `/verify-email?userId=&token=` | Auto-verifies on `OnInitializedAsync`; shows spinner → success icon or error icon; calls `ConfirmEmailAsync` |

**NavMenu updated** (`Components/Navigation/NavMenu.razor`):
- Authenticated users see: Dashboard, Loans group (Products/Calculator/Apply/My Loans), KYC Verification, Products (permission-gated), Admin (permission-gated)
- Unauthenticated users see: Login, Register (unchanged)

**Build:** ✅ 0 errors, 18 pre-existing warnings (CA1063 + MUD0002)

---

## Pending

### Sub-Phase 2H-2 — KYC Onboarding Wizard
- `/onboarding/kyc` — multi-step: Personal Info → ID Upload → Address Proof → Selfie
- Uses `IBorrowerApiClient` and `IDocumentsApiClient`

### Sub-Phase 2H-3 — Dashboard
- `/dashboard` — KYC status card, active loans summary, next EMI, recent applications

### Sub-Phase 2H-4 — Loan Products Catalogue
- `/loans` — card grid of loan products (Personal, Home, Business, Education)
- Uses `ILoanProductsApiClient` (anonymous, no auth required)

### Sub-Phase 2H-5 — Loan Calculator
- `/loans/calculator` — sliders for amount + tenure, real-time EMI calculation

### Sub-Phase 2H-6 — Loan Application Wizard
- `/loans/apply` — multi-step: Personal Info → Financial Info → Documents → Review → Success
- Uses `ILoanApplicationsApiClient`

### Sub-Phase 2H-7 — Loan Management
- `/my-loans` — loan list
- `/my-loans/{loanId}` — loan detail
- `/my-loans/{loanId}/schedule` — repayment schedule
- `/my-loans/{loanId}/track` — status tracking

### Sub-Phase 2G — Integration Tests (optional)
- End-to-end API tests using `WebApplicationFactory`
- Database integration tests with in-memory or SQLite

### Phase 3 — Payment Processing
- Razorpay integration for EMI collection
- Payment history, receipts, late fee calculation
