# PORTFOLIO PACKAGE

> **LoanFlow** — Complete portfolio presentation package for resumes, interviews, and professional profiles

---

## Resume Description (2 Lines)

**LoanFlow — AI-Powered Digital Lending Platform (.NET 10, Clean Architecture, CQRS)**  
Full-stack fintech platform with Razorpay payment integration (EMI, auto-debit, disbursements), 4 ONNX ML models for credit scoring, Blazor WebAssembly frontend, 14 background jobs, and .NET Aspire orchestration across 15 projects.

---

## Detailed Resume Description

**LoanFlow | Personal Project | 2025–2026**  
*Technology: .NET 10 · C# · ASP.NET Core · EF Core · SQL Server · Blazor WebAssembly · MudBlazor · Razorpay · ONNX Runtime · Microsoft Semantic Kernel · .NET Aspire · OpenTelemetry · xUnit · Testcontainers*

Designed and built a production-quality digital lending platform implementing the full loan lifecycle: borrower KYC onboarding, credit assessment, loan application/approval, Razorpay payment integration (EMI payments, auto-debit mandates, disbursements, refunds, disputes), and AI-powered analytics.

- Architected using Clean Architecture with CQRS (MediatR) across 15 C# projects, enabling complete separation of domain logic, application use cases, and infrastructure concerns
- Integrated 4 ONNX ML models for real-time credit scoring, loan recommendations, anomaly detection, and financial health assessment using Microsoft.ML.OnnxRuntime with thread-safe singleton InferenceSession
- Implemented Microsoft Semantic Kernel chatbot with OpenAI GPT for intelligent loan advisory and transaction analysis
- Built comprehensive Razorpay integration: payment orders, HMAC webhook verification with 64KB DoS protection, Razorpay Subscriptions for auto-debit, payout tracking, refunds, and disputes
- Implemented fine-grained RBAC with JWT-embedded claims (zero DB hit per request), 20+ custom authorization policies, and idempotency keys for duplicate payment prevention
- Developed 14 background jobs (hosted services) for EMI status updates, NPA classification (RBI 90-day rule), payment reconciliation, and notification processing
- Applied domain-driven design: rich entities with state machines (Loan, Borrower), factory methods, value objects (EmiCalculation), and global soft-delete query filters
- Achieved observability via OpenTelemetry metrics (payment, AI, notification counters/histograms) exported to .NET Aspire dashboard
- Wrote comprehensive tests: unit (xUnit + Moq + FluentAssertions), integration (Testcontainers real SQL Server + Respawn), component (bunit), E2E (Playwright)

---

## Interview Explanation (Verbal — 60 seconds)

> "I built LoanFlow, a full-stack digital lending platform in .NET 10. It handles the entire loan lifecycle: borrowers sign up, complete KYC, get AI-powered credit scores using ONNX machine learning models, apply for loans, and make EMI payments through Razorpay integration.
>
> The architecture is Clean Architecture with CQRS — every action goes through MediatR with pipeline behaviors for validation, idempotency, DB transactions, and performance logging. The domain layer has zero external dependencies — the business rules live in pure C# entity methods.
>
> On the infrastructure side, I have 14 background jobs for things like NPA classification, EMI reminders, and payment reconciliation. The frontend is Blazor WebAssembly with MudBlazor. Everything is orchestrated locally with .NET Aspire — one command starts the entire platform.
>
> I'm particularly proud of the payment integration: I implemented full Razorpay webhook processing with HMAC verification, a 64KB body cap to prevent DoS, and idempotency keys so duplicate webhooks are safely ignored."

---

## STAR Explanation

**Situation:**  
Most lending platform implementations I studied were either monolithic CRUD apps with no domain logic, or over-engineered with Kafka and microservices for a single-team project. I wanted to demonstrate that a production-grade fintech system can be built with a well-structured monolith using modern patterns.

**Task:**  
Design and build a complete digital lending platform — from borrower registration through loan repayment — that demonstrates real-world architectural decisions: CQRS, DDD, payment provider integration, ML inference, background processing, and observable infrastructure.

**Action:**  
- Applied Clean Architecture strictly: domain layer has zero external dependencies; only application layer references domain; infrastructure implements application's abstractions
- Used MediatR's pipeline behaviors to cross-cut validation, idempotency, and transactions without polluting handlers
- Integrated Razorpay at full depth: orders, webhooks (with HMAC + DoS protection), subscriptions (auto-debit), payouts, refunds, disputes, and reconciliation
- Embedded 4 ONNX models — credit scoring (12 features → 0–100 score), loan recommendations, anomaly detection, financial health — with model integrity SHA-256 verification at startup
- Implemented JWT RBAC where roles and permissions are embedded in the token (no DB lookup per request) with custom `IAuthorizationHandler` policy evaluation
- Built 14 background jobs as .NET hosted services for scheduled operations (EMI reminders, NPA classification, stale payment cleanup, balance snapshots)
- Wrote integration tests with Testcontainers (real SQL Server Docker container) and Respawn (DB reset between tests) for full pipeline testing

**Result:**  
A 15-project .NET solution covering the entire lending domain with production-quality patterns: AI inference, payment processing, background processing, observability, and comprehensive testing — demonstrating senior-level design decisions in a single cohesive codebase.

---

## Elevator Pitch (30 seconds)

> "I built a production-grade digital lending platform in .NET 10. It does everything: loan applications, ONNX-based AI credit scoring, Razorpay payments with full webhook processing, auto-debit mandates, NPA classification, and financial analytics with GPT categorization. The architecture is Clean Architecture with CQRS — 15 projects, 35+ database tables, 14 background jobs, Blazor WebAssembly frontend, and full observability with OpenTelemetry."

---

## Key Technical Challenges

### 1. Webhook Security and Reliability
**Challenge:** Razorpay webhooks must be verified for authenticity, but webhook payloads can be replayed. An oversized payload could also cause memory exhaustion.

**Solution:** 
- HMAC-SHA256 signature verification on every webhook (`X-Razorpay-Signature` header)
- Bounded body reading (64KB cap) with `+1 sentinel byte` pattern to detect overflow without over-allocating
- Idempotency key stored per `razorpay_event_id` in `WebhookEvents` table — duplicate deliveries are ignored
- Returns 200 OK even for known-duplicate events (Razorpay retries on non-2xx)

### 2. EMI Schedule with Financial Precision
**Challenge:** EMI calculation using the reducing-balance method must handle decimal rounding consistently. The last installment must zero out the balance exactly, and months with different day counts must be handled (e.g., Jan 31 + 1 month should not produce Feb 31).

**Solution:**
- `MoneyConstants.Round()` (4 decimal places, banker's rounding) applied at every arithmetic step
- Last EMI's principal component = exact remaining balance (eliminates accumulated rounding drift)
- `GetLastDayAdjustedDate()` clamps month-end dates to the actual last day of the month

### 3. Concurrent Bureau Checks
**Challenge:** Multiple concurrent requests from the same borrower could each trigger a paid bureau API call, multiplying costs.

**Solution:**
- `InMemoryBureauCheckLock` — singleton dictionary of `SemaphoreSlim` per borrower ID
- First request acquires the semaphore and fetches the score; concurrent requests wait and then re-read the cached score from the database — only one paid call per borrower per burst
- Rate limiting (3/min) at API level as an additional guard

### 4. ONNX Model Integrity and Warmup
**Challenge:** ONNX model files on disk could be corrupted or tampered. Cold-start latency on first inference would affect user experience.

**Solution:**
- `ModelIntegrityVerifier` computes SHA-256 of each `.onnx` file and compares against `model_registry.json` at startup
- `AiModelWarmupService` (hosted service) pre-warms all 4 `InferenceSession` instances before the API accepts traffic
- `ModelIntegrityCache` debounces repeated integrity checks (health endpoint calls it on every `/health/ai` probe)

### 5. Zero-Miss Audit Trail
**Challenge:** Ensuring `CreatedBy`, `ModifiedBy`, `DeletedBy`, and timestamps are always set — without relying on individual developers to remember.

**Solution:**
- `SaveChangesAsync()` override in `ApplicationDbContext` calls `ApplyAuditing()` and `ApplySoftDeleteTransform()` automatically
- `ICurrentUser` (implemented by `HttpContextCurrentUser`) extracts userId from JWT claims — no DB lookup
- Hard delete is impossible: `EntityState.Deleted` is intercepted and converted to a soft-delete update
- Global query filter `WHERE IsDeleted = 0` applied to all ISoftDeletable entities via reflection at model creation time

---

## Achievements

- 🏆 **15-project clean architecture solution** with strict dependency inversion
- 🤖 **4 ONNX ML models** in production-ready singleton InferenceSession pattern
- 💳 **Full Razorpay integration** covering 6+ payment flows (EMI, auto-debit, disbursement, foreclosure, refund, dispute)
- 📊 **35+ database tables** designed with EF Code-First, migrations, and IEntityTypeConfiguration
- ⚙️ **14 background jobs** as .NET hosted services with configurable scheduling
- 🔒 **Zero-miss audit trail** via automatic SaveChangesAsync interception
- 🧪 **5 test project types** (unit, integration, API client, UI component, E2E)
- 📡 **OpenTelemetry custom metrics** for business KPIs (payment conversion, AI inference duration)

---

## Possible Interview Questions

### Architecture

**Q: Why Clean Architecture instead of a simpler layered architecture?**  
A: The dependency rule ensures business logic is testable without any infrastructure. I can unit test every loan state transition without EF Core, SQL Server, or Razorpay. Integration tests then validate the infrastructure works correctly. This separation also means I could swap SQL Server for PostgreSQL by only changing Infrastructure — Application and Domain have zero SQL Server dependencies.

**Q: Why MediatR instead of direct service calls?**  
A: MediatR's pipeline behaviors give me cross-cutting concerns (validation, transactions, idempotency, performance logging) in one place that applies to every command/query. Without it, I'd need to manually call validation before every service method and wrap everything in try-catch + transaction. The pipeline guarantees these run in a fixed order on every operation.

**Q: How do you handle eventual consistency between your DB and Razorpay?**  
A: The webhook is the reconciliation mechanism. The verify endpoint is the optimistic fast path — the webhook is the reliable ground truth. The `RefundReconcileJob` and `ReconciliationJob` run hourly/daily to compare DB state with Razorpay's API state and flag discrepancies. `DisbursementPollingJob` polls Razorpay for payout status since Razorpay doesn't guarantee webhook delivery for payouts.

### Domain

**Q: Why does Loan copy product terms at creation time?**  
A: Financial contracts must be immutable. If a LoanProduct's interest rate changes after loans exist, existing borrowers' obligations must not change — that's both a legal requirement and a trust contract. Copying terms at creation time also eliminates join complexity in loan calculations.

**Q: How does your EMI calculation handle interest rate changes mid-tenure?**  
A: It doesn't — and intentionally so. All terms are fixed at loan creation (copied from LoanProduct). Variable-rate loans would require a different entity model (e.g., quarterly rate reset events). That's documented in the roadmap but not implemented — I don't invent features that aren't in the spec.

### Security

**Q: How do you secure the Aadhaar number?**  
A: We SHA-256 hash Aadhaar with a per-application salt and store only the hash and last 4 digits. The raw number never reaches our database. For bureau lookups, we take the raw number from the request, use it for the API call, and immediately discard it. This follows data minimization principles and PDPA/DPDP Act requirements for sensitive Indian government identifiers.

**Q: How does your RBAC work without a DB call on every request?**  
A: Roles and permissions are embedded as JWT claims at login time. A borrower's JWT might contain `role:Borrower,permission:lending:apply,permission:payments:manage-own`. The custom `IAuthorizationHandler` reads these claims directly — no DB query. The trade-off is that permission changes don't take effect until the user's JWT expires or they log in again (1 hour max).

### Testing

**Q: How do you test your payment flows?**  
A: Integration tests use a real SQL Server via Testcontainers (Docker) and a mock Razorpay service that simulates order creation and payment capture. Respawn resets the database between tests so there's no state leakage. For webhook handling, I POST test webhook payloads with correctly computed HMAC signatures directly to the running WebApplicationFactory. This tests the full pipeline including signature verification.

---

## GitHub Profile Highlight

**Repository description to add:**
> Full-stack AI-powered digital lending platform. .NET 10 Clean Architecture + CQRS, Razorpay payment integration (EMI/auto-debit/disbursements/webhooks), 4 ONNX ML models (credit scoring, recommendations, anomaly detection), Blazor WebAssembly, 14 background jobs, .NET Aspire orchestration.

**Topics to add:**
`dotnet` `csharp` `clean-architecture` `cqrs` `blazor` `fintech` `lending` `razorpay` `onnx` `machine-learning` `aspire` `entity-framework` `mediatr` `ddd` `opentelemetry`

---

*This portfolio package is based on actual implementation — every claim is verifiable in the source code.*
