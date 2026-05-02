# Velocity Credit Infrastructure



The Infrastructure layer implements external concerns and data persistence for the Velocity Credit application. This layer contains all framework-specific implementations and database access logic.

## 📋 Overview

**Target Framework**: .NET 10  
**Layer**: Infrastructure (Clean Architecture)  
**Dependencies**: `VelocityCredit.Domain`, `VelocityCredit.Application`

## 🎯 Purpose

The Infrastructure layer is responsible for:
- **Database Access**: Entity Framework Core DbContext and migrations
- **Repository Implementations**: Concrete implementations of repository interfaces
- **Authentication**: JWT token generation, password hashing, and validation
- **External Services**: Time providers, HTTP context access, and other infrastructure concerns
- **AI/ML Services**: ONNX Runtime model inference, feature mapping, and Semantic Kernel chatbot

## Recent updates

- **Razorpay platform DI is now genuinely idempotent** — `AddRazorpayPlatform`
  uses `TryAdd*` for every singleton/scoped registration and
  `TryAddEnumerable` for the auto-discovered `IWebhookEventHandler` set, so
  calling it twice cannot produce duplicate handlers behind
  `IEnumerable<IWebhookEventHandler>`.
- **Razorpay credential rotation without restart** — the typed `Razorpay`
  `HttpClient` factory now reads `IOptionsMonitor<RazorpayOptions>.CurrentValue`
  per request, so changes to `Razorpay:KeyId` / `Razorpay:KeySecret` are
  picked up by the next constructed client without a process restart.
- **`RefundReconcileJob` now applies the full refund-side reconciliation** —
  when the job promotes a stale refund to `Processed`, it invokes the same
  `IRefundFinalizer` the `refund.processed` webhook uses, so the parent
  payment status, EMI, and loan outstanding all converge correctly even
  when the webhook never arrived.
- **`Document.RazorpayDocumentId`** — new nullable column with a unique
  filtered index (migration `AddRazorpayDocumentIdToDocuments`). Holds the
  Razorpay-issued `doc_*` id used by the dispute-evidence contest API.

## 🏗️ Architecture Principle

> **Dependency Inversion**: This layer **implements** abstractions defined in `VelocityCredit.Application`. The Application layer depends on interfaces, and Infrastructure provides the concrete implementations.

```
VelocityCredit.Application (defines IProductRepository)
  ↑
        │ (implements)
        │
VelocityCredit.Infrastructure (provides ProductRepository)
```

## 📦 Project Structure

```
VelocityCredit.Infrastructure/
├── Authentication/          # JWT, password hashing, validation
│   ├── AuthenticationService.cs
│   ├── JwtTokenService.cs
│   ├── JwtOptions.cs
│   ├── PasswordHasher.cs
│   ├── PasswordValidator.cs
│   ├── RefreshTokenHandler.cs
│   ├── ClaimsPrincipalExtensions.cs
│   ├── HttpContextCurrentUser.cs
│   └── DesignTimeCurrentUser.cs
├── Persistence/       # Database configuration
│   ├── ApplicationDbContext.cs
│   ├── DesignTimeDbContextFactory.cs
│   ├── Configurations/      # Entity type configurations
│   │   ├── ApplicationUserConfiguration.cs
│   │   ├── ApplicationRoleConfiguration.cs
│   │ ├── UserRoleConfiguration.cs
│   │   └── ProductConfiguration.cs
│   └── Migrations/          # EF Core migrations
│  ├── 20251024121023_InitialCreate.cs
│     └── ApplicationDbContextModelSnapshot.cs
├── Repositories/   # Repository implementations
│   ├── BaseRepository.cs
│   ├── ProductRepository.cs
│   ├── UserRepository.cs
│   ├── RoleRepository.cs
│   ├── UserRoleRepository.cs
│   ├── PasswordResetTokenRepository.cs
│   ├── EmailConfirmationTokenRepository.cs
│   └── UnitOfWork.cs
├── Time/   # Time provider implementation
│   └── SystemTimeProvider.cs
├── AI/                         # Phase 4: AI infrastructure
│   ├── Models/                 # ONNX model files
│   │   ├── credit_scoring_v1.onnx
│   │   ├── loan_recommendation_v1.onnx
│   │   ├── anomaly_detection_v1.onnx
│   │   ├── financial_health_v3_rf_processed_input.onnx
│   │   └── model_registry.json
│   ├── Services/               # ONNX inference services
│   │   ├── OnnxCreditScoringService.cs
│   │   ├── OnnxLoanRecommendationService.cs
│   │   ├── OnnxAnomalyDetectionService.cs
│   │   ├── OnnxFinancialHealthService.cs
│   │   └── OnnxModelPathResolver.cs
│   ├── Mappers/                # Feature vector mappers
│   │   ├── CreditScoringFeatureMapper.cs
│   │   ├── LoanRecommendationFeatureMapper.cs
│   │   ├── AnomalyDetectionFeatureMapper.cs
│   │   └── FinancialHealthFeatureMapper.cs
│   └── Chatbot/                # Semantic Kernel chatbot
│       ├── ChatbotKernelFactory.cs
│       ├── SemanticKernelChatbotService.cs
│       └── Plugins/
│           ├── EmiCalculatorPlugin.cs
│           └── FaqPlugin.cs
└── DependencyInjection.cs   # Service registration
```

## 🔧 Key Components

### 1. Database Context

**`ApplicationDbContext.cs`**
- Inherits from `DbContext`
- Defines all `DbSet<>` properties for entities
- Configures entity relationships and constraints
- Implements soft delete query filters
- Handles automatic audit field updates (CreatedAt, ModifiedAt, etc.)

**Features**:
- ✅ Global query filter for soft-deleted entities
- ✅ Automatic audit tracking on SaveChanges
- ✅ Optimistic concurrency control with rowversion
- ✅ Custom entity type configurations

### 2. Repository Pattern

**`BaseRepository<T>`** - Generic base class providing:
- CRUD operations (Add, Update, Delete, GetById, GetAll)
- Soft delete support
- Optimistic concurrency handling with `SetOriginalRowVersion()`
- Async/await patterns
- Query filters

**Concrete Repositories**:
- `ProductRepository` - Product management
- `UserRepository` - User account management
- `RoleRepository` - Role management
- `UserRoleRepository` - User-role relationships
- `PasswordResetTokenRepository` - Password reset tokens
- `EmailConfirmationTokenRepository` - Email confirmation tokens

### 3. Unit of Work

**`UnitOfWork.cs`**
- Implements `IUnitOfWork` from Application layer
- Manages database transactions
- Coordinates multiple repository operations
- Ensures atomic saves with `SaveChangesAsync()`

### 4. Authentication Services

**`AuthenticationService`**
- User authentication and authorization
- Login/logout workflows
- Token validation

**`JwtTokenService`**
- JWT access token generation
- Token validation and parsing
- Claims management
- Token expiration handling

**`PasswordHasher`**
- Secure password hashing using BCrypt/PBKDF2
- Password verification
- Salt generation

**`PasswordValidator`**
- Password complexity rules
- Minimum/maximum length validation
- Character requirement checks
- Custom validation logic

**`RefreshTokenHandler`**
- Refresh token generation
- Token rotation
- Expiration management

### 5. Configuration

**`JwtOptions`**
```csharp
{
    "Jwt": {
        "Secret": "your-secret-key-here",
        "Issuer": "VelocityCredit.Api",
"Audience": "VelocityCredit.Client",
    "AccessTokenExpirationMinutes": 60,
        "RefreshTokenExpirationDays": 7
    }
}
```

**`PasswordPolicyOptions`**
```csharp
{
    "PasswordPolicy": {
        "MinimumLength": 8,
        "MaximumLength": 100,
        "RequireDigit": true,
        "RequireLowercase": true,
        "RequireUppercase": true,
      "RequireNonAlphanumeric": true
 }
}
```

### 6. Dependency Injection

**`DependencyInjection.cs`** - Extension methods for service registration:

```csharp
public static IServiceCollection AddInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    // Database
    services.AddDatabase(configuration);
    
    // Authentication
    services.AddAuthenticationServices(configuration, environment);
    
    // Repositories
    services.AddRepositories();
 
    // Infrastructure services
    services.AddInfrastructureServices();
    
    return services;
}
```

**Registered Services**:
- Database Context (SQL Server with retry logic)
- JWT Authentication (Bearer token validation)
- All repository implementations
- Password hashing and validation
- Current user context (`ICurrentUser`)
- Time provider (`ITimeProvider`)
- Bureau services (`IBureauService`, `IBureauCheckLock`) — see below

### 7. Bureau Services

`AddBureauServices` wires the credit-bureau integration:

- **`IBureauService`** — selected via `Bureau:Provider` configuration.
  Today only `"Mock"` (`MockBureauService`) is wired. Any unrecognised
  value is surfaced once via an `IHostedService` warning so a
  misconfiguration cannot silently fall back to the mock in production.
- **`IBureauCheckLock` (singleton)** — per-borrower in-process lock used
  by `RunBureauCheckCommandHandler` to deduplicate concurrent refreshes.
  A bureau call is non-idempotent (it burns a paid inquiry and shows up
  as an enquiry on the consumer's file), so two simultaneous requests
  for the same borrower must not both hit the provider. The default
  `InMemoryBureauCheckLock` covers single-instance deployments; swap it
  for a distributed lock (Redis / SQL advisory lock) when running multiple
  API instances.

## 📊 Database Features

### Optimistic Concurrency Control

All entities include a `RowVersion` column:

```csharp
[Timestamp]
public byte[] RowVersion { get; set; } = Array.Empty<byte>();
```

The `BaseRepository` provides concurrency handling:

```csharp
protected void SetOriginalRowVersion(T entity, byte[] originalRowVersion)
{
    _context.Entry(entity).Property(nameof(BaseEntity.RowVersion))
        .OriginalValue = originalRowVersion;
}
```

### Soft Delete

Entities implementing `ISoftDeletable` are automatically filtered:

```csharp
modelBuilder.Entity<Product>().HasQueryFilter(p => !p.IsDeleted);
```

### Persisting `TimeSpan` values

SQL Server's native `time` column caps at `23:59:59.9999999` and will
overflow for any multi-day duration. Entities that store validity/TTL
windows (e.g. `BureauCheckHistory.Validity`, default 90 days) must use a
ticks round-trip instead:

```csharp
b.Property(x => x.Validity)
    .HasConversion<long?>()
    .HasColumnType("bigint");
```

Any new `TimeSpan` property that can ever exceed one day must follow the
same pattern — otherwise inserts fail at runtime with
`SqlDbType.Time overflow`. The EF-generated migration for such a column
emits `bigint` rather than `time`.

### Automatic Auditing

On `SaveChangesAsync()`, the context automatically updates:
- `CreatedAt` - When entity is first added
- `CreatedBy` - User who created the entity
- `ModifiedAt` - When entity is last updated
- `ModifiedBy` - User who last modified the entity
- `DeletedAt` - When entity is soft deleted
- `DeletedBy` - User who deleted the entity

## 🗄️ Entity Framework Core

### Migrations

**Creating a Migration**:
```bash
cd src/VelocityCredit.Infrastructure
dotnet ef migrations add YourMigrationName
```

**Applying Migrations**:
```bash
dotnet ef database update
```

**Reverting a Migration**:
```bash
dotnet ef migrations remove
```

### Design-Time Services

**`DesignTimeDbContextFactory.cs`** - Enables EF Core tooling:
- Reads connection strings from appsettings.json
- Supports environment variable overrides
- Used by `dotnet ef` commands

### Connection String Configuration

The infrastructure layer supports multiple connection string names:
1. `"Sql"` - Preferred for .NET Aspire integration
2. `"velocitycreditdb"` - Legacy/fallback name

**Example** (`appsettings.json`):
```json
{
  "ConnectionStrings": {
    "Sql": "Server=localhost;Database=VelocityCreditDb;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

## 🔐 Authentication Features

### JWT Token Generation

```csharp
var claims = new[]
{
    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
    new Claim(ClaimTypes.Email, user.Email),
    new Claim(ClaimTypes.Name, user.UserName)
};

var token = _jwtTokenService.GenerateAccessToken(claims);
```

### Password Security

- **Hashing Algorithm**: BCrypt or PBKDF2 (configurable)
- **Salt**: Auto-generated per password
- **Work Factor**: Configurable iterations
- **Validation**: Enforced password complexity rules

### Current User Context

**`ICurrentUser`** provides access to the authenticated user:
- `UserId` - Unique identifier
- `Email` - User's email address
- `Roles` - User's roles
- `IsAuthenticated` - Authentication status

**Implementations**:
- `HttpContextCurrentUser` - ASP.NET Core HTTP context
- `DesignTimeCurrentUser` - For EF Core migrations and tooling

## 🕒 Time Provider

**`ITimeProvider`** abstraction for testable time-dependent logic:

```csharp
public interface ITimeProvider
{
    DateTime UtcNow { get; }
    DateTime Now { get; }
}
```

**Implementation**: `SystemTimeProvider` wraps `TimeProvider.System`

**Usage**:
```csharp
public class MyService
{
    private readonly ITimeProvider _timeProvider;
    
    public MyService(ITimeProvider timeProvider)
  {
        _timeProvider = timeProvider;
    }
    
    public void DoSomething()
    {
        var timestamp = _timeProvider.UtcNow;
        // ...
    }
}
```

## 📦 NuGet Packages

| Package | Version | Purpose |
|---------|---------|---------|
| Microsoft.EntityFrameworkCore | 10.0.5 | Core EF functionality |
| Microsoft.EntityFrameworkCore.SqlServer | 10.0.5 | SQL Server provider |
| Microsoft.EntityFrameworkCore.Design | 10.0.5 | Migration tooling |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.5 | JWT authentication |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.5 | Identity integration |
| System.IdentityModel.Tokens.Jwt | 8.2.1 | JWT token handling |

## 🔧 Configuration Examples

### Program.cs Integration

```csharp
using VelocityCredit.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add Infrastructure services
builder.Services.AddInfrastructure(
    builder.Configuration, 
    builder.Environment);

var app = builder.Build();
app.Run();
```

### SQL Server Retry Configuration

The infrastructure automatically configures:
- **Max Retry Count**: 5 attempts
- **Max Retry Delay**: 30 seconds
- **Command Timeout**: 30 seconds
- **Retry on Failure**: Enabled for transient errors

## 🧪 Testing Considerations

### Repository Testing

Use an in-memory database or test containers:

```csharp
var options = new DbContextOptionsBuilder<ApplicationDbContext>()
  .UseInMemoryDatabase(databaseName: "TestDb")
    .Options;

using var context = new ApplicationDbContext(options);
var repository = new ProductRepository(context);
```

### Mock Authentication

For unit tests, mock `ICurrentUser`:

```csharp
var mockCurrentUser = new Mock<ICurrentUser>();
mockCurrentUser.Setup(x => x.UserId).Returns(Guid.NewGuid());
mockCurrentUser.Setup(x => x.IsAuthenticated).Returns(true);
```

## 🚨 Error Handling

### Concurrency Conflicts

`DbUpdateConcurrencyException` is thrown when:
- RowVersion mismatch detected
- Another user modified the same entity

**Handling**:
```csharp
try
{
    await _repository.UpdateAsync(product, originalRowVersion);
    await _unitOfWork.SaveChangesAsync();
}
catch (DbUpdateConcurrencyException)
{
    return Result.Fail("Entity was modified by another user");
}
```

### Authentication Failures

`JwtSecurityTokenException` - Invalid or expired token  
`UnauthorizedAccessException` - User not authenticated  
`SecurityTokenException` - Token validation failure

## 🔍 Logging

All infrastructure services use `ILogger<T>`:
- Authentication events (login, logout, token validation)
- Database connection failures
- Retry attempts
- Concurrency conflicts
- Migration errors

## 📚 Related Documentation

- [Architecture Guide](../../docs/ARCHITECTURE.md) - Clean Architecture overview
- [Concurrency Guide](../../docs/CONCURRENCY_GUIDE.md) - Data integrity patterns
- [Application Layer](../VelocityCredit.Application/README.md) - Application abstractions
- [API Documentation](../VelocityCredit.Api/README.md) - REST API endpoints

## 🤝 Contributing

When adding infrastructure features:

1. **Define abstractions first** in `VelocityCredit.Application/Abstractions/`
2. **Implement in Infrastructure** following existing patterns
3. **Register services** in `DependencyInjection.cs`
4. **Add configurations** to `Persistence/Configurations/` for new entities
5. **Create migrations** after model changes
6. **Update this README** with new features

## 📝 Best Practices

✅ **DO**:
- Keep business logic in Domain/Application layers
- Use dependency injection for all services
- Write integration tests for repositories
- Use async/await for all database operations
- Apply query filters for soft delete
- Validate configuration on startup (e.g., `JwtOptions.Validate()`)

❌ **DON'T**:
- Reference presentation layer (API)
- Put business logic in repositories
- Use static dependencies
- Expose `DbContext` outside this layer
- Skip migration testing before deployment

## 🔄 Version History

| Version | Date | Changes |

|---------|------|---------|
| 1.0.0 | 2025-01-24 | Initial release with EF Core 9 |
| 1.1.0 | 2026-04-12 | Added Lending aggregate persistence (7 entities, 2 migrations, UoW, document storage) |
| 2.0.0 | 2026-04-13 | Phase 3: Payments, Analytics, Notifications (Razorpay, CSV parser, background jobs, 8 repositories) |
| 2.1.0 | 2026-04-13 | Phase 3 Cross-Cutting: Health checks (Razorpay, notification queue, stale payments), OTel metrics, input sanitization |
| 3.0.0 | 2026-04-14 | Phase 4: AI persistence (6 EF configs, 5 repositories, DbSets in ApplicationDbContext) |
| 3.1.0 | 2026-04-14 | Phase 4: AI Infrastructure (4 ONNX services, 4 feature mappers, Semantic Kernel chatbot, DI registration) |

---

## 💳 Lending Persistence (Sub-Phase 2B)

### New Entities Configured

| Entity | Configuration File | Notes |
|--------|-------------------|-------|
| `Borrower` | `Configurations/Lending/BorrowerConfiguration.cs` | PAN index, KYC status, phone |
| `LoanProduct` | `Configurations/Lending/LoanProductConfiguration.cs` | Rate/fee precision, optional DTI |
| `LoanApplication` | `Configurations/Lending/LoanApplicationConfiguration.cs` | Sequence-generated application number |
| `Loan` | `Configurations/Lending/LoanConfiguration.cs` | Sequence-generated loan number, 4dp amounts |
| `Emi` | `Configurations/Lending/EmiConfiguration.cs` | Loan FK, composite indexes |
| `ApplicationStatusHistory` | `Configurations/Lending/ApplicationStatusHistoryConfiguration.cs` | Immutable; no BaseRepository |
| `LoanStatusHistory` | `Configurations/Lending/LoanStatusHistoryConfiguration.cs` | Immutable; no BaseRepository |

### New Migrations

| Migration | Purpose |
|-----------|---------|
| `20260412000001_AddLendingAggregate` | Creates all 7 lending tables + sequences (`dbo.ApplicationNumberSeq`, `dbo.LoanNumberSeq`) |
| `20260412000002_SeedLoanProducts` | Seeds 3 loan products (Personal, Home, Business) with deterministic GUIDs |

### Document Storage

**`IDocumentStorageService`** (Application abstraction) → **`LocalFileDocumentStorageService`** (Infrastructure impl)

```
DocumentStorage:BasePath          # Required — base directory for uploads
DocumentStorage:MaxFileSizeBytes  # Default 5,242,880 (5 MB)
```

**Security features:**
- Magic bytes validation (PDF, JPEG, PNG, Word, Excel)
- Extension allowlist (`.pdf`, `.jpg`, `.jpeg`, `.png`, `.docx`, `.xlsx`)
- Path traversal guard (rejects `..` in filename)
- `CombinedStream` — wraps non-seekable streams for magic byte inspection without consuming

### Repository Additions

| Repository | Interface | Pattern |
|------------|-----------|---------|
| `BorrowerRepository` | `IBorrowerRepository` | Extends `BaseRepository<Borrower>` |
| `LoanProductRepository` | `ILoanProductRepository` | Extends `BaseRepository<LoanProduct>` |
| `LoanApplicationRepository` | `ILoanApplicationRepository` | Extends `BaseRepository<LoanApplication>` |
| `LoanRepository` | `ILoanRepository` | Extends `BaseRepository<Loan>` |
| `EmiRepository` | `IEmiRepository` | Extends `BaseRepository<Emi>` |
| `ApplicationStatusHistoryRepository` | `IApplicationStatusHistoryRepository` | Direct `DbContext` injection (no base class) |
| `LoanStatusHistoryRepository` | `ILoanStatusHistoryRepository` | Direct `DbContext` injection (no base class) |

> ⚠️ **`ApplicationStatusHistoryRepository` and `LoanStatusHistoryRepository`** do NOT extend `BaseRepository` — they are append-only audit repositories with no update/delete operations.

### Unit of Work

`UnitOfWork` exposes all lending repositories via lazy-initialized properties. They are **not registered individually in DI** — always access them through `IUnitOfWork`.

```csharp
// ✅ Correct — via UoW
await _unitOfWork.Borrowers.GetByIdAsync(borrowerId);

// ❌ Wrong — direct DI injection of individual repo
public MyHandler(IBorrowerRepository repo) { ... }
```

---

**Maintained by**: Velocity Credit Development Team  
**Last Updated**: 2026-04-14

---

## 🤖 Phase 4: AI Persistence

### AI Entity Configurations

| Entity | Configuration File | Notes |
|--------|-------------------|-------|
| `CreditAssessment` | `Configurations/AI/CreditAssessmentConfiguration.cs` | BorrowerId FK, AssessedAt index |
| `LoanRecommendation` | `Configurations/AI/LoanRecommendationConfiguration.cs` | BorrowerId FK, GeneratedAt index |
| `AnomalyAlert` | `Configurations/AI/AnomalyAlertConfiguration.cs` | BorrowerId FK, Status + DetectedAt index |
| `FinancialHealthAssessment` | `Configurations/AI/FinancialHealthAssessmentConfiguration.cs` | BorrowerId FK, AssessedAt index |
| `ChatConversation` | `Configurations/AI/ChatConversationConfiguration.cs` | UserId index, Status column |
| `ChatMessage` | `Configurations/AI/ChatMessageConfiguration.cs` | ConversationId FK, SentAt index |

### AI Repository Implementations

| Repository | Interface | Pattern |
|------------|-----------|---------|
| `CreditAssessmentRepository` | `ICreditAssessmentRepository` | Extends `BaseRepository<CreditAssessment>` with `AsNoTracking()` reads |
| `LoanRecommendationRepository` | `ILoanRecommendationRepository` | Extends `BaseRepository<LoanRecommendation>` with `AsNoTracking()` reads |
| `AnomalyAlertRepository` | `IAnomalyAlertRepository` | Extends `BaseRepository<AnomalyAlert>` with `AsNoTracking()` reads |
| `FinancialHealthAssessmentRepository` | `IFinancialHealthAssessmentRepository` | Extends `BaseRepository<FinancialHealthAssessment>` with `AsNoTracking()` reads |
| `ChatConversationRepository` | `IChatConversationRepository` | Extends `BaseRepository<ChatConversation>` with pagination |

### ApplicationDbContext Changes

Six new `DbSet<>` properties added to `ApplicationDbContext`:

```csharp
public DbSet<CreditAssessment> CreditAssessments => Set<CreditAssessment>();
public DbSet<LoanRecommendation> LoanRecommendations => Set<LoanRecommendation>();
public DbSet<AnomalyAlert> AnomalyAlerts => Set<AnomalyAlert>();
public DbSet<FinancialHealthAssessment> FinancialHealthAssessments => Set<FinancialHealthAssessment>();
public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();
public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
```

### Unit of Work

`UnitOfWork` exposes all AI repositories via lazy-initialized properties, following the same pattern as Lending:

```csharp
// ✅ Correct — via UoW
await _unitOfWork.CreditAssessments.GetLatestByBorrowerIdAsync(borrowerId);
await _unitOfWork.AnomalyAlerts.GetByBorrowerIdAsync(borrowerId, status);

// ❌ Wrong — direct DI injection of individual repo
public MyHandler(ICreditAssessmentRepository repo) { ... }
```

---

## 🧠 Phase 4: AI Infrastructure & Integration

### ONNX Runtime Services

All ONNX services are registered as **Singleton** — `InferenceSession` is expensive to create (~100ms) but thread-safe for concurrent `Run()` calls.

| Service | Interface | Model | Features | Output |
|---------|-----------|-------|----------|--------|
| `OnnxCreditScoringService` | `ICreditScoringService` | `credit_scoring_v1.onnx` (LightGBM) | 14 features | P(default), feature importance |
| `OnnxLoanRecommendationService` | `ILoanRecommendationService` | `loan_recommendation_v1.onnx` (XGBoost) | 8 features | 4-class probabilities (Personal/Business/Education/Emergency) |
| `OnnxAnomalyDetectionService` | `IAnomalyDetectionService` | `anomaly_detection_v1.onnx` (XGBoost) | 16 features | Batched inference, P(fraud) → IF-style anomaly scores, explanations |
| `OnnxFinancialHealthService` | `IFinancialHealthService` | `financial_health_v3_rf_processed_input.onnx` (RF) | 13 features | P(delinquent), health recommendations |

### Feature Mappers

Stateless singleton classes that transform domain value objects to ONNX-compatible float arrays:

| Mapper | Input | Output | Key Transformations |
|--------|-------|--------|---------------------|
| `CreditScoringFeatureMapper` | `CreditScoringFeatures` | `float[14]` | log1p(income), age bands, employment stability, trade line ratios |
| `LoanRecommendationFeatureMapper` | `LoanRecommendationFeatures` | `float[8]` | CIBIL normalization, grade encoding, log income |
| `AnomalyDetectionFeatureMapper` | `TransactionFeatures` | `float[16]` | Channel mapping, night flag, z-score thresholds, iso_score=0 (Option A) |
| `FinancialHealthFeatureMapper` | `FinancialHealthFeatures` | `float[13]` | Outlier clipping, derived features (log income, total past due) |

### Semantic Kernel Chatbot

| Component | Purpose |
|-----------|---------|
| `ChatbotKernelFactory` | Creates Semantic Kernel instances with OpenAI/Ollama provider |
| `SemanticKernelChatbotService` | Implements `IChatbotService` with function-calling plugins |
| `EmiCalculatorPlugin` | Pure-math EMI calculation (P × r × (1+r)^n / ((1+r)^n - 1)) |
| `FaqPlugin` | In-memory keyword-matching FAQ with 15+ VelocityCredit entries |

### Configuration

All AI options are bound from `appsettings.json` section `"AI"`:

```json
{
  "AI": {
    "ModelsPath": "AI/Models",
    "CreditScoring": { "ModelFileName": "credit_scoring_v1.onnx" },
    "FinancialHealth": { "ModelFileName": "financial_health_v3_rf_processed_input.onnx" },
    "AnomalyDetection": { "ModelFileName": "anomaly_detection_v1.onnx" },
    "LoanRecommendation": { "ModelFileName": "loan_recommendation_v1.onnx" },
    "Chatbot": { "Provider": "Ollama", "OllamaEndpoint": "http://localhost:11434" }
  }
}
```

---

### Razorpay Integration

**`IRazorpayService`** → **`RazorpayService`** — uses `IHttpClientFactory` named client with Basic auth.

| Method | Purpose |
|--------|---------|
| `CreateOrderAsync` | Creates Razorpay order (amount → paise via `MoneyConstants.Round`) |
| `VerifyPaymentSignature` | HMAC-SHA256 verification of `orderId\|paymentId` |
| `VerifyWebhookSignature` | HMAC-SHA256 verification of webhook body |
| `CreateTransferAsync` | NEFT/IMPS disbursement transfer |
| `CreateSubscriptionAsync` | Subscription creation with configurable `planId` |
| `CreateCustomerAsync` | Creates a Razorpay customer |
| `CreateRefundAsync` | Full/partial refund on a captured payment |
| `KeyId` (property) | Razorpay public `key_id` surfaced to clients so Razorpay Checkout can be initialised without leaking the secret. |
| `DefaultSubscriptionPlanId` (property) | Plan id used by `SetupAutoDebitCommandHandler` when none is supplied explicitly. |

**Configuration** (`appsettings.json`):
```json
{
  "Razorpay": {
    "KeyId": "rzp_test_...",
    "KeySecret": "...",
    "WebhookSecret": "whsec_...",
    "BaseUrl": "https://api.razorpay.com/v1/",
    "DefaultSubscriptionPlanId": "plan_..."
  }
}
```

### Bank Statement Parsing

**`CsvTransactionParser`** — auto-detects HDFC/SBI/ICICI column layouts from headers. Preserves source row numbers for downstream traceability. Supports Debit-only, Credit-only, and Amount-based column layouts.

**`TransactionCategorizationEngine`** — 16 keyword-based rules for Indian banking patterns (salary, EMI, UPI, rent, groceries, etc.).

**`RecurrenceDetector`** — groups by normalized description (numbers stripped), detects Monthly/Bi-Weekly/Weekly intervals.

### Notification Sender

**`LoggingNotificationSender`** — development-mode sender that logs channel + notification ID without exposing PII (recipient, subject are redacted).

> ⚠️ Production should replace this with a real sender (e.g., SendGrid, AWS SES).

### Background Jobs

All jobs use `BackgroundService` + `PeriodicTimer`, configurable via `BackgroundJobOptions`:

| Job | Purpose | Default Interval |
|-----|---------|-----------------|
| `EmiStatusUpdateJob` | Marks overdue EMIs | Daily 00:30 UTC |
| `StalePaymentCleanupJob` | Expires stale initiated payments | Every 15 min |
| `NotificationProcessorJob` | Claims and dispatches queued notifications | Every 30 sec |
| `EmiReminderJob` | Sends upcoming EMI reminders | Daily 09:00 UTC |
| `DisbursementPollingJob` | Polls Razorpay transfer status | Every 30 min |

> **Important**: Background jobs are only registered in the **API host** (not AdminApi) to prevent duplicate processing. Pass `enableBackgroundJobs: false` to `AddInfrastructure()` for non-worker hosts.

### Phase 3 Repository Additions

| Repository | Pattern |
|------------|---------|
| `PaymentRepository` | Extends `BaseRepository<Payment>` |
| `PaymentStatusHistoryRepository` | Direct `DbContext` (audit-only) |
| `DisbursementTransferRepository` | Extends `BaseRepository<DisbursementTransfer>` |
| `AutoDebitMandateRepository` | Extends `BaseRepository<AutoDebitMandate>` |
| `TransactionLogRepository` | Extends `BaseRepository<TransactionLog>` |
| `TransactionRecordRepository` | Extends `BaseRepository<TransactionRecord>` |
| `FinancialStatementRepository` | Extends `BaseRepository<FinancialStatement>` |
| `NotificationRepository` | Extends `BaseRepository<Notification>` |

### DI Registration

```csharp
// API host — runs background jobs
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

// AdminApi host — no background jobs
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment, enableBackgroundJobs: false);
```

---

## 🛡️ Phase 3: Cross-Cutting Concerns

### Health Checks

Registered via `AddPhase3HealthChecks()` and exposed at `/health`:

| Check | Tags | Degraded Threshold | Unhealthy Threshold |
|-------|------|-------------------|---------------------|
| `RazorpayHealthCheck` | `razorpay`, `ready`, `external`, `payment` | 401 (auth failed) / Mode-key mismatch | 5xx / timeout / unreachable |
| `NotificationQueueHealthCheck` | `internal`, `notification` | ≥ 500 queued | ≥ 1000 queued |
| `StalePaymentHealthCheck` | `internal`, `payment` | ≥ 10 stale (> 30 min) | ≥ 20 stale |

### OpenTelemetry Metrics

Custom meters are registered as singletons via `AddPhase3Metrics()` and subscribed in `ServiceDefaults`:

| Meter Name | Instruments |
|------------|------------|
| `VelocityCredit.Payments` | Counters: `created`, `captured`, `failed`, `refunded`, `webhook_processed`; Histogram: `webhook_duration_ms`; Counters: `disbursements.initiated`, `disbursements.completed` |
| `VelocityCredit.Analytics` | Counters: `uploads`, `transactions_parsed`; Histogram: `parse_duration_ms` |
| `VelocityCredit.Notifications` | Counters: `sent`, `failed`; Gauge: `queue_depth` |

> **Thread safety**: `NotificationMetrics.UpdateQueueDepth` uses `Interlocked.Exchange` for safe cross-thread gauge updates.

## 🔐 Phase 4: AI Cross-Cutting Concerns

### Model Security

**`ModelIntegrityVerifier`** (`AI/Security/`): Computes SHA-256 hashes of ONNX model files at startup and verifies against expected values in `model_registry.json`. Also cross-checks that every model filename in `AiOptions` (e.g., `AI:CreditScoring:ModelFileName`) has a matching registry entry — config overrides cannot bypass verification. Fails fast on mismatch to prevent tampered or corrupted models from loading.

**`FeatureVectorSanitizer`** (`AI/Services/`): Validates ONNX input feature vectors before inference — replaces `NaN` → `0f`, `+Infinity` → `float.MaxValue`, `-Infinity` → `float.MinValue`. Logs a single aggregated warning per call with sanitized indices. Also validates model outputs are finite.

### AI Model Warmup

**`AiModelWarmupService`** (`AI/Services/`): `IHostedService` that runs at startup to:
1. Verify model integrity via `ModelIntegrityVerifier` (including config/registry consistency)
2. Execute dummy inference on all 4 ONNX models to warm JIT and eliminate cold-start latency

Individual model warmup failures are logged as warnings but don't prevent app startup. `OperationCanceledException` is always propagated to honor startup cancellation. Integrity verification failures are fatal. Gated behind `AI:EnableWarmup` (default: `true`); set to `false` for hosts that don't serve AI endpoints.

### AI Health Checks

**`AiModelHealthCheck`** (`HealthChecks/`): Registered with tag `ai` at `/health`. Verifies all 4 ONNX AI services (`ICreditScoringService`, `ILoanRecommendationService`, `IAnomalyDetectionService`, `IFinancialHealthService`) are resolvable from DI. Uses `Debug` log level to avoid log spam on frequent health check polls:

| Status | Condition |
|--------|-----------|
| Healthy | All 4 services resolve |
| Degraded | Some services unavailable |
| Unhealthy | No services available |

### AI Telemetry

**`AiMetrics`** (`Telemetry/`): OpenTelemetry metrics for AI operations. Meter `VelocityCredit.AI` is subscribed in `ServiceDefaults/Extensions.cs`:

| Meter: `VelocityCredit.AI` | Type | Labels |
|-----------------------------|------|--------|
| `velocity.ai.inferences_total` | Counter | `model_name` |
| `velocity.ai.inference_errors_total` | Counter | `model_name` |
| `velocity.ai.inference_duration_ms` | Histogram | `model_name` |
| `velocity.ai.chatbot_messages_total` | Counter | `direction` |
| `velocity.ai.chatbot_tool_invocations` | Counter | `tool_name` |
| `velocity.ai.chatbot_fallbacks_total` | Counter | — |
| `velocity.ai.pii_detections_total` | Counter | `pii_type` |

## 📋 Phase 5: Admin Infrastructure

### Admin Repository Implementations (`Repositories/Admin/`)

| Repository | Base Class | Key Features |
|-----------|-----------|-------------|
| `AdminAuditLogRepository` | Standalone (AuditLogEntity base) | Append-only — Add + paged/filtered reads. No update/delete. |
| `ReconciliationReportRepository` | `BaseRepository<ReconciliationReport>` | Paged queries, include items, optimistic concurrency |
| `ReconciliationItemRepository` | `BaseRepository<ReconciliationItem>` | Filtered paging by report/status, bulk AddRange |
| `DashboardSnapshotRepository` | `BaseRepository<DashboardSnapshot>` | Upsert by SnapshotDate |
| `AdminNotificationPreferenceRepository` | `BaseRepository<AdminNotificationPreference>` | Upsert by AdminUserId |

### EF Core Configurations (`Persistence/Configurations/Admin/`)

| Configuration | Key Features |
|--------------|-------------|
| `AdminAuditLogConfiguration` | No soft-delete (AuditLogEntity), 5 named indexes, enums as int |
| `ReconciliationReportConfiguration` | RowVersion, cascade delete to Items, decimal(18,2) for amounts |
| `ReconciliationItemConfiguration` | Filtered index on nullable PaymentId, decimal(18,4) for fees |
| `DashboardSnapshotConfiguration` | Unique SnapshotDate, JSON as nvarchar(2000), decimal(5,2) for rates |
| `AdminNotificationPreferenceConfiguration` | Unique AdminUserId, decimal(5,2) for thresholds |

### Services

| Service | Location | Purpose |
|---------|----------|---------|
| `ReconciliationEngine` | `Services/` | Two-lane matching: payments lane (Razorpay settlements ↔ DB payments) + disputes lane (Razorpay chargeback adjustments ↔ DB `Dispute` aggregates, Phase 04 §28). Disputes-lane rows are tagged in `RazorpaySettlementId` with prefix `chargeback:adj_xxx` / `dispute:disp_xxx`. |
| `RazorpaySettlementService` | `Services/` | **Stub** for Razorpay Settlements API (returns empty data). Replace with real API integration before production. |
| `Razorpay/StubRazorpayChargebackSource` | `Services/Razorpay/` | **Stub** for the Razorpay Adjustments API used by the disputes reconciliation lane (Phase 04 §28). Returns 0 chargebacks; replace with a real `/v1/settlements/adjustments` call before production. |
| `DashboardAggregationService` | `Services/` | EF Core LINQ queries for dashboard KPI computation. All metrics are windowed consistently. |
| `StateSnapshotService` | `Services/` | Captures entity state as JSON for audit logging. Entity types must match registered snapshot strategies. |
| `CorrelationIdProvider` | `Services/` | Extracts/generates X-Correlation-ID per request. Caches generated ID when HttpContext is null (background jobs). |

### Background Jobs

| Job | Schedule | Purpose |
|-----|----------|---------|
| `DashboardSnapshotJob` | Daily 1:00 AM IST | Pre-computes dashboard metrics |
| `ReconciliationJob` | Daily 2:00 AM IST | Reconciles yesterday's payments with Razorpay |
| `NpaClassificationJob` | Daily 3:00 AM IST | Classifies 90+ DPD loans as NPA per RBI guidelines |
| `AdminAlertJob` | Every 15 minutes | Checks high-risk applications, reconciliation mismatches, and disbursement failures |
| `AuditLogArchiveJob` | Monthly 1st at 5:00 AM IST | Archives audit logs older than 12 months |

> **IST Scheduling:** All jobs use `JobSchedulingHelper` for IST (UTC+5:30) time calculations.

### Repository Safety

- **Pagination guards:** `ReconciliationReportRepository` and `ReconciliationItemRepository` clamp `pageNumber`/`pageSize` to minimum 1 to prevent EF `Skip()` errors.
- **Upsert safety:** `DashboardSnapshotRepository.UpsertAsync` and `AdminNotificationPreferenceRepository.UpsertAsync` preserve `Id` and `RowVersion` when updating existing rows, preventing PK/concurrency corruption from `SetValues()`.
- **Read-only queries:** `GetByIdWithItemsAsync` uses `AsNoTracking()` to avoid change-tracker side effects.

### DI Registration

Phase 5 admin services registered via `AddPhase5AdminServices()` in `DependencyInjection.Phase5.cs` (partial class). Background jobs are conditionally registered based on `enableBackgroundJobs` parameter.

### Phase 5 Health Checks

Registered via `AddPhase5HealthChecks()` and exposed at `/health` alongside Phase 3/4 checks:

| Check | Tags | Degraded Threshold | Unhealthy Threshold |
|-------|------|--------------------|---------------------|
| `DashboardSnapshotFreshnessCheck` | `internal`, `admin` | Snapshot > 24h old or missing | Snapshot > 72h old |
| `AuditLogTableGrowthCheck` | `internal`, `admin` | ≥ 500K rows | ≥ 1M rows |

> **Note**: `AuditLogTableGrowthCheck` caches the row count for 5 minutes to avoid running an expensive `COUNT(*)` on every health probe.
| `ReconciliationJobHealthCheck` | `internal`, `admin` | No completed report or > 48h since last | > 96h since last completed |

### Phase 5 Admin Metrics

**`AdminMetrics`** (`Telemetry/`): OpenTelemetry metrics for admin operations. Meter `VelocityCredit.Admin`:

| Metric | Type | Description |
|--------|------|-------------|
| `velocity.admin.dashboard.requests` | Counter | Dashboard stat requests (tagged: cached) |
| `velocity.admin.dashboard.refresh_duration_ms` | Histogram | Snapshot refresh time |
| `velocity.admin.reconciliation.runs` | Counter | Reconciliation reports executed (tagged: status) |
| `velocity.admin.reconciliation.duration_ms` | Histogram | Reconciliation end-to-end duration |
| `velocity.admin.reconciliation.items_processed` | Counter | Items by match status |
| `velocity.admin.audit.entries` | Counter | Audit log entries (tagged: action, success) |
| `velocity.admin.batch_review.size` | Histogram | Applications per batch review |
| `velocity.admin.batch_review.duration_ms` | Histogram | Batch review processing time |
| `velocity.admin.retry.disbursement` | Counter | Disbursement retry attempts |
| `velocity.admin.retry.notification` | Counter | Notification retry attempts |
| `velocity.admin.user.status_toggle` | Counter | User enable/disable actions |
| `velocity.admin.export.generated` | Counter | Export files generated (tagged: type) |


### AuditLogArchiveJob — durability notes

- Each batch is flushed through `StreamWriter → GZipStream → FileStream` and then `FileStream.Flush(flushToDisk: true)` is called **before** the batch's rows are deleted from `AdminAuditLogs`. This guarantees deleted audit rows are always durably persisted in the gzip archive, even if the process is interrupted between writing and deleting.
- Archive filenames include ticks and a short GUID suffix (`admin-audit-{yyyyMMddHHmmss}-{ticks}-{8-hex}.csv.gz`) so concurrent or same-second invocations cannot collide with `FileMode.CreateNew`.

### IUserRepository.GetByIdsAsync

- Added to support batch user lookups (e.g., from the admin audit-log query handler) and avoid N+1 patterns. Only returns users that exist; missing ids are silently skipped.
