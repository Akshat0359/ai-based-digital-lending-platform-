# PROJECT STRUCTURE

> **LoanFlow** — AI-Powered Lending Platform (formerly VelocityCredit)  
> .NET 10 · Clean Architecture · CQRS · Blazor WebAssembly · SQL Server

---

## Repository Root

```
velocity_credit/
├── VelocityCredit.sln               # Solution file — 20 projects
├── Directory.Packages.props         # Centralized NuGet version pinning
├── global.json                      # .NET SDK version lock
├── .editorconfig                    # Code style rules
├── .gitignore / .gitattributes
├── MIGRATION_TRACKER.md             # EF Core migration history log
├── QUICKSTART.md                    # Developer quick-start
├── README.md                        # Project readme (to be replaced)
├── docs/                            # Extended developer documentation
├── samples/                         # HTTP sample request files
├── src/                             # All application source code
└── tests/                           # All test projects
```

---

## src/ — Application Source

### `VelocityCredit.Domain`
**Purpose:** Core domain model. Zero external dependencies. Contains business rules, entities, value objects, and domain logic.

| Sub-folder | Contents |
|---|---|
| `Entities/Identity/` | ApplicationUser, ApplicationRole, UserRole, UserPermission, RolePermission, UserTokens |
| `Entities/Lending/` | Borrower, LoanApplication, Loan, EMI, LoanProduct, Document, Guarantor, BureauCheckHistory, ApplicationStatusHistory, LoanStatusHistory |
| `Entities/Payments/` | Payment, PaymentStatusHistory, DisbursementTransfer, AutoDebitMandate, Refund, Dispute |
| `Entities/Analytics/` | TransactionLog, TransactionRecord, FinancialStatement |
| `Entities/Notifications/` | Notification |
| `Entities/AI/` | CreditAssessment, LoanRecommendation, ChatConversation, ChatMessage, AnomalyAlert, FinancialHealthAssessment |
| `Entities/Admin/` | AdminAuditLog, ReconciliationReport, ReconciliationItem, DashboardSnapshot, AdminNotificationPreference |
| `Abstractions/` | IAuditable, ISoftDeletable, IEntity — marker interfaces |
| `Common/` | BaseEntity (Guid Id, audit fields) |
| `Enums/` | LoanStatus, EmiStatus, ApplicationStatus, KycStatus, PaymentStatus, Gender, EmploymentType, etc. |
| `ValueObjects/` | EmiCalculation (reducing-balance math), Money, MoneyConstants |
| `Extensions/` | Domain-layer extension helpers |

**Execution role:** Never instantiated directly by the API. All business rules live here as pure C# — no DB calls, no HTTP, no IoC.

---

### `VelocityCredit.Application`
**Purpose:** Use-case layer. Orchestrates domain entities via CQRS (MediatR). Defines all commands, queries, validators, and DTO mappings.

| Sub-folder | Contents |
|---|---|
| `AI/Commands/` | RunCreditScoring, GetLoanRecommendations, RunAnomalyDetection, RunFinancialHealth, SendChatMessage |
| `AI/Queries/` | GetCreditScore, GetChatHistory |
| `Analytics/` | UploadTransactionLog, GetExpenseAnalysis, GetIncomeAnalysis, GetSavingsAnalysis, GetFinancialStatement, GetTransactionRecords |
| `Auth/Commands/` | Register, Login, RefreshToken, Logout, ChangePassword, ForgotPassword, ResetPassword, ConfirmEmail |
| `Lending/Commands/Borrower/` | CreateBorrower, UpdateBorrower, SubmitKyc |
| `Lending/Commands/LoanApplication/` | CreateLoanApplication, ApproveLoanApplication, RejectLoanApplication |
| `Lending/Commands/Loan/` | DisburseLoan, ForeCloseLoan, ClassifyNPA, WriteOffLoan |
| `Lending/Commands/Document/` | UploadDocument |
| `Lending/Queries/` | GetBorrower, GetLoanApplications, GetLoan, GetEmiSchedule, GetBureauScore |
| `Payments/Commands/` | CreatePaymentOrder, VerifyPayment, ProcessWebhook, CreateForeclosureOrder, CompleteForeclosurePayment, SetupAutoDebit, CancelAutoDebit, PauseAutoDebit, ResumeAutoDebit, ResumeAutoDebitSetup |
| `Payments/Queries/` | GetPaymentHistory, GetPaymentById, GetPaymentReceipt, GetDisbursementStatus, GetAutoDebitStatus, GetAutoDebitCharges, GetPaymentRefunds |
| `Admin/Commands/` | RBAC management, KYC verification, write-off, disbursement, reconciliation |
| `Products/` | CreateProduct, UpdateProduct, DeleteProduct, GetProducts |
| `Notifications/` | MarkNotificationRead, GetUnreadNotifications |
| `Common/Behaviors/` | ValidationBehavior, IdempotencyBehavior, TransactionBehavior, PerformanceBehavior, AdminAuditBehavior |
| `Abstractions/` | Repository interfaces, ICurrentUser, ITimeProvider, IJwtTokenService, IRazorpayService, IBureauService, AI service interfaces |

**Execution role:** Every API controller dispatches a MediatR command or query — all business logic flows through this layer before touching the DB.

---

### `VelocityCredit.Infrastructure`
**Purpose:** Concrete implementations of all abstractions defined in Application. EF Core, JWT, Razorpay, ONNX AI, background jobs.

| Sub-folder | Contents |
|---|---|
| `Persistence/` | ApplicationDbContext, Migrations, EF Configurations (one file per entity) |
| `Repositories/` | ProductRepository, UserRepository, RoleRepository, PermissionRepository, RolePermissionRepository, UserPermissionRepository, PaymentRepository, UnitOfWork |
| `Authentication/` | JwtTokenService, PasswordHasher, PasswordValidator, AuthenticationService, HttpContextCurrentUser |
| `AI/Services/` | OnnxCreditScoringService, OnnxLoanRecommendationService, OnnxAnomalyDetectionService, OnnxFinancialHealthService, OpenAiTransactionCategorizationService, AiModelWarmupService |
| `AI/Chatbot/` | ChatbotKernelFactory (Semantic Kernel), SemanticKernelChatbotService |
| `AI/Mappers/` | CreditScoringFeatureMapper, LoanRecommendationFeatureMapper, AnomalyDetectionFeatureMapper, FinancialHealthFeatureMapper |
| `AI/Security/` | ModelIntegrityVerifier (SHA-256 hash check), ModelIntegrityCache |
| `AI/Models/` | *.onnx model files, model_registry.json |
| `Bureau/` | MockBureauService, BureauOptions, InMemoryBureauCheckLock |
| `Jobs/` | EmiStatusUpdateJob, StalePaymentCleanupJob, NotificationProcessorJob, EmiReminderJob, DisbursementPollingJob, BalanceSnapshotJob, RefundReconcileJob, MandateStuckJob, NpaClassificationJob, ReconciliationJob, AdminAlertJob, AuditLogArchiveJob, DashboardSnapshotJob |
| `Services/` | RazorpayService, MockRazorpayService, ReconciliationEngine, DashboardAggregationService, LoggingNotificationSender, StateSnapshotService, DisputesReconciliation |
| `HealthChecks/` | DatabaseHealthCheck, RazorpayHealthCheck, AiModelHealthCheck, AiReadinessHealthCheck, NotificationQueueHealthCheck, StalePaymentHealthCheck |
| `Telemetry/` | PaymentMetrics, AnalyticsMetrics, NotificationMetrics, AiMetrics (OpenTelemetry counters/histograms) |
| `Options/` | JwtOptions, RazorpayOptions, AiOptions, BureauOptions, PasswordPolicyOptions, RegistrationOptions, BackgroundJobOptions |
| `Storage/` | LocalFileDocumentStorageService |
| `Parsers/` | CsvTransactionParser, TransactionParserResolver |
| `Logging/` | CorrelationIdProvider |
| `Time/` | SystemTimeProvider |
| `DependencyInjection.cs` | Main DI registration — phases 1–5 wired here |
| `DependencyInjection.Razorpay.cs` | Razorpay platform registration |
| `DependencyInjection.Phase5.cs` | Admin phase services registration |

**Execution role:** Wired at startup via `AddInfrastructure()`. All 14+ background jobs run as hosted services. SQL Server accessed via EF Core with retry policy (5 retries, 30s back-off).

---

### `VelocityCredit.Api`
**Purpose:** Customer-facing REST API. All routes prefixed `api/v{version}/`. Versioned via URL segments.

| Sub-folder / File | Contents |
|---|---|
| `Controllers/` | AuthenticationController, BorrowerController, BureauController, LoanApplicationsController, LoanProductsController, LoansController, DocumentsController, PaymentsController, ProductsController, AiController, AiStatusController, AnalyticsController, ChatbotController, NotificationsController |
| `Authorization/` | PolicyNames (constants), VelocityCreditPolicies (AddAuthorization extension), custom IAuthorizationHandlers |
| `Middleware/` | GlobalExceptionHandlerMiddleware |
| `Health/` | DatabaseHealthCheck |
| `Program.cs` | App bootstrap — DI registration, middleware pipeline, Scalar UI, health endpoints, rate limiter |

**Dependencies:** VelocityCredit.Application, VelocityCredit.Infrastructure, VelocityCredit.Contracts  
**Exposed ports:** HTTPS 7123, HTTP 5268 (local dev)

---

### `VelocityCredit.AdminApi`
**Purpose:** Back-office REST API for admin/ops users. Separate host with separate JWT policies.

| Controller | Responsibility |
|---|---|
| `UsersController` | List, view, deactivate users |
| `RolesController` | Create/edit roles |
| `RolePermissionsController` | Assign permissions to roles |
| `UserRolesController` | Assign roles to users |
| `UserPermissionsController` | Grant direct permissions to users |
| `PermissionsController` | List all available permissions |
| `AdminBorrowersController` | View, KYC approve/reject, bureau re-check |
| `AdminApplicationsController` | Approve/reject loan applications, override underwriting |
| `AdminLoansController` | Disburse, write-off, NPA classification |
| `AdminPaymentsController` | View payments, force reconcile |
| `AdminDisbursementsController` | Initiate/track disbursement transfers |
| `AdminDisputesController` | View and manage payment disputes |
| `AdminReconciliationController` | Trigger reconciliation, view reports |
| `AdminFundingController` | Merchant funding ledger |
| `AdminWebhooksController` | Replay/view webhook events |
| `AdminDashboardController` | Aggregate dashboard metrics |
| `AdminAnalyticsController` | System-wide analytics |
| `AdminAiController` | AI model management, credit override |
| `AdminAuditLogController` | Search and export audit logs |
| `AdminNotificationsController` | Notification templates, broadcast |
| `AdminRazorpayController` | Razorpay config health |
| `InitializationController` | Seed roles/permissions on first run |

**Dependencies:** Same as VelocityCredit.Api  
**Exposed ports:** HTTPS 7124 (local dev)

---

### `VelocityCredit.Web` (Customer Blazor WebAssembly)
**Purpose:** Customer-facing SPA. Blazor WebAssembly hosted by ASP.NET Core. Communicates exclusively with `VelocityCredit.Api`.

| Pages | Routes |
|---|---|
| Login, Register, ForgotPassword, ResetPassword, EmailVerification | Auth flows |
| BorrowerOnboarding | `/onboarding/kyc` — 4-step KYC wizard |
| Dashboard | `/dashboard` — loan summary cards |
| LoanProducts | `/products` — browse available loan products |
| EmiCalculator | `/calculator` — interactive EMI calculator |
| LoanApply | `/apply` — submit loan application |
| MyLoans, LoanDetail | `/loans`, `/loans/{id}` |
| RepaymentSchedule | `/loans/{id}/schedule` |
| PayEmi | `/loans/{id}/pay` |
| DisbursementStatus | `/loans/{id}/disbursement` |
| AutoDebitSetup, AutoDebitStatus | `/loans/{id}/auto-debit` |
| PaymentHistory, PaymentReceipt, PaymentSuccess, PaymentFailed | Payment flows |
| CreditAssessment | `/ai/credit-score` — CIBIL + ONNX breakdown |
| LoanRecommendations | `/ai/recommendations` |
| FinancialInsights, ExpenseAnalysis, IncomeAnalysis, SavingsAnalysis | Analytics pages |
| UploadTransactionLog | `/analytics/upload` |
| TransactionViewer, FinancialStatement | Transaction analytics |
| ChatbotPage | `/chatbot` — AI-powered loan chatbot |

**Dependencies:** VelocityCredit.ApiClient (typed HTTP client), VelocityCredit.Ui (shared components), MudBlazor

---

### `VelocityCredit.AdminWeb` (Admin Blazor WebAssembly)
**Purpose:** Admin SPA. Communicates with `VelocityCredit.AdminApi` for admin operations and `VelocityCredit.Api` for shared auth endpoints.

**Dependencies:** VelocityCredit.AdminApiClient, VelocityCredit.AdminUi, MudBlazor

---

### `VelocityCredit.Ui` (Customer Shared Component Library)
**Purpose:** Shared Razor components, layout, theming, and state management for the customer-facing web app.

| Sub-folder | Contents |
|---|---|
| `Components/` | Reusable UI widgets (cards, dialogs, tables, loaders) |
| `Layouts/` | MainLayout, NavMenu |
| `Pages/` | All customer page components (69 Razor files) |
| `Services/` | HTTP service wrappers, state management |
| `State/` | Blazor state containers (AuthState, LoanState) |
| `Theming/` | MudBlazor theme configuration |
| `Configuration/` | API URL binding, auth configuration |

---

### `VelocityCredit.AdminUi` (Admin Shared Component Library)
**Purpose:** Shared Razor components for the admin web portal.

---

### `VelocityCredit.ApiClient`
**Purpose:** Typed HTTP client for `VelocityCredit.Api`. Used by the customer WebAssembly app.

---

### `VelocityCredit.AdminApiClient`
**Purpose:** Typed HTTP client for `VelocityCredit.AdminApi`. Used by the admin WebAssembly app.

---

### `VelocityCredit.Contracts`
**Purpose:** Shared DTOs and request/response models. Referenced by both API hosts and their clients.

---

### `VelocityCredit.SharedKernel`
**Purpose:** Cross-cutting utilities shared by all projects — Result<T>, ApiResponse<T>, pagination helpers, etc.

---

### `VelocityCredit.ServiceDefaults`
**Purpose:** .NET Aspire service defaults extension. Registers OpenTelemetry, health checks, service discovery, and resilience handlers on all services with a single `AddServiceDefaults()` call.

---

### `VelocityCredit.AppHost`
**Purpose:** .NET Aspire orchestration host. Declares all services and their dependencies for local development.

**Resources declared:**
- `sql` — SQL Server container (Docker with persistent volume) **or** local SQL Express
- `api` — VelocityCredit.Api
- `admin-api` — VelocityCredit.AdminApi
- `web` — VelocityCredit.Web (references api)
- `admin-web` — VelocityCredit.AdminWeb (references admin-api + api)

Toggle via: `VELOCITYCREDIT_USE_LOCAL_DB=true` env var

---

## tests/ — Test Projects

| Project | Type | Coverage |
|---|---|---|
| `VelocityCredit.UnitTests` | xUnit + Moq + FluentAssertions | Domain entities, Application handlers, Infrastructure services |
| `VelocityCredit.IntegrationTests` | xUnit + Testcontainers (SQL Server) + Respawn | Full API pipeline, EF migrations, Razorpay flows |
| `VelocityCredit.ApiClient.Tests` | xUnit + MockHttp | Typed API client contracts |
| `VelocityCredit.AdminApiClient.Tests` | xUnit + MockHttp | Admin API client contracts |
| `VelocityCredit.Ui.Tests` | bunit + AutoFixture + Bogus | Blazor component rendering |

---

## docs/ — Documentation

| File | Contents |
|---|---|
| `ARCHITECTURE.md` | High-level architecture diagram |
| `DEVELOPMENT_GUIDE.md` | Dev setup, DB migrations, running locally |
| `API_GUIDE.md` | API usage guide |
| `AUTHENTICATION_GUIDE.md` | JWT auth implementation details |
| `DATABASE_GUIDE.md` | Entity relationships, EF configs |
| `RAZORPAY_FLOW_AND_GAPS.md` | Payment integration details |
| `PROJECT_ROADMAP.md` | Feature phases plan |
| `FRONTEND_SCREENS_MAP.md` | UI screen inventory |
| `SYSTEM_ARCHITECTURE_OVERVIEW.md` | Layered architecture overview |
| `UI_GUIDE.md` | Blazor/MudBlazor UI patterns |
| `PhasePlans/` | Per-phase implementation plans |

---

*Generated by AI documentation tooling — reflects actual implementation.*
