# Velocity Credit — Digital Lending Platform

Velocity Credit is a digital lending platform built on .NET Clean Architecture. The foundation layer (authentication, admin API, Blazor UI, .NET Aspire orchestration) is **available now**. Upcoming modules — loan application & management, Razorpay payment integration, a log analyzer for smart financial statements, and AI-powered credit assessment (🔮 Future) — are being built on this foundation.


## 🚀 Quick Start

```bash
# Clone the repository
git clone https://github.com/chethandvg/velocity_credit.git
cd velocity_credit

# Run the entire stack with .NET Aspire
cd src/VelocityCredit.AppHost
dotnet run
```

The Aspire Dashboard will open automatically, showing all running services.

All service ports are **dynamic** when running via Aspire. Find the actual URLs in the **Aspire Dashboard**:

- **Aspire Dashboard**: http://localhost:15001 (check console output for actual port)
- **API / Admin API / Web App**: Click the service endpoint links in the Aspire Dashboard
- **Scalar API Docs**: Open the "api" endpoint from the Dashboard, then navigate to `/scalar/v1`

See **[QUICKSTART.md](QUICKSTART.md)** for detailed setup, troubleshooting, and first-time configuration.

---

## 📚 Documentation

### 🎯 Quick Navigation

| For… | Start Here | Then Read |
|------|------------|-----------|
| **New Developers** | [QUICKSTART.md](QUICKSTART.md) | [Getting Started](docs/GETTING_STARTED.md) → [Architecture](docs/ARCHITECTURE.md) |
| **Understanding the System** | [System Architecture](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md) | [Architecture Guide](docs/ARCHITECTURE.md) |
| **Project Roadmap & Phases** | [Project Roadmap](docs/PROJECT_ROADMAP.md) | [Frontend Screens Map](docs/FRONTEND_SCREENS_MAP.md) |
| **Loan / Lending Features** | [Project Roadmap](docs/PROJECT_ROADMAP.md) | [System Architecture](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md) |
| **API Development** | [API Guide](docs/API_GUIDE.md) | [Database Guide](docs/DATABASE_GUIDE.md) |
| **Authentication / Security** | [Authentication Guide](docs/AUTHENTICATION_GUIDE.md) | [Authorization Guide](docs/AUTHORIZATION_GUIDE.md) |
| **Testing** | [Testing Guide](tests/TESTING_GUIDE.md) | [Integration Tests](tests/INTEGRATION_TESTING_GUIDE.md) |
| **All Documentation** | [📖 Documentation Hub](docs/README.md) | Browse all guides |

### 📁 Essential Documents

| Document | Purpose |
|----------|---------|
| **[QUICKSTART.md](QUICKSTART.md)** | Get running in 5 minutes |
| **[docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md)** | High-level architecture for Velocity Credit |
| **[docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md)** | Full 6-phase delivery plan |
| **[docs/FRONTEND_SCREENS_MAP.md](docs/FRONTEND_SCREENS_MAP.md)** | All 48 screens across 9 modules |
| **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)** | Clean Architecture patterns & layers |
| **[docs/DEVELOPMENT_GUIDE.md](docs/DEVELOPMENT_GUIDE.md)** | Development workflow |
| **[tests/TESTING_GUIDE.md](tests/TESTING_GUIDE.md)** | Testing strategy |

---

## 🏗️ Architecture

Velocity Credit follows **Clean Architecture** with orchestration-based design connecting all modules:

```
┌─────────────────────────────────────────────┐
│         VelocityCredit.AppHost (.NET Aspire)          │  Orchestration layer
└──────────────────┬──────────────────────────┘
                   │
     ┌─────────────┼──────────────┐
     ▼             ▼              ▼
┌─────────┐  ┌──────────┐  ┌──────────┐
│VelocityCredit.Api│  │AdminApi  │  │VelocityCredit.Web │  Presentation layer
└────┬────┘  └────┬─────┘  └──────────┘
     │             │
     └──────┬──────┘
            ▼
┌──────────────────────┐
│  VelocityCredit.Application   │  CQRS / MediatR use cases
│  ┌────────────────┐  │
│  │ Lending Engine │  │  (Planned)
│  │ Log Analyzer   │  │  (Planned)
│  │ AI Services    │  │  🔮 Future
│  └────────────────┘  │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│    VelocityCredit.Domain      │  Entities, business logic (zero dependencies)
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│  VelocityCredit.Infrastructure│  EF Core, SQL Server, repositories
│  ┌────────────────┐  │
│  │ Razorpay       │  │  (Planned)
│  │ Payment GW     │  │
│  └────────────────┘  │
└──────────────────────┘
```

**Key Principles:**
- ✅ Clean Architecture with dependency inversion
- ✅ CQRS with MediatR
- ✅ Optimistic concurrency control
- ✅ Soft delete for data preservation
- ✅ Automatic audit tracking
- ✅ .NET Aspire for orchestration and cloud-native development

---

## 🛠️ Tech Stack

| Category | Technologies | Status |
|----------|-------------|--------|
| **Framework** | .NET 9, ASP.NET Core | ✅ Active |
| **Database** | Entity Framework Core 9, SQL Server | ✅ Active |
| **Architecture** | Clean Architecture, CQRS, MediatR | ✅ Active |
| **Cloud-Native** | .NET Aspire, OpenTelemetry | ✅ Active |
| **API Docs** | Scalar (OpenAPI) | ✅ Active |
| **UI** | Blazor WebAssembly + MudBlazor | ✅ Active |
| **Payments** | Razorpay (Checkout, Subscriptions, Routes) | 📋 Planned |
| **AI / ML** | ML.NET / Azure AI / OpenAI | 🔮 Future |
| **Chatbot** | OpenAI API / Semantic Kernel SDK | 🔮 Future |
| **File Parsing** | CsvHelper, EPPlus, PdfPig | 📋 Planned |
| **Charts** | MudBlazor Charts / Chart.js | 📋 Planned |

---

## 📋 Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (required by Aspire AppHost)
- SQL Server **or** Docker Desktop (for containerised SQL Server)
- Visual Studio 2022 / JetBrains Rider / VS Code

---

## 🎯 Key Features

### ✅ Foundation (Available Now)
- **Authentication & Authorisation** — JWT-based login/register, role-based access control
- **Admin API** — Separate administrative REST API
- **Clean Architecture** — CQRS, MediatR, repository pattern, result pattern
- **Aspire Orchestration** — One-command startup, real-time dashboard, OpenTelemetry

### 📋 Core Lending (Planned — Phase 2)
- **Loan Application & Management** — Multi-step wizard, document upload, status tracking
- **Loan Products Catalogue** — Personal, Business, Education, Emergency loan types
- **Repayment Schedule** — EMI breakdown, application timeline

### 📋 Payments & Analytics (Planned — Phase 3)
- **Razorpay Payment Integration** — EMI payments, auto-debit mandates, disbursement tracking
- **Log Analyzer & Smart Financial Statements** — Upload CSV/XLS/PDF bank statements, auto-categorise transactions, generate income/expense/savings dashboards

### 🔮 AI Features (Future — Phase 4)
- **AI-Powered Credit Assessment** — Creditworthiness scoring with risk factors and improvement suggestions
- **AI Loan Recommendations** — Personalised loan suggestions based on financial analysis
- **AI Chatbot** — Conversational assistant (requires API key — OpenAI / Azure OpenAI)
- **AI Financial Insights** — Proactive spending pattern detection and rate optimisation tips

### 📋 Administration (Planned — Phase 5)
- **Admin Panel for Loan Officers** — Application queue, approval/rejection workflow, Razorpay reconciliation

---

## 🗺️ Module Overview

| Module | Screens | Status | Priority |
|--------|---------|--------|----------|
| Authentication & Onboarding | 6 | 🔨 Building on existing | 🔴 Critical |
| Dashboard | 2 | 📋 Planned | 🔴 Critical |
| Loan Application Journey | 7 | 📋 Planned | 🔴 Critical |
| Loan Management | 4 | 📋 Planned | 🔴 Critical |
| Razorpay Payments | 7 | 📋 Planned | 🔴 Critical |
| Log Analyzer & Smart Statement | 6 | 📋 Planned | 🟡 High |
| AI Features | 5 | 🔮 Future | 🟡 High |
| Profile & Settings | 4 | 📋 Planned | 🟢 Medium |
| Admin Panel | 7 | 🔨 Building on existing | 🟡 High |
| **Total** | **48 screens** | | |

See **[docs/FRONTEND_SCREENS_MAP.md](docs/FRONTEND_SCREENS_MAP.md)** for the full screen-by-screen breakdown and **[docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md)** for the phased delivery plan.

---

## 🧪 Testing

```bash
# Run all tests
dotnet test

# Run specific test projects
dotnet test tests/VelocityCredit.IntegrationTests   # API integration tests
dotnet test tests/VelocityCredit.ApiClient.Tests    # HTTP client tests
dotnet test tests/VelocityCredit.Ui.Tests           # Accessibility tests
dotnet test tests/VelocityCredit.UnitTests          # Business logic tests

# Run with coverage
dotnet test /p:CollectCoverage=true
```

**Test Documentation:**
- 📖 **[tests/README.md](tests/README.md)** — Testing overview
- 📖 **[tests/TESTING_GUIDE.md](tests/TESTING_GUIDE.md)** — Comprehensive testing strategy
- 📖 **[tests/INTEGRATION_TESTING_GUIDE.md](tests/INTEGRATION_TESTING_GUIDE.md)** — API integration tests

---

## 🔧 Common Tasks

### Create a Migration
```bash
cd src/VelocityCredit.Infrastructure
dotnet ef migrations add YourMigrationName
dotnet ef database update
```

### Add a New Entity
Follow the guide in **[docs/DEVELOPMENT_GUIDE.md](docs/DEVELOPMENT_GUIDE.md)**:
1. Create entity in `VelocityCredit.Domain`
2. Create repository interface in `VelocityCredit.Application`
3. Implement repository in `VelocityCredit.Infrastructure`
4. Create DTOs and commands/queries
5. Add controller endpoints
6. Create migration

---

## 🚀 Deployment

### Local Development
Already covered in Quick Start above. See **[QUICKSTART.md](QUICKSTART.md)** for full details.

### Azure (via Aspire)
```bash
azd init
azd up
```

### Docker
```bash
dotnet publish --os linux --arch x64 -p:PublishProfile=DefaultContainer
```

---

## 🗂️ Project Structure

```
velocity_credit/
├── docs/                           # 📚 All documentation
│   ├── README.md                   # Documentation hub & navigation
│   ├── SYSTEM_ARCHITECTURE_OVERVIEW.md  # ⭐ Velocity Credit architecture
│   ├── PROJECT_ROADMAP.md          # ⭐ 6-phase delivery roadmap
│   ├── FRONTEND_SCREENS_MAP.md     # ⭐ All 48 screens across 9 modules
│   ├── ARCHITECTURE.md             # Clean Architecture patterns
│   ├── DEVELOPMENT_GUIDE.md        # Development workflow
│   ├── GETTING_STARTED.md          # Detailed setup guide
│   ├── API_GUIDE.md                # API documentation
│   ├── DATABASE_GUIDE.md           # Database guide
│   ├── AUTHENTICATION_GUIDE.md     # Authentication & security
│   └── AUTHORIZATION_GUIDE.md      # Authorization & permissions
├── src/
│   ├── VelocityCredit.Domain/               # Business entities (no dependencies)
│   ├── VelocityCredit.Application/          # Use cases, CQRS handlers (MediatR)
│   ├── VelocityCredit.Infrastructure/       # EF Core, repositories, SQL Server
│   ├── VelocityCredit.Contracts/            # API DTOs
│   ├── VelocityCredit.Api/                  # Main REST API
│   ├── VelocityCredit.AdminApi/             # Admin REST API
│   ├── VelocityCredit.ApiClient/            # HTTP client library
│   ├── VelocityCredit.Ui/                   # Shared Blazor components (MudBlazor)
│   ├── VelocityCredit.Web/                  # Blazor WebAssembly frontend
│   ├── VelocityCredit.ServiceDefaults/      # Shared Aspire configuration
│   └── VelocityCredit.AppHost/              # .NET Aspire orchestration
├── tests/
│   ├── README.md                   # Testing overview
│   ├── TESTING_GUIDE.md            # Comprehensive testing guide
│   ├── INTEGRATION_TESTING_GUIDE.md
│   ├── VelocityCredit.IntegrationTests/     # API integration tests
│   ├── VelocityCredit.ApiClient.Tests/      # HTTP client tests
│   ├── VelocityCredit.Ui.Tests/             # Accessibility tests
│   └── VelocityCredit.UnitTests/            # Business logic tests
├── README.md                       # This file
└── QUICKSTART.md                   # Fast setup guide
```

---

## 🤝 Contributing

1. Follow Clean Architecture principles — respect layer boundaries
2. Include concurrency control for entity updates
3. Write tests for new features
4. Update documentation alongside code changes
5. Use consistent patterns from existing code
6. Mark AI/unimplemented features with `🔮 Planned` or `⏳ Future`

See **[docs/README.md](docs/README.md)** for the full documentation hub and **[docs/DEVELOPMENT_GUIDE.md](docs/DEVELOPMENT_GUIDE.md)** for development workflow.

---

## 📄 License

[Your License Here]

## 🙋 Support

- **📚 Documentation**: Start with **[docs/README.md](docs/README.md)**
- **🏗️ Architecture**: See **[docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md)**
- **🗺️ Roadmap**: See **[docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md)**
- **🐛 Issues**: Report on [GitHub Issues](https://github.com/chethandvg/velocity_credit/issues)
- **🔐 Authentication**: See [docs/AUTHENTICATION_GUIDE.md](docs/AUTHENTICATION_GUIDE.md)
- **🗄️ Database**: See [docs/DATABASE_GUIDE.md](docs/DATABASE_GUIDE.md)
- **🧪 Testing**: See [tests/TESTING_GUIDE.md](tests/TESTING_GUIDE.md)

---

**Maintained by**: Velocity Credit Development Team  
**Last Updated**: 2026-04-12
