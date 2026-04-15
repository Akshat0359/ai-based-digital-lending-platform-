# Velocity Credit Unit Tests



Comprehensive unit tests for Velocity Credit's Domain, Application, and business logic layers using xUnit, Moq, AutoFixture, and FluentAssertions.

## Overview

This project contains **64+ unit test classes** covering the core business logic, CQRS handlers, validators, domain entities, common behaviors, and infrastructure cross-cutting concerns. Tests are isolated from external dependencies using mocks and test fixtures to ensure fast, reliable execution.

---

## Test Framework & Tools

| Tool | Version | Purpose |
|------|---------|---------|
| **xUnit** | 2.9.3 | Test framework |
| **Moq** | 4.20.72 | Mocking framework |
| **AutoFixture** | 4.18.1 | Test data generation |
| **AutoFixture.AutoMoq** | 4.18.1 | Auto-mocking with AutoFixture |
| **AutoFixture.Xunit2** | 4.18.1 | xUnit integration for AutoFixture |
| **FluentAssertions** | 7.0.0 | Fluent assertion library |
| **Coverlet** | 6.0.3 | Code coverage collection |

---

## Test Structure

```
VelocityCredit.UnitTests/
├── Application/
│ ├── Admin/
│   │   └── Commands/  # Admin command handler tests (6 test classes)
│   ├── AI/
│   │   └── Validators/      # AI validator tests (3 test classes)  ← NEW
│   │       ├── AiValidatorTests.cs
│   │       ├── GetCreditScoreQueryValidatorTests.cs
│   │       └── SendChatMessageQueryValidatorTests.cs
│   ├── Auth/
│   │   ├── Commands/      # Authentication command tests (8 test classes)
│   │   ├── Queries/          # Authentication query tests (1 test class)
│   │   └── Validators/              # Password validation tests (3 test classes)
│   ├── Common/
│   │   ├── Behaviors/                 # MediatR pipeline behaviors (2 test classes)
│   │   ├── BaseCommandHandlerTests.cs     # Base command handler tests
│   │   └── ResultTests.cs          # Result pattern tests
│   └── Products/
│       ├── Commands/        # Product command tests (3 test classes)
│       ├── Queries/        # Product query tests (2 test classes)
│       └── Validators/     # Product validation tests (3 test classes)
├── Domain/
│   ├── Common/
│   │   └── BaseEntityTests.cs          # Base entity tests (audit, soft delete, concurrency)
│   ├── Entities/
│   │   ├── AI/                                  # AI entity tests ← NEW
│   │   │   ├── CreditAssessmentTests.cs     # VelocityScore derivation, RiskLevel thresholds
│   │   │   ├── FinancialHealthAssessmentTests.cs # HealthCategory derivation
│   │   │   ├── AnomalyAlertTests.cs         # Severity derivation, dismiss with reason
│   │   │   ├── ChatConversationTests.cs     # Message count, CanAcceptMessage
│   │   │   ├── ChatMessageTests.cs          # Factory methods, content length enforcement
│   │   │   └── LoanRecommendationTests.cs   # Expiry check (IsValid)
│   │   ├── Lending/                             # Lending aggregate entity tests
│   │   │   ├── BorrowerTests.cs             # KYC state machine, GetAge, CanApplyForLoan
│   │   │   ├── LoanProductTests.cs          # IsEligible, IsDtiAcceptable, ValidateAmount/Tenure
│   │   │   ├── LoanApplicationTests.cs      # Application state machine, UpdateStep, IsExpired
│   │   │   ├── LoanTests.cs                 # Loan.Create, GenerateEmiSchedule, state transitions
│   │   │   └── EmiTests.cs                  # EMI state machine, CalculateLateFee, RecordPayment
│   │   ├── ApplicationRoleTests.cs        # ApplicationRole entity tests
│   │   ├── ApplicationUserTests.cs        # ApplicationUser entity tests
│   │   ├── EmailConfirmationTokenTests.cs # Email confirmation token tests
│   │   ├── PasswordResetTokenTests.cs     # Password reset token tests
│   │   ├── ProductTests.cs                # Product entity tests
│   │   └── UserRoleTests.cs               # UserRole entity tests
│   └── ValueObjects/
│       └── EmiCalculationTests.cs             # EMI formula: accuracy, guard clauses, precision
└── TestHelpers/
    ├── Builders/      # Test data builders (7 builders)
    │   ├── BorrowerBuilder.cs
    │   ├── LoanProductBuilder.cs
    │   └── LoanApplicationBuilder.cs
    ├── Exceptions/       # Test exception types
    └── Fixtures/          # Test fixtures and attributes (3 fixtures)

```

---

## Code Coverage Configuration

The project is configured with **80% coverage threshold** for both line and branch coverage:

```xml
<PropertyGroup>
  <CollectCoverage>true</CollectCoverage>
  <CoverletOutputFormat>opencover,cobertura</CoverletOutputFormat>
  <CoverletOutput>./TestResults/</CoverletOutput>
  <Threshold>80</Threshold>
  <ThresholdType>line,branch</ThresholdType>
</PropertyGroup>
```

---

## Test Coverage by Layer

### Domain Layer Tests (20 test classes)

**Purpose**: Verify domain entity behavior, business rules, and invariants.

#### Identity & Core Entities (7 test classes)

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `BaseEntityTests` | Audit tracking, soft delete, concurrency (RowVersion) | ✅ |
| `ApplicationRoleTests` | Role entity behavior and validation | ✅ |
| `ApplicationUserTests` | User entity behavior, email, password | ✅ |
| `EmailConfirmationTokenTests` | Email confirmation token generation and validation | ✅ |
| `PasswordResetTokenTests` | Password reset token generation and expiration | ✅ |
| `ProductTests` | Product entity business rules | ✅ |
| `UserRoleTests` | User-role relationship entity | ✅ |

#### Lending Entities (5 test classes)

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `BorrowerTests` | KYC state machine, `GetAge()`, `CanApplyForLoan()`, DTI ratio | ✅ |
| `LoanProductTests` | `IsEligible()` multi-criteria, `IsDtiAcceptable()`, `ValidateAmount/Tenure`, `GetRequiredDocuments()` | ✅ |
| `LoanApplicationTests` | Full application state machine, `UpdateStep`, `IsExpired`, `GetEffectiveStatus` | ✅ |
| `LoanTests` | `Loan.Create` factory, `GenerateEmiSchedule`, `MarkDisbursed`, `UpdateOutstandingAfterPayment` | ✅ |
| `EmiTests` | EMI state machine, `CalculateLateFee` with grace period, `RecordPayment` accumulation, `Waive` | ✅ |

#### AI Entities (6 test classes) ← NEW

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `CreditAssessmentTests` | VelocityScore derivation (300–900), RiskLevel threshold mapping, factory creation | ✅ |
| `FinancialHealthAssessmentTests` | HealthCategory derivation (Healthy/AtRisk/Critical), threshold mapping | ✅ |
| `AnomalyAlertTests` | AlertSeverity derivation from score, dismiss with reason, status transitions | ✅ |
| `ChatConversationTests` | Message count tracking, `CanAcceptMessage()`, conversation status | ✅ |
| `ChatMessageTests` | Factory methods, content length enforcement (4000 user / 8000 assistant), blank content rejection | ✅ |
| `LoanRecommendationTests` | `IsValid()` expiry check (24h), factory creation | ✅ |

#### Value Objects (1 test class)

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `EmiCalculationTests` | EMI formula accuracy (known values), guard clauses, zero-interest, decimal precision | ✅ |

**Key Tests**:
- ✅ Audit field tracking (CreatedAt, ModifiedAt, CreatedBy, ModifiedBy)
- ✅ Soft delete functionality (IsDeleted, DeletedAt, DeletedBy)
- ✅ RowVersion concurrency control
- ✅ Entity validation rules
- ✅ Domain invariants
- ✅ KYC state machine (Pending → Submitted → Verified/Rejected, resubmission from Rejected)
- ✅ Loan application state machine (Draft → Submitted → UnderReview → Approved/Rejected)
- ✅ EMI state machine (Upcoming → Due → Overdue → Paid/PartiallyPaid/Waived)
- ✅ Loan factory (`Loan.Create`) — processing fee deduction, EMI calculation
- ✅ EMI schedule generation (reducing-balance, last EMI rounding, sequential due dates)
- ✅ EMI formula (`EmiCalculation.Calculate`) — decimal precision, no float drift
- ✅ Late fee calculation with configurable grace period
- ✅ Payment accumulation and auto-close on full repayment
- ✅ AI credit assessment — VelocityScore derivation, RiskLevel thresholds
- ✅ AI financial health — HealthCategory derivation (Healthy/AtRisk/Critical)
- ✅ AI anomaly alerts — severity derivation, dismiss with reason
- ✅ AI chat — message limit enforcement, content length validation, factory methods
- ✅ AI loan recommendations — expiry check (24h)


---

### Application Layer Tests (33 test classes)

#### AI Validators (3 test classes) ← NEW

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `AiValidatorTests` | `DetectAnomaliesCommandValidator`, `DismissAnomalyAlertCommandValidator`, `GetFinancialHealthQueryValidator`, `GetLoanRecommendationsQueryValidator` | ✅ |
| `GetCreditScoreQueryValidatorTests` | BorrowerId required, non-empty GUID | ✅ |
| `SendChatMessageQueryValidatorTests` | Message required, max 4000 chars, Aadhaar pattern detection, history limit | ✅ |

#### Admin Command Handlers (6 test classes)

| Test Class | Command | Coverage |
|------------|---------|----------|
| `AssignRoleCommandHandlerTests` | Assign role to user | ✅ |
| `CreateRoleCommandHandlerTests` | Create new role | ✅ |
| `CreateUserCommandHandlerTests` | Create new user | ✅ |
| `DeleteUserCommandHandlerTests` | Delete user (soft delete) | ✅ |
| `InitializeSystemCommandHandlerTests` | System initialization | ✅ |
| `RemoveRoleCommandHandlerTests` | Remove role from user | ✅ |

#### Authentication Command Handlers (8 test classes)

| Test Class | Command | Coverage |
|------------|---------|----------|
| `ChangePasswordCommandHandlerTests` | Change user password | ✅ |
| `ConfirmEmailCommandHandlerTests` | Email confirmation | ✅ |
| `ForgotPasswordCommandHandlerTests` | Password reset request | ✅ |
| `LoginCommandHandlerTests` | User login with JWT token generation | ✅ |
| `LogoutCommandHandlerTests` | User logout and token revocation | ✅ |
| `RefreshTokenCommandHandlerTests` | JWT refresh token flow | ✅ |
| `RegisterCommandHandlerTests` | User registration | ✅ |
| `ResetPasswordCommandHandlerTests` | Password reset with token | ✅ |

#### Authentication Query Handlers (1 test class)

| Test Class | Query | Coverage |
|------------|-------|----------|
| `ValidateTokenQueryHandlerTests` | JWT token validation | ✅ |

#### Authentication Validators (3 test classes)

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `ChangePasswordRequestPasswordValidatorTests` | Password change validation | ✅ |
| `RegisterRequestPasswordValidatorTests` | Registration password validation | ✅ |
| `ResetPasswordRequestPasswordValidatorTests` | Password reset validation | ✅ |

**Password Policy Tests**:
- ✅ Minimum length (8 characters)
- ✅ Maximum length (100 characters)
- ✅ Uppercase letter required
- ✅ Lowercase letter required
- ✅ Digit required
- ✅ Special character required
- ✅ Empty/whitespace validation

#### Product Command Handlers (3 test classes)

| Test Class | Command | Coverage |
|------------|---------|----------|
| `CreateProductCommandHandlerTests` | Create product | ✅ |
| `DeleteProductCommandHandlerTests` | Delete product (soft delete) | ✅ |
| `UpdateProductCommandHandlerTests` | Update product with concurrency control | ✅ |

#### Product Query Handlers (2 test classes)

| Test Class | Query | Coverage |
|------------|-------|----------|
| `GetProductByIdQueryHandlerTests` | Get single product | ✅ |
| `GetProductsQueryHandlerTests` | Get paginated products | ✅ |

#### Product Validators (3 test classes)

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `CreateProductCommandValidatorTests` | Create product validation | ✅ |
| `UpdateProductCommandValidatorTests` | Update product validation | ✅ |
| `ProductBoundaryValueTests` | Product boundary value testing | ✅ |

**Product Validation Tests**:
- ✅ Name required and length validation
- ✅ Price range validation
- ✅ Boundary values (min/max prices)
- ✅ RowVersion validation for updates

#### Common Tests (4 test classes)

| Test Class | Focus | Coverage |
|------------|-------|----------|
| `BaseCommandHandlerTests` | Base command handler functionality | ✅ |
| `ResultTests` | Result pattern (Success/Failure) | ✅ |
| `PerformanceBehaviorTests` | Performance monitoring pipeline | ✅ |
| `ValidationBehaviorTests` | FluentValidation pipeline | ✅ |

**MediatR Pipeline Tests**:
- ✅ Performance monitoring and logging
- ✅ Automatic validation before handler execution
- ✅ Validation error aggregation
- ✅ Performance threshold warnings

---

## Test Helpers

### Builders (Test Data Construction)

| Builder | Purpose |
|---------|---------|
| `ProductBuilder` | Fluent builder for Product entities |
| `RoleBuilder` | Fluent builder for ApplicationRole entities |
| `UserBuilder` | Fluent builder for ApplicationUser entities |
| `UserTokenBuilder` | Fluent builder for user token entities |

**Example**:
```csharp
var product = new ProductBuilder()
    .WithName("Test Product")
    .WithPrice(99.99m)
    .Build();
```

### Fixtures (Test Infrastructure)

| Fixture | Purpose |
|---------|---------|
| `AutoMoqDataAttribute` | Combines AutoFixture + AutoMoq for xUnit |
| `InlineAutoMoqDataAttribute` | Inline data with AutoFixture |
| `CommandHandlerTestFixture` | Base fixture for command handler tests |
| `QueryHandlerTestFixture` | Base fixture for query handler tests |

**Example**:
```csharp
[Theory, AutoMoqData]
public async Task Handle_ShouldCreateProduct(
    [Frozen] Mock<IProductRepository> mockRepo,
    CreateProductCommand command)
{
    // Auto-generated mocks and test data
}
```

### Custom Exceptions

| Exception | Purpose |
|-----------|---------|
| `DbUpdateConcurrencyException` | Test EF Core concurrency conflicts |

---

## Running Tests

### Run All Tests

```bash
# From repository root
dotnet test tests/VelocityCredit.UnitTests

# From test project directory
cd tests/VelocityCredit.UnitTests
dotnet test
```

### Run Specific Test Class

```bash
dotnet test --filter "FullyQualifiedName~CreateProductCommandHandlerTests"
```

### Run Specific Test

```bash
dotnet test --filter "Handle_ShouldCreateProduct_WhenValidCommand"
```

### Run with Code Coverage

```bash
# Generate coverage report
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover

# Generate coverage report with threshold enforcement
dotnet test /p:CollectCoverage=true /p:Threshold=80 /p:ThresholdType=line,branch
```

### Run with Detailed Output

```bash
dotnet test --verbosity detailed
```

---

## Test Patterns

### 1. Arrange-Act-Assert (AAA)

```csharp
[Fact]
public async Task Handle_ShouldCreateProduct_WhenValidCommand()
{
    // Arrange
    var command = new CreateProductCommand("Test Product", 99.99m);
    var mockRepo = new Mock<IProductRepository>();
    
    // Act
    var result = await _handler.Handle(command, CancellationToken.None);
    
    // Assert
    result.IsSuccess.Should().BeTrue();
    mockRepo.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Once);
}
```

### 2. Mock Setup and Verification

```csharp
// Setup
_mockProductRepository
  .Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
    .ReturnsAsync(product);

// Verification
_mockProductRepository.Verify(
    r => r.UpdateAsync(It.IsAny<Product>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
    Times.Once);
```

### 3. FluentAssertions

```csharp
result.Should().NotBeNull();
result.IsSuccess.Should().BeTrue();
result.Value.Should().NotBeNull();
result.Value!.Name.Should().Be("Test Product");
result.Value!.Price.Should().Be(99.99m);
```

### 4. Theory Tests (Data-Driven)

```csharp
[Theory]
[InlineData("", false)]  // Empty name
[InlineData("A", true)]  // Valid name
[InlineData("ValidProduct123", true)]
public async Task Validate_ProductName(string name, bool isValid)
{
    // Test implementation
}
```

### 5. AutoFixture + AutoMoq

```csharp
[Theory, AutoMoqData]
public async Task Handle_ShouldReturnSuccess(
    [Frozen] Mock<IProductRepository> mockRepo,
    Product product,
    GetProductByIdQuery query)
{
    // mockRepo, product, and query are auto-generated
    mockRepo.Setup(r => r.GetByIdAsync(query.Id, default))
        .ReturnsAsync(product);
    
    var result = await _handler.Handle(query, default);
    
    result.IsSuccess.Should().BeTrue();
}
```

---

## What's Tested

### ✅ Domain Layer Coverage

- **BaseEntity**: Audit tracking, soft delete, concurrency control
- **Product**: Business rules, validation
- **ApplicationUser**: User management, email confirmation, password reset
- **ApplicationRole**: Role management
- **UserRole**: User-role relationships
- **EmailConfirmationToken**: Token generation, validation, expiration
- **PasswordResetToken**: Token generation, validation, expiration
- **AI Entities**: Credit assessment scoring, financial health classification, anomaly detection, chatbot conversations, loan recommendations

### ✅ Application Layer Coverage

- **CQRS Handlers**: All commands and queries for Products, Auth, Admin, and AI
- **Validators**: FluentValidation rules for commands (including AI validators with Aadhaar pattern detection)
- **MediatR Behaviors**: Performance monitoring, validation pipeline
- **Result Pattern**: Success/failure handling
- **Repository Abstractions**: Mocked repository interactions
- **Password Policies**: Comprehensive password validation

### ✅ Common Patterns

- **Unit of Work**: Transaction management testing
- **Concurrency Control**: RowVersion handling and conflict detection
- **Soft Delete**: IsDeleted flag and query filtering
- **Audit Tracking**: Created/Modified timestamps and user tracking
- **Error Handling**: Exception scenarios and Result failures

---

## Best Practices

### ✅ DO

- Use **AutoFixture** for automatic test data generation
- Use **Moq** for dependency mocking
- Use **FluentAssertions** for readable assertions
- Test both **success** and **error** scenarios
- Verify **repository interactions** (Verify method calls)
- Test **validation rules** separately from handlers
- Use **Theory** tests for multiple input scenarios
- Keep tests **isolated** (no shared state)
- Test **concurrency conflicts** (RowVersion)
- Test **soft delete** behavior
- Test **audit tracking** (CreatedAt, ModifiedAt, etc.)

### ❌ DON'T

- Test implementation details (test behavior, not internals)
- Share state between tests
- Use real database in unit tests (use mocks)
- Skip exception scenarios
- Test multiple concerns in one test
- Ignore concurrency control tests
- Skip validation tests
- Hardcode test data (use AutoFixture or builders)
- Forget to verify mock interactions

---

## Known Issues

None currently identified. All 64+ test classes are passing. ✅

---

## Future Improvements

### Test Coverage Expansion

1. **Additional Entity Tests** (Medium Priority)
   - Test more complex domain logic
   - Test entity relationships
   - Test domain events (if implemented)

2. **Additional Handler Tests** (Low Priority)
   - Test edge cases for existing handlers
   - Add more concurrency conflict scenarios
   - Test performance-critical paths

3. **Behavior Tests** (Low Priority)
   - Additional MediatR pipeline behaviors
   - Logging behavior tests
   - Caching behavior tests (if implemented)

### Code Quality

1. Increase code coverage to **90%+**
2. Add **mutation testing** with Stryker.NET
3. Add **performance benchmarks** with BenchmarkDotNet
4. Add **architecture tests** with NetArchTest

---

## Related Documentation

- 📖 **[VelocityCredit.Domain README](../../src/VelocityCredit.Domain/README.md)** - Domain layer documentation
- 📖 **[VelocityCredit.Application README](../../src/VelocityCredit.Application/README.md)** - Application layer documentation
- 📖 **[Integration Tests](../VelocityCredit.IntegrationTests/README.md)** - API integration tests
- 📖 **[API Client Tests](../VelocityCredit.ApiClient.Tests/README.md)** - API client unit tests
- 📖 **[Development Guide](../../docs/DEVELOPMENT_GUIDE.md)** - Development workflow
- 📖 **[Architecture Guide](../../docs/ARCHITECTURE.md)** - System architecture

---

## Statistics

| Metric | Value |
|--------|-------|
| **Total Test Classes** | 64+ ✅ |
| **Domain Tests** | 20 test classes (7 identity + 5 lending + 6 AI entities + 1 value object + 1 base) |
| **Application Tests** | 34 test classes |
| **Infrastructure Tests** | 10 test classes (Phase 3 + Phase 4 + Phase 5 cross-cutting) |
| **Test Helpers** | 14 (7 builders, 3 fixtures, 1 exception) |
| **Passing Rate** | 100% |
| **Code Coverage Target** | 80% (line + branch) |
| **Test Execution Time** | ~5-10 seconds |
| **Framework** | xUnit 2.9.3 |
| **Target Framework** | .NET 10 |

### Test Distribution

```
Application Tests (34):
  ├── Admin Commands: 6 tests
  ├── AI Validators: 3 tests
  ├── Auth Commands: 8 tests
  ├── Auth Queries: 1 test
  ├── Auth Validators: 3 tests
  ├── Product Commands: 3 tests
  ├── Product Queries: 2 tests
  ├── Product Validators: 3 tests
  ├── Common: 4 tests
  └── Common/PiiSanitizerTests: 1 test (24 test cases)     ← NEW (Phase 4 Cross-Cutting)

Domain Tests (20):
  ├── Common: 1 test (BaseEntity)
  ├── Entities/Identity: 6 tests
  ├── Entities/Lending: 5 tests (Borrower, LoanProduct, LoanApplication, Loan, Emi)
  ├── Entities/AI: 6 tests (CreditAssessment, FinancialHealth, AnomalyAlert, ChatConversation, ChatMessage, LoanRecommendation)
  └── ValueObjects: 1 test (EmiCalculation)

Infrastructure Cross-Cutting Tests (NEW — Phase 4):
  ├── AI/Security/ModelIntegrityVerifierTests: 8 tests      ← SHA-256 model + config/registry verification
  ├── AI/Services/AiModelWarmupServiceTests: 5 tests        ← Startup warmup + cancellation propagation
  ├── AI/Services/FeatureVectorSanitizerTests: 13 tests     ← NaN/Inf input sanitization
  ├── HealthChecks/AiModelHealthCheckTests: 6 tests         ← AI service resolution checks
  └── Telemetry/AiMetricsTests: 8 tests                    ← OpenTelemetry AI instruments

Infrastructure Cross-Cutting Tests (Phase 5):
  ├── HealthChecks/DashboardSnapshotFreshnessCheckTests     ← Dashboard snapshot age monitoring
  ├── HealthChecks/AuditLogTableGrowthCheckTests            ← Audit log table size monitoring
  ├── HealthChecks/ReconciliationJobHealthCheckTests         ← Reconciliation job status monitoring
  ├── Telemetry/AdminMetricsTests: 15 tests                 ← OpenTelemetry admin instruments
  └── Services/ReconciliationEngineTests: 3 tests           ← Settlement matching engine

Test Builders (7):
  ├── UserBuilder
  ├── ProductBuilder
  ├── RoleBuilder
  ├── TokenBuilder
  ├── BorrowerBuilder
  ├── LoanProductBuilder
  └── LoanApplicationBuilder
```

---

**Last Updated**: 2026-04-15
**Maintainer**: Velocity Credit Development Team  
**Status**: Active Development  
**Test Classes**: 64+ (all passing)  
**Coverage**: Domain (Identity + Lending + AI + Admin) + Application + Infrastructure cross-cutting layers fully tested

