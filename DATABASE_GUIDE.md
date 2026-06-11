# DATABASE GUIDE

> **LoanFlow Platform** — Complete Database Reference  
> Engine: Microsoft SQL Server · ORM: Entity Framework Core 10 · Pattern: Code-First with Migrations

---

## Table Inventory

### Identity & Auth

| Table | Entity Class | Purpose |
|---|---|---|
| `Users` | `ApplicationUser` | All registered users (borrowers + admins) |
| `Roles` | `ApplicationRole` | System roles (Borrower, Manager, Admin, etc.) |
| `UserRoles` | `UserRole` | Many-to-many: users ↔ roles |
| `Permissions` | `ApplicationPermission` | Granular permission definitions |
| `RolePermissions` | `RolePermission` | Many-to-many: roles ↔ permissions |
| `UserPermissions` | `UserPermission` | Direct user-level permission grants (bypass role) |
| `EmailConfirmationTokens` | `EmailConfirmationToken` | Time-limited email verification tokens |
| `PasswordResetTokens` | `PasswordResetToken` | Time-limited password reset tokens |

### Lending

| Table | Entity Class | Purpose |
|---|---|---|
| `Borrowers` | `Borrower` | KYC profiles, employment, income, CIBIL score |
| `LoanProducts` | `LoanProduct` | Product catalog (interest rate, tenure, limits) |
| `LoanApplications` | `LoanApplication` | Loan requests submitted by borrowers |
| `ApplicationStatusHistory` | `ApplicationStatusHistory` | Audit trail of application status changes |
| `Loans` | `Loan` | Active/closed loans (created from approved applications) |
| `Emis` | `Emi` | Installment schedule (one row per EMI installment) |
| `LoanStatusHistory` | `LoanStatusHistory` | Audit trail of loan status changes |
| `Documents` | `Document` | File references for uploaded KYC/income documents |
| `Guarantors` | `Guarantor` | Guarantor information linked to applications |
| `BureauCheckHistory` | `BureauCheckHistory` | Every bureau API call and result |

### Payments

| Table | Entity Class | Purpose |
|---|---|---|
| `Payments` | `Payment` | All payment records (EMI, foreclosure, auto-debit) |
| `PaymentStatusHistory` | `PaymentStatusHistory` | Status audit trail per payment |
| `DisbursementTransfers` | `DisbursementTransfer` | Razorpay payout records for loan disbursements |
| `AutoDebitMandates` | `AutoDebitMandate` | Razorpay subscriptions for recurring EMI collection |
| `Refunds` | `Refund` | Payment refund records |
| `Disputes` | `Dispute` | Payment disputes with Razorpay |
| `WebhookEvents` | `WebhookEvent` | Raw Razorpay webhook audit log |
| `MerchantFundingLedger` | `MerchantFundingLedger` | Merchant fund balance for pre-disbursement checks |

### Analytics

| Table | Entity Class | Purpose |
|---|---|---|
| `TransactionLogs` | `TransactionLog` | Uploaded CSV transaction files (metadata) |
| `TransactionRecords` | `TransactionRecord` | Individual transactions parsed from CSVs |
| `FinancialStatements` | `FinancialStatement` | Aggregated income/expense summaries |

### Notifications

| Table | Entity Class | Purpose |
|---|---|---|
| `Notifications` | `Notification` | In-app notification queue |

### AI

| Table | Entity Class | Purpose |
|---|---|---|
| `CreditAssessments` | `CreditAssessment` | ONNX model credit scoring results |
| `LoanRecommendations` | `LoanRecommendation` | Product recommendation results per borrower |
| `ChatConversations` | `ChatConversation` | Chatbot conversation sessions |
| `ChatMessages` | `ChatMessage` | Individual messages within a conversation |
| `AnomalyAlerts` | `AnomalyAlert` | Detected transaction anomalies |
| `FinancialHealthAssessments` | `FinancialHealthAssessment` | Holistic financial health scores |

### Admin

| Table | Entity Class | Purpose |
|---|---|---|
| `AdminAuditLogs` | `AdminAuditLog` | Every admin action with before/after state |
| `ReconciliationReports` | `ReconciliationReport` | Daily reconciliation run summaries |
| `ReconciliationItems` | `ReconciliationItem` | Individual reconciliation line items |
| `DashboardSnapshots` | `DashboardSnapshot` | Pre-computed dashboard metrics (hourly) |
| `AdminNotificationPreferences` | `AdminNotificationPreference` | Per-admin notification settings |
| `Products` | `Product` | Generic product catalog (separate from LoanProducts) |

---

## Entity Relationships

```
ApplicationUser ──────────────────────────────────────────────────────────────────
    │  ╔═══════════════╗    ╔══════════════╗    ╔══════════════════╗
    │  ║  UserRole     ║    ║ UserPermission║    ║ UserTokens       ║
    │  ║ (junction)   ║    ║ (direct grant)║    ║ (refresh tokens) ║
    │  ╚═══════════════╝    ╚══════════════╝    ╚══════════════════╝
    │
    │ [1:1]
    ▼
Borrower
    │ [1:*]
    ├──────────► LoanApplication ──[1:1]──► Loan
    │                │                       │ [1:*]
    │                │ [1:*]                 ├──────► Emi
    │                ▼                       │ [1:*]
    │            Document                   ├──────► LoanStatusHistory
    │                                        │ [1:*]
    │            Guarantor [0:*]            ├──────► Payment
    │                                        │            │ [1:*]
    │            ApplicationStatusHistory    │            ├──► PaymentStatusHistory
    │            [1:*]                       │            ├──► Refund
    │                                        │            └──► Dispute
    │            BureauCheckHistory [1:*]   │
    │                                        │ [1:1?]
    │ [1:*]                                 └──────► AutoDebitMandate
    ├──────────► CreditAssessment
    ├──────────► LoanRecommendation
    └──────────► ChatConversation ──[1:*]──► ChatMessage

LoanApplication ──[*:1]──► LoanProduct
Loan ────────────[*:1]──► LoanProduct (denormalized reference)
Loan ──[1:1?]──► DisbursementTransfer

ApplicationRole ──[*:*]──► ApplicationPermission  (via RolePermission junction)

TransactionLog ──[1:*]──► TransactionRecord

ReconciliationReport ──[1:*]──► ReconciliationItem
```

---

## Key Design Decisions

### 1. Soft Delete Everywhere

All entities implementing `ISoftDeletable` are **never hard-deleted**:
```sql
-- Logical delete stored as:
IsDeleted = 1
DeletedAtUtc = '2026-06-11T07:00:00Z'
DeletedBy = 'admin-user-id'

-- EF Core global query filter automatically adds:
WHERE IsDeleted = 0
-- to every LINQ query against these tables
```

### 2. Audit Trail Automatically Applied

All entities implementing `IAuditable` get automatic audit stamps:
```sql
CreatedAtUtc  -- Set on INSERT
CreatedBy     -- Set on INSERT (userId from JWT)
ModifiedAtUtc -- Set on UPDATE
ModifiedBy    -- Set on UPDATE (userId from JWT)
```

No developer needs to set these manually — `SaveChangesAsync()` does it.

### 3. Product Terms Copied at Loan Creation

When a Loan is created from an approved LoanApplication:
```
Loan.InterestRatePerAnnum  ← copied from LoanProduct.InterestRatePerAnnum AT CREATION TIME
Loan.TenureMonths          ← copied from LoanApplication.ApprovedTenureMonths
```

**Why?** If the LoanProduct's interest rate changes later, existing loans must not be affected. The Loan entity is the single source of truth for its own terms.

### 4. EMI Schedule Generated in Code, Stored in DB

The reducing-balance calculation runs in C# (`Loan.GenerateEmiSchedule()`), generating one `Emi` row per installment:
```sql
Emis (LoanId, InstallmentNumber, DueDate, TotalAmount, PrincipalComponent, 
      InterestComponent, RemainingBalance, Status)
```

Stored for: fast querying, historical reference, payment matching without recalculation.

### 5. Denormalized Outstanding Fields on Loan

```
Loan.OutstandingPrincipal  -- Decremented after each EMI payment
Loan.OutstandingAmount     -- Total remaining payable
Loan.PaidEmiCount          -- Incremented after each payment
Loan.OverdueEmiCount       -- Updated by EmiStatusUpdateJob daily
```

**Why denormalized?** Dashboard and loan listing pages need these values instantly without aggregating across the Emis table on every request.

---

## CRUD Flow Examples

### Create Borrower

```
POST /api/v1/borrowers (with JWT)
    ↓
CreateBorrowerCommandHandler
    ↓
Validates: no existing Borrower for this UserId
    ↓
new Borrower {
    UserId = currentUser.UserId,
    AadhaarNumberHash = SHA256(aadhaarInput + salt),  // Never store raw
    AadhaarLastFourDigits = aadhaarInput[^4..],
    KycStatus = KycStatus.Pending,
    ...
}
    ↓
_borrowerRepository.Add(borrower)
    ↓
_unitOfWork.SaveChangesAsync()  // → ApplyAuditing() sets CreatedAtUtc
    ↓
INSERT INTO Borrowers (Id, UserId, FirstName, ..., KycStatus, CreatedAtUtc, CreatedBy, IsDeleted)
VALUES (@id, @userId, @firstName, ..., 'Pending', @now, @currentUserId, 0)
```

### Approve Loan Application

```
POST /api/admin/v1/applications/{id}/approve (Admin only)
    ↓
ApproveLoanApplicationCommandHandler
    ↓
1. Load LoanApplication (EF + LoanProduct navigation)
2. application.Approve(adminId, approvedAmount, approvedTenure)
   → ApplicationStatus = Approved
   → raises domain event (not yet published)
3. loanNumber = GenerateLoanNumber()  // VCL-{YYYYMMDD}-{seq}
4. loan = Loan.Create(application, loanProduct, loanNumber)
5. emis = loan.GenerateEmiSchedule()  // Reducing-balance math
6. _loanRepository.Add(loan)
7. _emiRepository.AddRange(emis)
8. SaveChangesAsync()
    ↓
INSERT INTO Loans (...) VALUES (...)
INSERT INTO Emis (...) VALUES (...) x TenureMonths rows
UPDATE LoanApplications SET Status='Approved' WHERE Id=@id
```

### Record EMI Payment

```
POST /api/v1/payments/verify (after Razorpay checkout)
    ↓
VerifyPaymentCommandHandler
    ↓
1. Compute HMAC-SHA256(razorpayOrderId + "|" + razorpayPaymentId, webhookSecret)
2. Compare to razorpaySignature — reject if mismatch
3. Load Payment by RazorpayOrderId
4. Load Emi by Payment.EmiId
5. Load Loan by Emi.LoanId
6. payment.MarkCaptured(razorpayPaymentId)    // Status = Captured
7. emi.MarkPaid(payment.CapturedAt!.Value)    // EmiStatus = Paid
8. loan.UpdateOutstandingAfterPayment(emi.PrincipalComponent, emi.InterestComponent)
9. if loan.OutstandingPrincipal <= 0: loan auto-closes
10. SaveChangesAsync()
    ↓
UPDATE Payments SET Status='Captured', RazorpayPaymentId=@id, CapturedAt=@now
UPDATE Emis SET Status='Paid', PaidAt=@now
UPDATE Loans SET OutstandingPrincipal=@newPrincipal, PaidEmiCount=@count
```

---

## Query Lifecycle

### GetBorrowerDashboardQuery

```sql
-- Loan summary cards on dashboard
SELECT l.Id, l.LoanNumber, l.Status, l.OutstandingAmount, l.NextEmiDueDate,
       l.PaidEmiCount, l.TenureMonths,
       lp.Name AS ProductName,
       (SELECT TOP 1 e.DueDate FROM Emis e WHERE e.LoanId = l.Id 
        AND e.Status = 'Upcoming' ORDER BY e.DueDate) AS NextEmiDate
FROM Loans l
JOIN LoanProducts lp ON l.LoanProductId = lp.Id
WHERE l.BorrowerId = @borrowerId
AND l.IsDeleted = 0      -- ← added by EF global query filter
ORDER BY l.CreatedAtUtc DESC
```

### GetCreditAssessmentQuery

```sql
SELECT TOP 1 *
FROM CreditAssessments
WHERE BorrowerId = @borrowerId
AND IsDeleted = 0
ORDER BY AssessedAtUtc DESC
```

---

## Indexes

EF Configuration files set indexes. Key ones:
```
Users: IX_Users_Email (unique)
Borrowers: IX_Borrowers_UserId (unique), IX_Borrowers_PanNumber
LoanApplications: IX_LoanApplications_BorrowerId, IX_LoanApplications_Status
Loans: IX_Loans_BorrowerId, IX_Loans_Status, IX_Loans_LoanNumber (unique)
Emis: IX_Emis_LoanId, IX_Emis_DueDate (for EmiReminderJob)
Payments: IX_Payments_RazorpayOrderId (unique), IX_Payments_LoanId
WebhookEvents: IX_WebhookEvents_RazorpayEventId (idempotency)
```

---

## Running Migrations

```bash
# View pending migrations
dotnet ef migrations list \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api

# Create migration
dotnet ef migrations add AddNewField \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api

# Apply to database
dotnet ef database update \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api

# Rollback one migration
dotnet ef database update PreviousMigrationName \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api
```

---

*Database schema is maintained via EF Core Code-First migrations. All migration files are in `src/VelocityCredit.Infrastructure/Persistence/Migrations/`.*
