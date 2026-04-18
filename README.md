<div align="center">

# 🚀 Velocity Credit
### Digital Lending Platform — Built on .NET 10 Clean Architecture

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Clean Architecture](https://img.shields.io/badge/Architecture-Clean-00B4D8?style=flat-square)](docs/ARCHITECTURE.md)
[![.NET Aspire](https://img.shields.io/badge/.NET_Aspire-Orchestration-7B2FBE?style=flat-square&logo=microsoft&logoColor=white)](src/VelocityCredit.AppHost)
[![CQRS + MediatR](https://img.shields.io/badge/CQRS-MediatR-FF6B6B?style=flat-square)](docs/ARCHITECTURE.md)
[![EF Core 10](https://img.shields.io/badge/EF_Core-10.0-00897B?style=flat-square)](docs/DATABASE_GUIDE.md)
[![OpenTelemetry](https://img.shields.io/badge/OpenTelemetry-Enabled-F5A623?style=flat-square)](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md)

**Phase 1 ✅ Complete &nbsp;|&nbsp; Phase 2 ✅ Complete &nbsp;|&nbsp; Phase 3 ✅ Complete &nbsp;|&nbsp; Phase 4 🔨 In Progress**

*A production-grade digital lending platform managing the full loan lifecycle — from KYC onboarding and loan origination to Razorpay-powered EMI payments and AI-driven credit assessment. Built with a zero-compromise approach to architecture, testing, and observability.*

[Quick Start](#-quick-start) · [Architecture](#%EF%B8%8F-architecture) · [Roadmap](#-project-roadmap) · [Tech Stack](#%EF%B8%8F-tech-stack) · [Docs](docs/README.md) · [Testing](#-testing)

</div>

---

## ⚡ Key Highlights

<table>
<tr>
<td width="33%">

### 🏛️ Clean Architecture
Zero-dependency Domain layer. CQRS + MediatR pipeline with validation, logging, and transaction behaviours. Repository + Result patterns enforced via project references.

</td>
<td width="33%">

### ☁️ .NET Aspire Orchestration
One-command startup. Real-time dashboard, OpenTelemetry traces, health checks, Polly resilience, and dynamic service discovery — out of the box.

</td>
<td width="33%">

### 🏦 Lending Engine *(Phase 2)*
Full loan lifecycle: multi-step application wizard, KYC document management, EMI schedule generation (reducing-balance), admin approval workflow.

</td>
</tr>
<tr>
<td width="33%">

### 💳 Razorpay Payments *(Phase 3)*
Step-based payment orchestration pipeline. HMAC-SHA256 webhook verification. Idempotency at every layer. Compensation/rollback strategy for failure scenarios.

</td>
<td width="33%">

### 🤖 AI-Powered Credit *(Phase 4)*
Credit scoring from bank statement analysis. ML.NET / Azure AI / bureau API decision matrix. Semantic Kernel chatbot with MediatR tool integration.

</td>
<td width="33%">

### 📊 48-Screen UI
Complete Blazor WebAssembly frontend across 9 modules — all screens planned and mapped. MudBlazor component library. WCAG 2.1 accessibility tested.

</td>
</tr>
</table>

---

## 🔥 Current Focus — Phase 4: AI Features

> **What's in progress in Phase 4:**

- ✅ **AI Domain Model** — 6 entities (`CreditAssessment`, `LoanRecommendation`, `AnomalyAlert`, `FinancialHealthAssessment`, `ChatConversation`, `ChatMessage`) with derived scores, severity, and category
- ✅ **CQRS Handlers** — 10 handlers across 5 AI features (credit scoring, loan recommendations, anomaly detection, financial health, chatbot)
- ✅ **Service Abstractions** — `ICreditScoringService`, `ILoanRecommendationService`, `IAnomalyDetectionService`, `IFinancialHealthService`, `IChatbotService`, `ITransactionCategorizationAiService`
- ✅ **Validators** — 6 FluentValidation validators with Aadhaar pattern detection
- ✅ **AI Repositories** — 5 repository implementations with EF Core configurations and `AsNoTracking()` for reads
- ✅ **Security** — All handlers enforce borrower/user ownership via `ICurrentUser`; no client-supplied identity accepted
- ✅ **GPT Transaction Categorization** — `OpenAiTransactionCategorizationService` powered by OpenAI GPT-5.4 Nano (Semantic Kernel + JSON mode) with a 30-category taxonomy; automatic fallback to the keyword-based `TransactionCategorizationEngine` when the API is unavailable
- 📋 **ML Model Integration** — ONNX model inference via ML.NET (planned)
- 📋 **Semantic Kernel Chatbot** — OpenAI integration with MediatR tools (planned)

### 🤖 AI & OpenAI Configuration

All OpenAI-powered services (chatbot + transaction categorization) share a single API key configured under `AI:OpenAI:ApiKey`. Non-secret configuration lives in `appsettings.json`; the API key itself must be supplied via **User Secrets** (dev) or **environment variables** (prod/CI):

```bash
# Development (.NET User Secrets)
cd src/VelocityCredit.Api
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-your-openai-key-here"

# Production / CI
export AI__OpenAI__ApiKey="sk-your-openai-key-here"
```

The default model for both the chatbot and the transaction categorization service is **`gpt-5.4-nano`**. Override via `AI:Chatbot:ModelId` or `AI:TransactionCategorization:ModelId`. See [docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md](docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md) and [docs/gap-analysis/GAP_01_TRANSACTION_LOG_ANALYZER.md](docs/gap-analysis/GAP_01_TRANSACTION_LOG_ANALYZER.md) for the full specification.

**AI readiness probe.** Hit `GET /health/ai` on either API host to verify ONNX SHA-256 integrity, OpenAI-key presence, and Semantic Kernel build in one call. Results from the SHA-256 check are memoised (invalidated on file change) so routine probes don't re-hash every model on every request. Missing keys report **Degraded** (chatbot falls back to FAQ-only mode); missing / tampered ONNX files also report **Degraded** so non-AI endpoints stay ready to serve. The Blazor UI (`/ai/chat` and Credit Assessment) reads `GET /api/v1/ai/status` to render friendly degradation banners. See [docs/readiness/06_AI_AND_CONFIGURATION.md](docs/readiness/06_AI_AND_CONFIGURATION.md) for the full shape.

**Personalised chatbot.** In addition to loan-product / EMI / eligibility FAQs, the chatbot can answer "What's my profile summary?", "Show my active loans?", "What's my latest AI credit score?" — backed by `BorrowerProfilePlugin`, which resolves the borrower from `ICurrentUser` server-side and never trusts LLM-supplied user ids.

> ⚠️ **Never commit a real API key.** Placeholders in `appsettings.json` are always empty strings.

See **[docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md)** for the full 6-phase delivery plan.

---

## 🏗️ Architecture

Velocity Credit follows **Clean Architecture** with .NET Aspire orchestrating all services:

```
┌──────────────────────────────────────────────────────────┐
│              VelocityCredit.AppHost (.NET Aspire)         │  ← Orchestration + Dashboard
│         OpenTelemetry · Health Checks · Dynamic Ports     │
└──────────────────┬───────────────────────────────────────┘
                   │
     ┌─────────────┼──────────────────┐
     ▼             ▼                  ▼
┌──────────┐  ┌───────────┐  ┌───────────────┐
│Velocity  │  │ AdminApi  │  │VelocityCredit │  ← Presentation
│Credit.Api│  │           │  │     .Web      │
└────┬─────┘  └─────┬─────┘  └───────────────┘
     │               │
     └──────┬─────────┘
            ▼
┌──────────────────────────────┐
│   VelocityCredit.Application  │  ← CQRS / MediatR use cases
│  ┌────────────────────────┐  │
│  │ ValidationBehavior      │  │  FluentValidation on every command
│  │ PerformanceBehavior     │  │  Execution-time monitoring for requests
│  │ TransactionBehavior     │  │  DB transaction (📋 planned)
│  ├────────────────────────┤  │
│  │ Lending Engine (Phase 2)│  │
│  │ Payment Pipeline (Ph. 3)│  │  PaymentOrchestrationContext
│  │ AI Services  (Phase 4) │  │  Semantic Kernel + MediatR tools
│  └────────────────────────┘  │
└──────────────┬───────────────┘
               ▼
┌──────────────────────────────┐
│    VelocityCredit.Domain      │  ← Business entities (zero external dependencies)
│   Entities · Value Objects   │
│   Domain Rules · Result<T>   │
└──────────────┬───────────────┘
               ▼
┌──────────────────────────────┐
│  VelocityCredit.Infrastructure│  ← EF Core 9, SQL Server, repositories
│  ┌────────────────────────┐  │
│  │ Razorpay SDK (Phase 3) │  │  IRazorpayService + WebhookHandler
│  │ Azure Blob (Phase 3)   │  │  IDocumentStorageService
│  │ ML / AI    (Phase 4)   │  │  ICreditScoringService
│  └────────────────────────┘  │
└──────────────────────────────┘
```

**Key Principles:**
- ✅ **Clean Architecture** — strict dependency inversion (Domain has zero dependencies)
- ✅ **CQRS** — separate Command and Query handlers via MediatR
- ✅ **Persistence Abstraction** — `IUnitOfWork` with aggregate-specific repositories (e.g., `IProductRepository`) over EF Core
- ✅ **Result Pattern** — explicit `Result<T>` — no exceptions for business failures
- ✅ **Optimistic Concurrency** — SQL Server `rowversion` on all entities
- ✅ **Soft Delete** — `IsDeleted` flag with EF query filters; handled in `ApplicationDbContext.SaveChangesAsync()`
- ✅ **Audit Tracking** — automatic `CreatedBy`/`ModifiedAt` via `ApplicationDbContext.SaveChangesAsync()` override

---

## 🚀 Quick Start

```bash
# 1. Clone the repository
git clone https://github.com/chethandvg/velocity_credit.git
cd velocity_credit

# 2. Start the entire stack with .NET Aspire
cd src/VelocityCredit.AppHost
dotnet run
```

The **Aspire Dashboard** opens automatically — click the service links for real URLs (ports are dynamic).

> 📖 **Need more detail?** See **[QUICKSTART.md](QUICKSTART.md)** for first-time setup, database configuration, and troubleshooting.

| Service | How to Find URL |
|---------|----------------|
| Aspire Dashboard | `http://localhost:15001` (check console for actual port) |
| API (Scalar Docs) | Click "api" in dashboard → append `/scalar/v1` |
| Admin API | Click "admin-api" in dashboard |
| Web App | Click "web" in dashboard |

---

## 🗺️ Project Roadmap

```
Phase 1 ✅  →  Phase 2 ✅  →  Phase 3 ✅  →  Phase 4 🔨  →  Phase 5 📋  →  Phase 6 📋
Foundation     Lending        Payments       AI Features    Admin           Profile
```

| Phase | Status | Scope | Effort |
|-------|--------|-------|--------|
| **Phase 1 — Foundation** | ✅ Complete | Clean Architecture, Aspire, Auth, CQRS, Tests | Done |
| **Phase 2 — Core Lending** | ✅ Complete | Loan lifecycle, EMI engine, KYC, admin review | Done |
| **Phase 3 — Payments** | ✅ Complete | Razorpay integration, payment orchestration pipeline, log analyzer | Done |
| **Phase 4 — AI Features** | 🔨 In Progress | Credit scoring, anomaly detection, financial health, loan recommendations, chatbot | 4–6 weeks |
| **Phase 5 — Admin** | 📋 Planned | Reconciliation engine, audit trail, loan officer workflow | 3–4 weeks |
| **Phase 6 — Profile** | 📋 Planned | TOTP 2FA, document vault, notification preferences | 2–3 weeks |

> Phase 3 includes a **Payment Orchestration Pipeline** (Validate → Razorpay Order → Webhook → Enrich → Post to Ledger → Notify → Complete) with `PaymentOrchestrationContext`, idempotency at three layers, and a compensation/rollback strategy — informed by analysis of the [RahulAutade2288/real-time-payment-architecture-orchestration](https://github.com/RahulAutade2288/real-time-payment-architecture-orchestration) reference repo.

📋 **[Full roadmap with deep technical detail →](docs/PROJECT_ROADMAP.md)**

---

## 🛠️ Tech Stack

<details>
<summary><strong>View full tech stack</strong></summary>

| Category | Technology | Status |
|----------|-----------|--------|
| **Runtime** | .NET 10, ASP.NET Core | ✅ Active |
| **Database** | Entity Framework Core 10, SQL Server | ✅ Active |
| **Architecture** | Clean Architecture, CQRS, MediatR | ✅ Active |
| **Cloud-Native** | .NET Aspire, OpenTelemetry | ✅ Active |
| **Resilience** | Polly (via Aspire ServiceDefaults) | ✅ Active |
| **API Docs** | Scalar (OpenAPI) | ✅ Active |
| **Validation** | FluentValidation | ✅ Active |
| **UI Framework** | Blazor WebAssembly + MudBlazor | ✅ Active |
| **Testing** | xUnit, Moq, FluentAssertions, AutoFixture | ✅ Active |
| **Integration Tests** | Testcontainers (SQL Server), Respawn | ✅ Active |
| **Accessibility Tests** | bUnit, WCAG 2.1 | ✅ Active |
| **Payments** | Razorpay .NET SDK | 📋 Planned |
| **File Parsing** | CsvHelper, EPPlus / ClosedXML, PdfPig | 📋 Planned |
| **Charts** | MudBlazor Charts / Chart.js | 📋 Planned |
| **File Storage** | Azure Blob Storage / Local FS | 📋 Planned |
| **Notifications** | SendGrid (email) / Twilio (SMS) | 📋 Planned |
| **AI / ML** | ML.NET / ONNX Runtime | 🔨 In Progress |
| **Chatbot** | Semantic Kernel SDK + OpenAI | 🔨 In Progress |

</details>

---

## 📋 Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server **or** Docker Desktop (for containerised SQL Server via Aspire)
- Visual Studio 2022 / JetBrains Rider / VS Code

---

## 🗂️ Module Overview

| Module | Screens | Status | Phase |
|--------|---------|--------|-------|
| Authentication & Onboarding | 6 | 🔨 In Progress | Phase 1–2 |
| Dashboard | 2 | 📋 Planned | Phase 2 |
| Loan Application Journey | 7 | 📋 Planned | Phase 2 |
| Loan Management | 4 | 📋 Planned | Phase 2 |
| Razorpay Payments | 7 | 📋 Planned | Phase 3 |
| Log Analyzer & Smart Statement | 6 | 📋 Planned | Phase 3 |
| AI Features | 5 | 🔨 In Progress | Phase 4 |
| Admin Panel | 7 | 📋 Planned | Phase 5 |
| Profile & Settings | 4 | 📋 Planned | Phase 6 |
| **Total** | **48 screens** | | |

📋 **[Full screen-by-screen breakdown →](docs/FRONTEND_SCREENS_MAP.md)**

---

<details>
<summary><strong>🗂️ Project Structure</strong></summary>

```
velocity_credit/
├── docs/                                   # 📚 All documentation
│   ├── README.md                           # Documentation hub & navigation
│   ├── SYSTEM_ARCHITECTURE_OVERVIEW.md    # ⭐ Architecture overview
│   ├── PROJECT_ROADMAP.md                 # ⭐ 6-phase delivery roadmap (detailed)
│   ├── FRONTEND_SCREENS_MAP.md            # ⭐ All 48 screens mapped
│   ├── ARCHITECTURE.md                    # Clean Architecture patterns
│   ├── DEVELOPMENT_GUIDE.md               # Development workflow
│   ├── GETTING_STARTED.md                 # Detailed setup guide
│   ├── API_GUIDE.md                       # API documentation
│   ├── DATABASE_GUIDE.md                  # Database & migrations guide
│   ├── AUTHENTICATION_GUIDE.md            # Auth & security
│   └── AUTHORIZATION_GUIDE.md             # Authorization & permissions
├── src/
│   ├── VelocityCredit.Domain/             # Business entities (zero dependencies)
│   ├── VelocityCredit.Application/        # Use cases, CQRS handlers (MediatR)
│   ├── VelocityCredit.Infrastructure/     # EF Core, repositories, SQL Server
│   ├── VelocityCredit.Contracts/          # API DTOs, request/response models
│   ├── VelocityCredit.Api/                # Main REST API
│   ├── VelocityCredit.AdminApi/           # Admin REST API
│   ├── VelocityCredit.ApiClient/          # Typed HTTP client library
│   ├── VelocityCredit.Ui/                 # Shared Blazor components (MudBlazor)
│   ├── VelocityCredit.Web/                # Blazor WebAssembly frontend
│   ├── VelocityCredit.ServiceDefaults/    # Shared Aspire configuration
│   └── VelocityCredit.AppHost/            # .NET Aspire orchestration entry point
├── tests/
│   ├── VelocityCredit.UnitTests/          # Domain logic, Application handlers
│   ├── VelocityCredit.IntegrationTests/   # Full API request/response (Testcontainers)
│   ├── VelocityCredit.ApiClient.Tests/    # HTTP client tests (MockHttp)
│   └── VelocityCredit.Ui.Tests/           # Blazor accessibility tests (bUnit)
├── README.md                              # This file
└── QUICKSTART.md                          # Fast setup guide
```

</details>

---

## 🧪 Testing

```bash
# Run all tests
dotnet test

# Run specific test project
dotnet test tests/VelocityCredit.UnitTests          # Business logic + handlers
dotnet test tests/VelocityCredit.IntegrationTests   # Full API integration (requires Docker)
dotnet test tests/VelocityCredit.ApiClient.Tests    # HTTP client behaviour
dotnet test tests/VelocityCredit.Ui.Tests           # Blazor accessibility (WCAG 2.1)

# Run with coverage
dotnet test /p:CollectCoverage=true
```

| Test Project | What's Tested | Infrastructure |
|-------------|---------------|----------------|
| `UnitTests` | Domain rules, CQRS handlers, EMI calculation | Moq, FluentAssertions, AutoFixture |
| `IntegrationTests` | Full HTTP request → DB → response cycle | Testcontainers SQL Server, Respawn |
| `ApiClient.Tests` | Typed HTTP client pagination, auth, errors | MockHttp |
| `Ui.Tests` | Blazor component rendering + WCAG 2.1 | bUnit |

📖 [Testing Guide](tests/TESTING_GUIDE.md) · [Integration Testing Guide](tests/INTEGRATION_TESTING_GUIDE.md)

---

## 📚 Documentation

| Document | Purpose |
|----------|---------|
| **[QUICKSTART.md](QUICKSTART.md)** | Get running in 5 minutes |
| **[docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md)** | Full 6-phase delivery plan with deep technical detail |
| **[docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md)** | Module architecture, data flows |
| **[docs/FRONTEND_SCREENS_MAP.md](docs/FRONTEND_SCREENS_MAP.md)** | All 48 screens across 9 modules |
| **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)** | Clean Architecture patterns & layers |
| **[docs/DEVELOPMENT_GUIDE.md](docs/DEVELOPMENT_GUIDE.md)** | How to add entities, handlers, endpoints |
| **[docs/API_GUIDE.md](docs/API_GUIDE.md)** | API documentation |
| **[docs/DATABASE_GUIDE.md](docs/DATABASE_GUIDE.md)** | Migrations, seeding, concurrency |
| **[docs/AUTHENTICATION_GUIDE.md](docs/AUTHENTICATION_GUIDE.md)** | JWT auth, 2FA, security |
| **[docs/AUTHORIZATION_GUIDE.md](docs/AUTHORIZATION_GUIDE.md)** | RBAC, policies, permissions |
| **[docs/README.md](docs/README.md)** | 📖 Full documentation hub |

---

## 🤝 Contributing

1. **Respect layer boundaries** — Domain has zero external dependencies; Application depends only on Domain
2. **Follow the CQRS pattern** — new features = new Command/Query + Handler + Validator
3. **Concurrency control** — always include `RowVersion` for entity updates
4. **Write tests** — unit tests for domain logic, integration tests for new endpoints
5. **Update docs** — if you add a new entity, endpoint, or screen, update the relevant documentation
6. **Status markers** — use `📋 Planned`, `🔮 Future` for unimplemented features in documentation

📖 [Development Guide](docs/DEVELOPMENT_GUIDE.md) · [Documentation Hub](docs/README.md)

---

## 🔧 Common Tasks

```bash
# Add a database migration
cd src/VelocityCredit.Infrastructure
dotnet ef migrations add YourMigrationName
dotnet ef database update

# Deploy to Azure via Aspire
azd init && azd up

# Docker build
dotnet publish --os linux --arch x64 -p:PublishProfile=DefaultContainer
```

---

## 📄 License & Support

**License:** [Your License Here]

| Need Help With | Resource |
|----------------|---------|
| 🏗️ Architecture | [docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md) |
| 🗺️ Roadmap | [docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md) |
| 🧪 Testing | [tests/TESTING_GUIDE.md](tests/TESTING_GUIDE.md) |
| 🔐 Authentication | [docs/AUTHENTICATION_GUIDE.md](docs/AUTHENTICATION_GUIDE.md) |
| 🗄️ Database | [docs/DATABASE_GUIDE.md](docs/DATABASE_GUIDE.md) |
| 🐛 Bug Reports | [GitHub Issues](https://github.com/chethandvg/velocity_credit/issues) |
| 📚 All Docs | [docs/README.md](docs/README.md) |

---

<div align="center">

**Maintained by**: Velocity Credit Development Team &nbsp;|&nbsp; **Last Updated**: 2026-04-14

</div>
