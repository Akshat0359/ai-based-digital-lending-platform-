# LEARN THIS PROJECT

> A 7-Day Guide to Understanding the LoanFlow Platform  
> Target audience: Junior to mid-level engineers joining the project

---

## Day 1 — Architecture Overview

### What to Understand First

This project follows **Clean Architecture** (also called Onion Architecture). Before reading any code, internalize this rule:

> **Dependency rule:** Inner layers know nothing about outer layers.

```
Domain              ← Knows nothing external
    ↑
Application         ← Knows Domain only
    ↑
Infrastructure      ← Knows Application + Domain (implements abstractions)
    ↑
API (Presentation)  ← Knows Application only (calls MediatR)
```

### The Most Important Pattern: CQRS + MediatR

Every action in the system goes through MediatR. Controllers never call services directly.

```csharp
// Controller → sends a command
var command = new CreatePaymentOrderCommand(loanId, emiId, amount);
var result = await _mediator.Send(command);

// Handler → implements IRequestHandler<TCommand, TResult>
public class CreatePaymentOrderCommandHandler : IRequestHandler<CreatePaymentOrderCommand, Result<PaymentOrderDto>>
{
    // Business logic here
}
```

### MediatR Pipeline Behaviors (run on every request)

```
Request enters MediatR pipeline
    ↓
ValidationBehavior    → FluentValidation. Throws if invalid. No handler runs if this fails.
    ↓
IdempotencyBehavior   → Checks idempotency key. Skips duplicate commands.
    ↓
TransactionBehavior   → Opens DB transaction. Commits on success. Rolls back on exception.
    ↓
PerformanceBehavior   → Logs warning if handler > 500ms.
    ↓
Your Handler          → Actual business logic.
```

### Important Files to Read on Day 1

1. [`Program.cs`](src/VelocityCredit.Api/Program.cs) — App bootstrap, see the order of middleware
2. [`DependencyInjection.cs`](src/VelocityCredit.Infrastructure/DependencyInjection.cs) — See how everything is wired
3. [`ApplicationDbContext.cs`](src/VelocityCredit.Infrastructure/Persistence/ApplicationDbContext.cs) — See all tables
4. [`PROJECT_STRUCTURE.md`](PROJECT_STRUCTURE.md) — Full folder map

### Architecture Exercise

Draw a box diagram of this flow from memory:

```
User clicks "Pay EMI" → ... → SQL Server → ... → User sees "Payment Successful"
```

Check your answer against `PROJECT_FLOW.md`.

---

## Day 2 — Backend: Domain + Application

### Domain Layer — Where Business Rules Live

The domain is **pure C#**. No Entity Framework. No HTTP. No IoC.

#### Key Domain Entities

**`Loan`** — The most complex entity. Learn these methods:
```csharp
Loan.Create(application, loanProduct, loanNumber)    // Factory method
Loan.GenerateEmiSchedule()                           // Reducing-balance EMI math
Loan.MarkDisbursed(transactionId, disbursedAt)       // State transition
Loan.UpdateOutstandingAfterPayment(principal, interest)
Loan.ClassifyAsNpa()                                 // 90+ days overdue
Loan.CompleteForeclosure(amountPaid, paymentDate)
```

**State Machine in Loan:**
```
PendingDisbursement → Active → Closed
                    → DefaultedNPA → WrittenOff
                                   → Active (recovered)
```

**`Borrower`** — KYC state machine:
```
Pending → Submitted → Verified ✓ (can apply for loans)
                    → Rejected → Pending (can re-submit)
```

**Security in Borrower:**
```csharp
AadhaarNumberHash    // SHA-256 hash — never raw Aadhaar
AadhaarLastFourDigits // Only for display
PanNumber            // Stored plaintext (needed for lookups)
```

#### Application Layer — Where Handlers Live

Each feature is organized as:
```
FeatureName/
├── Commands/
│   └── DoSomethingCommand.cs        // Command + Result type
├── Queries/
│   └── GetSomethingQuery.cs         // Query + Result type
├── Validators/
│   └── DoSomethingValidator.cs      // FluentValidation
└── FeatureMappings.cs               // Entity → DTO mappings
```

#### Result Pattern

The project uses `Result<T>` (not exceptions for business failures):
```csharp
// Handler returns:
return Result<PaymentOrderDto>.Success(dto);
return Result<PaymentOrderDto>.Failure("Loan not found");

// Controller converts:
if (result.IsFailure)
    return NotFound(ApiResponse<object>.Fail(result.Error!));
return Ok(ApiResponse<PaymentOrderDto>.Ok(result.Value!, "Order created"));
```

### Important Files for Day 2

1. [`Loan.cs`](src/VelocityCredit.Domain/Entities/Lending/Loan.cs)
2. [`Borrower.cs`](src/VelocityCredit.Domain/Entities/Lending/Borrower.cs)
3. [`LoanApplication.cs`](src/VelocityCredit.Domain/Entities/Lending/LoanApplication.cs)
4. Any handler in `src/VelocityCredit.Application/Payments/Commands/`
5. [`ValidationBehavior.cs`](src/VelocityCredit.Application/Common/Behaviors/ValidationBehavior.cs)
6. [`TransactionBehavior.cs`](src/VelocityCredit.Application/Common/Behaviors/TransactionBehavior.cs)

### Backend Exercise

Trace a `POST /api/v1/payments/create-order` request from controller to DB write. List every class that executes, in order.

---

## Day 3 — Frontend: Blazor WebAssembly

### How Blazor WebAssembly Works

The app runs entirely in the browser (compiled to WebAssembly). There is **no server-side rendering** for the customer UI.

```
User's browser downloads the .NET runtime + app DLLs
→ App runs in browser (C# → WebAssembly)
→ HTTP calls to VelocityCredit.Api via HttpClient (typed via VelocityCredit.ApiClient)
```

### Component Architecture

Every page uses the code-behind pattern:
```
LoanApply.razor         // HTML/Razor markup
LoanApply.razor.cs      // C# code-behind class (partial class)
```

### State Management

Blazor uses cascading parameters and injected services for state:
```csharp
[Inject] private ILoanApiClient LoanClient { get; set; }  // Typed HTTP client
[Inject] private AuthState AuthState { get; set; }         // Auth state container
```

### MudBlazor UI Components

The project uses MudBlazor (Material Design for Blazor):
```razor
<MudCard>
    <MudCardContent>
        <MudTextField @bind-Value="model.PanNumber" Label="PAN Number" />
        <MudButton Variant="Variant.Filled" OnClick="Submit">Submit</MudButton>
    </MudCardContent>
</MudCard>
```

### Important UI Pages to Study

| Page | File | What it teaches |
|---|---|---|
| BorrowerOnboarding | `Pages/BorrowerOnboarding.razor` | Multi-step form, validation |
| PayEmi | `Pages/PayEmi.razor` | Razorpay JS interop |
| CreditAssessment | `Pages/CreditAssessment.razor` | AI results display |
| LoanApply | `Pages/LoanApply.razor` | Complex form with rules |
| Dashboard | `Pages/Dashboard.razor` | Data loading pattern |

### Important Files for Day 3

1. `src/VelocityCredit.Ui/Pages/BorrowerOnboarding.razor`
2. `src/VelocityCredit.Ui/Pages/PayEmi.razor`
3. `src/VelocityCredit.ApiClient/` — see how typed HTTP clients are built
4. `src/VelocityCredit.Web/Program.cs` — how the WASM app starts

### Frontend Exercise

Add a new field to the BorrowerOnboarding page (e.g., "Occupation") without touching the backend. Trace where the new field would need to be added throughout the frontend.

---

## Day 4 — Database

### EF Core Configuration Pattern

Every entity has its own configuration file:
```csharp
// Persistence/Configurations/Lending/LoanConfiguration.cs
public class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> builder)
    {
        builder.ToTable("Loans");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.LoanNumber).IsRequired().HasMaxLength(30);
        builder.HasOne(e => e.Application).WithOne().HasForeignKey<Loan>(e => e.ApplicationId);
        // ...
    }
}
```

### Automatic Behaviors in SaveChangesAsync

Every save automatically does two things:
```
ApplyAuditing():
    On Add: entity.CreatedAtUtc = now; entity.CreatedBy = currentUserId;
    On Update: entity.ModifiedAtUtc = now; entity.ModifiedBy = currentUserId;

ApplySoftDeleteTransform():
    If EntityState.Deleted: converts to EntityState.Modified
        Sets IsDeleted = true, DeletedAtUtc, DeletedBy
    → Records are NEVER hard-deleted from the database
```

### Key Relationships

```
ApplicationUser (1) ←──── (1) Borrower
Borrower (1) ────────────── (*) LoanApplication
LoanApplication (1) ─────── (1) Loan
Loan (1) ────────────────── (*) Emi
Loan (1) ────────────────── (*) LoanStatusHistory
LoanApplication (1) ────── (*) Document
Loan (1) ────────────────── (*) Payment
Payment (1) ─────────────── (*) Refund
Loan (1) ────────────────── (1?) AutoDebitMandate
CreditAssessment (*) ──── (1) Borrower
ChatConversation (1) ──── (*) ChatMessage
```

### EF Core Migrations

```bash
# Add a new migration
dotnet ef migrations add MigrationName \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api

# Apply migrations
dotnet ef database update \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api
```

### Important Files for Day 4

1. [`ApplicationDbContext.cs`](src/VelocityCredit.Infrastructure/Persistence/ApplicationDbContext.cs) — all tables
2. Any file in `src/VelocityCredit.Infrastructure/Persistence/Configurations/`
3. `MIGRATION_TRACKER.md` — history of all migrations

### Database Exercise

Write a raw SQL query that returns: "All active loans where the next EMI due date is within 7 days and no auto-debit mandate is active."

---

## Day 5 — Deployment

### Local Development via Aspire

```bash
# Start everything (API + AdminAPI + Web + DB)
cd src/VelocityCredit.AppHost
dotnet run

# Aspire dashboard: http://localhost:15012
# Customer API: https://localhost:7123/scalar/v1
# Admin API: https://localhost:7124/scalar/v1
# Customer Web: https://localhost:7200
```

### Docker vs Local DB Toggle

```bash
# Use Docker (default) — SQL Server in Docker container:
dotnet run

# Use local SQL Server Express:
$env:VELOCITYCREDIT_USE_LOCAL_DB="true"; dotnet run
```

### Environment Configuration

| Environment | Configuration |
|---|---|
| Development | `appsettings.Development.json` — relaxed JWT, CORS open, Mock bureau |
| Staging | `appsettings.Staging.json` — production-like config |
| Production | `appsettings.Production.json` — strict config, real Razorpay keys required |

### Required Environment Variables / Secrets

```json
{
  "Jwt": {
    "Secret": "your-256-bit-secret-minimum-32-chars",
    "Issuer": "VelocityCredit",
    "Audience": "VelocityCredit.Client"
  },
  "Razorpay": {
    "KeyId": "rzp_test_...",
    "KeySecret": "your-key-secret",
    "WebhookSecret": "your-webhook-secret"
  },
  "AI": {
    "OpenAiApiKey": "sk-..."
  }
}
```

### Health Check Endpoints

| Endpoint | What it checks |
|---|---|
| `GET /health` | All checks (SQL Server, EF, Razorpay, AI queues) |
| `GET /health/ready` | Ready to accept traffic |
| `GET /health/live` | Application is running |
| `GET /health/razorpay` | Razorpay connectivity + config |
| `GET /health/ai` | ONNX model integrity + OpenAI key |

---

## Day 6 — Advanced Concepts

### Rate Limiting

Bureau check (CIBIL score lookup) is rate-limited per user:
```csharp
// 3 requests per minute per userId (or IP if anonymous)
options.AddPolicy("bureau-check", httpContext => {
    var userKey = httpContext.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anon";
    return RateLimitPartition.GetFixedWindowLimiter(userKey,
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1) });
});
```

This prevents borrowers (or attackers) from burning money on real bureau API calls.

### ONNX AI Models

The system ships 4 ONNX models:
```
AI/Models/
├── credit_scoring.onnx          # Predicts creditworthiness score (0–100)
├── loan_recommendation.onnx     # Recommends loan products
├── anomaly_detection.onnx       # Flags unusual transaction patterns
├── financial_health.onnx        # Overall financial health assessment
└── model_registry.json          # SHA-256 hashes for integrity verification
```

**Thread safety:** `InferenceSession` is singleton and thread-safe — multiple requests share one session.

### Idempotency

Commands marked with `IIdempotentCommand` carry an idempotency key. If the same key is seen twice:
```
First call: executes, stores result against key
Second call: skips execution, returns cached result
```

This prevents duplicate payments if the network retries a request.

### Soft Delete vs Hard Delete

This system **never hard-deletes records**. When you call `dbContext.Remove(entity)`, the `ApplySoftDeleteTransform` hook intercepts it:
```
EntityState.Deleted → EntityState.Modified
entity.IsDeleted = true
entity.DeletedAtUtc = now
entity.DeletedBy = currentUserId
```

Global query filters on all ISoftDeletable entities:
```csharp
builder.Entity<TEntity>().HasQueryFilter(e => !e.IsDeleted);
// All LINQ queries automatically add WHERE IsDeleted = 0
```

### OpenTelemetry Metrics

The project exports structured metrics via OpenTelemetry:
- `payment.orders.created` — counter
- `payment.capture.duration` — histogram
- `ai.inference.duration` — histogram by model type
- `notification.sent` — counter by channel
- `emi.overdue.count` — gauge

These flow to Aspire's dashboard (dev) or an OTLP collector (prod).

### Feature Flags

Feature flags are configuration-driven:
```csharp
IFeatureFlags flags = container.GetRequiredService<IFeatureFlags>();
if (flags.IsEnabled("AI:EnableWarmup"))
    services.AddHostedService<AiModelWarmupService>();
```

Config:
```json
{
  "FeatureFlags": {
    "AI:EnableWarmup": true
  }
}
```

---

## Day 7 — Interview Preparation

### What This Project Demonstrates

- **Clean Architecture** — separation of concerns across 4+ layers
- **CQRS + MediatR** — every write is a Command, every read is a Query
- **DDD (Domain-Driven Design)** — rich domain entities with state machines, factory methods, domain rules
- **Event-driven patterns** — Razorpay webhooks, background jobs
- **AI/ML integration** — ONNX Runtime (4 models), Semantic Kernel chatbot, OpenAI GPT
- **Payment integration** — Razorpay orders, subscriptions (auto-debit), refunds, disputes, webhooks
- **Fintech security** — JWT + RBAC + custom policies, Aadhaar hashing, HMAC webhook verification
- **Observability** — OpenTelemetry metrics, structured logging, health checks
- **Resilience** — EF Core retry, rate limiting, idempotency, bounded webhook body reads
- **Testing** — Unit (xUnit + Moq), Integration (Testcontainers), Component (bunit), E2E (Playwright)

### Common Interview Questions & Answers

**Q: Explain Clean Architecture in your project.**  
A: Domain layer has zero dependencies. Application layer depends only on Domain. Infrastructure implements Application's abstractions (repos, services). API calls Application via MediatR. This means business rules are testable without a DB or HTTP server.

**Q: How does your payment flow work end-to-end?**  
A: User clicks Pay EMI → we create a Razorpay order (server-side) → return order_id to browser → browser renders Razorpay checkout SDK → user completes payment on Razorpay's secure iframe → user sends razorpay_payment_id + razorpay_signature to our /verify endpoint → we compute HMAC-SHA256 and compare → if match, mark EMI paid and update loan outstanding balance. We also receive webhook confirmation from Razorpay as a second signal.

**Q: How do you handle concurrency in payments?**  
A: Idempotency keys prevent duplicate payment processing. Razorpay order IDs are unique and stored in DB — we reject if already processed. EF optimistic concurrency (RowVersion) prevents simultaneous loan balance updates. TransactionBehavior wraps commands in DB transactions.

**Q: How does your AI credit scoring work?**  
A: We extract 12 features from the borrower (CIBIL score, income, DTI ratio, employment type, age, existing EMIs, etc.). A feature mapper normalizes these into a float[] vector. We run it through an ONNX InferenceSession (singleton, thread-safe). The model outputs a probability score 0–100. We then use a RiskFactorDeriver to generate human-readable explanations. The result is saved to CreditAssessments table.

**Q: How do you protect Aadhaar data?**  
A: We never store the raw Aadhaar number. We store SHA-256(aadhaar + per-application salt) and only the last 4 digits for display. PAN is stored in plaintext because it's needed for bureau API lookups — we mask it in API responses to non-admin users.

**Q: How is your RBAC implemented?**  
A: Three tables: ApplicationRole, ApplicationPermission, RolePermission (role-permission junction). Plus UserPermission for direct grants. All roles and permissions are embedded as claims in the JWT at login — no DB hit per request. Custom IAuthorizationHandlers read these claims and evaluate policy requirements.

**Q: What happens when the database goes down?**  
A: EF Core has retry policy (5 retries, 30s max delay) for transient SQL failures. Health checks at /health surface the DB status to load balancers. Background jobs use retry-on-failure. Razorpay webhooks return 200 OK even on transient DB errors and are replayed by Razorpay's built-in retry.

**Q: How do you test an integrated system like this?**  
A: Unit tests mock repositories and services (Moq). Integration tests use Testcontainers.MsSql — a real SQL Server in Docker — with Respawn to reset between tests. We test the full HTTP pipeline via WebApplicationFactory. Blazor components are tested with bunit. E2E flows use Playwright against the running app.

### Concepts to Review

- [ ] CQRS vs traditional CRUD
- [ ] Dependency Inversion Principle
- [ ] Repository + Unit of Work patterns
- [ ] JWT anatomy (header.payload.signature)
- [ ] HMAC-SHA256 for webhook verification
- [ ] Reducing-balance EMI calculation formula
- [ ] ONNX Runtime threading model
- [ ] EF Core change tracking
- [ ] Blazor WASM vs Blazor Server
- [ ] .NET Aspire orchestration
- [ ] OpenTelemetry tracing vs metrics vs logs

---

*Start with Day 1, take notes, and don't skip the exercises. This codebase is production-quality — understanding it thoroughly will make you a significantly stronger engineer.*
