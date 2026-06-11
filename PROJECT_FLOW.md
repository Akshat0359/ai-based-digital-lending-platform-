# PROJECT FLOW

> **LoanFlow** — AI-Powered Lending Platform  
> End-to-end flow documentation for developers

---

## 1. Startup Sequence

```
AppHost (Aspire) starts
    │
    ├─► Provision SQL Server (Docker container OR local SQL Express)
    │
    ├─► Start VelocityCredit.Api
    │       │
    │       ├─ WebApplication.CreateBuilder()
    │       ├─ AddServiceDefaults()          ← OpenTelemetry, health checks, service discovery
    │       ├─ AddInfrastructure()           ← DB, JWT, repositories, services
    │       │       ├─ AddDatabase()         ← EF Core with SQL Server + retry policy
    │       │       ├─ AddAuthenticationServices()  ← JWT Bearer middleware
    │       │       ├─ AddRepositories()     ← Scoped repository registrations
    │       │       ├─ AddPhase3Services()   ← Razorpay, parsers, 8 background jobs
    │       │       ├─ AddPhase4AiServices() ← ONNX engines, Semantic Kernel chatbot
    │       │       └─ AddPhase5AdminServices() ← Admin jobs, dashboard
    │       │
    │       ├─ AddMediatR() + Behaviors (Validation → Idempotency → Transaction → Performance)
    │       ├─ AddFluentValidation()
    │       ├─ AddAuthorization() + custom policies
    │       ├─ AddApiVersioning()
    │       ├─ AddHealthChecks() → SQL Server + DB Context + Razorpay + AI + queues
    │       ├─ AddRateLimiter() → bureau-check: 3/min per user
    │       ├─ AddOpenApi() + Scalar UI
    │       │
    │       └─ app.Build() → middleware pipeline:
    │               GlobalExceptionHandlerMiddleware
    │               OpenApi + Scalar (dev only)
    │               HttpsRedirection
    │               CORS (AllowBlazorWasm)
    │               UseAuthentication
    │               UseAuthorization
    │               UseRateLimiter
    │               MapControllers
    │               MapHealthChecks (/health, /health/ready, /health/live, /health/razorpay, /health/ai)
    │               MapDefaultEndpoints
    │
    ├─► Start VelocityCredit.AdminApi (same pattern, separate port)
    │
    ├─► Start VelocityCredit.Web (Blazor WASM dev server)
    │       └─ API URL injected by Aspire via WithReference(api)
    │
    └─► Start VelocityCredit.AdminWeb
            └─ Admin API URL + regular API URL injected by Aspire
```

**Background Jobs (auto-start after DI wires up):**

| Job | Cadence | Purpose |
|---|---|---|
| `EmiStatusUpdateJob` | Daily | Mark EMIs as Overdue when due date passed |
| `StalePaymentCleanupJob` | Every 30 min | Expire uncommitted payment orders |
| `NotificationProcessorJob` | Every 5 min | Send pending notifications |
| `EmiReminderJob` | Daily | Send EMI due reminders 3 days before |
| `DisbursementPollingJob` | Every 10 min | Poll Razorpay for disbursement status |
| `BalanceSnapshotJob` | Daily | Snapshot outstanding balances |
| `RefundReconcileJob` | Every hour | Reconcile refunds with Razorpay |
| `MandateStuckJob` | Every hour | Unstick pending auto-debit mandates |
| `NpaClassificationJob` | Daily | Classify 90+ days overdue loans as NPA |
| `ReconciliationJob` | Daily | Full payment reconciliation |
| `AdminAlertJob` | Every 15 min | Send admin alerts for anomalies |
| `AuditLogArchiveJob` | Weekly | Archive old audit logs |
| `DashboardSnapshotJob` | Every hour | Pre-compute dashboard metrics |

---

## 2. User Flow — Customer Journey

### 2a. Registration & Authentication

```
User visits app
    │
    └─► POST /api/v1/authentication/register
            │
            ├─ FluentValidation checks email format, password policy (8+ chars)
            ├─ ValidationBehavior runs in MediatR pipeline
            ├─ RegisterCommandHandler:
            │       ├─ Checks email uniqueness (UserRepository)
            │       ├─ Hashes password (BCrypt via PasswordHasher)
            │       ├─ Creates ApplicationUser entity
            │       ├─ Assigns "Borrower" role
            │       ├─ Generates JWT access token (1 hour) + refresh token (7 days)
            │       └─ Stores refresh token hash in UserTokens table
            │
            └─► Returns { accessToken, refreshToken, expiresAt }

Client stores tokens → includes Bearer token in every subsequent request
```

### 2b. Token Refresh Flow

```
Access token expires (401 response)
    │
    └─► POST /api/v1/authentication/refresh-token
            │
            ├─ Validates refresh token (not expired, not revoked, matches stored hash)
            ├─ Issues new access token + new refresh token (rotating)
            └─► Returns new token pair
```

### 2c. KYC Onboarding

```
Authenticated user → BorrowerOnboarding page (/onboarding/kyc)
    │
    ├─ Step 1: Personal info (name, DOB, gender)
    ├─ Step 2: Government IDs
    │       ├─ PAN number (plaintext — needed for lookups)
    │       └─ Aadhaar (SHA-256 hashed + only last 4 digits stored)
    ├─ Step 3: Employment & income
    └─ Step 4: Review & submit
            │
            └─► POST /api/v1/borrowers
                    └─ CreateBorrowerCommandHandler creates Borrower entity
                       Links to ApplicationUser via UserId FK
                       KycStatus = Pending

Admin reviews → POST /api/admin/v1/borrowers/{id}/verify-kyc
    └─ Borrower.VerifyKyc(adminId) → KycStatus = Verified
       Only Verified borrowers can apply for loans
```

### 2d. Loan Application Flow

```
Borrower (KYC Verified)
    │
    ├─► GET /api/v1/loan-products → Browse available loan products
    │
    ├─► GET /api/v1/ai/credit-score → ONNX model scores borrower
    │       └─ OnnxCreditScoringService → ONNX InferenceSession
    │          Features: CibilScore, income, DTI ratio, employment type, age, etc.
    │          Output: ApprovedScore (0–100), confidence, risk factors
    │
    ├─► GET /api/v1/ai/recommendations → ONNX recommends products for borrower
    │
    └─► POST /api/v1/loan-applications
            │
            ├─ Validates: borrower KYC verified, no active application, amount within product limits
            ├─ Creates LoanApplication entity (Status = Submitted)
            └─ Admin review triggers:
                    │
                    ├─► POST /api/admin/v1/applications/{id}/approve
                    │       └─ ApproveApplicationCommandHandler:
                    │          Sets ApplicationStatus = Approved
                    │          Creates Loan entity (copies product terms)
                    │          GenerateEmiSchedule() — reducing-balance method
                    │          Loan.Status = PendingDisbursement
                    │
                    └─► POST /api/admin/v1/applications/{id}/reject
                            └─ Sets ApplicationStatus = Rejected with reason
```

### 2e. Disbursement Flow

```
Approved Loan → PendingDisbursement
    │
    └─► Admin: POST /api/admin/v1/disbursements/{loanId}/disburse
            │
            ├─ Checks merchant funding ledger (pre-disbursement check)
            ├─ Calls Razorpay payout API (or MockRazorpayService in dev)
            ├─ Creates DisbursementTransfer entity
            ├─ Loan.MarkDisbursed(transactionId, disbursedAt)
            │       └─ Status: PendingDisbursement → Active
            └─ Updates EMI due dates based on actual disbursement date

DisbursementPollingJob polls every 10 min:
    └─ Checks Razorpay for transfer status updates
       Updates DisbursementTransfer.Status
       If settled: Loan is fully Active for repayment
```

### 2f. EMI Payment Flow (Razorpay)

```
Borrower → PayEmi page (/loans/{id}/pay)
    │
    ├─► POST /api/v1/payments/create-order
    │       │
    │       ├─ Validates: EMI due, loan active, borrower owns loan
    │       ├─ Calls RazorpayService.CreateOrder(amount, currency, receipt)
    │       ├─ Creates Payment entity (Status = Pending)
    │       └─ Returns { razorpayOrderId, amount, currency, key }
    │
    ├─ Client renders Razorpay Checkout JS SDK (payment gateway UI)
    │
    ├─► POST /api/v1/payments/verify  (after user completes checkout)
    │       │
    │       ├─ HMAC-SHA256 signature verification (order_id + payment_id signed with secret)
    │       ├─ Updates Payment.Status = Captured
    │       ├─ Marks EMI as Paid
    │       ├─ Calls Loan.UpdateOutstandingAfterPayment()
    │       └─ Triggers notification
    │
    └─► Razorpay sends webhook → POST /api/v1/payments/webhook
            │
            ├─ [AllowAnonymous] — but HMAC verified
            ├─ Bounded body read (64KB cap)
            ├─ Rate limit: none (webhook must always land)
            ├─ ProcessWebhookCommandHandler → dispatches to WebhookHandlers by event type:
            │       payment.captured → RecordCaptureHandler
            │       payment.failed   → RecordFailureHandler
            │       refund.processed → RecordRefundHandler
            │       subscription.*   → AutoDebitWebhookHandler
            └─ Creates WebhookEvent audit record
```

### 2g. Auto-Debit (Razorpay Subscriptions) Flow

```
Borrower → AutoDebitSetup page
    │
    ├─► POST /api/v1/payments/auto-debit/{loanId}/setup
    │       └─ Creates Razorpay subscription
    │          Creates AutoDebitMandate entity (Status = SetupInitiated)
    │          Returns authorization_url (Razorpay hosted page)
    │
    ├─ User completes bank authorization on Razorpay hosted page
    │
    └─► Razorpay webhook: subscription.activated
            └─ Mandate.Status = Active
               Auto-debit charges happen on EMI due dates automatically
```

### 2h. Foreclosure Flow

```
Borrower requests loan closure
    │
    ├─► POST /api/v1/payments/foreclosure/create-order
    │       └─ Calculates outstanding + accrued interest + prepayment penalty
    │          Creates Razorpay order for full foreclosure amount
    │
    ├─ Razorpay checkout
    │
    └─► POST /api/v1/payments/foreclosure/complete
            └─ Verifies signature
               Loan.CompleteForeclosure()
               Status: Active → Closed
               ClosureType = Foreclosure
```

---

## 3. API Flow — Request Lifecycle

```
HTTP Request arrives
    │
    ├─ GlobalExceptionHandlerMiddleware (catches unhandled exceptions → 500 JSON)
    ├─ Authentication Middleware (validates JWT Bearer token → claims principal)
    ├─ Authorization Middleware (checks policy: role + permission)
    ├─ Rate Limiter (bureau-check: 3/min per userId)
    │
    └─► Controller Action
            │
            ├─ Binds [FromBody] / [FromQuery] / [FromRoute] to request model
            ├─ [Authorize(Policy = "...")] checked
            │
            └─► _mediator.Send(command/query)
                    │
                    ├─ ValidationBehavior
                    │       └─ FluentValidation runs → throws ValidationException if invalid
                    │
                    ├─ IdempotencyBehavior (for commands with IIdempotentCommand)
                    │       └─ Checks idempotency key → skips if already processed
                    │
                    ├─ TransactionBehavior (for commands with ITransactional)
                    │       └─ Wraps in DB transaction → commits or rolls back
                    │
                    ├─ PerformanceBehavior
                    │       └─ Logs warning if handler takes > 500ms
                    │
                    └─► Command/Query Handler
                            │
                            ├─ Calls repository methods (EF Core queries)
                            ├─ Calls domain entity methods (business rules)
                            ├─ Calls external services (Razorpay, ONNX, OpenAI)
                            ├─ SaveChangesAsync() → ApplyAuditing() + ApplySoftDeleteTransform()
                            └─ Returns Result<T> (success/failure wrapper)

Controller converts Result<T> → ApiResponse<T> → IActionResult
```

---

## 4. Database Flow

```
EF Core DbContext (ApplicationDbContext)
    │
    ├─ OnModelCreating:
    │       ├─ ApplyConfigurationsFromAssembly() → loads all IEntityTypeConfiguration<T> files
    │       └─ SetSoftDeleteFilter<T>() → global query filter: WHERE IsDeleted = 0
    │
    ├─ SaveChangesAsync():
    │       ├─ ApplyAuditing() → sets CreatedAtUtc/CreatedBy on Add, ModifiedAtUtc/ModifiedBy on Update
    │       └─ ApplySoftDeleteTransform() → converts EntityState.Deleted → EntityState.Modified
    │                                        sets IsDeleted=true, DeletedAtUtc, DeletedBy
    │
    └─ SQL Server with:
            ├─ EnableRetryOnFailure (5 retries, 30s max delay)
            ├─ CommandTimeout (30s)
            └─ Migrations assembly = Infrastructure

Repository Pattern:
    IProductRepository → ProductRepository (EF-backed)
    IUserRepository    → UserRepository
    IPaymentRepository → PaymentRepository
    ... etc

Unit of Work:
    IUnitOfWork → UnitOfWork
    └─ Wraps ApplicationDbContext.SaveChangesAsync()
       Called by TransactionBehavior at end of each command
```

---

## 5. Authentication Flow (JWT + RBAC)

```
Registration/Login
    │
    └─ JwtTokenService.GenerateAccessToken(user, roles, permissions)
            │
            ├─ Claims: sub (userId), email, role[], permission[]
            ├─ Signs with HMAC-SHA256 (secret from JwtOptions.Secret)
            ├─ Expiry: 1 hour (JwtOptions.AccessTokenExpiryMinutes)
            └─ Returns access token + refresh token

Request with Bearer token
    │
    ├─ JWT Bearer middleware validates:
    │       ├─ Signature (ValidateIssuerSigningKey = true)
    │       ├─ Issuer (JwtOptions.Issuer)
    │       ├─ Audience (JwtOptions.Audience)
    │       ├─ Lifetime (ValidateLifetime = true, ClockSkew = 5 min)
    │       └─ Claims → HttpContext.User populated
    │
    └─ Authorization policies evaluated:
            PolicyNames.Lending.CanApply → Requires role: Borrower
            PolicyNames.Admin.ManageUsers → Requires role: Admin
            PolicyNames.Payments.ManageOwn → Requires role: Borrower + owns resource
            PolicyNames.Bureau.CheckScore → Rate-limited (3/min)
            ... (20+ custom policies)

Permission model:
    ApplicationRole ←→ RolePermission ←→ ApplicationPermission
    ApplicationUser ←→ UserPermission (direct grants)
    
    Custom IAuthorizationHandlers read role + permission claims from JWT
    No DB hit at authorization time (all claims embedded in token)
```

---

## 6. AI Flow

```
Credit Scoring Request → GET /api/v1/ai/credit-score
    │
    └─► GetCreditScoreQueryHandler
            │
            ├─ Loads Borrower (CIBIL score, income, employment, DTI)
            ├─ CreditScoringFeatureMapper → float[] feature vector
            ├─ FeatureVectorSanitizer → clamps NaN/Inf values
            ├─ OnnxCreditScoringService.ScoreAsync(features)
            │       └─ InferenceSession.Run() → ONNX model
            │          Model: credit_scoring.onnx
            ├─ RiskFactorDeriver → generates human-readable risk narrative
            ├─ Saves CreditAssessment entity to DB
            └─ Returns CreditAssessmentDto (score, confidence, risk factors, suggestions)

AI Model Startup:
    AiModelWarmupService (hosted service)
        ├─ ModelIntegrityVerifier → SHA-256 hash check against model_registry.json
        ├─ Pre-warms OnnxCreditScoringService, OnnxLoanRecommendationService,
        │  OnnxAnomalyDetectionService, OnnxFinancialHealthService
        └─ Logs health status

Chatbot Request → POST /api/v1/chatbot/send
    │
    └─► ChatbotKernelFactory creates Semantic Kernel instance
            ├─ Loads conversation history (ChatConversation, ChatMessage from DB)
            ├─ Builds SK ChatHistory
            ├─ Calls OpenAI GPT via SemanticKernel (Microsoft.SemanticKernel)
            ├─ Streams or returns response
            └─ Saves ChatMessage to DB

Transaction Categorization → POST /api/v1/analytics/upload
    │
    └─ CsvTransactionParser → parses uploaded CSV
       OpenAiTransactionCategorizationService.CategorizeAsync()
           ├─ Calls GPT-4o API (openai.com)
           └─ Falls back to TransactionCategorizationEngine (keyword rules) if API key missing
```

---

*Generated by AI documentation tooling — reflects actual implementation.*
