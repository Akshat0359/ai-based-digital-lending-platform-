# Velocity Credit Application Layer



The Application layer contains the business use cases and application logic for the Velocity Credit system. This layer orchestrates the flow of data and implements CQRS patterns using MediatR.

## 📋 Overview

**Target Framework**: .NET 10  
**Layer**: Application (Clean Architecture)  
**Dependencies**: `VelocityCredit.Domain`, `VelocityCredit.Contracts`

## 🎯 Purpose

The Application layer is responsible for:
- **Use Cases**: Implementing business workflows and application logic
- **CQRS**: Commands (mutations) and Queries (reads) using MediatR
- **Validation**: Input validation using FluentValidation
- **Abstractions**: Defining interfaces for infrastructure services
- **DTOs & Mapping**: Converting between domain entities and contracts

## Recent updates

- **Razorpay refund reconciliation** — `IRefundFinalizer`
  (`Payments/Services/RefundFinalizer.cs`) is now the single entry point for
  applying a `Processed` refund's effects: parent `Payment.RegisterRefund`,
  EMI rollback to `Due`, and loan outstanding credit. Both the
  `refund.processed` webhook handler and the `RefundReconcileJob` safety net
  call it, so a missed webhook can no longer leave the payment `Captured`
  while the refund is settled. When the parent loan is already `Closed`, the
  finaliser deliberately does **not** mutate the loan / EMI (which would
  produce a Closed loan with `OutstandingPrincipal > 0`); instead it logs an
  error so ops can reconcile manually.
- **Dispute evidence — Razorpay document IDs** —
  `SubmitDisputeEvidenceCommandHandler` now sends only the `doc_*` id stored
  on `Document.RazorpayDocumentId`. Submissions for a document that hasn't
  been mirrored into Razorpay storage are rejected before the outbound call,
  with a clear actionable error message.
- **Refund initiation audit trail** — `InitiateRefundCommandHandler` no
  longer writes a no-op `(FromStatus == ToStatus)` `PaymentStatusHistory`
  row; the `Refund` aggregate is the audit trail for refund initiation, and
  `PaymentStatusHistory` is reserved for true `Payment` status transitions.
- `RunBureauCheckCommandHandler` now acquires an `IBureauCheckLock` per
  borrower before any provider call and re-checks the validity cache
  inside the lock, so two concurrent refreshes for the same borrower
  result in at most one (paid, non-idempotent) bureau hit.
- `GetCreditScoreQueryHandler` now treats a null `CibilScoreExpiresAtUtc`
  (or any missing bureau-score provenance field) as stale via
  `Borrower.HasValidBureauScore()`, so legacy rows predating the bureau
  migration cannot bypass freshness enforcement.
- `GetCreditScoreQueryHandler` now rejects `LoanApplicationId` links when the application's `LoanProductId` differs from the requested product, preventing inconsistent AI assessment linkage.
- `UploadTransactionLogCommandHandler` now removes transfer-category rows (`Transfer`, `Transfer (Inter-Account)`) before generating financial statements.

## 🏗️ Architecture Principle

> **Dependency Inversion**: This layer defines **what** the application needs (interfaces) without caring **how** it's implemented. The Infrastructure layer provides the concrete implementations.

```
VelocityCredit.Application (defines IProductRepository)
  ↓ depends on
VelocityCredit.Domain (entities: Product, User, etc.)

  ↑ implements
VelocityCredit.Infrastructure (provides ProductRepository)
```

## 📦 Project Structure

```
VelocityCredit.Application/
├── Abstractions/          # Interfaces for infrastructure
│   ├── Authentication/
│   │   ├── IAuthenticationService.cs
│   │   ├── IPasswordHasher.cs
│   │   ├── IPasswordValidator.cs
│   │   ├── IJwtTokenService.cs
│   │   ├── ITokenService.cs
│   │   └── PasswordValidationResult.cs
│   ├── Repositories/
│   │   ├── IUserRepository.cs
│   │   ├── IRoleRepository.cs
│   │   ├── IUserRoleRepository.cs
│   │   └── IUserTokenRepositories.cs
│   ├── ICurrentUser.cs
│   ├── IProductRepository.cs
│   ├── ITimeProvider.cs
│   └── IUnitOfWork.cs
├── Admin/          # Admin operations
│   ├── Commands/
│   │   ├── AssignRole/
│   │   ├── CreateRole/
│   │ ├── CreateUser/
│   │   ├── DeleteUser/
│   │   ├── InitializeSystem/
│   │   └── RemoveRole/
│   └── Queries/
│       ├── GetRoles/
│       └── GetUsers/
├── Auth/          # Authentication & authorization
│   ├── Commands/
│   │   ├── ChangePassword/
│   │   ├── ConfirmEmail/
│   │   ├── ForgotPassword/
│   │   ├── Login/
│   │   ├── Logout/
│   │   ├── RefreshToken/
│   │   ├── Register/
│   │   └── ResetPassword/
│   ├── Queries/
│   │   └── ValidateToken/
│   └── Validators/
│       ├── ChangePasswordRequestValidator.cs
│       ├── RegisterUserRequestValidator.cs
│       └── ResetPasswordRequestPasswordValidator.cs
├── Products/      # Product management
│   ├── Commands/
│   │   ├── CreateProduct/
│   │   │   ├── CreateProductCommand.cs
│   │   │   └── CreateProductCommandHandler.cs
│   │   ├── UpdateProduct/
│   │   │   ├── UpdateProductCommand.cs
│   │   │   └── UpdateProductCommandHandler.cs
│   │   └── DeleteProduct/
│   │       ├── DeleteProductCommand.cs
│   │       └── DeleteProductCommandHandler.cs
│   ├── Queries/
│   │   ├── GetProducts/
│   │   │├── GetProductsQuery.cs
│   │   │   └── GetProductsQueryHandler.cs
│   │ └── GetProductById/
│   │       ├── GetProductByIdQuery.cs
│   │       └── GetProductByIdQueryHandler.cs
│   └── Validators/
│  ├── CreateProductCommandValidator.cs
│       └── UpdateProductCommandValidator.cs
├── Common/       # Shared application components
│   ├── Behaviors/
│   │ ├── ValidationBehavior.cs
│   │   └── PerformanceBehavior.cs
│   ├── ApplicationRoles.cs
│   ├── BaseCommandHandler.cs
│   ├── InputSanitizer.cs
│   └── Result.cs
└── AssemblyReference.cs   # Assembly marker for scanning
```

## 🔧 Key Components

### 1. CQRS Pattern

**Commands** - Modify state:
```csharp
public record CreateProductCommand(
    string Name,
    decimal Price) : IRequest<Result<ProductDto>>;

public class CreateProductCommandHandler 
    : IRequestHandler<CreateProductCommand, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> Handle(
        CreateProductCommand request, 
CancellationToken cancellationToken)
    {
        var product = new Product 
     { 
         Name = request.Name, 
            Price = request.Price 
     };
        
        await _repository.AddAsync(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        
  return Result.Success(new ProductDto 
        { 
     Id = product.Id, 
       Name = product.Name,
            Price = product.Price 
        });
    }
}
```

**Queries** - Read state:
```csharp
public record GetProductsQuery : IRequest<Result<List<ProductDto>>>;

public class GetProductsQueryHandler 
    : IRequestHandler<GetProductsQuery, Result<List<ProductDto>>>
{
    public async Task<Result<List<ProductDto>>> Handle(
        GetProductsQuery request, 
  CancellationToken cancellationToken)
  {
        var products = await _repository.GetAllAsync(cancellationToken);
        
      var dtos = products.Select(p => new ProductDto 
        { 
     Id = p.Id, 
   Name = p.Name,
            Price = p.Price,
        RowVersion = p.RowVersion
   }).ToList();
  
        return Result.Success(dtos);
    }
}
```

### 2. Validation with FluentValidation

**Validator Classes**:
```csharp
public class CreateProductCommandValidator 
    : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name)
    .NotEmpty().WithMessage("Product name is required")
   .MaximumLength(200).WithMessage("Name too long");
  
     RuleFor(x => x.Price)
          .GreaterThan(0).WithMessage("Price must be positive");
    }
}
```

**Validation Behavior** - Automatic validation pipeline:
```csharp
public class ValidationBehavior<TRequest, TResponse> 
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var validationResults = await Task.WhenAll(
 _validators.Select(v => v.ValidateAsync(request)));
     
        var failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f != null)
          .ToList();
   
        if (failures.Any())
        {
         throw new ValidationException(failures);
 }
        
        return await next();
    }
}
```

### 3. Result Pattern

Explicit success/failure handling without exceptions:

```csharp
public class Result<T>
{
 public bool IsSuccess { get; init; }
    public T? Value { get; init; }
    public string? Error { get; init; }
    
  public static Result<T> Success(T value) => new() 
    { 
        IsSuccess = true, 
        Value = value 
    };
    
    public static Result<T> Fail(string error) => new() 
    { 
        IsSuccess = false, 
    Error = error 
    };
}
```

**Usage**:
```csharp
var result = await _mediator.Send(new GetProductByIdQuery(id));

if (!result.IsSuccess)
    return NotFound(result.Error);
    
return Ok(result.Value);
```

### 4. Abstractions

**Repository Interfaces** (`Abstractions/Repositories/`):
```csharp
public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Product>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(Product product, CancellationToken ct = default);
    Task UpdateAsync(Product product, byte[] originalRowVersion, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
```

**Authentication Interfaces** (`Abstractions/Authentication/`):
```csharp
public interface IPasswordValidator
{
    PasswordValidationResult Validate(string password);
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string hashedPassword, string providedPassword);
}

public interface IJwtTokenService
{
    string GenerateAccessToken(IEnumerable<Claim> claims);
    ClaimsPrincipal? ValidateToken(string token);
}
```

**Infrastructure Services**:
```csharp
public interface ICurrentUser
{
    Guid UserId { get; }
    string Email { get; }
    bool IsAuthenticated { get; }
    IEnumerable<string> Roles { get; }
}

public interface ITimeProvider
{
    DateTime UtcNow { get; }
    DateTime Now { get; }
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
```

### 5. MediatR Behaviors

**Performance Monitoring**:
```csharp
public class PerformanceBehavior<TRequest, TResponse> 
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<TRequest> _logger;
    private readonly Stopwatch _timer;
    
    public async Task<TResponse> Handle(...)
    {
        _timer.Restart();
      
        var response = await next();

        _timer.Stop();
        
        if (_timer.ElapsedMilliseconds > 500)
        {
            _logger.LogWarning(
      "Long Running Request: {Name} ({ElapsedMilliseconds} ms)",
    typeof(TRequest).Name,
             _timer.ElapsedMilliseconds);
   }
   
        return response;
    }
}
```

### 6. Base Command Handler

Provides common functionality for command handlers:

```csharp
public abstract class BaseCommandHandler
{
    protected readonly IUnitOfWork _unitOfWork;
 protected readonly ICurrentUser _currentUser;
    protected readonly ITimeProvider _timeProvider;
  
    protected BaseCommandHandler(
        IUnitOfWork unitOfWork,
      ICurrentUser currentUser,
        ITimeProvider timeProvider)
    {
        _unitOfWork = unitOfWork;
      _currentUser = currentUser;
        _timeProvider = timeProvider;
    }
}
```

## 📂 Feature Organization

Each feature follows a consistent folder structure:

```
Products/
├── Commands/
│   ├── CreateProduct/
│   │   ├── CreateProductCommand.cs       # Command definition
│   │ └── CreateProductCommandHandler.cs # Handler implementation
│   ├── UpdateProduct/
│   └── DeleteProduct/
├── Queries/
│   ├── GetProducts/
│   │   ├── GetProductsQuery.cs
│   │   └── GetProductsQueryHandler.cs
│   └── GetProductById/
└── Validators/
    ├── CreateProductCommandValidator.cs
    └── UpdateProductCommandValidator.cs
```

## 🔐 Authentication & Authorization

### Application Roles

Defined in `Common/ApplicationRoles.cs`:
```csharp
public static class ApplicationRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string User = "User";
}
```

### Authentication Commands

- **Login** - Authenticate user and return tokens
- **Register** - Create new user account
- **RefreshToken** - Renew access token
- **ChangePassword** - Update user password (authenticated)
- **ForgotPassword** - Request password reset token
- **ResetPassword** - Reset password with token
- **ConfirmEmail** - Verify email address
- **Logout** - Revoke refresh token

### Admin Operations

- **InitializeSystem** - Bootstrap admin user and roles
- **CreateUser** - Admin creates user account
- **DeleteUser** - Soft delete user
- **AssignRole** - Add role to user
- **RemoveRole** - Remove role from user
- **GetUsers** - List all users
- **GetRoles** - List all roles

## 🧩 MediatR Integration

### Service Registration

```csharp
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(
 typeof(AssemblyReference).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
});
```

### Request Flow

```
Controller receives request
  ↓
MediatR dispatcher
  ↓
ValidationBehavior (validates request)
  ↓
PerformanceBehavior (monitors execution time)
  ↓
Command/Query Handler (executes business logic)
  ↓
Returns Result<T>
  ↓
Controller maps to ApiResponse<T>
```

## 📦 NuGet Packages

| Package | Version | Purpose |
|---------|---------|---------|
| MediatR | 13.0.0 | CQRS pattern implementation |
| FluentValidation | 12.0.0 | Validation rules |
| FluentValidation.DependencyInjectionExtensions | 12.0.0 | DI integration |
| Microsoft.Extensions.Logging.Abstractions | 10.0.5 | Logging |

## 🔧 Usage Examples

### Creating a New Feature

**1. Define the Command**:
```csharp
// Products/Commands/CreateProduct/CreateProductCommand.cs
public record CreateProductCommand(
    string Name,
    decimal Price) : IRequest<Result<ProductDto>>;
```

**2. Create the Handler**:
```csharp
// Products/Commands/CreateProduct/CreateProductCommandHandler.cs
public class CreateProductCommandHandler 
    : BaseCommandHandler, 
      IRequestHandler<CreateProductCommand, Result<ProductDto>>
{
    private readonly IProductRepository _repository;
    
    public CreateProductCommandHandler(
        IProductRepository repository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ITimeProvider timeProvider)
  : base(unitOfWork, currentUser, timeProvider)
    {
        _repository = repository;
    }
    
    public async Task<Result<ProductDto>> Handle(
   CreateProductCommand request,
     CancellationToken cancellationToken)
    {
        var product = new Product
        {
 Name = request.Name,
     Price = request.Price
        };
        
        await _repository.AddAsync(product, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        
        var dto = new ProductDto
  {
            Id = product.Id,
     Name = product.Name,
            Price = product.Price,
      RowVersion = product.RowVersion
        };
 
     return Result.Success(dto);
    }
}
```

**3. Add Validation**:
```csharp
// Products/Validators/CreateProductCommandValidator.cs
public class CreateProductCommandValidator 
    : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
   .MaximumLength(200);
     
        RuleFor(x => x.Price)
            .GreaterThan(0);
    }
}
```

**4. Use in Controller**:
```csharp
[HttpPost]
public async Task<ActionResult<ApiResponse<ProductDto>>> CreateProduct(
    CreateProductRequest request)
{
    var command = new CreateProductCommand(request.Name, request.Price);
    var result = await _mediator.Send(command);
    
    if (!result.IsSuccess)
        return BadRequest(ApiResponse<object>.Fail(result.Error!));
        
    return CreatedAtAction(
    nameof(GetProduct),
        new { id = result.Value!.Id },
        ApiResponse<ProductDto>.Ok(result.Value, "Product created"));
}
```

## 🧪 Testing Strategies

### Unit Testing Handlers

```csharp
public class CreateProductCommandHandlerTests
{
    [Fact]
    public async Task Handle_ValidCommand_CreatesProduct()
    {
        // Arrange
 var mockRepo = new Mock<IProductRepository>();
        var mockUow = new Mock<IUnitOfWork>();
     var mockUser = new Mock<ICurrentUser>();
    var mockTime = new Mock<ITimeProvider>();
    
      var handler = new CreateProductCommandHandler(
         mockRepo.Object,
            mockUow.Object,
       mockUser.Object,
          mockTime.Object);
        
        var command = new CreateProductCommand("Test", 10.00m);
        
        // Act
        var result = await handler.Handle(command, CancellationToken.None);
        
        // Assert
        Assert.True(result.IsSuccess);
        mockRepo.Verify(x => x.AddAsync(
       It.IsAny<Product>(), 
It.IsAny<CancellationToken>()), Times.Once);
        mockUow.Verify(x => x.SaveChangesAsync(
       It.IsAny<CancellationToken>()), Times.Once);
    }
}
```

### Validation Testing

```csharp
public class CreateProductCommandValidatorTests
{
    [Fact]
    public void Validate_EmptyName_ReturnsError()
    {
        // Arrange
        var validator = new CreateProductCommandValidator();
        var command = new CreateProductCommand("", 10.00m);
        
        // Act
   var result = validator.Validate(command);
 
        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Name");
    }
}
```

## 📚 Design Patterns

### CQRS (Command Query Responsibility Segregation)
- **Commands**: Mutate state, return `Result<T>`
- **Queries**: Read state, never modify
- Clear separation of concerns

### Repository Pattern
- Abstractions defined in Application layer
- Implementations in Infrastructure layer
- Testable without database

### Unit of Work
- Groups repository operations
- Single transaction boundary
- Explicit SaveChanges

### Result Pattern
- No exceptions for business failures
- Explicit success/failure handling
- Type-safe error messages

### Mediator Pattern
- Decouples request from handler
- Pipeline behaviors (validation, logging)
- Single responsibility per handler

## 🚨 Error Handling

### Validation Errors
```csharp
FluentValidation.ValidationException
```
Caught by `ValidationBehavior` and converted to validation failure response.

### Business Logic Errors
```csharp
return Result.Fail("Product not found");
```
Returned as structured error response.

### Infrastructure Errors
```csharp
DbUpdateConcurrencyException
```
Handled in Infrastructure layer, returned as concurrency conflict.

## 📋 Best Practices

✅ **DO**:
- Keep handlers focused on single responsibility
- Use `Result<T>` for business logic outcomes
- Write validators for all commands
- Leverage `BaseCommandHandler` for common dependencies
- Use `CancellationToken` for async operations
- Return DTOs, never domain entities

❌ **DON'T**:
- Put infrastructure code in handlers
- Return domain entities from handlers
- Skip validation for any command
- Use exceptions for business logic failures
- Directly access DbContext (use repositories)

## 🔗 Related Documentation

- [Architecture Guide](../../docs/ARCHITECTURE.md) - Clean Architecture overview
- [Infrastructure Layer](../VelocityCredit.Infrastructure/README.md) - Repository implementations
- [Domain Layer](../VelocityCredit.Domain/README.md) - Business entities
- [API Documentation](../VelocityCredit.Api/README.md) - REST endpoints

## 🤝 Contributing

When adding new use cases:

1. **Create folder structure**: `Feature/Commands|Queries/CommandName/`
2. **Define command/query**: Record with `IRequest<Result<T>>`
3. **Implement handler**: Class implementing `IRequestHandler<,>`
4. **Add validator**: FluentValidation rules
5. **Write tests**: Unit tests for handler and validator
6. **Update documentation**: Add to this README

## 🔄 Version History

| Version | Date | Changes |
|---------|------|---------|
| 1.0.0 | 2025-01-24 | Initial release with CQRS pattern |
| 2.0.0 | 2026-04-13 | Phase 3: Payments, Analytics, Notifications (CQRS, pipeline behaviors, validators) |
| 2.1.0 | 2026-04-13 | Phase 3 Cross-Cutting: InputSanitizer (Razorpay ID, file name, category, IFSC validation) |
| 3.0.0 | 2026-04-14 | Phase 4: AI features (5 service interfaces, 10 CQRS handlers, 6 validators) |

---

**Maintained by**: Velocity Credit Development Team

---

## 💳 Phase 3: Payments, Analytics & Notifications

### Pipeline Behaviors (MediatR)

Pipeline order: **Validation → Idempotency → Transaction → Performance**

| Behavior | Marker Interface | Purpose |
|----------|-----------------|---------|
| `ValidationBehavior<,>` | — (always runs) | FluentValidation on all requests |
| `IdempotencyBehavior<,>` | `IIdempotentCommand` | Skips if Payment.Receipt already captured (DB-based dedup) |
| `TransactionBehavior<,>` | `ITransactionalCommand` | Wraps handler in `BeginTransaction`/`Commit`; guards rollback |
| `PerformanceBehavior<,>` | — (always runs) | Logs slow requests (>500ms) |

> **TransactionBehavior safety**: Only rolls back if this behavior successfully started the transaction. If `BeginTransactionAsync` fails (e.g., nested transaction), the original error propagates without masking. Rollback failures are logged but swallowed to preserve the root exception.

> **⚠️ `ITransactionalCommand` and side effects**: Do **not** mark a command as `ITransactionalCommand` if its handler performs non-idempotent external side effects (payment-gateway calls, outbound webhooks, message-broker publishes, etc.). The DbContext is configured with `EnableRetryOnFailure`. Any retry-strategy wrap of a user-initiated transaction will re-execute the handler body on transient failures, double-issuing those side effects. Handlers that need both transactional atomicity and retry resilience must self-manage their unit of work via `IUnitOfWork.ExecuteWithRetryAsync` and either move external calls outside the retried delegate or guard them with an idempotency key.

> **IdempotencyBehavior**: Uses `IPaymentRepository.GetByReceiptAsync()` for deduplication — not `IDistributedCache`. The receipt key format is `"vc-emi-{loanId}-{emiId}"` or `"vc-fc-{loanId}"`.

### CQRS Records

| Area | Commands | Queries |
|------|----------|---------|
| Payments | 8 | 5 |
| Analytics | 2 | 6 |
| Notifications | 2 | — |

### Validators

10 FluentValidation validators + `IndianBankValidators` (IFSC regex `^[A-Z]{4}0[A-Z0-9]{6}$`, account number 9–18 digits).  

---

## 🏦 Lending Feature (Sub-Phase 2C)

The Lending feature is the core of VelocityCredit — it covers the full lifecycle from borrower onboarding through loan disbursement and repayment.

### 📂 Lending Folder Structure

```
Lending/
├── Commands/
│   ├── Borrower/
│   │   ├── CreateBorrowerProfileCommand + Handler   # Onboard a new borrower (SHA-256 Aadhaar hash)
│   │   ├── UpdateBorrowerProfileCommand + Handler   # Update contact/employment details
│   │   ├── SubmitKycCommand + Handler               # Borrower submits for KYC review
│   │   ├── VerifyKycCommand + Handler               # Admin marks KYC as verified
│   │   └── RejectKycCommand + Handler               # Admin rejects KYC with reason
│   ├── Document/
│   │   ├── UploadDocumentCommand + Handler          # Upload file (magic-byte + size validated)
│   │   ├── VerifyDocumentCommand + Handler          # Admin marks document as verified
│   │   └── RejectDocumentCommand + Handler          # Admin rejects document with reason
│   ├── Guarantor/
│   │   ├── AddGuarantorCommand + Handler            # Add guarantor to draft application
│   │   └── RemoveGuarantorCommand + Handler         # Remove guarantor from draft application
│   ├── LoanApplication/
│   │   ├── CreateLoanApplicationCommand + Handler   # Create draft (VC-YYYYMMDD-NNNNN number)
│   │   ├── UpdateApplicationStepCommand + Handler   # Auto-save wizard step JSON
│   │   ├── SubmitLoanApplicationCommand + Handler   # Submit for review (status → UnderReview)
│   │   ├── PickUpApplicationCommand + Handler       # Admin claims application for review
│   │   ├── ReviewApplicationCommand + Handler       # Admin approve/reject
│   │   └── CancelLoanApplicationCommand + Handler   # Borrower cancels draft/submitted
│   └── Loan/
│       ├── CreateLoanFromApplicationCommand + Handler  # Admin creates loan from approved app
│       ├── MarkLoanDisbursedCommand + Handler          # Admin records disbursement
│       └── InitiateForeclosureCommand + Handler        # Borrower/admin initiates foreclosure
├── Queries/
│   ├── Borrower/
│   │   └── GetBorrowerProfileQuery + Handler
│   ├── LoanProduct/
│   │   ├── GetLoanProductsQuery + Handler           # Paginated list of active products
│   │   ├── GetLoanProductByIdQuery + Handler
│   │   ├── CalculateEmiQuery + Handler              # P×r×(1+r)^n / ((1+r)^n-1)
│   │   └── CheckProductEligibilityQuery + Handler   # DTI, age, CIBIL, income checks
│   ├── LoanApplication/
│   │   ├── GetMyApplicationsQuery + Handler         # Borrower's own applications (paged)
│   │   ├── GetLoanApplicationByIdQuery + Handler
│   │   ├── GetAdminApplicationQueueQuery + Handler  # Admin review queue (paged, filterable)
│   │   └── GetAdminApplicationDetailQuery + Handler # Full detail + borrower + DTI
│   └── Loan/
│       ├── GetMyLoansQuery + Handler
│       ├── GetLoanByIdQuery + Handler
│       ├── GetRepaymentScheduleQuery + Handler      # Full EMI schedule
│       └── GetDashboardSummaryQuery + Handler       # Borrower dashboard widget data
├── Validators/
│   ├── CreateLoanApplicationCommandValidator.cs
│   ├── ReviewApplicationCommandValidator.cs        # Conditional: approve vs reject fields
│   ├── AddGuarantorCommandValidator.cs             # Indian mobile + PAN regex
│   ├── UploadDocumentCommandValidator.cs           # MIME whitelist, 5 MB cap
│   ├── CalculateEmiQueryValidator.cs
│   └── MarkLoanDisbursedCommandValidator.cs
└── LendingMappings.cs                              # Entity → DTO mapping helpers
```

### 🔄 Lending Domain State Machines

#### Application Status Flow
```
Draft ──submit──► UnderReview ──pick-up──► InReview ──approve──► Approved ──► (loan created)
  │                   │                       │
  └──cancel──► Cancelled               reject──► Rejected
                                               │
                                         (virtual) Expired (30 days after approval with no loan)
```

#### Loan Status Flow
```
Sanctioned ──disburse──► Active ──all EMIs paid──► Closed(NormalClosure)
                           │
                           └──foreclosure──► Closed(ForeclosureClosure)
```

### 🔑 Key Business Rules

| Rule | Where Enforced |
|------|---------------|
| KYC must be `Verified` before submitting application | `SubmitLoanApplicationCommandHandler` |
| Requested amount must be within product `[Min, Max]` | `CreateLoanApplicationCommandValidator` + handler |
| Requested tenure must be within product `[Min, Max]` | Same as above |
| Rejection requires a reason | `ReviewApplicationCommandValidator` |
| Approved amount must be within product bounds | `ReviewApplicationCommandHandler` |
| Upload max 5 MB, allowed types: PDF/JPEG/PNG | `UploadDocumentCommandValidator` + handler (defence-in-depth) |
| Magic-byte validation (not just MIME header) | `LocalFileDocumentStorageService` |
| Aadhaar never stored in plaintext — SHA-256 hash only | `CreateBorrowerProfileCommandHandler` |
| Disbursement timestamp must not be >5 min in future | `MarkLoanDisbursedCommandValidator` |
| ApplicationNumber format: `VC-{YYYYMMDD}-{seq:D5}` | `CreateLoanApplicationCommandHandler` (SQL sequence) |
| LoanNumber format: `VCL-{YYYYMMDD}-{seq:D5}` | `CreateLoanFromApplicationCommandHandler` (SQL sequence) |

### 📐 EMI Calculation Formula

```
r = InterestRatePerAnnum / 12 / 100
EMI = P × r × (1 + r)^n / ((1 + r)^n - 1)

where:
  P = Principal (requested/approved amount)
  r = Monthly interest rate
  n = Tenure in months
```

### 🛡️ Security Notes

- **Aadhaar**: SHA-256 hashed immediately in `CreateBorrowerProfileCommandHandler`. Only last 4 digits stored in `BorrowerProfileDto`.
- **Documents**: Internal `StoragePath` is never exposed in `DocumentDto`. Magic-byte validation prevents disguised executables.
- **Path traversal**: `LocalFileDocumentStorageService` rejects filenames containing `..`.
- **Auth guard**: All command handlers throw `UnauthorizedAccessException` if `ICurrentUser.IsAuthenticated` is false.

### 🧪 Test Coverage (Sub-Phase 2C)

| Test Class | Tests | Coverage |
|-----------|-------|---------|
| `LocalFileDocumentStorageServiceTests` | 34 | Upload/download/delete/exists, magic bytes, path traversal, non-seekable streams |
| `CreateLoanApplicationCommandHandlerTests` | 11 | Happy path, KYC guard, product guard, amount/tenure bounds, auth guard |
| `ReviewApplicationCommandHandlerTests` | 10 | Approve/reject, wrong status, missing reason, amount bounds, auth guard |
| `UploadDocumentCommandHandlerTests` | 8 | All MIME types, size guard, compensating delete on DB failure, auth guard |
| `CreateLoanApplicationCommandValidatorTests` | ~15 | Boundary values, empty fields |
| `ReviewApplicationCommandValidatorTests` | ~20 | Conditional approve/reject fields |
| `AddGuarantorCommandValidatorTests` | ~25 | Phone regex, PAN regex, optional fields |
| `CalculateEmiQueryValidatorTests` | ~12 | Principal/rate/tenure bounds |
| `MarkLoanDisbursedCommandValidatorTests` | ~10 | Future timestamp, pre-2000 guard |
| `UploadDocumentCommandValidatorTests` | ~10 | MIME whitelist, size, stream null |

### 🔧 DI Registration

Lending validators are registered automatically via FluentValidation's assembly scanning:

```csharp
// In VelocityCredit.Application/DependencyInjection.cs
services.AddValidatorsFromAssembly(typeof(AssemblyReference).Assembly);
```

No manual registration needed — `AbstractValidator<T>` implementations are auto-discovered.

### ⚠️ Known Gotchas (for future contributors)

1. **Namespace collision in tests**: The test project has `VelocityCredit.UnitTests.Domain.Entities.Lending` — use `using DomainLending = VelocityCredit.Domain.Entities.Lending;` alias in any test file referencing domain entities.
2. **`[InlineData]` with `decimal`**: Not allowed (CS0182). Use `double` parameter and cast to `decimal` in the test body.
3. **`DocumentDto` has no `StoragePath`**: Internal storage paths are not exposed. Assert on `FileName` instead.
4. **`AddGuarantorCommand`** has 9 parameters including `EmploymentType?` and `DocumentId?` — always supply all when constructing in tests.
5. **`EmiCalculationDto` and `EligibilityResultDto`** are `sealed class` (not records) — use object initializer syntax, not positional constructors.
6. **`KycStatus` enum**: Values are `Pending=0, Submitted=1, Verified=2, Rejected=3`. There is no `NotStarted`.

---

## 🤖 Phase 4: AI Features

The AI feature set adds five ML-driven capabilities: credit scoring, loan recommendations, anomaly detection, financial health assessment, and a chatbot. All handlers enforce borrower/user ownership via `ICurrentUser` — no client-supplied identity is accepted.

### 📂 AI Folder Structure

```
AI/
├── Commands/
│   ├── DetectAnomalies/
│   │   ├── DetectAnomaliesCommand.cs             # Trigger anomaly detection for a borrower
│   │   └── DetectAnomaliesCommandHandler.cs      # Loads transactions, calls ML service, creates alerts
│   └── DismissAnomalyAlert/
│       ├── DismissAnomalyAlertCommand.cs         # Dismiss an anomaly alert with reason
│       └── DismissAnomalyAlertCommandHandler.cs  # Validates ownership before dismissal
│   └── OverrideCreditAssessment/
│       ├── OverrideCreditAssessmentCommand.cs    # Admin override with reason (Phase 4 API)
│       └── OverrideCreditAssessmentCommandHandler.cs  # Validates admin identity, applies override
├── Queries/
│   ├── GetCreditScore/
│   │   ├── GetCreditScoreQuery.cs                # Request credit scoring for a borrower
│   │   └── GetCreditScoreQueryHandler.cs         # Builds features, calls ML, persists CreditAssessment
│   ├── GetCreditAssessment/
│   │   ├── GetCreditAssessmentQuery.cs           # Retrieve latest assessment
│   │   └── GetCreditAssessmentQueryHandler.cs    # Ownership check + read
│   ├── GetLoanRecommendations/
│   │   ├── GetLoanRecommendationsQuery.cs        # Get recommendations (24h cache)
│   │   └── GetLoanRecommendationsQueryHandler.cs # Cache check → ML service → persist
│   ├── GetAnomalyAlerts/
│   │   ├── GetAnomalyAlertsQuery.cs              # List alerts for a borrower
│   │   └── GetAnomalyAlertsQueryHandler.cs       # Ownership check + filtered read
│   ├── GetFinancialHealth/
│   │   ├── GetFinancialHealthQuery.cs            # Get health assessment (7-day cache)
│   │   └── GetFinancialHealthQueryHandler.cs     # Cache check → ML service → persist
│   ├── SendChatMessage/
│   │   ├── SendChatMessageQuery.cs               # Send message (no client UserId)
│   │   └── SendChatMessageQueryHandler.cs        # Creates/continues conversation, calls chatbot
│   ├── GetChatConversations/
│   │   ├── GetChatConversationsQuery.cs          # Paginated conversation list (uses CurrentUser)
│   │   └── GetChatConversationsQueryHandler.cs
│   └── GetChatMessages/
│       ├── GetChatMessagesQuery.cs               # Get messages for a conversation
│       └── GetChatMessagesQueryHandler.cs        # Ownership validation via CurrentUser
│   ├── GetAiDashboard/
│   │   ├── GetAiDashboardQuery.cs                # Admin AI dashboard (Phase 4 API)
│   │   └── GetAiDashboardQueryHandler.cs         # Returns model statuses, chatbot usage, alerts
│   ├── GetAllCreditAssessments/
│   │   ├── GetAllCreditAssessmentsQuery.cs       # Admin paginated credit assessments
│   │   └── GetAllCreditAssessmentsQueryHandler.cs # No ownership check (admin)
│   └── GetAdminCreditAssessment/
│       ├── GetAdminCreditAssessmentQuery.cs      # Admin single assessment by ID
│       └── GetAdminCreditAssessmentQueryHandler.cs # Full detail including SHAP
└── Validators/
    ├── GetCreditScoreQueryValidator.cs
    ├── GetLoanRecommendationsQueryValidator.cs
    ├── GetFinancialHealthQueryValidator.cs
    ├── DetectAnomaliesCommandValidator.cs
    ├── DismissAnomalyAlertCommandValidator.cs
    └── SendChatMessageQueryValidator.cs           # Aadhaar pattern detection, 4000-char limit
```

### AI Service Abstractions (`Abstractions/AI/`)

| Interface | Purpose |
|-----------|---------|
| `ICreditScoringService` | ONNX credit scoring model inference |
| `ILoanRecommendationService` | Loan product recommendation engine |
| `IAnomalyDetectionService` | Transaction anomaly detection |
| `IFinancialHealthService` | Financial health classification |
| `IChatbotService` | Semantic Kernel chatbot integration |

### AI Repository Abstractions (`Abstractions/Repositories/AI/`)

| Interface | Purpose |
|-----------|---------|
| `ICreditAssessmentRepository` | CRUD for `CreditAssessment` entities |
| `ILoanRecommendationRepository` | CRUD for `LoanRecommendation` entities |
| `IAnomalyAlertRepository` | CRUD for `AnomalyAlert` entities |
| `IFinancialHealthAssessmentRepository` | CRUD for `FinancialHealthAssessment` entities |
| `IChatConversationRepository` | CRUD for `ChatConversation` entities (with pagination) |

### 🛡️ Security Design

| Concern | How Handled |
|---------|------------|
| Borrower ownership | All borrower-scoped handlers derive borrower from `GetCurrentUserId()` + `GetByUserIdAsync()` |
| Chat ownership | All chat handlers derive UserId from `CurrentUser.UserId` — no client-supplied UserId |
| Alert dismissal | `DismissAnomalyAlertCommandHandler` validates `alert.BorrowerId` matches current user's borrower |
| Archived conversations | `SendChatMessageQueryHandler` blocks sends to archived conversations |
| Message capacity | `CanAcceptMessage(maxMessages: 98)` reserves capacity for user + assistant message pair |
| Aadhaar detection | `SendChatMessageQueryValidator` rejects messages containing Aadhaar-like 12-digit patterns |

### 🔑 Key Business Rules

| Rule | Where Enforced |
|------|---------------|
| Credit assessment uses domain entity as single source of truth for RiskLevel | `GetCreditScoreQueryHandler` — domain `SetCreditResult()` derives RiskLevel |
| Financial health uses domain entity as single source of truth for HealthCategory | `GetFinancialHealthQueryHandler` — domain `SetHealthResult()` derives category |
| Loan recommendations expire after 24 hours | `LoanRecommendation.IsValid()` |
| Financial health assessments cached for 7 days | `GetFinancialHealthQueryHandler` |
| Anomaly detection requires ≥ 10 transactions | `DetectAnomaliesCommandHandler` |
| Max 100 active alerts per borrower | `DetectAnomaliesCommandHandler` |

### 🔒 PII Sanitization (`Common/PiiSanitizer.cs`)

Static utility for stripping Indian financial PII from text before logging, LLM calls, or persistence:

| Method | Description | Replacement |
|--------|-------------|-------------|
| `RedactAadhaar(string?)` | Strips 12-digit Aadhaar numbers (space/hyphen separated) | `[REDACTED_AADHAAR]` |
| `RedactPan(string?)` | Strips 10-char PAN numbers | `[REDACTED_PAN]` |
| `SanitizeAll(string?)` | Applies both Aadhaar and PAN redaction | Combined |
| `ContainsPii(string?)` | Fast boolean check without allocation | `true`/`false` |

Uses `[GeneratedRegex]` for compile-time optimized pattern matching. Call `SanitizeAll()` before sending user text to external AI services (Section 22.1 of Phase 4 plan).

## 📋 Phase 5: Admin Application Layer

### Admin Commands (`Admin/Commands/`)

| Directory | Command | Auditable | Transactional | Purpose |
|-----------|---------|-----------|---------------|---------|
| `Reconciliation/` | `RunReconciliationReportCommand` | ✅ | ✅ | Run 3-pass reconciliation for a date range |
| `Reconciliation/` | `ResolveReconciliationItemCommand` | ✅ | ✅ | Resolve a mismatched reconciliation item |
| `Reconciliation/` | `ReconcilePaymentCommand` | ✅ | ✅ | Manually reconcile a payment |
| `Retry/` | `RetryDisbursementCommand` | ✅ | ✅ | Retry a failed disbursement transfer |
| `Retry/` | `RetryNotificationCommand` | ✅ | — | Retry a failed notification |
| `Dashboard/` | `RefreshDashboardSnapshotCommand` | ✅ | — | Force-refresh dashboard metrics |
| `Dashboard/` | `UpdateAdminNotificationPreferenceCommand` | — | — | Update admin notification preferences |
| `Application/` | `BatchReviewApplicationsCommand` | — | ✅ | Batch approve/reject loan applications |
| `Application/` | `AssignApplicationToReviewerCommand` | ✅ | — | Assign reviewer to an application |
| `Export/` | `ExportReconciliationReportCommand` | — | — | Export reconciliation report (CSV/Excel) |
| `Export/` | `ExportAdminAuditLogCommand` | — | — | Export audit log (CSV/Excel) |
| `UserManagement/` | `ToggleUserStatusCommand` | ✅ | — | Enable/disable admin user account |

### Admin Abstractions

| Interface | Purpose |
|-----------|---------|
| `IAuditableAdminCommand` | Marker for commands that generate automatic audit logs |
| `IStateSnapshotService` | Captures entity state as JSON for before/after audit snapshots |
| `ICorrelationIdProvider` | Provides per-request correlation ID for audit log linking |
| `IReconciliationEngine` | Orchestrates 3-pass Razorpay reconciliation algorithm |
| `IRazorpaySettlementService` | Fetches Razorpay settlement data for reconciliation |
| `IDashboardAggregationService` | Computes dashboard KPI metrics via aggregation queries |

### Admin Repository Interfaces (`Abstractions/Repositories/Admin/`)

| Interface | Purpose |
|-----------|---------|
| `IAdminAuditLogRepository` | Append-only audit log CRUD (no update/delete) |
| `IReconciliationReportRepository` | Reconciliation report CRUD with paged items |
| `IReconciliationItemRepository` | Reconciliation item CRUD with bulk operations |
| `IDashboardSnapshotRepository` | Dashboard snapshot upsert by date |
| `IAdminNotificationPreferenceRepository` | Notification preference upsert by admin user |

### AdminAuditBehaviour Pipeline

MediatR `IPipelineBehavior` registered in AdminApi between Transaction and Performance behaviors:

```
Validation → Idempotency → Transaction → AdminAudit → Performance → Handler
```

- Intercepts commands implementing `IAuditableAdminCommand`
- **Skips audit** (with warning) when `ICurrentUser.UserId` is not a valid GUID
- Captures before/after state via `IStateSnapshotService` (skips previous-state capture when `TargetEntityId == Guid.Empty`)
- For **create operations** where `TargetEntityId == Guid.Empty`, extracts the entity ID from `Result<Guid>` responses
- Creates `AdminAuditLog` entries on success
- On failure, uses `IServiceScopeFactory` to persist failure logs in a separate DI scope with `CancellationToken.None` (survives both transaction rollback and request cancellation)

### Admin Handlers — recent hardening

- `BatchReviewApplicationsCommand` returns `Result<BatchReviewResultDto>` with real per-item outcomes (`Results[].Success` + `ErrorMessage`). The `ApplicationDecision` enum includes `ApproveWithConditions`; `BatchReviewItem.Conditions` (string) is forwarded to `LoanApplication.Approve(..., conditions: ...)` when that decision is used and is required to be non-empty.
- `GetAdminAuditLogsQueryHandler` pushes `EntityId` and `Severity` filters into the repository. `Severity` is expanded to a matching `AdminAction` set via `AdminActionCatalogue` so SQL paging + total counts stay consistent with the applied filters. Admin display fields are batch-loaded through `IUserRepository.GetByIdsAsync` (no more per-row N+1).
- `ResolveReconciliationItemCommand` returns `Result<ResolveReconciliationItemResultDto>` populated from the persisted entity state so API responses always reflect saved values.
- `RequestInfoCommandHandler` only sends a notification when a real `ApplicationUser` id can be resolved for the borrower; otherwise `NotificationSent=false` and a warning is logged.
- `UploadSettlementCommand` uses a dedicated `AdminAction.SettlementUploaded` audit action (separate from `ReconciliationReportGenerated`).
- `GetPaymentRefundsQueryHandler` (Phase 03 §22.5) enforces borrower tenancy: a non-admin caller may read `/payments/{paymentId}/refunds` only for a payment whose loan they own; cross-borrower lookups return the same opaque "Payment not found" error so the endpoint cannot be used as an existence oracle. `Administrator` and `SuperAdmin` roles bypass the check (used by `AdminPaymentsController`).
- `ResumeAutoDebitSetupCommandHandler` (Phase 03 §20.1 B2) never echoes raw upstream Razorpay error messages — exceptions are logged with the subscription id but the user-facing failure is generic.
- `GetFundingBalanceQueryHandler` (Phase 03 §20.2 A14) uses `MoneyConstants.Round` (AwayFromZero) for rupee values, consistent with the rest of the lending domain.
