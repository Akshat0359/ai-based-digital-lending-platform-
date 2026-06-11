# LoanFlow

**AI-Powered Digital Lending Platform** — Production-grade fintech backend with ONNX credit scoring, Razorpay payment integration, and Clean Architecture on .NET 10.

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Architecture: Clean](https://img.shields.io/badge/Architecture-Clean%20Architecture-blue)](https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html)
[![Pattern: CQRS](https://img.shields.io/badge/Pattern-CQRS%20%2B%20MediatR-green)](https://www.mediatr.com)

---

## Overview

**LoanFlow** is a full-stack digital lending platform built to production standards. It enables borrowers to apply for loans, complete KYC onboarding, make EMI payments via Razorpay, and receive AI-powered credit assessments — all through a Blazor WebAssembly frontend backed by a Clean Architecture .NET API.

The platform ships with:
- **4 ONNX ML models** for credit scoring, loan recommendations, anomaly detection, and financial health assessment
- **Razorpay** payment integration (EMI payments, auto-debit mandates, disbursements, refunds, disputes)
- **14 background jobs** for EMI reminders, NPA classification, reconciliation, and more
- **Dual API surface**: Customer API + Admin API with fine-grained RBAC
- **Blazor WebAssembly** frontend (customer portal + admin portal)
- **OpenTelemetry** observability with custom business metrics
- **.NET Aspire** orchestration for zero-config local development

---

## Features

### Lending Lifecycle
- 🏦 **Borrower Onboarding** — 4-step KYC wizard with document upload
- 📋 **Loan Applications** — Submit, review, approve/reject workflow
- 💰 **Loan Products Catalog** — Configurable interest rates, tenure, processing fees
- 📅 **EMI Schedule Generation** — Reducing-balance method with end-of-month date handling
- 🚫 **Loan Foreclosure** — Early closure with penalty calculation
- ⚠️ **NPA Classification** — Automated 90-day RBI-compliant NPA detection

### Payments (Razorpay)
- 💳 **EMI Payments** — Razorpay order + HMAC signature verification flow
- 🔄 **Auto-Debit Mandates** — Recurring collection via Razorpay subscriptions
- 🏧 **Disbursements** — Razorpay payout with polling-based status tracking
- 💸 **Refunds & Disputes** — Full refund lifecycle and dispute management
- 🔗 **Webhook Processing** — HMAC-verified, bounded-read (64KB cap), idempotent

### AI & Analytics
- 🤖 **Credit Scoring** — ONNX Runtime inference on 12 borrower features
- 📊 **Loan Recommendations** — ML-based product matching
- 🔍 **Anomaly Detection** — Transaction pattern analysis
- 💡 **Financial Health** — Holistic borrower financial assessment
- 💬 **AI Chatbot** — Microsoft Semantic Kernel + OpenAI GPT loan advisor
- 📈 **Transaction Analytics** — CSV upload, GPT categorization, expense/income/savings analysis

### Security & Auth
- 🔐 **JWT Authentication** — Access tokens (1hr) + rotating refresh tokens (7d)
- 👥 **Role-Based Access Control** — Roles + permissions embedded in JWT claims
- 🛡️ **Aadhaar Protection** — SHA-256 hashing; raw number never stored
- ⚡ **Rate Limiting** — Bureau check: 3/min per user
- 🔒 **Webhook HMAC** — X-Razorpay-Signature validation

### Operations
- 🏥 **Health Checks** — SQL Server, EF Core, Razorpay, AI models, notification queue
- 📊 **OpenTelemetry Metrics** — Payment, analytics, AI, notification counters/histograms
- 📝 **Structured Logging** — High-performance `[LoggerMessage]` source generators
- 🔄 **14 Background Jobs** — EMI updates, NPA classification, reconciliation, notifications
- 🛠️ **Aspire Orchestration** — Single command starts entire platform

---

## Architecture

```
┌────────────────────────────────────────────────────────────────────┐
│                        CLIENT LAYER                                 │
│  VelocityCredit.Web (Blazor WASM)  VelocityCredit.AdminWeb (WASM)  │
└────────────────────┬───────────────────────────┬────────────────────┘
                     │                           │
          ┌──────────▼──────────┐    ┌──────────▼──────────┐
          │  VelocityCredit.Api │    │ VelocityCredit.Admin │
          │   (Customer REST)   │    │      Api (Admin)     │
          └──────────┬──────────┘    └──────────┬──────────┘
                     │                           │
          ┌──────────▼───────────────────────────▼──────────┐
          │              APPLICATION LAYER                    │
          │  CQRS Handlers · MediatR Pipeline Behaviors      │
          │  Validators · DTOs · Domain Event Handlers       │
          └──────────────────────┬───────────────────────────┘
                                 │
          ┌──────────────────────▼───────────────────────────┐
          │                 DOMAIN LAYER                      │
          │  Entities · Value Objects · Enums · Domain Rules  │
          │  (Zero external dependencies)                     │
          └──────────────────────┬───────────────────────────┘
                                 │
          ┌──────────────────────▼───────────────────────────┐
          │             INFRASTRUCTURE LAYER                  │
          │  EF Core · JWT · Razorpay · ONNX · Semantic      │
          │  Kernel · Background Jobs · OpenTelemetry        │
          └──────────────────────┬───────────────────────────┘
                                 │
          ┌──────────────────────▼───────────────────────────┐
          │                   DATABASE                        │
          │      Microsoft SQL Server (35+ tables)            │
          └──────────────────────────────────────────────────┘
```

**Design Patterns:**
- Clean Architecture (Onion Architecture)
- CQRS with MediatR + Pipeline Behaviors (Validation → Idempotency → Transaction → Performance)
- Repository + Unit of Work
- Domain-Driven Design (rich entities, state machines, factory methods, value objects)
- Result Pattern (`Result<T>` — no exceptions for business failures)
- Soft Delete (global EF query filters)

---

## Tech Stack

| Layer | Technology |
|---|---|
| **Language** | C# 13 / .NET 10 |
| **API Framework** | ASP.NET Core 10 (Minimal + Controller) |
| **Frontend** | Blazor WebAssembly, MudBlazor 8 |
| **Database** | Microsoft SQL Server |
| **ORM** | Entity Framework Core 10 |
| **CQRS** | MediatR 13 |
| **Validation** | FluentValidation 12 |
| **Authentication** | JWT Bearer (System.IdentityModel.Tokens.Jwt) |
| **Payments** | Razorpay (orders, payouts, subscriptions, webhooks) |
| **AI/ML** | ONNX Runtime 1.24, Microsoft.SemanticKernel 1.74, OpenAI GPT |
| **Observability** | OpenTelemetry (traces + metrics + logs) |
| **API Docs** | Scalar 2.9 (OpenAPI) |
| **Orchestration** | .NET Aspire 13 |
| **Testing** | xUnit, Moq, FluentAssertions, Testcontainers, bunit, Playwright |
| **Versioning** | Asp.Versioning (URL segments: `/api/v1/`) |

---

## Folder Structure

```
velocity_credit/
├── src/
│   ├── VelocityCredit.Domain/          # Business entities, rules, enums, value objects
│   ├── VelocityCredit.Application/     # CQRS handlers, validators, DTOs
│   ├── VelocityCredit.Infrastructure/  # EF Core, JWT, Razorpay, ONNX, jobs
│   ├── VelocityCredit.Api/             # Customer REST API (15 controllers)
│   ├── VelocityCredit.AdminApi/        # Admin REST API (24 controllers)
│   ├── VelocityCredit.Web/             # Customer Blazor WebAssembly app
│   ├── VelocityCredit.AdminWeb/        # Admin Blazor WebAssembly app
│   ├── VelocityCredit.Ui/              # Customer shared Razor components (69 pages)
│   ├── VelocityCredit.AdminUi/         # Admin shared Razor components
│   ├── VelocityCredit.ApiClient/       # Typed HTTP client for Customer API
│   ├── VelocityCredit.AdminApiClient/  # Typed HTTP client for Admin API
│   ├── VelocityCredit.Contracts/       # Shared DTOs and request/response models
│   ├── VelocityCredit.SharedKernel/    # Result<T>, ApiResponse<T>, pagination
│   ├── VelocityCredit.ServiceDefaults/ # Aspire service defaults (OTel, health checks)
│   └── VelocityCredit.AppHost/         # Aspire orchestration host
├── tests/
│   ├── VelocityCredit.UnitTests/
│   ├── VelocityCredit.IntegrationTests/
│   ├── VelocityCredit.ApiClient.Tests/
│   ├── VelocityCredit.AdminApiClient.Tests/
│   └── VelocityCredit.Ui.Tests/
├── docs/                               # Extended documentation
├── PROJECT_STRUCTURE.md
├── PROJECT_FLOW.md
├── DATABASE_GUIDE.md
├── API_REFERENCE.md
└── LEARN_THIS_PROJECT.md
```

---

## Installation

### Prerequisites

| Requirement | Version |
|---|---|
| .NET SDK | 10.0 (see `global.json`) |
| SQL Server | 2022+ or SQL Express (or Docker) |
| Docker Desktop | Latest (for Aspire SQL container) |
| Node.js | Not required (Blazor WASM only) |

### Clone

```bash
git clone https://github.com/chethandvg/velocity_credit.git
cd velocity_credit
```

---

## Configuration

### Environment Variables

Copy and fill in the required values:

```bash
cp src/VelocityCredit.Api/appsettings.Development.json.example src/VelocityCredit.Api/appsettings.Development.json
```

### Required Configuration Sections

#### JWT (required)
```json
{
  "Jwt": {
    "Secret": "your-super-secret-key-minimum-32-characters-long",
    "Issuer": "LoanFlow",
    "Audience": "LoanFlow.Client",
    "AccessTokenExpiryMinutes": 60,
    "RefreshTokenExpiryDays": 7
  }
}
```

#### Razorpay (required for payments)
```json
{
  "Razorpay": {
    "KeyId": "rzp_test_your_key_id",
    "KeySecret": "your_key_secret",
    "WebhookSecret": "your_webhook_secret",
    "MaxWebhookBodyBytes": 65536,
    "Mode": "Test"
  }
}
```

#### AI (required for AI endpoints)
```json
{
  "AI": {
    "OpenAiApiKey": "sk-...",
    "OpenAiModel": "gpt-4o",
    "EnableWarmup": true
  }
}
```

#### Bureau (mock for development)
```json
{
  "Bureau": {
    "Provider": "Mock"
  }
}
```

#### Database
```json
{
  "ConnectionStrings": {
    "Sql": "Server=localhost\\SQLEXPRESS;Database=LoanFlowDb;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

---

## Running Locally

### Option 1: .NET Aspire (Recommended)

Starts everything (Customer API + Admin API + Customer Web + Admin Web + SQL Server Docker container):

```bash
cd src/VelocityCredit.AppHost
dotnet run
```

Open the **Aspire Dashboard** at `http://localhost:15012` to see all running services.

### Option 2: Local SQL Server

```bash
# Use local SQL Express instead of Docker
$env:VELOCITYCREDIT_USE_LOCAL_DB="true"
cd src/VelocityCredit.AppHost
dotnet run
```

### Option 3: API Only

```bash
cd src/VelocityCredit.Api
dotnet run
```

---

## Database Setup

### Apply Migrations

```bash
dotnet ef database update \
    --project src/VelocityCredit.Infrastructure \
    --startup-project src/VelocityCredit.Api
```

### Seed Initial Data

```bash
# Initialize roles and permissions via Admin API:
POST https://localhost:7124/api/admin/v1/initialization/seed
```

This creates all system roles (Borrower, Manager, Admin) and all permission definitions.

---

## API Reference

Interactive API documentation (Scalar UI) is available at runtime:
- **Customer API:** `https://localhost:7123/scalar/v1`
- **Admin API:** `https://localhost:7124/scalar/v1`

See [`API_REFERENCE.md`](API_REFERENCE.md) for the complete endpoint documentation.

### Quick Start

```bash
# 1. Register
curl -X POST https://localhost:7123/api/v1/authentication/register \
  -H "Content-Type: application/json" \
  -d '{"email":"user@example.com","password":"SecurePass123!","firstName":"Jane","lastName":"Doe"}'

# 2. Use the returned accessToken in subsequent requests:
curl https://localhost:7123/api/v1/loan-products \
  -H "Authorization: Bearer eyJ..."
```

---

## Screenshots Section

> Screenshots of the customer portal, admin dashboard, AI credit assessment page, and payment flows.  
> *(Add screenshots here for portfolio presentation)*

---

## Deployment

### Environment Targets

| Environment | Configuration File | Notes |
|---|---|---|
| Development | `appsettings.Development.json` | Mock bureau, Docker SQL |
| Staging | `appsettings.Staging.json` | Real Razorpay test keys |
| Production | `appsettings.Production.json` | Real keys, HTTPS enforced |

### Docker / Containers

The Aspire AppHost generates Docker Compose-compatible configurations for all services. For production, deploy each project as a separate container:

```bash
docker build -t loanflow-api -f src/VelocityCredit.Api/Dockerfile .
docker build -t loanflow-admin-api -f src/VelocityCredit.AdminApi/Dockerfile .
```

### Health Checks

Before routing traffic, verify all health checks pass:
```bash
curl https://your-domain.com/health
curl https://your-domain.com/health/razorpay
curl https://your-domain.com/health/ai
```

---

## Performance

- **EF Core retry policy:** 5 retries with 30-second exponential backoff
- **ONNX InferenceSession:** Singleton (thread-safe), zero per-request allocation
- **JWT claims-based auth:** Zero DB hits per request for authorization
- **Dashboard denormalization:** Outstanding balance, overdue count cached on Loan entity
- **DashboardSnapshotJob:** Pre-computes admin dashboard metrics hourly
- **Structured logging:** `[LoggerMessage]` source generators eliminate boxing allocations

---

## Security

- ✅ JWT with HMAC-SHA256 signing, clock skew tolerance
- ✅ Rotating refresh tokens (revoked on use)
- ✅ Aadhaar: SHA-256 hash + only last 4 digits stored
- ✅ Razorpay webhook: HMAC-SHA256 signature verification on every event
- ✅ Webhook DoS protection: 64KB body cap with bounded reads
- ✅ Bureau rate limiting: 3 calls/min per user (cost protection)
- ✅ GHSA-vh55-786g-wjwj: Explicit `System.Security.Cryptography.Xml` version pin
- ✅ Soft delete: No hard deletes, full audit trail
- ✅ HTTP/HTTPS: Redirect enforced in non-dev environments
- ✅ CORS: Locked to known Blazor origins in production

---

## Testing

```bash
# Unit tests
dotnet test tests/VelocityCredit.UnitTests

# Integration tests (requires Docker for SQL Server container)
dotnet test tests/VelocityCredit.IntegrationTests

# UI component tests
dotnet test tests/VelocityCredit.Ui.Tests

# API client contract tests
dotnet test tests/VelocityCredit.ApiClient.Tests
dotnet test tests/VelocityCredit.AdminApiClient.Tests
```

**Test stack:**
- xUnit 2.9 + Moq 4.20 + FluentAssertions 7.0
- Testcontainers.MsSql (real SQL Server in Docker)
- Respawn (database reset between integration tests)
- bunit (Blazor component testing)
- Playwright (E2E flows)
- Bogus (test data generation)

---

## Troubleshooting

**"Database connection string not configured"**  
→ Ensure `ConnectionStrings:Sql` is set in `appsettings.Development.json` or set `VELOCITYCREDIT_USE_LOCAL_DB=true` for Aspire with local SQL Express.

**"JWT configuration is missing"**  
→ Ensure `Jwt:Secret` (minimum 32 characters), `Jwt:Issuer`, and `Jwt:Audience` are configured.

**AI health check failing**  
→ ONNX model files must exist in `src/VelocityCredit.Infrastructure/AI/Models/`. Check `model_registry.json` SHA-256 hashes match the actual files.

**Razorpay webhook signature mismatch**  
→ Verify `Razorpay:WebhookSecret` matches the webhook secret configured in the Razorpay dashboard.

**Bureau check 429 Too Many Requests**  
→ Rate limit: 3 requests per minute per user. Wait 60 seconds or test with a different user account.

---

## Roadmap

- [ ] Push notifications (FCM/APNs) via SendGrid
- [ ] Co-applicant/joint loan application support
- [ ] Real bureau provider integration (CIBIL/Experian API)
- [ ] Loan statement PDF generation
- [ ] Multi-currency support
- [ ] Mobile app (MAUI)
- [ ] Azure/AWS deployment manifests
- [ ] Admin bulk operations (bulk KYC, bulk disbursement)

See [`docs/PROJECT_ROADMAP.md`](docs/PROJECT_ROADMAP.md) for the full phase-by-phase roadmap.

---

## Contributing

1. Fork the repository
2. Create a feature branch: `git checkout -b feature/your-feature-name`
3. Follow the existing CQRS + Clean Architecture patterns
4. Add unit tests for domain logic and integration tests for API endpoints
5. Ensure `dotnet build` and `dotnet test` pass cleanly
6. Submit a pull request with a clear description

---

## License

MIT License — see [LICENSE](LICENSE) for details.

---

*Built with .NET 10, Clean Architecture, CQRS, Razorpay, ONNX Runtime, and Microsoft Semantic Kernel.*
