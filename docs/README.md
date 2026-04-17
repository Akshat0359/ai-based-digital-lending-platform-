# Velocity Credit — Documentation Hub 📚

**Welcome to the complete documentation for the Velocity Credit digital lending platform!**
This hub contains all essential guides, API references, architecture overviews, and testing information.


---

## 📚 Quick Navigation

### Essential Guides (Start Here)

1. **[System Architecture Overview](SYSTEM_ARCHITECTURE_OVERVIEW.md)** ⭐ NEW
   - Velocity Credit-specific high-level architecture
   - Module breakdown: Lending, Payments, Log Analyzer, AI
   - Data flow and planned database schema

2. **[Project Roadmap](PROJECT_ROADMAP.md)** ⭐ NEW
   - 6-phase delivery plan (Foundation → Core Lending → Payments → AI → Admin → Profile)
   - Complete 48-screen overview with statuses
   - Tech stack additions planned

3. **[Frontend Screens Map](FRONTEND_SCREENS_MAP.md)** ⭐ NEW
   - All 48 screens across 9 modules
   - Routes, purpose, and UX notes
   - Razorpay UX flow diagram

4. **[Getting Started Guide](GETTING_STARTED.md)** ⚡ START HERE FOR SETUP
   - Complete setup in 10 minutes
   - JWT configuration, database seeding
   - Testing your setup

5. **[Architecture Guide](ARCHITECTURE.md)**
   - Clean Architecture explained
   - Layer comparison and dependency flow
   - Project structure & design patterns

6. **[Development Guide](DEVELOPMENT_GUIDE.md)**
   - Development workflow
   - Adding new entities (step-by-step tutorial)
   - Solution conventions & best practices

7. **[API Guide](API_GUIDE.md)**
   - Complete API reference (Main API + Admin API)
   - Authentication flows, error handling
   - Common workflows with examples

8. **[Authentication Guide](AUTHENTICATION_GUIDE.md)**
   - JWT configuration, token management
   - Security architecture, troubleshooting

9. **[Authorization Guide](AUTHORIZATION_GUIDE.md)**
   - Role-based access control
   - Policy configuration

10. **[Password Security Guide](PASSWORD_SECURITY_GUIDE.md)**
    - Password policies and complexity rules

11. **[Database Guide](DATABASE_GUIDE.md)**
    - Setup, migrations, seeding, concurrency control

12. **[Testing Guide](../tests/TESTING_GUIDE.md)**
    - Unified testing strategy for all test types

---

## 🎯 Documentation by Task

### I want to understand the lending system…
1. ✅ **[System Architecture Overview](SYSTEM_ARCHITECTURE_OVERVIEW.md)** — Velocity Credit architecture and module design
2. ✅ **[Project Roadmap](PROJECT_ROADMAP.md)** — Phased plan for building the lending platform
3. ✅ **[Architecture Guide](ARCHITECTURE.md)** — Clean Architecture foundation
4. 📋 *Lending System Guide* — Planned (will cover loan lifecycle, domain entities, CQRS handlers)

### I want to work with loan applications…
1. ✅ **[Project Roadmap — Phase 2](PROJECT_ROADMAP.md)** — Loan Application domain design
2. ✅ **[Frontend Screens Map — Module 3](FRONTEND_SCREENS_MAP.md)** — 7-screen loan application wizard
3. ✅ **[Development Guide](DEVELOPMENT_GUIDE.md)** — How to add new entities and handlers
4. 📋 *Lending System Guide* — Planned

### I want to integrate payments…
1. ✅ **[System Architecture Overview — Payment Module](SYSTEM_ARCHITECTURE_OVERVIEW.md)** — Razorpay integration design
2. ✅ **[Frontend Screens Map — Module 5](FRONTEND_SCREENS_MAP.md)** — 7 payment screens + Razorpay UX flow
3. 📋 *Payment Integration Guide* — Planned

### I want to set up the log analyzer…
1. ✅ **[System Architecture Overview — Log Analyzer Module](SYSTEM_ARCHITECTURE_OVERVIEW.md)** — Log analyzer design
2. ✅ **[Frontend Screens Map — Module 6](FRONTEND_SCREENS_MAP.md)** — 6 analytics screens
3. 📋 *Log Analyzer Guide* — Planned

### I want to understand AI features… 🔮
1. ✅ **[System Architecture Overview — AI Module](SYSTEM_ARCHITECTURE_OVERVIEW.md)** — AI integration approaches
2. ✅ **[Project Roadmap — Phase 4](PROJECT_ROADMAP.md)** — AI features roadmap
3. ✅ **[Frontend Screens Map — Module 7](FRONTEND_SCREENS_MAP.md)** — 5 AI screens
4. ✅ **[Gap Analysis](gap-analysis/GAP_00_EXECUTIVE_SUMMARY.md)** — Current implementation gaps for AI, analytics, chatbot, and orchestration
5. 🔮 *AI Features Guide* — Future (not yet designed)

### I want to get started with development…
1. ✅ **[Getting Started Guide](GETTING_STARTED.md)** — Complete setup (10 minutes)
2. ✅ **[Architecture Guide](ARCHITECTURE.md)** — Understand the system (15 minutes)
3. ✅ **[API Guide](API_GUIDE.md)** — Explore the APIs (20 minutes)

### I want to use the API…
1. ✅ **[API Guide](API_GUIDE.md)** — Complete API reference
2. ✅ **HTTP Request Files** — `src/VelocityCredit.Api/VelocityCredit.Api.http` (40+ examples)
3. ✅ **Scalar UI** — Open the "api" endpoint from the Aspire Dashboard, then navigate to `/scalar/v1`

### I want to build a frontend…
1. ✅ **[Frontend Screens Map](FRONTEND_SCREENS_MAP.md)** — All 48 planned screens
2. ✅ **[Velocity Credit Web README](../src/VelocityCredit.Web/README.md)** — Blazor WebAssembly application
3. ✅ **[Velocity Credit API Client README](../src/VelocityCredit.ApiClient/README.md)** — HTTP client library
4. ✅ **[Velocity Credit UI README](../src/VelocityCredit.Ui/README.md)** — Shared component library
5. 📋 **[Frontend Screens Guide](FRONTEND_SCREENS_MAP.md)** — Screen routes and UX notes

### I want to develop features…
1. ✅ **[Development Guide](DEVELOPMENT_GUIDE.md)** — Development workflow + Adding new entities tutorial
2. ✅ **[Architecture Guide](ARCHITECTURE.md)** — Design patterns & layer responsibilities
3. ✅ **[Application Layer](../src/VelocityCredit.Application/README.md)** — CQRS & use cases
4. ✅ **[Infrastructure Layer](../src/VelocityCredit.Infrastructure/README.md)** — Data access & repositories

### I want to manage security…
1. ✅ **[Authentication Guide](AUTHENTICATION_GUIDE.md)** — JWT setup + Security architecture
2. ✅ **[Authentication Implementation](AUTHENTICATION_IMPLEMENTATION.md)** — Technical details
3. ✅ **[Authorization Guide](AUTHORIZATION_GUIDE.md)** — Role management
4. ✅ **[Password Security Guide](PASSWORD_SECURITY_GUIDE.md)** — Password policies

### I want to work with the database…
1. ✅ **[Database Guide](DATABASE_GUIDE.md)** — Complete database guide + Concurrency control
2. ✅ **[Development Guide](DEVELOPMENT_GUIDE.md)** — Migrations and patterns

### I want to build UI components…
1. ✅ **[UI Guide](UI_GUIDE.md)** — UI authorization, loading boundaries, error handling
2. ✅ **[Velocity Credit Web README](../src/VelocityCredit.Web/README.md)** — Blazor WebAssembly application
3. ✅ **[Velocity Credit UI README](../src/VelocityCredit.Ui/README.md)** — Shared component library

### I want to test the application…
1. ✅ **[Testing Guide](../tests/TESTING_GUIDE.md)** — Comprehensive testing strategy
2. ✅ **[Integration Tests](../tests/INTEGRATION_TESTING_GUIDE.md)** — API integration testing
3. ✅ **[tests/README.md](../tests/README.md)** — Testing overview for Velocity Credit
4. ✅ **[Manual Testing Guide](testing/README.md)** — Step-by-step scripts covering auth, analytics, AI, orchestration and gaps
5. ✅ **[Manual-Testing Readiness](readiness/README.md)** — Split documents describing every remaining item before the prototype is ready for manual testing, plus a consolidated go/no-go checklist

---

## 📋 Planned Documentation

The following guides are planned as lending features are built:

| Document | Description | Status |
|----------|-------------|--------|
| `docs/gap-analysis/` | Gap analysis: analytics, AI, chatbot, orchestration gaps vs requirements | ✅ Done |
| `docs/LENDING_SYSTEM_GUIDE.md` | Loan lifecycle, domain entities, CQRS handlers | 📋 Planned |
| `docs/PAYMENT_INTEGRATION_GUIDE.md` | Razorpay Checkout, Subscriptions, webhooks | 📋 Planned |
| `docs/LOG_ANALYZER_GUIDE.md` | File upload, transaction parsing, financial statement generation | 📋 Planned |
| `docs/AI_FEATURES_GUIDE.md` | Credit scoring, chatbot, financial insights | 🔮 Future |
| `docs/FRONTEND_SCREENS_MAP.md` | All 48 screens *(already created)* | ✅ Done |

---

## 🗂️ Project Structure

```
velocity_credit/
├── src/
│   ├── VelocityCredit.Api/              # Main REST API (auth, loans, analytics endpoints)
│   ├── VelocityCredit.AdminApi/         # Administrative REST API
│   ├── VelocityCredit.Web/              # Blazor WebAssembly frontend
│   ├── VelocityCredit.ApiClient/        # Typed HTTP client library
│   ├── VelocityCredit.Ui/               # Shared MudBlazor components
│   ├── VelocityCredit.Application/      # CQRS handlers & business logic
│   ├── VelocityCredit.Contracts/        # Shared request/response DTOs
│   ├── VelocityCredit.Domain/           # Domain entities and value objects
│   ├── VelocityCredit.Infrastructure/   # EF Core, repositories, SQL Server
│   ├── VelocityCredit.ServiceDefaults/  # Shared Aspire configuration
│   └── VelocityCredit.AppHost/          # .NET Aspire orchestration
├── tests/
│   ├── VelocityCredit.IntegrationTests/ # API integration tests
│   ├── VelocityCredit.ApiClient.Tests/  # HTTP client unit tests
│   ├── VelocityCredit.Ui.Tests/         # Accessibility tests
│   └── VelocityCredit.UnitTests/        # Business logic unit tests
├── docs/                       # This directory — all documentation
└── README.md                   # Root project overview
```

---

## 🧪 Running Tests

```bash
# Run all tests
dotnet test

# Run specific test project
dotnet test tests/VelocityCredit.IntegrationTests
dotnet test tests/VelocityCredit.ApiClient.Tests
dotnet test tests/VelocityCredit.Ui.Tests
dotnet test tests/VelocityCredit.UnitTests

# Run with code coverage
dotnet test /p:CollectCoverage=true
```

See **[tests/README.md](../tests/README.md)** for full testing documentation.

---

## 📊 Documentation Statistics

| Metric | Value |
|--------|-------|
| **Core Documentation Files** | 15 files |
| **Quick Start Time** | 10 minutes |
| **Full Onboarding Time** | 45 minutes |
| **HTTP Request Examples** | 71+ examples |
| **API Endpoints (current)** | 28 total (16 Main + 12 Admin) |
| **Planned Screens** | 48 screens across 9 modules |
| **Total Tests (current)** | 67+ tests |

---

## 📅 Version History

| Version | Date | Changes |
|---------|------|---------|
| 6.0 | 2026-04-12 | **Velocity Credit rebranding** — new system architecture, roadmap, frontend screens map docs |
| 5.2 | 2025-01-24 | Documentation consolidation (18 → 12 files, 33% reduction) |
| 5.1 | 2025-01-24 | Documentation verification & cleanup |
| 5.0 | 2025-01-23 | Documentation cleanup (removed 12 files) |
| 4.4 | 2025-01-24 | Added unit tests documentation |
| 4.3 | 2025-01-24 | Added test documentation (3 new test project READMEs) |
| 4.2 | 2025-01-23 | Added Aspire documentation |
| 4.1 | 2025-01-23 | Added frontend documentation |
| 4.0 | 2025-01-22 | Major consolidation |
| 3.0 | 2025-01-22 | Major API documentation overhaul |
| 1.0 | 2025-01-17 | Initial documentation |

---

**Last Updated**: 2026-04-12  
**Version**: 6.0  
**Maintained by**: Velocity Credit Development Team  
**Questions?** Open an issue on [GitHub](https://github.com/chethandvg/velocity_credit/issues)
