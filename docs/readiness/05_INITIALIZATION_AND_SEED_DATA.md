# 05 — Initialization & Seed Data

> **Status:** 🔴 P0 — The very first step of any manual-test run can fail today because DB migrations are not applied on startup and an admin user may not exist.

---

## 1. Current State

- Migrations live in `src/VelocityCredit.Infrastructure/Migrations/` (including `SeedLoanProducts`) but are **not** applied on app startup — a tester must remember to run `dotnet ef database update` against the Aspire-hosted SQL Server.
- `InitializationController` (Admin API) exists and can be called manually, but nothing invokes it automatically on first run.
- Default loan products are seeded **only** via the migration (`SeedLoanProducts`), so if migrations are skipped the catalogue is empty.
- No deterministic admin user is seeded. Several testing documents assume an admin exists but give no recipe for creating one.
- KYC admin-approval path is implemented in code (`AdminBorrowersController.VerifyKyc/RejectKyc`), but it is not clearly exercised from the admin UI — testers may not know to approve KYC before a borrower can apply for a loan (the `KycVerified` check is enforced in `CreateLoanApplicationCommandHandler`).

---

## 2. What Remains to Implement

### 2.1 Auto-migrate on startup (P0)

In `src/VelocityCredit.Api/Program.cs` and `src/VelocityCredit.AdminApi/Program.cs`, after the host is built:

1. Resolve `ApplicationDbContext` from a scope.
2. Call `await dbContext.Database.MigrateAsync()` when `ASPNETCORE_ENVIRONMENT != "Production"` (or gate on a config flag `Database:AutoMigrate = true`).
3. Log success/failure at `Information` / `Critical` level.

Add a health check for "database migrated" so the Aspire dashboard turns red if migrations fail.

### 2.2 Seed admin + test borrower on first run (P0)

Extend the existing `InitializationController` with a startup-time counterpart:

- Add `IStartupSeeder` (Application abstraction) + `StartupSeeder` (Infrastructure).
- On app start (behind `Seed:RunOnStartup = true`, default `true` in Development, `false` in Production):
  - Create an `admin@velocitycredit.com` / `Admin@12345` user with `Admin` role if not present.
  - Create a `tester@velocitycredit.com` / `Tester@12345` user with a full borrower profile + KYC in `Verified` state.
  - Verify that at least one of each `LoanProduct` type (`Personal`, `Business`, `Education`, `Emergency`) is `IsActive = true`.
- Emit an `Information` log listing the seeded credentials so testers can copy them.

> **Do not** enable seeding in production appsettings; keep the flag `false` there.

### 2.3 KYC admin-approval flow — visible path (P1)

- Confirm `AdminKycQueue.razor` + `AdminKycReview.razor` are registered in the admin navigation menu.
- Ensure `AdminBorrowersController.VerifyKyc` and `RejectKyc` are the endpoints used by those pages (they are, per `PROGRESS.md` Sub-Phase 2E).
- Add a tester-focused walkthrough to [`docs/testing/01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md` Section 8](../testing/01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md):
  - "After submitting KYC as the borrower, log in as admin → KYC Queue → Verify."
  - Show the exact URL and button clicks.

### 2.4 First-run smoke check endpoint (P2)

Add `GET /health/readiness` that returns JSON describing:

- Whether migrations are applied.
- Number of `LoanProduct` rows.
- Whether the default admin user exists.
- Whether `AI:OpenAI:ApiKey` is configured.
- Whether `Razorpay:KeyId` is configured.

This gives a tester one call that answers "is my environment ready?".

---

## 3. Workaround for manual testing **today**

Until 2.1–2.4 land, follow this exact sequence after starting Aspire:

```bash
# 1. Apply migrations manually
dotnet ef database update \
  --project src/VelocityCredit.Infrastructure \
  --startup-project src/VelocityCredit.Api

# 2. Bootstrap the super admin user (one-off; can only be called when no users exist)
#    Endpoint: POST /api/v1/admin/initialization/initialize on the AdminApi.
#    Request body matches InitializeSystemRequest (userName, email, password).
curl -X POST "http://localhost:<admin-api-port>/api/v1/admin/initialization/initialize" \
  -H "Content-Type: application/json" \
  -d '{
        "userName": "superadmin",
        "email": "admin@velocitycredit.com",
        "password": "Admin@12345!"
      }'

# 3. (Optional) Confirm loan products
curl http://localhost:<api-port>/api/v1/loan-products?pageSize=100
```

> Step 2 creates the 5 system roles (Guest, User, Manager, Administrator, SuperAdmin) and a SuperAdmin user. It rejects subsequent calls — re-running it after users exist returns a 400. Find the actual `<admin-api-port>` and `<api-port>` in the Aspire dashboard.

Document these exact commands verbatim in testing doc 1 §2.

---

## 4. Exit criteria (sign-off for this document)

- [ ] Auto-migration on startup in place for Development + gated by a config flag.
- [ ] `StartupSeeder` creates deterministic admin + test borrower + verifies default loan products.
- [ ] KYC admin-approval step is called out explicitly in testing doc 1.
- [ ] `docs/testing/05_GAP_ANALYSIS_AND_MISSING_FEATURES.md` updated to remove the "Initialization Is Not Automatic" gap once it lands.

---

**Previous:** [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md) · **Next:** [06 — AI Configuration Readiness](06_AI_AND_CONFIGURATION.md)
