# Velocity Credit — Testing

Comprehensive testing suite for the Velocity Credit digital lending platform, covering unit tests, integration tests, API client tests, and UI accessibility tests.


## 📋 Test Projects

| Project | Type | Description |
|---------|------|-------------|
| **VelocityCredit.UnitTests** | Unit Tests | Business logic in Domain & Application layers |
| **VelocityCredit.IntegrationTests** | Integration Tests | Full API endpoints with real database |
| **VelocityCredit.ApiClient.Tests** | API Client Tests | HTTP client behaviour |
| **VelocityCredit.Ui.Tests** | UI / Accessibility Tests | Blazor component accessibility (WCAG 2.1) |

> Run `dotnet test` to see the latest test count. Test counts grow as features are added.

---

## 🚀 Quick Start

### Prerequisites

- .NET 10 SDK
- Docker Desktop (for Testcontainers in integration tests)
- Visual Studio 2022 / JetBrains Rider / VS Code with C# Dev Kit

### Run All Tests

```bash
# From solution root
dotnet test

# With detailed output
dotnet test --logger "console;verbosity=detailed"

# Generate code coverage
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=cobertura
```

### Run Specific Test Project

```bash
# Unit Tests only
dotnet test tests/VelocityCredit.UnitTests

# Integration Tests only (requires Docker)
dotnet test tests/VelocityCredit.IntegrationTests

# API Client Tests only
dotnet test tests/VelocityCredit.ApiClient.Tests

# UI / Accessibility Tests only
dotnet test tests/VelocityCredit.Ui.Tests
```

### Run in Visual Studio

1. Open `VelocityCredit.sln`
2. Open **Test Explorer** (Test → Test Explorer)
3. Click **Run All Tests** or right-click specific tests

---

## 📦 Test Coverage

### Unit Tests (`VelocityCredit.UnitTests`)

**Target**: Application layer handlers (e.g., `GetProductsQueryHandler`)

**Coverage:**
- ✅ Returns correct results when data exists
- ✅ Returns empty list when no data found
- ✅ Maps entity properties to DTOs correctly
- ✅ Respects cancellation tokens
- ✅ Logs information messages
- ✅ Handles varying data counts (0, 1, 5, 100)
- ✅ Calls repository exactly once

**Planned lending test areas:**
- 📋 `CreateLoanApplicationCommandHandler` — validate loan application creation
- 📋 `GetLoanByIdQueryHandler` — loan retrieval and mapping
- 📋 `ProcessEmiPaymentCommandHandler` — payment processing logic
- 📋 Log Analyzer parsing logic (CSV, XLS, PDF)

**Technology Stack:**
- xUnit — test framework
- Moq — mocking dependencies
- FluentAssertions — readable assertions
- AutoFixture — test data generation

---

### Integration Tests (`VelocityCredit.IntegrationTests`)

**Target**: Full HTTP request/response cycle through the API with a real database

**Coverage:**
- ✅ Returns 200 OK with correct data
- ✅ Returns 401 Unauthorized without authentication
- ✅ Returns empty list when no data exists
- ✅ Allows access for authenticated roles (User, Manager, Administrator)
- ✅ Returns correct Content-Type header
- ✅ Excludes soft-deleted records
- ✅ Handles concurrent requests safely
- ✅ Returns proper API response format

**Planned lending test areas:**
- 📋 **Loan Application Workflow** — submit application, validate status transitions
- 📋 **Payment Integration** — Razorpay webhook handling, EMI payment recording
- 📋 **Log Analyzer** — file upload, transaction parsing, financial statement generation
- 🔮 **AI Credit Assessment** — mock AI service responses, credit score calculation *(Future)*

**Phase 4 AI Infrastructure Tests (Unit):**
- ✅ **Feature Mappers** — CreditScoring (14-feat), LoanRecommendation (8-feat), AnomalyDetection (16-feat), FinancialHealth (13-feat)
- ✅ **ONNX Services** — Real model loading, inference with sample inputs, output shape/range validation
- ✅ **Chatbot Plugins** — EmiCalculator (valid/invalid inputs, known EMI values), FAQ (keyword matching, fallback)

**Phase 5 Admin Domain Tests (Unit):**
- ✅ **AdminAuditLog** — Create success/failure entries, validation (empty IDs/types), SetDuration
- ✅ **ReconciliationReport** — Create with validation (date range, 90-day max, future dates), state transitions (Pending→InProgress→Completed/Failed)
- ✅ **ReconciliationItem** — CreateMatched (within/beyond tolerance), CreateUnmatchedInRazorpay, CreateMissingInRazorpay, Resolve with notes requirements
- ✅ **DashboardSnapshot** — Create empty, UpdateMetrics with CollectionEfficiency calc, zero-EMI edge case, monetary rounding
- ✅ **AdminNotificationPreference** — CreateDefault, Update with threshold validation (0–100%), boundary values
- ✅ **DateRange** — Constructor validation, Contains, OverlapsWith, DurationDays, ThisMonth/ThisQuarter/ThisFinancialYear (India FY)
- ✅ **DisbursementTransfer (enhanced)** — CanRetry, IncrementRetry, full retry flow, retry limit enforcement
- ✅ **Payment (enhanced)** — Updated SetReconciliation with report/user tracking

**Technology Stack:**
- WebApplicationFactory — in-memory API hosting
- Testcontainers — real SQL Server 2022 container
- Respawn — database cleanup between tests
- JWT token generation — authentication support
- FluentAssertions — assertions

---

### API Client Tests (`VelocityCredit.ApiClient.Tests`)

**Target**: Typed HTTP client implementation (`ProductsApiClient`, `AiApiClient`, Phase 5 admin clients, etc.)

**Coverage:**
- ✅ Returns success when API returns data
- ✅ Sends correct query parameters
- ✅ Throws `ResourceNotFoundException` on 404
- ✅ Throws `AuthorizationException` on 401
- ✅ Throws `ServerException` on 500
- ✅ Throws `ConflictException` on 409 (Phase 5)
- ✅ Throws `RateLimitExceededException` on 429 (Phase 5)
- ✅ Throws `ValidationException` on 400/422
- ✅ Respects cancellation tokens
- ✅ Deserializes paged results correctly
- ✅ File upload (multipart/form-data) for settlement upload

**Phase 5 Admin API Client Tests:**
- ✅ `AdminDashboardApiClient` — stats, charts (with query params), refresh (429 rate limit)
- ✅ `AdminReconciliationApiClient` — reports, run (409 conflict), resolve (409 already resolved), upload, export
- ✅ `AdminAuditLogApiClient` — paginated logs with filters, authorization checks
- ✅ `AdminApplicationsApiClient` — full review, batch review, assign (409), request info

**Technology Stack:**
- RichardSzalay.MockHttp — mocking HTTP responses
- Moq — logger mocking
- FluentAssertions — assertions

---

### UI / Accessibility Tests (`VelocityCredit.Ui.Tests`)

**Target**: Blazor component accessibility (WCAG 2.1)

**Coverage:**
- ✅ Login page — no WCAG violations
- ✅ Register page — no WCAG violations

**Planned lending test areas:**
- 📋 Loan Application wizard — multi-step form accessibility
- 📋 Dashboard — screen reader compatibility
- 📋 Payment screens — Razorpay overlay accessibility

---

## 🏗️ Test Architecture

### Clean Architecture Alignment

```
┌───────────────────────────────────┐
│  VelocityCredit.ApiClient.Tests            │  HTTP Client Layer
│  (Mock HTTP responses)            │
└─────────────────┬─────────────────┘
                  │
┌─────────────────▼─────────────────┐
│  VelocityCredit.IntegrationTests           │  API Layer + Database
│  (WebApplicationFactory +         │
│   SQL Server Container)           │
└─────────────────┬─────────────────┘
                  │
┌─────────────────▼─────────────────┐
│  VelocityCredit.UnitTests                  │  Application Layer
│  (Mocked Repositories)            │
└───────────────────────────────────┘
         │
┌────────▼──────────────────────────┐
│  VelocityCredit.Ui.Tests                   │  Blazor UI Layer
│  (Accessibility / WCAG checks)    │
└───────────────────────────────────┘
```

### Test Data Management

| Layer | Strategy | Speed |
|-------|----------|-------|
| Unit Tests | In-memory test data, mocked repositories | < 1 second |
| Integration Tests | Real SQL Server container (Testcontainers), Respawn cleanup | ~25 seconds |
| API Client Tests | Mocked HTTP (RichardSzalay.MockHttp) | < 1 second |
| UI Tests | bUnit component rendering | < 5 seconds |

---

## 🔧 Configuration

### Integration Tests

`WebApplicationFactoryFixture` automatically configures:
- SQL Server 2022 container via Testcontainers
- Test JWT tokens (1-hour expiration)
- Database schema via EF Core migrations
- Connection string injection
- Respawn database reset between tests

### Test JWT Tokens

| Setting | Value |
|---------|-------|
| Secret | `ThisIsATestSecretKeyForJWTTokenGenerationWithAtLeast32Characters` |
| Issuer | `TestIssuer` |
| Audience | `TestAudience` |
| Expiration | 1 hour |
| Roles | Configurable (User, Manager, Administrator) |

---

## 📊 Test Results

### Expected Output

```bash
$ dotnet test

Test run for VelocityCredit.UnitTests.dll (.NET 10.0)
Test run for VelocityCredit.IntegrationTests.dll (.NET 10.0)
Test run for VelocityCredit.ApiClient.Tests.dll (.NET 10.0)
Test run for VelocityCredit.Ui.Tests.dll (.NET 10.0)

Passed!  (exact counts depend on current suite)
```

> Run `dotnet test --logger "console;verbosity=normal"` for detailed per-project counts.

---

## 🐛 Troubleshooting

### "Docker not running" — Integration tests fail

```bash
docker info   # Check Docker status
# Start Docker Desktop, then:
dotnet test tests/VelocityCredit.IntegrationTests
```

### "Connection refused" — Testcontainers timeout

```bash
dotnet clean
dotnet build
dotnet test
```

### "Mock not configured" — Unit test failures

Ensure all repository methods are properly mocked:
```csharp
_mockRepository
    .Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
    .ReturnsAsync(testData);
```

---

## 🎯 Best Practices

### Test Naming Convention
```
[MethodName]_Should[ExpectedBehavior]_When[Condition]
```

Examples:
- `Handle_ShouldReturnAllLoans_WhenLoansExist`
- `GetLoans_ShouldReturn401_WhenUnauthorized`
- `SubmitLoanApplication_ShouldReturn400_WhenRequiredFieldsMissing`

### Arrange-Act-Assert Pattern

```csharp
[Fact]
public async Task Handle_ShouldReturnLoan_WhenLoanExists()
{
    // Arrange
    var loan = CreateTestLoan();
    _mockRepository.Setup(r => r.GetByIdAsync(loan.Id, It.IsAny<CancellationToken>()))
                   .ReturnsAsync(loan);

    // Act
    var result = await _handler.Handle(new GetLoanByIdQuery(loan.Id), CancellationToken.None);

    // Assert
    result.Should().NotBeNull();
    result.Id.Should().Be(loan.Id);
}
```

---

## ✅ Continuous Integration

Add to `.github/workflows/test.yml`:

```yaml
name: Velocity Credit Tests

on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest
    steps:
    - uses: actions/checkout@v4

    - name: Setup .NET
      uses: actions/setup-dotnet@v4
      with:
        dotnet-version: '10.0.x'

    - name: Restore
      run: dotnet restore

    - name: Build
      run: dotnet build --no-restore

    - name: Unit Tests
      run: dotnet test tests/VelocityCredit.UnitTests --no-build --verbosity normal

    - name: Integration Tests
      run: dotnet test tests/VelocityCredit.IntegrationTests --no-build --verbosity normal

    - name: API Client Tests
      run: dotnet test tests/VelocityCredit.ApiClient.Tests --no-build --verbosity normal

    - name: UI Tests
      run: dotnet test tests/VelocityCredit.Ui.Tests --no-build --verbosity normal
```

---

## 🔗 Related Documentation

- [System Architecture Overview](../docs/SYSTEM_ARCHITECTURE_OVERVIEW.md)
- [Project Roadmap](../docs/PROJECT_ROADMAP.md)
- [Architecture Guide](../docs/ARCHITECTURE.md)
- [Development Guide](../docs/DEVELOPMENT_GUIDE.md)
- [API Guide](../docs/API_GUIDE.md)

---

## 📝 Test Statistics

| Metric | Value |
|--------|-------|
| **Test Projects** | 4 |
| **Execution Time** | ~25 seconds (including container startup) |
| **Code Coverage** | > 95% for tested components |

> Run `dotnet test` for the latest test counts per project.

---

**Last Updated**: 2026-04-12  
**Version**: 2.0  
**Maintained by**: Velocity Credit Development Team
