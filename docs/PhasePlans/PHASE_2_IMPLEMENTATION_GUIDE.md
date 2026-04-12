# Phase 2: Core Lending System — Detailed Implementation Guide

> **Purpose:** This document expands Phase 2 of the PROJECT_ROADMAP into an exhaustive, implementation-ready specification. It covers every domain entity, business rule, API contract, UI screen, database design, test strategy, and edge case — providing enough detail for a developer to implement the entire lending core without ambiguity.
>
> **Audience:** Developers, architects, and code reviewers working on Velocity Credit.
>
> **Prerequisite:** Phase 1 (Foundation) must be complete. This document assumes familiarity with the existing codebase patterns documented in ARCHITECTURE.md and DEVELOPMENT_GUIDE.md.

---

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [Domain Model — Entities](#2-domain-model--entities)
3. [Domain Model — Value Objects & Enums](#3-domain-model--value-objects--enums)
4. [Domain Rules & Business Logic](#4-domain-rules--business-logic)
5. [Application Layer — CQRS Handlers](#5-application-layer--cqrs-handlers)
6. [Application Layer — Validators](#6-application-layer--validators)
7. [Application Layer — Pipeline Behaviours](#7-application-layer--pipeline-behaviours)
8. [Infrastructure — Repository Interfaces & Implementations](#8-infrastructure--repository-interfaces--implementations)
9. [Infrastructure — EF Core Configuration & Migrations](#9-infrastructure--ef-core-configuration--migrations)
10. [Infrastructure — Document Storage](#10-infrastructure--document-storage)
11. [API Layer — Endpoints & Contracts](#11-api-layer--endpoints--contracts)
12. [API Layer — Error Handling & Edge Cases](#12-api-layer--error-handling--edge-cases)
13. [Admin API — Endpoints & Workflows](#13-admin-api--endpoints--workflows)
14. [Frontend — Screens & UX Flows](#14-frontend--screens--ux-flows)
15. [Security Considerations](#15-security-considerations)
16. [Database Seeding & Initial Data](#16-database-seeding--initial-data)
17. [Testing Strategy](#17-testing-strategy)
18. [Performance & Scalability](#18-performance--scalability)
19. [Observability & Monitoring](#19-observability--monitoring)
20. [Implementation Order & Dependencies](#20-implementation-order--dependencies)
21. [Corner Cases & Known Risks](#21-corner-cases--known-risks)
22. [Recommendations](#22-recommendations)
23. [Glossary](#23-glossary)

---

## 1. Executive Summary

Phase 2 transforms the generic CRUD foundation into a purpose-built digital lending platform. It is the **largest and most critical phase** in the Velocity Credit roadmap.

### What Phase 2 Delivers

| Capability | Description |
|---|---|
| **Borrower Onboarding** | Users complete KYC (PAN, Aadhaar, employment, income) to become verified borrowers |
| **Loan Products** | Configurable loan products (Personal, Business, Education, Emergency) with eligibility criteria |
| **Loan Application Wizard** | Multi-step application: Personal Info → Financial Info → Documents → Review → Submit |
| **Document Management** | Upload, store, verify KYC and loan documents with content-type validation |
| **Admin Review** | Loan officers review applications, approve/reject with notes |
| **Loan Creation & EMI Schedule** | On approval, generate Loan entity with full reducing-balance EMI schedule |
| **Loan Lifecycle** | Track loans from PendingDisbursement → Active → Closed/Defaulted |
| **EMI Calculator** | Public calculator for prospective borrowers |
| **Foreclosure** | Early loan closure with pre-payment penalty calculation |
| **21 New UI Screens** | Dashboard, loan application wizard, loan management, auth enhancements |

### What Phase 2 Does NOT Include

- Payment processing (Razorpay integration — Phase 3)
- Bank statement parsing / financial analysis (Phase 3)
- AI credit scoring (Phase 4)
- Admin analytics dashboards with charts (Phase 5)
- 2FA / TOTP (Phase 6)

### Existing Patterns to Follow

All new code must follow the established conventions:

| Pattern | Convention | Reference |
|---|---|---|
| Entity base class | Extend `BaseEntity` (inherits `IAuditable`, `ISoftDeletable`, `RowVersion`) | `Domain/Common/BaseEntity.cs` |
| Repository | Interface in `Application/Abstractions/`, implementation in `Infrastructure/Repositories/` | `IProductRepository`, `ProductRepository` |
| Unit of Work | Add new repository properties to `IUnitOfWork` and `UnitOfWork` | `IUnitOfWork.cs`, `UnitOfWork.cs` |
| CQRS | Commands return `Result<T>` or DTOs; Queries return DTOs or null | `Products/Commands/`, `Products/Queries/` |
| Validation | `AbstractValidator<TCommand>` per command, auto-discovered | `CreateProductCommandValidator.cs` |
| Controller | `[ApiController]` + `[Route("api/v{version:apiVersion}/[controller]")]` + `IMediator` | `ProductsController.cs` |
| DTOs | Separate request/response classes in `VelocityCredit.Contracts` | `ProductDto.cs`, `CreateProductRequest.cs` |
| API Response | Wrap all responses in `ApiResponse<T>` | `ApiResponse.cs` |
| Tests | Unit: Moq + FluentAssertions + AutoFixture. Integration: Testcontainers + Respawn | `tests/` |

---

## 2. Domain Model — Entities

All new entities reside in `VelocityCredit.Domain/Entities/Lending/`. Each entity extends `BaseEntity` and inherits audit tracking, soft-delete, and optimistic concurrency.

### 2.1 Borrower

**Purpose:** Represents the lending profile of a registered user. A user becomes a borrower once they start the KYC onboarding process. One-to-one relationship with `ApplicationUser`.

**File:** `Domain/Entities/Lending/Borrower.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `UserId` | `Guid` | Required, FK → `ApplicationUser.Id`, Unique | Links borrower to authentication identity |
| `FirstName` | `string` | Required, MaxLength(100) | Legal first name from KYC |
| `LastName` | `string` | Required, MaxLength(100) | Legal last name from KYC |
| `DateOfBirth` | `DateOnly` | Required | Must be 18+ at time of application |
| `Gender` | `Gender` (enum) | Required | Male, Female, Other |
| `PanNumber` | `string` | Required, MaxLength(10), Unique | Indian PAN format: `[A-Z]{5}[0-9]{4}[A-Z]{1}` |
| `AadhaarNumberHash` | `string` | Required, MaxLength(128) | SHA-256 hash — never store raw Aadhaar (UIDAI compliance) |
| `AadhaarLastFourDigits` | `string` | Required, MaxLength(4) | Display-only, for user verification |
| `PhoneNumber` | `string` | Required, MaxLength(15) | Indian mobile: `+91XXXXXXXXXX` |
| `Email` | `string` | Required, MaxLength(256) | Synced from ApplicationUser |
| `AddressLine1` | `string` | Required, MaxLength(500) | |
| `AddressLine2` | `string?` | Optional, MaxLength(500) | |
| `City` | `string` | Required, MaxLength(100) | |
| `State` | `string` | Required, MaxLength(100) | |
| `PinCode` | `string` | Required, MaxLength(6) | Indian PIN: 6 digits |
| `EmploymentType` | `EmploymentType` (enum) | Required | Salaried, SelfEmployed, Business, Student, Retired, Unemployed |
| `EmployerName` | `string?` | Required if Salaried | MaxLength(200) |
| `MonthlyIncome` | `decimal` | Required, > 0 | `decimal(18,2)` |
| `ExistingEmiAmount` | `decimal` | Default 0 | Total monthly EMI obligations to other lenders |
| `CibilScore` | `int?` | Nullable, Range(300, 900) | Optional; may be fetched from bureau in Phase 4 |
| `KycStatus` | `KycStatus` (enum) | Required, Default: `Pending` | Pending → Submitted → Verified → Rejected |
| `KycSubmittedAt` | `DateTime?` | Nullable | Timestamp when borrower submitted KYC |
| `KycVerifiedAt` | `DateTime?` | Nullable | Timestamp when admin verified KYC |
| `KycVerifiedBy` | `string?` | Nullable | Admin user ID who verified |
| `KycRejectionReason` | `string?` | Nullable, MaxLength(1000) | If KYC rejected, reason text |

**Navigation Properties:**
- `ApplicationUser User` (required)
- `ICollection<LoanApplication> LoanApplications`
- `ICollection<Document> Documents`

**Domain Methods:**

```
SubmitKyc() → sets KycStatus = Submitted, KycSubmittedAt = now
    Precondition: KycStatus must be Pending or Rejected
    Validation: PAN, Aadhaar, DOB, Address, EmploymentType, Income must be filled

VerifyKyc(adminUserId) → sets KycStatus = Verified, KycVerifiedAt = now, KycVerifiedBy
    Precondition: KycStatus must be Submitted

RejectKyc(adminUserId, reason) → sets KycStatus = Rejected, KycRejectionReason
    Precondition: KycStatus must be Submitted
    Postcondition: Borrower can re-submit after correcting issues

CanApplyForLoan() → bool
    Returns true only if KycStatus == Verified
```

**Corner Cases:**
- A user who registers but never starts KYC should NOT have a Borrower record. Create the Borrower entity only when the user begins onboarding (first time they navigate to `/onboarding/kyc`).
- Aadhaar number must NEVER be stored in plaintext per UIDAI regulations. Store SHA-256 hash for deduplication and last 4 digits for display.
- PAN validation regex: `^[A-Z]{3}[PCHABGJLFT][A-Z][0-9]{4}[A-Z]$` (the 4th character indicates entity type). This is the single canonical regex — use it consistently across domain validation and FluentValidation rules (see Section 6, Validators).
- A rejected borrower may re-submit KYC; the transition `Rejected → Pending` is allowed when they update their profile.
- `MonthlyIncome` should be validated against `EmploymentType`: Students and Unemployed may have ₹0 income but cannot apply for most loan products.

---

### 2.2 LoanProduct

**Purpose:** Defines a lending product with its terms, limits, and eligibility criteria. Managed by admins. Users browse active products.

**File:** `Domain/Entities/Lending/LoanProduct.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `Name` | `string` | Required, MaxLength(200), Unique | e.g., "Personal Loan", "Education Loan" |
| `Code` | `string` | Required, MaxLength(50), Unique | Machine-readable: `PERSONAL`, `BUSINESS`, `EDUCATION`, `EMERGENCY` |
| `Type` | `LoanProductType` (enum) | Required | Personal, Business, Education, Emergency |
| `Description` | `string` | Required, MaxLength(2000) | Rich description for product catalogue |
| `InterestRatePerAnnum` | `decimal` | Required, Range(0.01, 36.00) | Annual interest rate as percentage. `decimal(5,2)` |
| `ProcessingFeePercent` | `decimal` | Required, Range(0, 10) | Percentage of loan amount. `decimal(5,2)` |
| `MinAmount` | `decimal` | Required, > 0 | Minimum loan amount. `decimal(18,2)` |
| `MaxAmount` | `decimal` | Required, > MinAmount | Maximum loan amount. `decimal(18,2)` |
| `MinTenureMonths` | `int` | Required, >= 1 | |
| `MaxTenureMonths` | `int` | Required, > MinTenureMonths | |
| `MinCibilScore` | `int?` | Nullable, Range(300, 900) | Minimum CIBIL score required (null = no check) |
| `MinMonthlyIncome` | `decimal?` | Nullable, > 0 | Minimum monthly income (null = no check) |
| `MaxDebtToIncomeRatio` | `decimal?` | Nullable, Range(0, 1) | Max DTI ratio (null = no check). E.g., 0.5 = 50% |
| `MinAgeYears` | `int` | Required, Default: 18 | |
| `MaxAgeYears` | `int` | Required, Default: 65 | |
| `RequiredDocumentTypes` | `string` | Required | JSON-serialised `List<DocumentType>`. E.g., `["PanCard","Aadhaar","SalarySlip"]` |
| `EligibilityCriteria` | `string?` | Optional, MaxLength(2000) | Human-readable eligibility text for UI display |
| `IsActive` | `bool` | Required, Default: true | Inactive products are hidden from catalogue |
| `PrepaymentPenaltyPercent` | `decimal` | Default: 0 | Percentage of remaining principal charged on foreclosure. `decimal(5,2)` |
| `LatePenaltyRatePerAnnum` | `decimal` | Default: 2.0 | Annual penalty rate for overdue EMIs. `decimal(5,2)` |
| `GracePeriodDays` | `int` | Default: 0 | Days after due date before penalty applies |

**Navigation Properties:**
- `ICollection<LoanApplication> Applications`

**Domain Methods:**

```
IsEligible(borrower) → (bool isEligible, List<string> reasons)
    Checks:
    1. borrower.KycStatus == Verified
    2. Age ≥ MinAgeYears and ≤ MaxAgeYears (from DateOfBirth)
    3. borrower.MonthlyIncome ≥ MinMonthlyIncome (if configured)
    4. borrower.CibilScore ≥ MinCibilScore (if configured and borrower has score)
    5. DebtToIncomeRatio ≤ MaxDebtToIncomeRatio (if configured)
       DTI = (existingEmiAmount + proposedEmi) / monthlyIncome
    Returns (false, ["Insufficient income", "CIBIL score too low"]) or (true, [])

ValidateAmount(amount) → bool
    Returns true if MinAmount ≤ amount ≤ MaxAmount

ValidateTenure(months) → bool
    Returns true if MinTenureMonths ≤ months ≤ MaxTenureMonths

GetRequiredDocuments() → List<DocumentType>
    Deserialises RequiredDocumentTypes JSON string
```

**Corner Cases:**
- When a product is deactivated (`IsActive = false`), existing applications against it must continue to work. Only new applications are blocked.
- `RequiredDocumentTypes` is stored as JSON string (not a separate table) for simplicity, since the set of document types is small and fixed. Use a JSON value converter in EF Core.
- Interest rate changes on a product do NOT retroactively affect existing loans. The rate is copied to the `Loan` entity at disbursement time.
- Products can overlap in amount ranges — a borrower may be eligible for multiple products.

---

### 2.3 LoanApplication

**Purpose:** Represents a user's request for a loan. Goes through a multi-step wizard and admin review process.

**File:** `Domain/Entities/Lending/LoanApplication.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `ApplicationNumber` | `string` | Required, Unique, MaxLength(20) | Auto-generated: `VC-{YYYYMMDD}-{sequence}`. E.g., `VC-20260412-00042` |
| `BorrowerId` | `Guid` | Required, FK → `Borrower.Id` | |
| `LoanProductId` | `Guid` | Required, FK → `LoanProduct.Id` | |
| `RequestedAmount` | `decimal` | Required, > 0 | Must be within product's min/max range. `decimal(18,2)` |
| `RequestedTenureMonths` | `int` | Required, >= 1 | Must be within product's tenure bounds |
| `Purpose` | `string?` | Optional, MaxLength(1000) | Free-text purpose description |
| `Status` | `ApplicationStatus` (enum) | Required, Default: `Draft` | Draft → Submitted → UnderReview → Approved/Rejected → Cancelled |
| `CurrentStep` | `int` | Required, Default: 1 | Tracks wizard progress (1=Personal, 2=Financial, 3=Documents, 4=Review) |
| `PersonalInfoJson` | `string?` | Optional | JSON blob storing step 1 form data (auto-saved on step navigation) |
| `FinancialInfoJson` | `string?` | Optional | JSON blob storing step 2 form data |
| `SubmittedAt` | `DateTime?` | Nullable | When borrower submitted the application |
| `ReviewedBy` | `string?` | Nullable | Admin user ID who reviewed |
| `ReviewedAt` | `DateTime?` | Nullable | Timestamp of review decision |
| `ReviewNotes` | `string?` | Nullable, MaxLength(2000) | Admin's review notes/comments |
| `ApprovalConditions` | `string?` | Nullable, MaxLength(2000) | Conditions attached to approval |
| `ApprovedAmount` | `decimal?` | Nullable | Admin may approve a different amount than requested |
| `ApprovedTenureMonths` | `int?` | Nullable | Admin may approve different tenure |
| `RejectionReason` | `string?` | Nullable, MaxLength(2000) | Required if Status = Rejected |
| `CancelledAt` | `DateTime?` | Nullable | When borrower cancelled |
| `CancellationReason` | `string?` | Nullable, MaxLength(1000) | |
| `ExpiresAt` | `DateTime?` | Nullable | Applications expire 30 days after approval if not disbursed |
| `CreditAssessmentId` | `Guid?` | Nullable, FK | Reserved for Phase 4 AI scoring |

**Navigation Properties:**
- `Borrower Borrower` (required)
- `LoanProduct LoanProduct` (required)
- `ICollection<Guarantor> Guarantors`
- `ICollection<Document> Documents`
- `Loan? Loan` (populated after disbursement)
- `ICollection<ApplicationStatusHistory> StatusHistory`

**Domain Methods:**

```
UpdateStep(stepNumber, jsonData) → void
    Precondition: Status == Draft
    Sets CurrentStep and saves JSON data for that step
    Throws if stepNumber < 1 or > 4

Submit() → void
    Precondition: Status == Draft
    Validation:
      - CurrentStep must be 4 (review page reached)
      - PersonalInfoJson and FinancialInfoJson must not be null
      - At least 1 Document with matching required types must exist
      - RequestedAmount within product bounds
      - RequestedTenureMonths within product bounds
    Sets Status = Submitted, SubmittedAt = now
    Records status change in StatusHistory

PickUpForReview(adminUserId) → void
    Precondition: Status == Submitted
    Sets Status = UnderReview
    Records status change in StatusHistory

Approve(adminUserId, notes, conditions?, approvedAmount?, approvedTenure?) → void
    Precondition: Status == UnderReview
    Sets Status = Approved, ReviewedBy, ReviewedAt, ReviewNotes, etc.
    Sets ExpiresAt = now + 30 days
    ApprovedAmount defaults to RequestedAmount if null
    ApprovedTenureMonths defaults to RequestedTenureMonths if null
    Records status change in StatusHistory

Reject(adminUserId, reason, notes?) → void
    Precondition: Status == UnderReview
    Validation: reason must not be empty
    Sets Status = Rejected, RejectionReason, ReviewedBy, ReviewedAt, ReviewNotes
    Records status change in StatusHistory

Cancel(reason?) → void
    Precondition: Status in [Draft, Submitted, Approved]
    Cannot cancel once UnderReview (admin is actively working on it)
    Sets Status = Cancelled, CancelledAt, CancellationReason
    Records status change in StatusHistory

IsExpired() → bool
    Returns true if Status == Approved and ExpiresAt < now
```

**Corner Cases:**
- **Auto-save:** The wizard auto-saves each step as JSON. If the user's session expires mid-wizard, they can resume from where they left off. The `PersonalInfoJson` and `FinancialInfoJson` fields store raw form data, NOT validated at save time — only validated on submit.
- **Approved amount vs requested amount:** Admin may approve a lower amount. The `ApprovedAmount` is what gets disbursed, not `RequestedAmount`.
- **Expiration:** Approved applications that are not disbursed within 30 days should be marked as `Expired`. This requires a background job (or check on access). Implement as a query-time check initially: `IsExpired()` method on the entity, and filter in queries.
- **Reapplication:** A rejected borrower can create a NEW application. The old application remains in the system for audit purposes.
- **Concurrent review:** If two admins try to pick up the same application, the optimistic concurrency (`RowVersion`) will prevent the second admin from succeeding. Return HTTP 409.
- **Application number generation:** Use a database sequence or a date-based counter. The format `VC-{YYYYMMDD}-{sequence}` ensures uniqueness and human readability. Implement via a SQL sequence: `CREATE SEQUENCE dbo.ApplicationNumberSeq START WITH 1 INCREMENT BY 1`.

---

### 2.4 ApplicationStatusHistory

**Purpose:** Immutable audit trail of every status change on a loan application.

**File:** `Domain/Entities/Lending/ApplicationStatusHistory.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanApplicationId` | `Guid` | Required, FK | |
| `FromStatus` | `ApplicationStatus` | Required | Previous status |
| `ToStatus` | `ApplicationStatus` | Required | New status |
| `ChangedBy` | `string` | Required | User ID or "System" for auto-transitions |
| `ChangedAt` | `DateTime` | Required | UTC timestamp |
| `Notes` | `string?` | Optional, MaxLength(1000) | Reason for status change |

**Important:** This entity should NOT be soft-deletable. Use a separate base class or override the soft-delete filter. Status history must be immutable and append-only.

---

### 2.5 Loan

**Purpose:** Represents an active loan created after an application is approved and disbursement is initiated. This is the core financial record.

**File:** `Domain/Entities/Lending/Loan.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanNumber` | `string` | Required, Unique, MaxLength(20) | Format: `VCL-{YYYYMMDD}-{sequence}`. E.g., `VCL-20260412-00015` |
| `ApplicationId` | `Guid` | Required, FK → `LoanApplication.Id`, Unique | One loan per application |
| `BorrowerId` | `Guid` | Required, FK → `Borrower.Id` | Denormalized for query performance |
| `LoanProductId` | `Guid` | Required, FK → `LoanProduct.Id` | Denormalized for query performance |
| `PrincipalAmount` | `decimal` | Required, > 0 | The approved/disbursed amount. `decimal(18,2)` |
| `InterestRatePerAnnum` | `decimal` | Required | Copied from LoanProduct at creation time. `decimal(5,2)` |
| `TenureMonths` | `int` | Required, >= 1 | Approved tenure |
| `EmiAmount` | `decimal` | Required | Calculated EMI per month. `decimal(18,2)` |
| `TotalInterest` | `decimal` | Required | Total interest over loan tenure. `decimal(18,2)` |
| `TotalPayable` | `decimal` | Required | PrincipalAmount + TotalInterest. `decimal(18,2)` |
| `ProcessingFee` | `decimal` | Required, >= 0 | Actual processing fee charged. `decimal(18,2)` |
| `Status` | `LoanStatus` (enum) | Required, Default: `PendingDisbursement` | |
| `DisbursedAmount` | `decimal?` | Nullable | Actual amount disbursed (may differ if processing fee deducted) |
| `DisbursedAt` | `DateTime?` | Nullable | |
| `DisbursementTransactionId` | `string?` | Nullable, MaxLength(100) | Razorpay/bank reference for Phase 3 |
| `OutstandingPrincipal` | `decimal` | Required | Remaining principal balance. Updated on each EMI payment. `decimal(18,2)` |
| `OutstandingAmount` | `decimal` | Required | Total outstanding (principal + interest remaining). `decimal(18,2)` |
| `NextEmiDueDate` | `DateOnly?` | Nullable | Denormalized for dashboard queries |
| `PaidEmiCount` | `int` | Default: 0 | Number of EMIs fully paid |
| `OverdueEmiCount` | `int` | Default: 0 | Number of EMIs currently overdue |
| `ClosedAt` | `DateTime?` | Nullable | |
| `ClosureType` | `LoanClosureType?` (enum) | Nullable | FullPayment, Foreclosure, WriteOff |
| `ForeclosureAmount` | `decimal?` | Nullable | Amount paid for early closure. `decimal(18,2)` |
| `ForeclosurePenalty` | `decimal?` | Nullable | Prepayment penalty amount. `decimal(18,2)` |
| `NpaClassifiedAt` | `DateTime?` | Nullable | When loan was classified as NPA |
| `WrittenOffAt` | `DateTime?` | Nullable | |
| `WrittenOffAmount` | `decimal?` | Nullable | Amount written off |

**Navigation Properties:**
- `LoanApplication Application` (required)
- `Borrower Borrower` (required)
- `LoanProduct LoanProduct` (required)
- `ICollection<Emi> Emis`
- `ICollection<LoanStatusHistory> StatusHistory`

**Domain Methods:**

```
static Create(application, loanProduct) → Loan
    Factory method that:
    1. Copies amount, interest rate, tenure from application/product
    2. Calculates EMI using reducing-balance formula
    3. Calculates TotalInterest and TotalPayable
    4. Sets ProcessingFee = PrincipalAmount × product.ProcessingFeePercent / 100
    5. Sets OutstandingPrincipal = PrincipalAmount
    6. Sets OutstandingAmount = TotalPayable
    7. Sets Status = PendingDisbursement
    8. Generates EMI schedule via GenerateEmiSchedule()

GenerateEmiSchedule() → void
    Creates N Emi entities where N = TenureMonths
    For each installment:
      - InterestComponent = OutstandingPrincipal × monthlyRate
      - PrincipalComponent = EmiAmount - InterestComponent
      - RemainingBalance = previousBalance - PrincipalComponent
      - DueDate = DisbursalDate + i months (1st of each month or same day)
    Last EMI adjusted for rounding difference to ensure exact closure

MarkDisbursed(transactionId?, disbursedAt) → void
    Precondition: Status == PendingDisbursement
    Sets DisbursedAmount, DisbursedAt, DisbursementTransactionId
    Sets Status = Active
    Sets NextEmiDueDate to first EMI's due date

Foreclose(foreclosureDate) → (decimal totalAmount, decimal penalty)
    Precondition: Status == Active
    Calculates:
      penalty = OutstandingPrincipal × product.PrepaymentPenaltyPercent / 100
      totalAmount = OutstandingPrincipal + accruedInterest + penalty + anyOverdueFees
    Returns amounts for payment processing
    Does NOT change status (status changes after payment is confirmed)

CompleteForclosure(amountPaid, paymentDate) → void
    Precondition: Status == Active
    Sets Status = Closed, ClosedAt, ClosureType = Foreclosure
    Sets ForeclosureAmount, ForeclosurePenalty
    Marks all remaining Upcoming EMIs as status = Waived
    Sets OutstandingPrincipal = 0, OutstandingAmount = 0

ClassifyAsNpa() → void
    Precondition: Status == Active and OverdueEmiCount > 0 and oldest overdue > 90 days
    Sets Status = DefaultedNPA, NpaClassifiedAt = now

WriteOff(amount, adminUserId) → void
    Precondition: Status == DefaultedNPA
    Sets Status = WrittenOff, WrittenOffAt, WrittenOffAmount

UpdateOutstandingAfterPayment(paidPrincipal, paidInterest) → void
    Reduces OutstandingPrincipal and OutstandingAmount
    Updates PaidEmiCount and OverdueEmiCount
    Updates NextEmiDueDate to next unpaid EMI
    If all EMIs paid → Status = Closed, ClosureType = FullPayment
```

**Corner Cases:**
- **EMI rounding:** The last EMI must be adjusted so that the total of all EMIs equals exactly `TotalPayable`. Use `decimal` arithmetic throughout (never `float`/`double`).
- **DisbursedAmount vs PrincipalAmount:** If the processing fee is deducted upfront (net disbursement), then `DisbursedAmount = PrincipalAmount - ProcessingFee`. Clarify with business: is the processing fee deducted from disbursement or charged separately? **Recommendation:** Deduct from disbursement (industry standard).
- **EMI due date:** If the disbursement happens on the 31st, what's the due date for months with fewer days? Use the last day of the month. E.g., disbursed Jan 31 → Feb 28, Mar 31, Apr 30.
- **Concurrent payment recording:** Two webhook calls for the same payment must be handled idempotently (Phase 3). For Phase 2, ensure `Emi.Status` transitions are atomic.
- **NPA classification:** In India, RBI guidelines classify loans as NPA after 90 days past due. This should be a scheduled background job, not a user-triggered action.

---

### 2.6 Emi

**Purpose:** Represents a single EMI installment in a loan's repayment schedule.

**File:** `Domain/Entities/Lending/Emi.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanId` | `Guid` | Required, FK → `Loan.Id` | |
| `InstallmentNumber` | `int` | Required, >= 1 | Unique within a loan |
| `DueDate` | `DateOnly` | Required | |
| `TotalAmount` | `decimal` | Required | EMI amount (principal + interest). `decimal(18,2)` |
| `PrincipalComponent` | `decimal` | Required | Principal portion. `decimal(18,2)` |
| `InterestComponent` | `decimal` | Required | Interest portion. `decimal(18,2)` |
| `RemainingBalance` | `decimal` | Required | Outstanding principal after this EMI. `decimal(18,2)` |
| `Status` | `EmiStatus` (enum) | Required, Default: `Upcoming` | Upcoming, Due, Overdue, Paid, PartiallyPaid, Waived |
| `PaidAmount` | `decimal?` | Nullable | Actual amount paid. `decimal(18,2)` |
| `PaidAt` | `DateTime?` | Nullable | |
| `PaymentReferenceId` | `string?` | Nullable, MaxLength(100) | Razorpay payment ID (Phase 3) |
| `LateFee` | `decimal` | Default: 0 | Late penalty amount. `decimal(18,2)` |
| `LateFeeCalculatedAt` | `DateTime?` | Nullable | When late fee was last recalculated |
| `WaivedAt` | `DateTime?` | Nullable | For foreclosure scenarios |

**Composite Unique Index:** `(LoanId, InstallmentNumber)`

**Navigation Properties:**
- `Loan Loan` (required)

**Domain Methods:**

```
MarkAsDue() → void
    Precondition: Status == Upcoming and DueDate <= today
    Sets Status = Due

MarkAsOverdue() → void
    Precondition: Status == Due and DueDate < today
    Sets Status = Overdue
    Calculates LateFee (delegated to parent loan's product penalty rate)

CalculateLateFee(annualPenaltyRatePercent, gracePeriodDays) → decimal
    dailyPenaltyRate = (annualPenaltyRatePercent / 100) / 365
    overdueDays = max(0, (today - DueDate).Days - gracePeriodDays)
    fee = TotalAmount × dailyPenaltyRate × overdueDays
    Sets LateFee, LateFeeCalculatedAt
    Returns fee amount

RecordPayment(amount, paymentReferenceId, paidAt) → void
    Precondition: Status in [Due, Overdue, PartiallyPaid]
    If amount >= TotalAmount + LateFee → Status = Paid, PaidAmount = amount
    If amount < TotalAmount + LateFee → Status = PartiallyPaid, PaidAmount = amount
    Sets PaidAt, PaymentReferenceId

Waive() → void
    Precondition: Status in [Upcoming, Due]
    Used during foreclosure to cancel remaining EMIs
    Sets Status = Waived, WaivedAt = now
```

**Corner Cases:**
- **Partial payment:** If a borrower pays less than the full EMI, track `PartiallyPaid` status. The remaining amount carries over. Partial payment does NOT reduce late fees — it's still overdue until fully paid.
- **EMI status transitions:** Upcoming → Due → Overdue are automated by a background job. Due date should be checked daily.
- **Grace period:** Some products allow N grace days before late fees kick in. The `GracePeriodDays` on the product should be respected.
- **Extra payment:** If a borrower pays more than the EMI amount, the excess should be applied to the next EMI's principal (reducing interest). This is complex — **Recommendation:** For Phase 2, only accept exact EMI amounts. Handle overpayment in Phase 3.

---

### 2.7 Document

**Purpose:** Stores metadata about uploaded documents (KYC docs, salary slips, etc.). Actual file bytes are stored in blob storage (local FS for development, Azure Blob for production).

**File:** `Domain/Entities/Lending/Document.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `OwnerId` | `Guid` | Required | Borrower ID or LoanApplication ID |
| `OwnerType` | `DocumentOwnerType` (enum) | Required | Borrower, LoanApplication |
| `DocumentType` | `DocumentType` (enum) | Required | PanCard, Aadhaar, SalarySlip, BankStatement, AddressProof, Photo, OfferLetter, ITR, Other |
| `FileName` | `string` | Required, MaxLength(500) | Original filename |
| `StoredFileName` | `string` | Required, MaxLength(500) | UUID-based filename on storage (prevents path traversal) |
| `ContentType` | `string` | Required, MaxLength(100) | MIME type: `image/jpeg`, `image/png`, `application/pdf` |
| `FileSizeBytes` | `long` | Required, > 0 | |
| `StoragePath` | `string` | Required, MaxLength(1000) | Relative path in blob storage |
| `VerificationStatus` | `DocumentVerificationStatus` (enum) | Required, Default: `Pending` | Pending, Verified, Rejected |
| `VerifiedBy` | `string?` | Nullable | Admin user ID |
| `VerifiedAt` | `DateTime?` | Nullable | |
| `RejectionReason` | `string?` | Nullable, MaxLength(1000) | |

**Navigation Properties:**
- `Borrower? Borrower` (if OwnerType == Borrower)
- `LoanApplication? LoanApplication` (if OwnerType == LoanApplication)

**Corner Cases:**
- **File naming:** Always rename uploaded files to `{Guid}.{extension}` on storage to prevent path traversal attacks and filename collisions.
- **MIME type validation:** Do NOT trust the `Content-Type` header from the client. Read the file's magic bytes to determine the actual MIME type. E.g., a file named `document.pdf` could contain an executable.
- **Size limit:** Enforce 5 MB per file at the controller level (before reading the stream) AND at the infrastructure level.
- **Allowed types:** Only `image/jpeg`, `image/png`, `application/pdf`. Reject everything else with HTTP 415.
- **Polymorphic ownership:** The `OwnerId` + `OwnerType` pattern avoids multiple nullable FKs. Index on `(OwnerId, OwnerType)`.

---

### 2.8 Guarantor

**Purpose:** Optional guarantor for a loan application. Some loan products may require guarantors.

**File:** `Domain/Entities/Lending/Guarantor.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanApplicationId` | `Guid` | Required, FK → `LoanApplication.Id` | |
| `Name` | `string` | Required, MaxLength(200) | |
| `Relationship` | `string` | Required, MaxLength(100) | E.g., "Father", "Spouse", "Business Partner" |
| `PhoneNumber` | `string` | Required, MaxLength(15) | |
| `Email` | `string?` | Optional, MaxLength(256) | |
| `PanNumber` | `string?` | Optional, MaxLength(10) | |
| `EmploymentType` | `EmploymentType?` (enum) | Optional | |
| `MonthlyIncome` | `decimal?` | Optional | `decimal(18,2)` |
| `DocumentId` | `Guid?` | Optional, FK → `Document.Id` | ID proof of guarantor |

**Navigation Properties:**
- `LoanApplication Application` (required)
- `Document? Document` (optional)

---

### 2.9 LoanStatusHistory

**Purpose:** Immutable audit trail for loan status changes (similar to `ApplicationStatusHistory`).

**File:** `Domain/Entities/Lending/LoanStatusHistory.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanId` | `Guid` | Required, FK → `Loan.Id` | |
| `FromStatus` | `LoanStatus` | Required | |
| `ToStatus` | `LoanStatus` | Required | |
| `ChangedBy` | `string` | Required | User ID, Admin ID, or "System" |
| `ChangedAt` | `DateTime` | Required | |
| `Notes` | `string?` | Optional, MaxLength(1000) | |

**Important:** Like `ApplicationStatusHistory`, this entity should be append-only, immutable, and exempt from soft-delete.

---

## 3. Domain Model — Value Objects & Enums

### 3.1 Enums

All enums reside in `Domain/Enums/`.

```
ApplicationStatus
    Draft = 0
    Submitted = 1
    UnderReview = 2
    Approved = 3
    Rejected = 4
    Cancelled = 5
    Expired = 6          // Virtual status — see Section 4.1 for details. NEVER stored in DB.
                         // Calculated at query time when Status == Approved && ExpiresAt < now.

LoanStatus
    PendingDisbursement = 0
    Active = 1
    Closed = 2
    DefaultedNPA = 3
    WrittenOff = 4

LoanClosureType
    FullPayment = 0
    Foreclosure = 1
    WriteOff = 2

EmiStatus
    Upcoming = 0
    Due = 1
    Overdue = 2
    Paid = 3
    PartiallyPaid = 4
    Waived = 5           // For foreclosure

KycStatus
    Pending = 0
    Submitted = 1
    Verified = 2
    Rejected = 3

EmploymentType
    Salaried = 0
    SelfEmployed = 1
    Business = 2
    Student = 3
    Retired = 4
    Unemployed = 5

LoanProductType
    Personal = 0
    Business = 1
    Education = 2
    Emergency = 3

DocumentType
    PanCard = 0
    Aadhaar = 1
    SalarySlip = 2
    BankStatement = 3
    AddressProof = 4
    Photo = 5
    OfferLetter = 6
    ITR = 7              // Income Tax Return
    Other = 99

DocumentOwnerType
    Borrower = 0
    LoanApplication = 1

DocumentVerificationStatus
    Pending = 0
    Verified = 1
    Rejected = 2

Gender
    Male = 0
    Female = 1
    Other = 2
```

### 3.2 Value Objects

#### Money (Recommended)

**File:** `Domain/ValueObjects/Money.cs`

Although the roadmap mentions a `Money` value object, for Phase 2 **recommendation** is to use `decimal` directly for all monetary fields with a consistent `decimal(18,2)` SQL column type. Reasons:
- All amounts are in INR (single currency) for the foreseeable future
- `Money` value objects add mapping complexity with EF Core owned types
- Consistency with existing `Product.Price` which uses `decimal`

**If a multi-currency requirement emerges, introduce `Money` then.** For now, add a `MoneyConstants` helper:

```
static class MoneyConstants
{
    public const string DefaultCurrency = "INR";
    public const int DecimalPlaces = 2;
    public const MidpointRounding RoundingMode = MidpointRounding.AwayFromZero;
}
```

All EMI and financial calculations should use `Math.Round(value, MoneyConstants.DecimalPlaces, MoneyConstants.RoundingMode)` for consistency.

#### EmiCalculation (Value Object)

**File:** `Domain/ValueObjects/EmiCalculation.cs`

Encapsulates the result of an EMI calculation:

```
record EmiCalculation
{
    decimal EmiAmount
    decimal TotalInterest
    decimal TotalPayable
    int TenureMonths
    decimal PrincipalAmount
    decimal InterestRatePerAnnum
}
```

Used by the `CalculateEmiQuery` and `Loan.Create()` factory method.

---

## 4. Domain Rules & Business Logic

### 4.1 Application Status State Machine

```
Allowed Transitions:
    Draft       → Submitted     (borrower submits; all fields valid, docs uploaded)
    Draft       → Cancelled     (borrower cancels before submission)
    Submitted   → UnderReview   (admin picks up for review)
    Submitted   → Cancelled     (borrower cancels while pending review)
    UnderReview → Approved      (admin approves)
    UnderReview → Rejected      (admin rejects with reason)
    Approved    → Cancelled     (borrower withdraws before disbursement)

Virtual Status (NOT stored in DB):
    Expired — An application with Status == Approved whose ExpiresAt < DateTime.UtcNow
              is treated as "Expired" at query time. No stored status transition occurs.
              The Expired value in the ApplicationStatus enum (value 6) exists only for
              DTO/display purposes. It is NEVER persisted to the Status column. Instead,
              queries and the IsExpired() domain method compute this dynamically. This
              avoids needing a background job to update expired applications.

Disallowed Transitions (throw InvalidOperationException):
    Rejected    → Approved      (must create new application)
    Cancelled   → any           (terminal state)
    Submitted   → Draft         (cannot un-submit)
    Approved    → UnderReview   (cannot un-approve)
```

**Implementation:** Use a private method `ValidateStatusTransition(ApplicationStatus newStatus)` that contains a switch/dictionary of allowed transitions and throws `InvalidOperationException` with a clear message on disallowed transitions.

### 4.2 Loan Status State Machine

```
Allowed Transitions:
    PendingDisbursement → Active         (funds confirmed disbursed)
    Active              → Closed         (all EMIs paid OR foreclosure completed)
    Active              → DefaultedNPA   (90+ days overdue; system/admin triggered)
    DefaultedNPA        → WrittenOff     (admin writes off after legal process)
    DefaultedNPA        → Active         (borrower catches up on payments — re-classification)

Disallowed:
    Closed              → any            (terminal)
    WrittenOff          → any            (terminal)
    PendingDisbursement → Closed         (must disburse first)
```

### 4.3 EMI Calculation — Reducing Balance Method

```
Formula:
    EMI = P × r × (1 + r)^n / ((1 + r)^n - 1)

Where:
    P = Principal amount
    r = Monthly interest rate = AnnualRate / 12 / 100
    n = Tenure in months

Schedule Generation:
    For installment i (1 to n):
        InterestComponent_i = OutstandingPrincipal_{i-1} × r
        PrincipalComponent_i = EMI - InterestComponent_i
        OutstandingPrincipal_i = OutstandingPrincipal_{i-1} - PrincipalComponent_i

    Last installment adjustment:
        PrincipalComponent_n = OutstandingPrincipal_{n-1}  (pay off remaining exactly)
        EMI_n = PrincipalComponent_n + InterestComponent_n  (may differ slightly from standard EMI)
```

**Implementation Notes:**
- All calculations must use `decimal` type (NOT `double`)
- Round each component to 2 decimal places using `MidpointRounding.AwayFromZero`
- The last EMI should exactly zero out the outstanding principal
- Validate: sum of all PrincipalComponents == PrincipalAmount
- Validate: sum of all EMI amounts == TotalPayable

### 4.4 Late Fee Calculation

```
DailyPenaltyRate = (AnnualPenaltyRate / 100) / 365
OverdueDays = max(0, (CurrentDate - DueDate).Days - GracePeriodDays)
LateFee = EmiTotalAmount × DailyPenaltyRate × OverdueDays

Note: AnnualPenaltyRate is stored as a percentage value (e.g., 2.0 means 2%).
The division by 100 converts it to a decimal fraction before dividing by 365.
Without this, penalties would be 100× too high.

Example: ₹8,885 EMI, 2% p.a. penalty, 10 days overdue, 0 grace days
  DailyPenaltyRate = (2.0 / 100) / 365 = 0.00005479
  LateFee = 8885 × 0.00005479 × 10 = ₹4.87
```

Late fees are recalculated each time the EMI is accessed (not stored incrementally). The `LateFee` field on the EMI entity is the latest calculated value.

### 4.5 Foreclosure Calculation

```
OutstandingPrincipal = Sum of remaining PrincipalComponents for unpaid EMIs
AccruedInterest = OutstandingPrincipal × MonthlyRate × (DaysSinceLastPayment / 30)
PrepaymentPenalty = OutstandingPrincipal × PrepaymentPenaltyPercent / 100
TotalOverdueFees = Sum of LateFee for all overdue EMIs
ForeclosureAmount = OutstandingPrincipal + AccruedInterest + PrepaymentPenalty + TotalOverdueFees
```

### 4.6 Debt-to-Income Ratio

```
DTI = (ExistingEmiAmount + ProposedEmi) / MonthlyIncome

Thresholds:
    DTI ≤ 0.40  → Low risk (green)
    DTI 0.41-0.50 → Medium risk (yellow)
    DTI > 0.50  → High risk (red, may be auto-rejected for some products)
```

### 4.7 Age Calculation

```
Leap-safe age calculation using month/day comparison (NOT DayOfYear):

    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    int age = today.Year - dob.Year;
    if (today.Month < dob.Month || (today.Month == dob.Month && today.Day < dob.Day))
        age--;

⚠ Do NOT use DayOfYear for the birthday-has-passed check.
  DayOfYear differs between leap years and non-leap years for dates
  after Feb 28, causing off-by-one errors at age boundaries.
  E.g., DOB 2000-03-01 (leap year, DayOfYear=61) evaluated on
  2021-03-01 (non-leap, DayOfYear=60): DayOfYear comparison
  incorrectly subtracts 1, computing age as 20 instead of 21.

Must be >= product.MinAgeYears at application time
Must be <= product.MaxAgeYears at loan maturity (age + tenureMonths/12)
```

---

## 5. Application Layer — CQRS Handlers

All handlers reside in `VelocityCredit.Application/Lending/`.

### 5.1 Commands

#### CreateBorrowerProfileCommand
- **Input:** `UserId` (from JWT), personal details, address, employment
- **Action:** Creates Borrower entity linked to ApplicationUser
- **Returns:** `Result<BorrowerProfileDto>`
- **Preconditions:** User is authenticated, no existing Borrower for this user
- **Corner Case:** If Borrower already exists, return error (not create duplicate)

#### UpdateBorrowerProfileCommand
- **Input:** Borrower fields to update, `RowVersion`
- **Action:** Updates borrower details; resets KycStatus to Pending if key fields change (PAN, Aadhaar, etc.)
- **Returns:** `Result<BorrowerProfileDto>`
- **Concurrency:** Uses optimistic concurrency via RowVersion
- **Corner Case:** If KYC is already Verified and user changes PAN number, KYC status must revert to Pending (re-verification required)

#### SubmitKycCommand
- **Input:** `BorrowerId` (from JWT)
- **Action:** Validates all KYC fields are filled, documents uploaded, transitions KycStatus
- **Returns:** `Result<BorrowerProfileDto>`
- **Validation:** PAN format, Aadhaar last 4 digits, DOB (18+), address complete, at least PanCard + Aadhaar documents uploaded

#### VerifyKycCommand (Admin)
- **Input:** `BorrowerId`, `AdminUserId`
- **Action:** Admin verifies KYC, sets status to Verified
- **Returns:** `Result<BorrowerProfileDto>`
- **Authorization:** Requires Manager or Admin role

#### RejectKycCommand (Admin)
- **Input:** `BorrowerId`, `AdminUserId`, `RejectionReason`
- **Action:** Admin rejects KYC with reason
- **Returns:** `Result<BorrowerProfileDto>`
- **Validation:** RejectionReason must not be empty

#### CreateLoanApplicationCommand
- **Input:** `LoanProductId`, `RequestedAmount`, `RequestedTenureMonths`, `Purpose`
- **Action:** Creates application in Draft status, generates ApplicationNumber
- **Returns:** `Result<LoanApplicationDto>`
- **Preconditions:** Borrower exists and KycStatus == Verified; product is active; amount and tenure within product bounds
- **Corner Case:** Generate unique ApplicationNumber using database sequence

#### UpdateApplicationStepCommand
- **Input:** `ApplicationId`, `StepNumber` (1-4), `StepData` (JSON string)
- **Action:** Saves wizard step data (auto-save)
- **Returns:** `Result<LoanApplicationDto>`
- **Preconditions:** Status == Draft, user owns the application
- **Validation:** Step number must be 1-4; step data must be valid JSON
- **Corner Case:** This is a "save draft" operation — minimal validation. Full validation happens on submit.

#### SubmitLoanApplicationCommand
- **Input:** `ApplicationId`
- **Action:** Validates all fields and documents, transitions to Submitted
- **Returns:** `Result<LoanApplicationDto>`
- **Validation:**
  - All wizard steps completed (PersonalInfoJson, FinancialInfoJson not null)
  - All required document types uploaded (per product's RequiredDocumentTypes)
  - Amount within product bounds
  - Tenure within product bounds
  - At least one guarantor (if product requires)
- **Corner Case:** If documents were uploaded but then deleted, re-validate

#### ReviewLoanApplicationCommand (Admin)
- **Input:** `ApplicationId`, `Decision` (Approve/Reject), `Notes`, `RejectionReason?`, `ApprovedAmount?`, `ApprovedTenure?`, `Conditions?`
- **Action:** Admin approves or rejects. On approval, may adjust amount/tenure.
- **Returns:** `Result<LoanApplicationDto>`
- **Authorization:** Manager or Admin role
- **Preconditions:** Status == UnderReview
- **Corner Case:** If admin approves with modified amount, ensure it's still within product bounds

#### PickUpApplicationCommand (Admin)
- **Input:** `ApplicationId`, `AdminUserId`
- **Action:** Transitions from Submitted → UnderReview
- **Returns:** `Result<LoanApplicationDto>`
- **Concurrency:** RowVersion check to prevent two admins picking up the same application

#### CancelLoanApplicationCommand
- **Input:** `ApplicationId`, `CancellationReason?`
- **Action:** User cancels their application
- **Returns:** `Result`
- **Preconditions:** Status in [Draft, Submitted, Approved]; user owns the application

#### CreateLoanFromApplicationCommand (Admin / System)
- **Input:** `ApplicationId`
- **Action:**
  1. Validates application is Approved and not expired
  2. Creates Loan entity with all financial calculations
  3. Generates full EMI schedule
  4. Records loan status history
- **Returns:** `Result<LoanDto>`
- **Transaction:** This is a multi-step command — MUST run in a transaction
- **Corner Case:** If the same application is submitted twice (UI retry), check if a Loan already exists for this application (unique constraint on ApplicationId)

#### MarkLoanDisbursedCommand (Admin / Phase 3 webhook)
- **Input:** `LoanId`, `DisbursementTransactionId?`, `DisbursedAt?`
- **Action:** Transitions loan from PendingDisbursement → Active
- **Returns:** `Result<LoanDto>`
- **Preconditions:** Status == PendingDisbursement

#### InitiateForeclosureCommand
- **Input:** `LoanId`
- **Action:** Calculates foreclosure amount (does not close the loan yet)
- **Returns:** `Result<ForeclosureQuoteDto>` containing amounts breakdown
- **Preconditions:** Status == Active, user owns the loan

#### CompleteForeclosureCommand (after payment — Phase 3)
- **Input:** `LoanId`, `AmountPaid`, `PaymentReferenceId`
- **Action:** Closes the loan, marks remaining EMIs as Waived
- **Returns:** `Result<LoanDto>`

#### UploadDocumentCommand
- **Input:** `OwnerId`, `OwnerType`, `DocumentType`, `File` (stream)
- **Action:** Validates file, stores in blob storage, creates Document record
- **Returns:** `Result<DocumentDto>`
- **Validation:** File size ≤ 5MB, content type in allowed list, magic bytes check
- **Corner Case:** If upload succeeds but DB save fails, clean up the blob (compensating action)

#### VerifyDocumentCommand (Admin)
- **Input:** `DocumentId`, `AdminUserId`
- **Action:** Marks document as Verified
- **Returns:** `Result<DocumentDto>`

#### RejectDocumentCommand (Admin)
- **Input:** `DocumentId`, `AdminUserId`, `RejectionReason`
- **Action:** Marks document as Rejected with reason
- **Returns:** `Result<DocumentDto>`

#### AddGuarantorCommand
- **Input:** `LoanApplicationId`, guarantor details
- **Action:** Adds guarantor to application
- **Returns:** `Result<GuarantorDto>`
- **Preconditions:** Application Status == Draft

#### RemoveGuarantorCommand
- **Input:** `GuarantorId`
- **Action:** Soft-deletes guarantor
- **Returns:** `Result`
- **Preconditions:** Application Status == Draft

### 5.2 Queries

#### GetBorrowerProfileQuery
- **Input:** `UserId` (from JWT)
- **Returns:** `BorrowerProfileDto?`
- **Access:** Owner only

#### GetLoanProductsQuery
- **Input:** `PageNumber`, `PageSize`, `Type?` (filter), `IsActive` (default: true)
- **Returns:** `PagedResult<LoanProductDto>`
- **Access:** Public (no auth required for browsing)

#### GetLoanProductByIdQuery
- **Input:** `ProductId`
- **Returns:** `LoanProductDto?`
- **Access:** Public

#### CalculateEmiQuery
- **Input:** `Amount`, `InterestRatePerAnnum`, `TenureMonths`
- **Returns:** `EmiCalculationDto` (monthly EMI, total interest, total payable, schedule preview)
- **Access:** Public
- **Corner Case:** Validate inputs are positive; handle edge case of 1-month tenure

#### CheckProductEligibilityQuery
- **Input:** `ProductId`, `BorrowerId` (from JWT)
- **Returns:** `EligibilityResultDto` (isEligible, reasons list, DTI ratio)
- **Access:** Authenticated user

#### GetLoanApplicationByIdQuery
- **Input:** `ApplicationId`
- **Returns:** `LoanApplicationDetailDto` (with documents, guarantors, product info)
- **Access:** Owner or Admin
- **Authorization:** If user is not admin, verify application.BorrowerId matches current user's borrower

#### GetMyApplicationsQuery
- **Input:** `Status?` (filter), `PageNumber`, `PageSize`
- **Returns:** `PagedResult<LoanApplicationSummaryDto>`
- **Access:** Owner only (filtered by JWT user's BorrowerId)

#### GetLoanByIdQuery
- **Input:** `LoanId`
- **Returns:** `LoanDetailDto` (with EMI schedule, status history, borrower info)
- **Access:** Owner or Admin

#### GetMyLoansQuery
- **Input:** `Status?` (filter), `PageNumber`, `PageSize`
- **Returns:** `PagedResult<LoanSummaryDto>`
- **Access:** Owner only

#### GetRepaymentScheduleQuery
- **Input:** `LoanId`
- **Returns:** `RepaymentScheduleDto` (list of EMIs with amounts, dates, status)
- **Access:** Owner or Admin

#### GetLoanStatusTimelineQuery
- **Input:** `LoanId` or `ApplicationId`
- **Returns:** `List<StatusTimelineEntryDto>` (status history entries)
- **Access:** Owner or Admin

#### GetAdminApplicationQueueQuery (Admin)
- **Input:** `Status?`, `DateFrom?`, `DateTo?`, `MinAmount?`, `MaxAmount?`, `SortBy`, `SortDirection`, `PageNumber`, `PageSize`
- **Returns:** `PagedResult<AdminApplicationSummaryDto>`
- **Access:** Admin only

#### GetAdminApplicationDetailQuery (Admin)
- **Input:** `ApplicationId`
- **Returns:** `AdminApplicationDetailDto` (full borrower info, documents, guarantors, KYC status, assessment)
- **Access:** Admin only

#### GetDashboardSummaryQuery
- **Input:** `UserId` (from JWT)
- **Returns:** `DashboardSummaryDto` containing:
  - Active loans count and total outstanding
  - Next EMI due date and amount
  - Overdue EMIs count and total
  - Recent applications status
  - KYC status
- **Access:** Owner only

#### GetMyDocumentsQuery
- **Input:** `UserId` (from JWT), `OwnerType?` (filter)
- **Returns:** `List<DocumentDto>`
- **Access:** Owner only

---

## 6. Application Layer — Validators

Every command handler must have a corresponding `AbstractValidator<TCommand>`. Validators are auto-discovered by the `ValidationBehavior` pipeline behaviour.

### Key Validation Rules

| Command | Rule | Error Message |
|---|---|---|
| `CreateBorrowerProfileCommand` | PAN matches `^[A-Z]{3}[PCHABGJLFT][A-Z][0-9]{4}[A-Z]$` (see Section 2.1 Borrower Corner Cases for details on the 4th character) | "PAN number format is invalid" |
| `CreateBorrowerProfileCommand` | AadhaarLastFourDigits is exactly 4 digits | "Aadhaar last 4 digits must be numeric" |
| `CreateBorrowerProfileCommand` | DateOfBirth makes user ≥ 18 years old | "Applicant must be at least 18 years old" |
| `CreateBorrowerProfileCommand` | PinCode matches `^[1-9][0-9]{5}$` | "PIN code must be a valid 6-digit Indian PIN" |
| `CreateBorrowerProfileCommand` | PhoneNumber matches `^\+91[6-9][0-9]{9}$` | "Phone number must be a valid Indian mobile number" |
| `CreateBorrowerProfileCommand` | MonthlyIncome > 0 (unless Student/Unemployed) | "Monthly income must be greater than zero" |
| `CreateLoanApplicationCommand` | Amount ≥ product.MinAmount AND ≤ product.MaxAmount | "Loan amount must be between ₹{min} and ₹{max}" |
| `CreateLoanApplicationCommand` | Tenure ≥ product.MinTenure AND ≤ product.MaxTenure | "Loan tenure must be between {min} and {max} months" |
| `SubmitLoanApplicationCommand` | All required documents uploaded | "Missing required documents: {types}" |
| `UploadDocumentCommand` | File size ≤ 5 MB | "File size must not exceed 5 MB" |
| `UploadDocumentCommand` | ContentType in allowed list | "File type '{type}' is not allowed" |
| `ReviewLoanApplicationCommand` | If decision = Reject, RejectionReason is not empty | "Rejection reason is required" |
| `CalculateEmiQuery` | Amount > 0, Rate > 0, Tenure ≥ 1 | "All parameters must be positive" |

### Recommendation: Validator Base Classes

Create reusable validator rules for common patterns:

```
AbstractValidator<T> extensions:
    RuleFor(x => x.PanNumber).ValidIndianPan()
    RuleFor(x => x.PhoneNumber).ValidIndianMobile()
    RuleFor(x => x.PinCode).ValidIndianPinCode()
    RuleFor(x => x.Amount).ValidMoneyAmount()
```

Register these as FluentValidation extension methods in `Application/Common/Validators/`.

---

## 7. Application Layer — Pipeline Behaviours

### 7.1 TransactionBehavior (New — Phase 2)

**Purpose:** Wraps command handlers in a database transaction. Essential for multi-step commands like `CreateLoanFromApplicationCommand` (creates Loan + EMIs in one transaction).

**File:** `Application/Common/Behaviors/TransactionBehavior.cs`

**Design:**
- Apply to commands that implement a marker interface: `ITransactionalCommand`
- Use `IUnitOfWork.BeginTransactionAsync()` / `CommitTransactionAsync()` / `RollbackTransactionAsync()`
- On exception, rollback and rethrow
- Log transaction begin/commit/rollback

**Commands that need transactions:**
- `CreateLoanFromApplicationCommand` (creates Loan + N EMIs + status history)
- `CompleteForeclosureCommand` (closes loan + waives EMIs + updates outstanding)
- `ReviewLoanApplicationCommand` with Approve (updates application + creates status history)

### 7.2 AuthorizationBehavior (Recommended — New)

**Purpose:** Enforce resource-level authorization before command/query execution. Currently, authorization is checked in individual handlers — centralizing it reduces repetition and the risk of missing auth checks.

**Design:**
- Commands/queries implement `IAuthorizedRequest` with a `AuthorizationRequirements` property
- The behavior checks the current user against the requirements before passing to the handler
- For owner-based access: verify `BorrowerId` or `ApplicationId` belongs to the current user
- For admin access: verify user has admin role

**Recommendation:** Implement this in Phase 2 to prevent authorization bugs as the number of handlers grows.

---

## 8. Infrastructure — Repository Interfaces & Implementations

### 8.1 New Repository Interfaces

Add to `Application/Abstractions/`:

| Interface | Key Methods |
|---|---|
| `IBorrowerRepository` | `GetByUserIdAsync(userId)`, `GetByIdAsync(id)`, `AddAsync(borrower)`, `UpdateAsync(borrower, rowVersion)`, `ExistsByUserIdAsync(userId)`, `ExistsByPanNumberAsync(pan)` |
| `ILoanProductRepository` | `GetAllActiveAsync()`, `GetByIdAsync(id)`, `GetPagedAsync(page, size, type?)`, `GetByCodeAsync(code)` |
| `ILoanApplicationRepository` | `GetByIdAsync(id)`, `GetByIdWithDetailsAsync(id)` (includes documents, guarantors), `GetByBorrowerIdAsync(borrowerId, status?, page, size)`, `GetPendingForReviewAsync(filters, page, size)`, `AddAsync(app)`, `UpdateAsync(app, rowVersion)`, `GetNextApplicationNumberAsync()` |
| `ILoanRepository` | `GetByIdAsync(id)`, `GetByIdWithDetailsAsync(id)` (includes EMIs, history), `GetByBorrowerIdAsync(borrowerId, status?, page, size)`, `GetByApplicationIdAsync(applicationId)`, `AddAsync(loan)`, `UpdateAsync(loan, rowVersion)`, `GetNextLoanNumberAsync()` |
| `IEmiRepository` | `GetByLoanIdAsync(loanId)`, `GetOverdueAsync(date)`, `GetDueAsync(date)`, `UpdateAsync(emi, rowVersion)`, `AddRangeAsync(emis)` |
| `IDocumentRepository` | `GetByIdAsync(id)`, `GetByOwnerAsync(ownerId, ownerType)`, `GetByOwnerAndTypeAsync(ownerId, ownerType, docType)`, `AddAsync(doc)`, `UpdateAsync(doc, rowVersion)` |
| `IGuarantorRepository` | `GetByApplicationIdAsync(applicationId)`, `AddAsync(guarantor)`, `DeleteAsync(guarantor)` |
| `IApplicationStatusHistoryRepository` | `GetByApplicationIdAsync(applicationId)`, `AddAsync(entry)` |
| `ILoanStatusHistoryRepository` | `GetByLoanIdAsync(loanId)`, `AddAsync(entry)` |

### 8.2 Update IUnitOfWork

Add all new repository properties to `IUnitOfWork`:

```
IBorrowerRepository Borrowers { get; }
ILoanProductRepository LoanProducts { get; }
ILoanApplicationRepository LoanApplications { get; }
ILoanRepository Loans { get; }
IEmiRepository Emis { get; }
IDocumentRepository Documents { get; }
IGuarantorRepository Guarantors { get; }
IApplicationStatusHistoryRepository ApplicationStatusHistory { get; }
ILoanStatusHistoryRepository LoanStatusHistory { get; }
```

### 8.3 Repository Implementation Pattern

Follow the existing `ProductRepository` pattern:
- Extend `BaseRepository<TEntity>`
- Use `AsNoTracking()` for all read queries
- Use `Include()` / `ThenInclude()` sparingly — prefer separate queries for complex aggregates
- Always pass `CancellationToken`

### 8.4 Document Storage Service

**New Interface:** `Application/Abstractions/IDocumentStorageService.cs`

```
interface IDocumentStorageService
{
    Task<string> UploadAsync(Stream fileStream, string fileName, string contentType, CancellationToken ct)
    Task<Stream> DownloadAsync(string storagePath, CancellationToken ct)
    Task DeleteAsync(string storagePath, CancellationToken ct)
    Task<bool> ExistsAsync(string storagePath, CancellationToken ct)
}
```

**Implementation:** `Infrastructure/Storage/LocalFileDocumentStorageService.cs`

- Stores files in `wwwroot/uploads/{year}/{month}/{guid}.{ext}` for development
- Uses `Path.Combine()` safely to prevent path traversal
- Validates storage directory exists, creates if not
- **Production:** Replace with `AzureBlobDocumentStorageService` (Phase 3+)

---

## 9. Infrastructure — EF Core Configuration & Migrations

### 9.1 Entity Configurations

Create `IEntityTypeConfiguration<T>` for each new entity in `Infrastructure/Persistence/Configurations/Lending/`:

| Configuration | Key Rules |
|---|---|
| `BorrowerConfiguration` | Unique index on `UserId`; Unique index on `PanNumber`; `MonthlyIncome` precision(18,2); FK to `ApplicationUser` (restrict delete) |
| `LoanProductConfiguration` | Unique index on `Code`; `InterestRatePerAnnum` precision(5,2); `MinAmount`/`MaxAmount` precision(18,2); `RequiredDocumentTypes` use JSON value converter |
| `LoanApplicationConfiguration` | Unique index on `ApplicationNumber`; FK to `Borrower` (restrict delete); FK to `LoanProduct` (restrict delete); Index on `(BorrowerId, Status)`; Index on `Status` |
| `LoanConfiguration` | Unique index on `LoanNumber`; Unique index on `ApplicationId`; FK to `LoanApplication` (restrict delete); Index on `(BorrowerId, Status)`; All money columns precision(18,2) |
| `EmiConfiguration` | Composite unique index on `(LoanId, InstallmentNumber)`; FK to `Loan` (cascade delete); Index on `(DueDate, Status)`; All money columns precision(18,2) |
| `DocumentConfiguration` | Index on `(OwnerId, OwnerType)`; Index on `(OwnerId, OwnerType, DocumentType)` |
| `GuarantorConfiguration` | FK to `LoanApplication` (cascade delete) |
| `ApplicationStatusHistoryConfiguration` | FK to `LoanApplication` (cascade delete); No soft-delete filter; Index on `LoanApplicationId` |
| `LoanStatusHistoryConfiguration` | FK to `Loan` (cascade delete); No soft-delete filter; Index on `LoanId` |

### 9.2 DbContext Updates

Add new `DbSet<T>` properties:

```
DbSet<Borrower> Borrowers
DbSet<LoanProduct> LoanProducts
DbSet<LoanApplication> LoanApplications
DbSet<Loan> Loans
DbSet<Emi> Emis
DbSet<Document> Documents
DbSet<Guarantor> Guarantors
DbSet<ApplicationStatusHistory> ApplicationStatusHistory
DbSet<LoanStatusHistory> LoanStatusHistory
```

### 9.3 Soft-Delete Exceptions

The existing auto-discovery of `ISoftDeletable` entities applies globally. For `ApplicationStatusHistory` and `LoanStatusHistory`, either:

**Option A (Recommended):** Don't inherit from `BaseEntity`. Create a separate `AuditLogEntity` base class with only `Id`, `CreatedAtUtc` (no soft-delete, no modification tracking).

**Option B:** Inherit from `BaseEntity` but override the query filter for these entities.

**Recommendation:** Option A — simpler and clearer intent.

### 9.4 Migrations

Two migrations needed:

1. **`AddLendingEntities`** — Creates all new tables, indexes, constraints
2. **`SeedLoanProducts`** — Seeds initial loan products (see Section 16)

### 9.5 Database Sequence for Application/Loan Numbers

```sql
CREATE SEQUENCE dbo.ApplicationNumberSeq
    AS INT
    START WITH 1
    INCREMENT BY 1
    NO CACHE;

CREATE SEQUENCE dbo.LoanNumberSeq
    AS INT
    START WITH 1
    INCREMENT BY 1
    NO CACHE;
```

Add via migration. Use `context.Database.SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.ApplicationNumberSeq")` in repositories.

---

## 10. Infrastructure — Document Storage

### 10.1 Local File Storage (Development)

**Location:** `Infrastructure/Storage/LocalFileDocumentStorageService.cs`

**Storage structure:**
```
uploads/
  2026/
    04/
      {guid}.pdf
      {guid}.jpg
```

**Implementation details:**
- Base path configurable via `appsettings.json`: `"DocumentStorage:BasePath": "uploads"`
- File naming: always `{Guid.NewGuid()}.{extension}` — never use original filename
- Create year/month directories automatically
- Return relative path (e.g., `2026/04/abc123.pdf`) as `StoragePath`
- On download, resolve to absolute path and stream the file

### 10.2 Content-Type Validation

**Magic bytes check (in addition to extension check):**

| Format | Magic Bytes |
|---|---|
| JPEG | `FF D8 FF` |
| PNG | `89 50 4E 47 0D 0A 1A 0A` |
| PDF | `25 50 44 46` (`%PDF`) |

Read first 8 bytes of the uploaded stream, verify against known signatures. Reject if mismatch.

### 10.3 Configuration

```json
{
  "DocumentStorage": {
    "BasePath": "uploads",
    "MaxFileSizeBytes": 5242880,
    "AllowedContentTypes": ["image/jpeg", "image/png", "application/pdf"],
    "AllowedExtensions": [".jpg", ".jpeg", ".png", ".pdf"]
  }
}
```

---

## 11. API Layer — Endpoints & Contracts

### 11.1 Borrower Profile Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/borrower/profile` | User | Create borrower profile (onboarding) |
| `GET` | `/api/v1/borrower/profile` | User | Get own borrower profile |
| `PUT` | `/api/v1/borrower/profile` | User | Update borrower profile |
| `POST` | `/api/v1/borrower/kyc/submit` | User | Submit KYC for verification |

**Request/Response DTOs:**

```
CreateBorrowerProfileRequest {
    FirstName, LastName, DateOfBirth, Gender,
    PanNumber, AadhaarNumber (raw — hashed server-side), AadhaarLastFourDigits,
    PhoneNumber, Email,
    AddressLine1, AddressLine2?, City, State, PinCode,
    EmploymentType, EmployerName?, MonthlyIncome, ExistingEmiAmount?
}

BorrowerProfileDto {
    Id, UserId, FirstName, LastName, DateOfBirth, Gender,
    PanNumber, AadhaarLastFourDigits (NOT the hash),
    PhoneNumber, Email,
    Address (formatted), City, State, PinCode,
    EmploymentType, EmployerName, MonthlyIncome, ExistingEmiAmount,
    KycStatus, KycSubmittedAt, KycVerifiedAt
}
```

**Security Note:** The `CreateBorrowerProfileRequest` accepts the raw Aadhaar number for hashing server-side. It must NEVER be logged, stored in plaintext, or returned in any response. The API should accept it, hash it immediately in the command handler, and discard the raw value.

### 11.2 Loan Products Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/loan-products` | Public | List active loan products |
| `GET` | `/api/v1/loan-products/{id}` | Public | Product details |
| `GET` | `/api/v1/loan-products/calculator` | Public | EMI calculation |
| `GET` | `/api/v1/loan-products/{id}/eligibility` | User | Check eligibility for a product |

**Query Parameters for calculator:**
```
GET /api/v1/loan-products/calculator?amount=100000&ratePerAnnum=12&tenureMonths=12

Response: EmiCalculationDto {
    MonthlyEmi: 8884.88,
    TotalInterest: 6618.56,
    TotalPayable: 106618.56,
    PrincipalAmount: 100000,
    InterestRatePerAnnum: 12,
    TenureMonths: 12
}
```

### 11.3 Loan Application Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/applications` | User | Create draft application |
| `GET` | `/api/v1/applications/{id}` | User/Admin | Get application details |
| `GET` | `/api/v1/applications/my` | User | List own applications |
| `PUT` | `/api/v1/applications/{id}/step/{stepNumber}` | User | Save wizard step |
| `POST` | `/api/v1/applications/{id}/submit` | User | Submit application |
| `POST` | `/api/v1/applications/{id}/cancel` | User | Cancel application |
| `POST` | `/api/v1/applications/{id}/guarantors` | User | Add guarantor |
| `DELETE` | `/api/v1/applications/{id}/guarantors/{guarantorId}` | User | Remove guarantor |

### 11.4 Loan Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/loans/my` | User | List own loans |
| `GET` | `/api/v1/loans/{id}` | User/Admin | Loan details |
| `GET` | `/api/v1/loans/{id}/schedule` | User/Admin | EMI repayment schedule |
| `GET` | `/api/v1/loans/{id}/timeline` | User/Admin | Status change history |
| `POST` | `/api/v1/loans/{id}/foreclose/quote` | User | Get foreclosure quote |

### 11.5 Document Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/documents/upload` | User | Upload document (multipart/form-data) |
| `GET` | `/api/v1/documents/{id}/download` | User/Admin | Download document |
| `GET` | `/api/v1/documents/my` | User | List own documents |

**Upload request:** `multipart/form-data` with fields:
- `file` — the file binary
- `ownerId` — Guid
- `ownerType` — "Borrower" or "LoanApplication"
- `documentType` — "PanCard", "Aadhaar", etc.

**Download:** Stream the file with appropriate `Content-Type` and `Content-Disposition` headers.

### 11.6 Dashboard Endpoint

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/dashboard/summary` | User | Dashboard overview data |

```
DashboardSummaryDto {
    KycStatus,
    ActiveLoansCount, TotalOutstanding,
    NextEmiDueDate, NextEmiAmount, NextEmiLoanNumber,
    OverdueEmisCount, TotalOverdueAmount,
    PendingApplicationsCount,
    RecentApplications: List<ApplicationSummaryDto> (last 5)
}
```

### 11.7 Authentication Extensions

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/auth/forgot-password` | Public | Send password reset email |
| `POST` | `/api/v1/auth/reset-password` | Public | Reset password with token |
| `POST` | `/api/v1/auth/verify-email/{token}` | Public | Verify email address |

These extend the existing auth endpoints. The `ForgotPasswordAsync` and `ResetPasswordAsync` methods already exist in `IAuthenticationService` — just need API endpoints and email sending.

---

## 12. API Layer — Error Handling & Edge Cases

### 12.1 Standardised Error Responses

All errors must follow the existing `ApiResponse<T>` pattern:

```json
{
    "success": false,
    "message": "Validation failed",
    "errors": [
        "Loan amount must be between ₹10,000 and ₹5,00,000",
        "Loan tenure must be between 3 and 60 months"
    ],
    "timestamp": "2026-04-12T10:30:00Z"
}
```

### 12.2 HTTP Status Code Mapping

| Scenario | HTTP Status | Response |
|---|---|---|
| Successful operation | 200 OK | `ApiResponse<T>.Ok(data)` |
| Resource created | 201 Created | `CreatedAtAction(...)` with `ApiResponse<T>` |
| Validation failed (FluentValidation) | 400 Bad Request | `ApiResponse<T>.Fail(errors)` |
| Not authenticated | 401 Unauthorized | Standard JWT challenge |
| Insufficient permissions | 403 Forbidden | `ApiResponse<T>.Fail("Access denied")` |
| Resource not found | 404 Not Found | `ApiResponse<T>.Fail("not found")` |
| Concurrency conflict (stale RowVersion) | 409 Conflict | `ApiResponse<T>.Fail("modified by another user")` |
| Business rule violation | 422 Unprocessable Entity | `ApiResponse<T>.Fail("Cannot submit: missing documents")` |
| File too large | 413 Payload Too Large | `ApiResponse<T>.Fail("File exceeds 5 MB limit")` |
| Unsupported media type | 415 Unsupported Media Type | `ApiResponse<T>.Fail("File type not allowed")` |
| Server error | 500 Internal Server Error | `ApiResponse<T>.Fail("An unexpected error occurred")` |

### 12.3 Concurrency Conflict Handling

When `DbUpdateConcurrencyException` is caught:

1. Return HTTP 409 Conflict
2. Include the current `RowVersion` in the response so the client can retry
3. Log the conflict with entity type, ID, and user

**Middleware or exception filter** should catch this globally:

```
catch (DbUpdateConcurrencyException)
{
    return Conflict(ApiResponse<object>.Fail(
        "This record has been modified by another user. Please refresh and try again."));
}
```

### 12.4 Rate Limiting (Recommended)

Apply rate limiting to sensitive endpoints:
- `/api/v1/auth/forgot-password` — 3 requests per email per hour
- `/api/v1/documents/upload` — 10 uploads per user per minute
- `/api/v1/applications` (POST) — 5 applications per user per day

Use ASP.NET Core's built-in `AddRateLimiter()` with fixed window policies.

---

## 13. Admin API — Endpoints & Workflows

All admin endpoints go in `VelocityCredit.AdminApi`. Follow the existing AdminApi project structure.

### 13.1 Endpoints

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/v1/admin/applications` | Application queue with filters |
| `GET` | `/api/v1/admin/applications/{id}` | Full application detail for review |
| `POST` | `/api/v1/admin/applications/{id}/pick-up` | Pick up application for review |
| `POST` | `/api/v1/admin/applications/{id}/approve` | Approve application |
| `POST` | `/api/v1/admin/applications/{id}/reject` | Reject application |
| `POST` | `/api/v1/admin/loans/{id}/disburse` | Mark loan as disbursed |
| `POST` | `/api/v1/admin/borrowers/{id}/kyc/verify` | Verify borrower KYC |
| `POST` | `/api/v1/admin/borrowers/{id}/kyc/reject` | Reject borrower KYC |
| `POST` | `/api/v1/admin/documents/{id}/verify` | Verify document |
| `POST` | `/api/v1/admin/documents/{id}/reject` | Reject document |
| `GET` | `/api/v1/admin/dashboard/stats` | Basic stats (counts) |

### 13.2 Admin Application Queue

**Query parameters:**
```
GET /api/v1/admin/applications?status=Submitted&dateFrom=2026-01-01&dateTo=2026-04-12&minAmount=10000&maxAmount=500000&sortBy=submittedAt&sortDirection=asc&pageNumber=1&pageSize=20
```

**Response includes:**
- Application number, borrower name, product name
- Requested amount, tenure
- Submitted date, current status
- Borrower's KYC status, CIBIL score (if available)

### 13.3 Admin Review Workflow

1. Admin opens application queue, sees list of Submitted applications
2. Admin clicks an application → system calls `PickUpApplicationCommand` → status changes to UnderReview
3. Admin sees full detail view: borrower profile, documents (with preview), financial info, guarantors
4. Admin decides:
   - **Approve:** Sets approved amount/tenure (can modify), adds notes/conditions → `ReviewLoanApplicationCommand` with Decision=Approve
   - **Reject:** Enters rejection reason → `ReviewLoanApplicationCommand` with Decision=Reject
5. On Approve → system creates Loan + EMI schedule via `CreateLoanFromApplicationCommand`
6. Admin can then disburse the loan via `MarkLoanDisbursedCommand`

**Corner Case:** If admin navigates away from the review screen without deciding, the application stays in UnderReview. Provide a "Release" action to send it back to Submitted (optional, nice-to-have).

---

## 14. Frontend — Screens & UX Flows

### 14.1 Screen Inventory (21 Screens)

| # | Screen | Route | Module | Priority |
|---|---|---|---|---|
| 1 | Enhanced Login | `/login` | Auth | High |
| 2 | Enhanced Register | `/register` | Auth | High |
| 3 | Forgot Password | `/forgot-password` | Auth | High |
| 4 | Reset Password | `/reset-password/{token}` | Auth | High |
| 5 | Email Verification | `/verify-email/{token}` | Auth | High |
| 6 | KYC Onboarding | `/onboarding/kyc` | Auth | High |
| 7 | Dashboard Home | `/dashboard` | Dashboard | High |
| 8 | Notifications Centre | `/notifications` | Dashboard | Medium |
| 9 | Loan Products Catalogue | `/loans` | Loans | High |
| 10 | Loan Calculator | `/loans/calculator` | Loans | High |
| 11 | Apply — Personal Info | `/loans/apply/{productId}/step/1` | Loans | High |
| 12 | Apply — Financial Info | `/loans/apply/{productId}/step/2` | Loans | High |
| 13 | Apply — Documents | `/loans/apply/{productId}/step/3` | Loans | High |
| 14 | Apply — Review | `/loans/apply/{productId}/step/4` | Loans | High |
| 15 | Apply — Success | `/loans/apply/success/{applicationId}` | Loans | High |
| 16 | My Loans | `/my-loans` | Loan Mgmt | High |
| 17 | Loan Detail | `/my-loans/{loanId}` | Loan Mgmt | High |
| 18 | Repayment Schedule | `/my-loans/{loanId}/schedule` | Loan Mgmt | High |
| 19 | Application Tracker | `/my-loans/track/{applicationId}` | Loan Mgmt | Medium |
| 20 | My Documents | `/profile/documents` | Documents | Medium |
| 21 | Profile Summary | `/profile` | Profile | Medium |

### 14.2 Authentication Enhancements

**Login Page Enhancements:**
- Add "Forgot Password?" link → `/forgot-password`
- Add post-login redirect: if KYC not complete, redirect to `/onboarding/kyc`
- Add post-login redirect: if email not verified, redirect to `/verify-email`

**Register Page Enhancements:**
- After registration, show "Verification email sent" message
- Redirect to `/verify-email/{token}` on email link click

**Forgot Password Flow:**
1. User enters email → POST `/api/v1/auth/forgot-password`
2. Shows "If this email exists, a reset link has been sent" (prevent email enumeration)
3. User clicks link in email → opens `/reset-password/{token}`
4. User enters new password + confirm → POST `/api/v1/auth/reset-password`
5. On success → redirect to `/login` with success message

**KYC Onboarding Flow:**
- Multi-section form with `MudStepper` or accordion layout
- Sections: Personal Details → Address → Employment → Document Upload
- Each section validates on "Next"
- Final "Submit KYC" button calls `SubmitKycCommand`
- After submission, shows "KYC under review" status badge

### 14.3 Dashboard Home

**Layout:** Card-based grid using `MudGrid` and `MudPaper`

**Components:**
- **KYC Status Card** — Badge showing current KYC status with action button (complete KYC / under review / verified ✓)
- **Active Loans Card** — Count and total outstanding amount
- **Next EMI Card** — Next EMI due date, amount, loan number, "Pay" button (disabled until Phase 3)
- **Overdue Alert** — `MudAlert` Severity.Error if any EMIs are overdue
- **Recent Applications** — `MudList` of last 5 applications with status chips
- **Quick Actions** — "Apply for Loan", "Upload Document", "View Loans" buttons

### 14.4 Loan Application Wizard

**MudStepper Component** — 4 steps with progress tracking

**Step 1: Personal Info**
- Pre-filled from borrower profile
- Fields: Name (read-only), DOB (read-only), Phone, Email, Address
- Allow editing non-KYC fields (phone, email)
- Auto-save on "Next" (calls `UpdateApplicationStepCommand`)

**Step 2: Financial Info**
- Employment type (dropdown), Employer name, Monthly income
- Existing EMI amount, Purpose of loan
- Loan amount (with product min/max as slider bounds)
- Loan tenure (with product min/max as slider bounds)
- Live EMI preview: as user adjusts amount/tenure, show calculated EMI
- Auto-save on "Next"

**Step 3: Documents**
- Show required documents list (from product configuration)
- Each document type has an upload zone (`MudFileUpload`)
- Upload status indicators: Uploading → Uploaded ✓ → Verified ✓ / Rejected ✗
- Allow re-upload if rejected
- Show file preview (image thumbnail or PDF icon)

**Step 4: Review & Submit**
- Summary of all previous steps (read-only)
- Eligibility check result (call `CheckProductEligibilityQuery`)
- EMI calculation summary
- Guarantor list (if any)
- "Submit Application" button
- Checkbox: "I agree to the terms and conditions"

**Step 5: Success**
- Application number displayed prominently
- Status: "Submitted — Under Review"
- Links: "Track Application", "Go to Dashboard"

**UX Details:**
- Back/Forward navigation between steps
- Step validation prevents forward navigation until current step is valid
- Auto-save debounced (300ms after last change) for partially filled steps
- Skeleton loaders during data fetch
- `MudAlert` for validation errors (inline, not dialog)

### 14.5 Loan Management Screens

**My Loans Page:**
- Tab layout: Active | Pending | Closed
- Each loan as a `MudCard` with: Loan number, product name, outstanding amount, next EMI, status badge
- Click → navigate to Loan Detail

**Loan Detail Page:**
- `MudExpansionPanels` (accordion) sections:
  - **Overview** — Loan number, amount, tenure, interest rate, status, dates
  - **EMI Schedule** — `MudDataGrid` with all EMIs, color-coded by status
  - **Payment History** — Table of recorded payments (populated in Phase 3)
  - **Documents** — List of application documents
  - **Status Timeline** — `MudTimeline` showing all status changes

**Repayment Schedule Page:**
- Full `MudDataGrid` with columns: #, Due Date, EMI Amount, Principal, Interest, Outstanding, Status, Paid Date
- Color coding: Green (Paid), Yellow (Due), Red (Overdue), Grey (Upcoming)
- Summary row at bottom: Total Principal, Total Interest, Total Paid, Total Remaining

**Application Tracker:**
- `MudTimeline` showing: Draft → Submitted → Under Review → Approved/Rejected
- Each step shows timestamp and any notes
- Current status highlighted

### 14.6 MudBlazor Component Usage

| Component | Usage |
|---|---|
| `MudStepper` | Loan application wizard (4 steps) |
| `MudDataGrid` | EMI schedule, loan lists, document lists |
| `MudTimeline` | Application tracker, loan status timeline |
| `MudFileUpload` | Document upload with drag-and-drop |
| `MudAlert` | Validation errors, overdue warnings |
| `MudChip` | Status badges (Approved=Green, Rejected=Red, etc.) |
| `MudCard` / `MudPaper` | Dashboard cards, loan cards |
| `MudExpansionPanels` | Loan detail sections |
| `MudProgressLinear` | File upload progress |
| `MudSkeleton` | Loading placeholders |
| `MudBreadcrumbs` | Navigation trail in wizard and detail pages |
| `MudNumericField` | Amount and tenure inputs with formatting |
| `MudDatePicker` | Date of birth |
| `MudSelect` | Dropdowns for enums (employment type, gender, etc.) |

---

## 15. Security Considerations

### 15.1 Aadhaar Number Handling

**UIDAI Compliance Requirement:** Aadhaar numbers must NEVER be stored in plaintext.

- Accept raw Aadhaar in the API request (HTTPS encrypted in transit)
- In the command handler, immediately compute `SHA256(aadhaarNumber + salt)` and store only the hash
- Store `AadhaarLastFourDigits` separately for display purposes
- Use a per-application salt stored securely (e.g., in User Secrets or Key Vault)
- Never log the raw Aadhaar number (configure logging filters)
- Never return the hash or raw number in API responses

### 15.2 PAN Number Handling

- PAN is semi-public (used on financial documents) but should still be treated carefully
- Store in plaintext (needed for lookups and display)
- Mask in non-essential API responses: `ABCPD1234E` → `ABCP****4E`
- Unique constraint prevents duplicate PAN registrations

### 15.3 Document Security

- Files stored with UUID names (not original filenames)
- Content-type validated via magic bytes (not extension alone)
- File size enforced before reading the full stream
- Documents served via signed URLs or through the API (never direct blob access)
- Access control: only the owner and admins can download

### 15.4 Authorization Matrix

| Resource | Action | User (Owner) | User (Other) | Admin |
|---|---|---|---|---|
| Borrower Profile | View | ✅ | ❌ | ✅ |
| Borrower Profile | Edit | ✅ | ❌ | ❌ |
| Loan Products | List/View | ✅ | ✅ | ✅ |
| Loan Application | Create | ✅ (own) | ❌ | ❌ |
| Loan Application | View | ✅ (own) | ❌ | ✅ |
| Loan Application | Submit/Cancel | ✅ (own) | ❌ | ❌ |
| Loan Application | Review | ❌ | ❌ | ✅ |
| Loan | View | ✅ (own) | ❌ | ✅ |
| Document | Upload | ✅ | ❌ | ❌ |
| Document | Download | ✅ (own) | ❌ | ✅ |
| Document | Verify/Reject | ❌ | ❌ | ✅ |
| KYC | Verify/Reject | ❌ | ❌ | ✅ |

### 15.5 Input Sanitisation

- All string inputs must be trimmed and sanitised
- HTML tags stripped from all text fields (prevent XSS in admin review screens)
- SQL injection prevented by EF Core parameterized queries (no raw SQL)
- JSON fields (`PersonalInfoJson`, `FinancialInfoJson`) must be validated as valid JSON before storage

### 15.6 Logging Security

Configure structured logging to EXCLUDE:
- Aadhaar numbers (raw or hashed)
- Passwords
- JWT tokens
- File contents

Use `[LoggerMessage]` source generators (already in use) and avoid string interpolation of sensitive fields.

---

## 16. Database Seeding & Initial Data

### 16.1 Loan Products Seed Data

Seed 4 loan products on first migration:

| Code | Name | Type | Interest Rate | Processing Fee | Min Amount | Max Amount | Min Tenure | Max Tenure | Min CIBIL | Min Income | Required Docs |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `PERSONAL` | Personal Loan | Personal | 12.00% | 2.00% | ₹10,000 | ₹5,00,000 | 3 | 60 | 650 | ₹15,000 | PanCard, Aadhaar, SalarySlip |
| `BUSINESS` | Business Loan | Business | 14.00% | 2.50% | ₹50,000 | ₹25,00,000 | 6 | 84 | 700 | ₹30,000 | PanCard, Aadhaar, BankStatement, ITR |
| `EDUCATION` | Education Loan | Education | 10.50% | 1.00% | ₹25,000 | ₹10,00,000 | 6 | 120 | null | null | PanCard, Aadhaar, OfferLetter |
| `EMERGENCY` | Emergency Loan | Emergency | 15.00% | 3.00% | ₹5,000 | ₹1,00,000 | 1 | 12 | null | ₹10,000 | PanCard, Aadhaar |

**Additional product properties:**
- Personal: MinAge=21, MaxAge=60, MaxDTI=0.50, PrepaymentPenalty=2%, LatePenaltyRate=2%, GracePeriod=3 days
- Business: MinAge=25, MaxAge=65, MaxDTI=0.60, PrepaymentPenalty=3%, LatePenaltyRate=2.5%, GracePeriod=5 days
- Education: MinAge=18, MaxAge=30, MaxDTI=null, PrepaymentPenalty=0%, LatePenaltyRate=1.5%, GracePeriod=7 days
- Emergency: MinAge=18, MaxAge=60, MaxDTI=0.60, PrepaymentPenalty=0%, LatePenaltyRate=3%, GracePeriod=0 days

### 16.2 Authorization Seeding

Add new authorization policies and permissions:

```
New Permissions:
    ManageBorrowers = 1024
    ManageLoanProducts = 2048
    ManageLoanApplications = 4096
    ManageLoans = 8192
    ManageDocuments = 16384
    ViewAdminDashboard = 32768

Policy Mappings:
    "CanManageBorrowers" → ManageBorrowers permission
    "CanManageLoanApplications" → ManageLoanApplications permission
    "CanManageLoans" → ManageLoans permission
    "CanViewAdminDashboard" → ViewAdminDashboard permission

Role-Permission Mappings:
    Administrator → all new permissions
    Manager → ManageLoanApplications, ManageLoans, ManageDocuments, ViewAdminDashboard
    User → (no admin permissions)
```

---

## 17. Testing Strategy

### 17.1 Unit Tests

| Test Class | What to Test | Key Assertions |
|---|---|---|
| `EmiCalculationTests` | EMI formula accuracy | Given ₹1,00,000 at 12% for 12 months → EMI = ₹8,884.88; Total Interest = ₹6,618.56 |
| `EmiCalculationTests` | Schedule generation | Sum of all PrincipalComponents == PrincipalAmount; Last EMI zeros out balance |
| `EmiCalculationTests` | Edge cases | 1-month tenure; very large amounts (₹10Cr); very small amounts (₹1,000); 0% interest |
| `EmiCalculationTests` | Rounding | All amounts rounded to 2 decimal places; no floating-point drift |
| `ApplicationStatusTransitionTests` | Valid transitions | Draft→Submitted ✅; Submitted→UnderReview ✅; UnderReview→Approved ✅ |
| `ApplicationStatusTransitionTests` | Invalid transitions | Rejected→Approved ❌ (throws); Cancelled→Submitted ❌ (throws) |
| `LoanStatusTransitionTests` | Valid transitions | PendingDisbursement→Active ✅; Active→Closed ✅ |
| `LoanStatusTransitionTests` | Invalid transitions | Closed→Active ❌; WrittenOff→Active ❌ |
| `BorrowerDomainTests` | KYC transitions | Pending→Submitted ✅; Submitted→Verified ✅; Rejected→Pending ✅ (re-submit) |
| `BorrowerDomainTests` | Eligibility check | Verified borrower → can apply; Pending borrower → cannot apply |
| `LoanProductEligibilityTests` | Eligibility rules | Income below min → ineligible; CIBIL below min → ineligible; Age outside bounds → ineligible |
| `LoanProductEligibilityTests` | DTI calculation | Existing EMI ₹10,000 + Proposed ₹5,000 / Income ₹30,000 = 0.50 → at threshold |
| `LateFeeCalculationTests` | Fee formula | 10 days overdue, 2% annual penalty → correct fee; Grace period respected |
| `ForeclosureCalculationTests` | Foreclosure amount | Outstanding + Accrued Interest + Penalty + Overdue Fees = Total |
| `CreateBorrowerCommandHandlerTests` | Handler logic | Creates borrower, saves via UoW, returns DTO |
| `CreateLoanApplicationCommandHandlerTests` | Handler logic | Validates product bounds, KYC status, creates application |
| `SubmitApplicationCommandHandlerTests` | Handler logic | Validates required docs, transitions status |
| `ReviewApplicationCommandHandlerTests` | Handler logic | Approve → creates loan + EMIs; Reject → sets reason |
| `CreateLoanCommandHandlerTests` | Handler logic | Creates loan + N EMI records in transaction |
| `ValidatorTests` | PAN format | "ABCPD1234E" ✅; "12345" ❌; "abcpd1234e" ❌ (lowercase) |
| `ValidatorTests` | Phone format | "+919876543210" ✅; "9876543210" ❌ (no prefix); "+911234567890" ❌ (starts with 1) |
| `ValidatorTests` | PIN code | "560001" ✅; "012345" ❌ (starts with 0); "56000" ❌ (5 digits) |

### 17.2 Integration Tests

| Test Class | Flow | Assertions |
|---|---|---|
| `BorrowerOnboardingTests` | Register → Create Borrower → Submit KYC → Admin Verifies | Borrower KycStatus == Verified |
| `LoanApplicationFlowTests` | Create Draft → Save Steps → Upload Docs → Submit → Admin Review → Approve | Application Status == Approved, Loan created |
| `LoanApplicationFlowTests` | Create Draft → Submit (missing docs) → 422 error | Error lists missing document types |
| `LoanApplicationFlowTests` | Create Draft → Cancel | Status == Cancelled |
| `LoanApplicationFlowTests` | Admin Reject → User creates new application | New application allowed |
| `LoanCreationTests` | Approve application → Loan created with correct EMI schedule | EMI count == tenure; amounts correct |
| `ForeclosureTests` | Get foreclosure quote → correct amounts | Outstanding + penalty calculated |
| `ConcurrencyTests` | Two admins try to pick up same application | First succeeds, second gets 409 |
| `AuthorizationTests` | User A tries to view User B's application | 403 Forbidden |
| `AuthorizationTests` | Non-admin tries admin endpoint | 403 Forbidden |
| `DocumentUploadTests` | Upload valid PDF → 201 Created | Document record created, file stored |
| `DocumentUploadTests` | Upload 6MB file → 413 error | File size limit enforced |
| `DocumentUploadTests` | Upload .exe renamed to .pdf → 415 error | Magic bytes check catches it |

### 17.3 API Client Tests

Add to `VelocityCredit.ApiClient.Tests`:

| Test | Description |
|---|---|
| `BorrowerApiClientTests` | `CreateBorrowerAsync()` → correct HTTP call, deserialization |
| `LoanProductsApiClientTests` | `GetProductsAsync()` → correct pagination handling |
| `ApplicationsApiClientTests` | `SubmitApplicationAsync()` → handles 422 errors correctly |
| `LoansApiClientTests` | `GetMyLoansAsync()` → returns `PagedResult<LoanSummaryDto>` |

### 17.4 UI Tests

Add to `VelocityCredit.Ui.Tests`:

| Test | Description |
|---|---|
| `KycOnboardingTests` | Form renders without WCAG violations; all fields accessible |
| `LoanWizardTests` | Stepper renders 4 steps; navigation works; validation messages display |
| `DashboardTests` | Dashboard renders cards; skeleton loaders appear during fetch |
| `LoanDetailTests` | EMI schedule grid renders; timeline shows status changes |
| `DocumentUploadTests` | File upload component renders; drag-and-drop accessible |

---

## 18. Performance & Scalability

### 18.1 Query Performance

| Query | Expected Volume | Optimization |
|---|---|---|
| Dashboard summary | Called on every login | Denormalized fields on Loan (NextEmiDueDate, OverdueEmiCount) to avoid joining EMI table |
| My Loans list | Per-user, small dataset | Index on `(BorrowerId, Status)` |
| Admin application queue | Could grow to thousands | Index on `Status`, `SubmittedAt`; paginated with keyset pagination for large datasets |
| EMI schedule | Per-loan, up to 120 EMIs | Index on `(LoanId, InstallmentNumber)`; loaded eagerly with loan |
| Overdue EMI detection (background job) | Across all active loans | Index on `(DueDate, Status)` for efficient scan |

### 18.2 Bulk Operations

- **EMI schedule creation:** Insert up to 120 EMI records per loan. Use `AddRangeAsync()` for batch insert.
- **Overdue EMI update:** Daily job updates EMI statuses. Use `ExecuteUpdateAsync()` (EF Core 7+) for bulk updates without loading entities.
- **Late fee recalculation:** Calculate on-demand (when EMI is accessed), not proactively for all EMIs.

### 18.3 Caching Strategy

| Data | Cache | TTL | Invalidation |
|---|---|---|---|
| Active loan products | In-memory (`IMemoryCache`) | 5 minutes | On product CRUD |
| EMI calculation (for same inputs) | In-memory | 10 minutes | Automatic (TTL) |
| Borrower profile | No cache | — | Changes too frequently during onboarding |
| Dashboard summary | No cache | — | Must be real-time |

---

## 19. Observability & Monitoring

### 19.1 Structured Logging

Key events to log (using existing `ILogger` pattern):

| Event | Level | Data |
|---|---|---|
| Borrower created | Information | UserId, BorrowerId |
| KYC submitted | Information | BorrowerId |
| KYC verified/rejected | Information | BorrowerId, AdminId, Decision |
| Application created | Information | ApplicationNumber, BorrowerId, ProductId, Amount |
| Application submitted | Information | ApplicationNumber |
| Application status change | Information | ApplicationNumber, FromStatus, ToStatus, AdminId |
| Loan created | Information | LoanNumber, ApplicationNumber, Amount, Tenure |
| Loan disbursed | Information | LoanNumber, Amount |
| Document uploaded | Information | DocumentId, OwnerId, Type, Size |
| Document magic bytes mismatch | Warning | FileName, ClaimedType, ActualType |
| Concurrency conflict | Warning | EntityType, EntityId, UserId |
| Authorization failure | Warning | UserId, Resource, Action |
| EMI calculation error | Error | Amount, Rate, Tenure, Exception |

### 19.2 Health Checks

Extend existing health checks:
- Database connectivity (already exists)
- Document storage accessibility (new: check write access to uploads directory)

### 19.3 OpenTelemetry Metrics (via Aspire)

The existing Aspire setup provides automatic metrics. Phase 2 adds custom metrics:

| Metric | Type | Description |
|---|---|---|
| `velocity.applications.created` | Counter | Applications created (by product type) |
| `velocity.applications.approved` | Counter | Applications approved |
| `velocity.applications.rejected` | Counter | Applications rejected |
| `velocity.loans.active` | Gauge | Currently active loans |
| `velocity.loans.total_outstanding` | Gauge | Total outstanding amount across all loans |

---

## 20. Implementation Order & Dependencies

### Phase 2 Sub-Phase Ordering

Implement in this order to minimize blocking dependencies:

```
Sub-Phase 2A: Domain Model & Enums (Week 1)
    1. Create all enums in Domain/Enums/
    2. Create all entity classes in Domain/Entities/Lending/
    3. Add domain methods to entities
    4. Write unit tests for domain logic (EMI calculation, status transitions, eligibility)

Sub-Phase 2B: Infrastructure — Data Access (Week 1-2)
    5. Create EF Core configurations for all entities
    6. Add DbSet properties to ApplicationDbContext
    7. Create repository interfaces in Application/Abstractions/
    8. Implement repositories in Infrastructure/Repositories/
    9. Update IUnitOfWork and UnitOfWork
    10. Create database migration (AddLendingEntities)
    11. Create seed data migration (SeedLoanProducts)
    12. Implement LocalFileDocumentStorageService

Sub-Phase 2C: Application Layer — Handlers (Week 2-3)
    13. Create DTOs in Contracts/Lending/
    14. Create command handlers (Borrower profile, KYC)
    15. Create command handlers (Loan application CRUD, submit)
    16. Create command handlers (Admin review, loan creation)
    17. Create query handlers (Products, Calculator, Eligibility)
    18. Create query handlers (Applications, Loans, Schedule)
    19. Create query handlers (Dashboard, Documents)
    20. Create FluentValidation validators for all commands
    21. Implement TransactionBehavior
    22. Write unit tests for all handlers

Sub-Phase 2D: API Layer (Week 3-4)
    23. Create BorrowerController
    24. Create LoanProductsController
    25. Create ApplicationsController
    26. Create LoansController
    27. Create DocumentsController
    28. Create DashboardController
    29. Add admin endpoints to AdminApi
    30. Update authorization policies and permissions
    31. Write integration tests for all endpoints

Sub-Phase 2E: Frontend — Auth & Onboarding (Week 4-5)
    32. Enhance Login page (forgot password link)
    33. Enhance Register page (email verification)
    34. Create Forgot Password page
    35. Create Reset Password page
    36. Create Email Verification page
    37. Create KYC Onboarding page

Sub-Phase 2F: Frontend — Loan Flow (Week 5-6)
    38. Create Dashboard Home page
    39. Create Loan Products Catalogue page
    40. Create Loan Calculator page
    41. Create Loan Application Wizard (4-step MudStepper)
    42. Create Application Success page
    43. Create My Loans page
    44. Create Loan Detail page
    45. Create Repayment Schedule page
    46. Create Application Tracker page
    47. Write UI tests
```

### Dependency Graph

```
Enums ← Entities ← EF Configs ← Migrations
                  ← Repository Interfaces ← Repository Implementations ← UnitOfWork
                                           ← Command/Query Handlers ← Validators
                                                                     ← Controllers
                                                                     ← Frontend Pages
DTOs (can be built in parallel with handlers)
Tests (at each sub-phase)
```

---

## 21. Corner Cases & Known Risks

### 21.1 Critical Corner Cases

| # | Scenario | Risk | Mitigation |
|---|---|---|---|
| 1 | User creates multiple draft applications for the same product | Data clutter, confusion | Allow it — user may want to compare options. Show active drafts on dashboard. |
| 2 | Admin approves application but product is deactivated before disbursement | Loan terms reference inactive product | Copy all product terms to the Loan entity at creation time. Loan is self-contained. |
| 3 | Borrower updates profile after application submission | Application data becomes stale | Application stores a snapshot of borrower info (PersonalInfoJson). Borrower profile changes do NOT affect submitted applications. |
| 4 | Two admins approve/reject the same application simultaneously | Data inconsistency | Optimistic concurrency (RowVersion) prevents this. Second request gets 409. |
| 5 | Application approved, loan created, but EMI generation fails mid-way | Partial loan with incomplete schedule | Wrap in transaction (TransactionBehavior). All-or-nothing. |
| 6 | File upload succeeds to storage but database insert fails | Orphaned blob | Catch exception, delete blob, rethrow. Or implement a cleanup job for orphaned blobs. |
| 7 | User submits KYC, then registers with same PAN from different account | Duplicate identity | Unique constraint on PAN catches this. Return clear error message. |
| 8 | Loan amount precision issues (₹1,00,000.005) | Incorrect calculations | Round all inputs to 2 decimal places on entry. Use `decimal(18,2)` in DB. |
| 9 | EMI due date falls on a weekend/holiday | Late fee confusion | Due dates are calendar dates, not business days. Payments can be made before the due date. No holiday adjustment (industry standard for most Indian lenders). |
| 10 | Large number of concurrent application submissions | Database sequence contention | SQL Server sequences handle concurrency well with `NO CACHE`. Monitor under load. |
| 11 | Borrower changes PAN after KYC verification | KYC invalidation | When PAN changes, KycStatus reverts to Pending. Existing applications are unaffected. |
| 12 | Application expires (30 days after approval) but borrower tries to proceed | Invalid state | Check `IsExpired()` on every access. Return 422 "Application has expired. Please apply again." |

### 21.2 Known Risks

| Risk | Probability | Impact | Mitigation |
|---|---|---|---|
| EMI rounding errors accumulate over long tenures (120 months) | Medium | Low (₹0.01-₹0.10 difference) | Last EMI adjustment ensures exact closure |
| Aadhaar hash collision (SHA-256) | Extremely Low | Low | SHA-256 collision is practically impossible. No mitigation needed. |
| Document storage fills up (local FS) | Medium (dev only) | Medium | Production uses Azure Blob. Dev: monitor disk space, clean old test uploads. |
| Background job for EMI status updates not implemented in Phase 2 | High | Medium | Implement status checks on-access (query time). Add background job in Phase 3. |
| Email sending not implemented in Phase 2 | High | Low | Log "email would be sent" messages. Actual email integration (SendGrid) in Phase 3. |

---

## 22. Recommendations

### 22.1 Architecture Recommendations

1. **Implement `TransactionBehavior` early** — It's needed for `CreateLoanFromApplicationCommand` and `CompleteForeclosureCommand`. Without it, partial state corruption is possible.

2. **Use `DateOnly` for date-only fields** — `DateOfBirth`, `DueDate` should use `DateOnly` (not `DateTime`) to avoid timezone issues. EF Core 8+ supports `DateOnly` natively with SQL Server `date` column.

3. **Create a `LendingDomainService`** — For complex multi-entity operations (e.g., loan creation with EMI schedule), use a domain service rather than putting all logic in the entity or command handler. This keeps entities focused and handlers thin.

4. **Implement outbox pattern for cross-cutting events** — When an application is approved, multiple things should happen (create loan, send notification, update dashboard). Use domain events (MediatR `INotification`) to decouple these. This is not a full outbox pattern but uses MediatR's notification mechanism.

5. **Consider using `INotification` for status changes** — When application status changes, publish a `LoanApplicationStatusChangedEvent`. Handlers can then independently update dashboards, send notifications, log audit entries, etc.

### 22.2 Data Modeling Recommendations

6. **Denormalize sparingly but strategically** — The `Loan.NextEmiDueDate` and `Loan.OverdueEmiCount` fields avoid expensive JOINs on the dashboard. Update them atomically when EMI status changes.

7. **Use JSON columns for flexible data** — `PersonalInfoJson` and `FinancialInfoJson` on `LoanApplication` allow the wizard to evolve without schema changes. But define clear JSON schemas (document them) and validate on submit.

8. **Application numbers should be human-friendly** — The format `VC-20260412-00042` is readable over phone calls with customer support. Important for a lending platform.

9. **Consider an `AuditableEvent` base class** — For `ApplicationStatusHistory` and `LoanStatusHistory`, create a lightweight base class with just `Id` and `CreatedAtUtc` (no soft-delete, no modification tracking). These records are append-only.

### 22.3 Security Recommendations

10. **Never return internal IDs in error messages** — Error messages like "Borrower {id} not found" leak GUIDs. Use generic messages: "Borrower not found".

11. **Implement request correlation IDs** — Add a correlation ID to every API request (via middleware) for end-to-end tracing. Aspire already provides this via OpenTelemetry.

12. **Add CAPTCHA to public endpoints** — Forgot password and EMI calculator are public. Protect against abuse with rate limiting (minimum) and CAPTCHA (recommended) when deployed to production.

13. **Consider field-level encryption for sensitive data** — Beyond Aadhaar hash, consider encrypting PAN numbers at rest using `IDataProtector`. This provides defense-in-depth against database breaches.

### 22.4 Testing Recommendations

14. **Create a `LendingTestFixture`** — Base test class with pre-seeded loan products, a verified borrower, and helper methods for common operations (create application, approve, etc.). This reduces test setup boilerplate significantly.

15. **Use `Bogus` library for test data** — `Bogus` v35.6.1 is already in `Directory.Packages.props`. Use it to generate realistic Indian names, addresses, PAN numbers, phone numbers in tests. Better than `AutoFixture` for domain-specific data.

16. **Test EMI calculations against a known reference** — Use an online EMI calculator (e.g., BankBazaar) to generate expected values for test assertions. Include at least 5 different amount/rate/tenure combinations.

17. **Test all status transitions exhaustively** — Create a matrix test that tries every possible from-to status combination and asserts either success or the correct exception.

### 22.5 Frontend Recommendations

18. **Implement auto-save with debouncing** — The loan wizard should auto-save after 300ms of inactivity (not on every keystroke). Use a debounce timer in the Blazor component.

19. **Show a confirmation dialog before destructive actions** — Cancelling an application, deleting a guarantor should show a MudBlazor `MudDialog` confirmation.

20. **Implement optimistic UI updates** — Show success state immediately on submit, then revert if the API call fails. This makes the UI feel faster.

21. **Add print/export for EMI schedule** — Borrowers often need a printed schedule for tax purposes. Add a "Print" button that formats the schedule for A4 paper.

### 22.6 Operational Recommendations

22. **Implement a daily background job for EMI status updates** — Although Phase 2 can check on-access, a background job is more reliable for:
    - Transitioning Upcoming → Due (on due date)
    - Transitioning Due → Overdue (after due date)
    - Recalculating late fees
    - This can be a simple `IHostedService` with a daily timer.

23. **Add database indexes for reporting queries** — Even though full analytics are Phase 5, add indexes now that will support future reporting:
    - `LoanApplication(SubmittedAt, Status)` — for date-range queries
    - `Loan(DisbursedAt, Status)` — for disbursement volume queries
    - `Emi(PaidAt)` — for collection tracking

24. **Plan for data migration** — If any test/demo data is created during development, plan for cleaning it before production. Use a migration or seed script that is environment-aware.

---

## 23. Glossary

| Term | Definition |
|---|---|
| **Aadhaar** | 12-digit unique identity number issued by UIDAI (Government of India) |
| **CIBIL Score** | Credit score (300-900) maintained by TransUnion CIBIL, used to assess creditworthiness |
| **DTI** | Debt-to-Income Ratio — total monthly debt payments divided by gross monthly income |
| **EMI** | Equated Monthly Installment — fixed monthly payment by borrower to lender |
| **Foreclosure** | Early closure of a loan before the end of tenure, usually with a prepayment penalty |
| **KYC** | Know Your Customer — identity verification process required by RBI regulations |
| **NPA** | Non-Performing Asset — a loan classified as defaulted (90+ days past due per RBI norms) |
| **PAN** | Permanent Account Number — 10-character alphanumeric identifier issued by Income Tax department |
| **Reducing Balance** | Interest calculation method where interest is charged on the outstanding principal only |
| **TOTP** | Time-based One-Time Password — used for 2-factor authentication (Phase 6) |
| **UoW** | Unit of Work — design pattern that groups database operations into a single transaction |
| **Write-off** | Accounting action where a loan is removed from the balance sheet as uncollectable |

---

**Document Version:** 1.0
**Created:** 2026-04-12
**Last Updated:** 2026-04-12
**Author:** Velocity Credit Development Team
