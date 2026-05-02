# Velocity Credit Admin API



Administrative API for managing users, roles, and system configuration in the Velocity Credit application.

## Overview

The Admin API provides secure endpoints for system administration tasks:

- **🚀 System Initialization** - Bootstrap system with roles and super admin
- **👥 User Management** - Create, read, update, and delete users
- **🎭 Role Management** - Manage system roles and permissions
- **🔗 Role Assignment** - Assign and remove roles from users with security restrictions
- **🔐 JWT Authentication** - Secure token-based authentication
- **🛡️ Security Controls** - Privilege escalation protection and role hierarchy enforcement

## Getting Started

### Prerequisites

- .NET 10 SDK
- SQL Server (local or Docker)
- Completed database migrations
- JWT secret configured (shared with VelocityCredit.Api)

### Quick Start

1. **Run Database Migrations**

   ```bash
   cd src/VelocityCredit.Infrastructure
   dotnet ef database update --startup-project ../VelocityCredit.AdminApi
   ```

2. **Verify JWT Configuration**

   Check `appsettings.Development.json` (already configured):
   ```json
   {
     "Jwt": {
       "Secret": "VelocityCreditDevelopmentSecretKeyForJwtTokensThisIsAtLeast32CharactersLong!",
       "Issuer": "https://localhost:7001",
       "Audience": "https://localhost:7001",
       "AccessTokenExpirationMinutes": 15,
       "RefreshTokenExpirationDays": 7
     }
   }
   ```

3. **Start the Admin API**

   ```bash
   cd src/VelocityCredit.AdminApi
   dotnet run
   ```

4. **Initialize the System**

   Use Scalar UI at `https://localhost:7290/scalar/v1` or HTTP request:

   ```bash
   POST /api/v1/admin/initialization/initialize
   Content-Type: application/json

   {
     "userName": "superadmin",
     "email": "admin@yourcompany.com",
     "password": "YourSecurePassword123!"
   }
   ```

   **What gets created:**
   - ✅ 5 System Roles (Guest, User, Manager, Administrator, SuperAdmin)
   - ✅ Super admin user with provided credentials
   - ✅ SuperAdmin role assigned to the user

5. **Get JWT Token**

   Login via VelocityCredit.Api to get access token:

   ```bash
   POST https://localhost:7123/api/v1/authentication/login
   Content-Type: application/json

   {
     "email": "admin@yourcompany.com",
     "password": "YourSecurePassword123!"
   }
   ```

   Use the returned `accessToken` for all Admin API requests.

## API Endpoints

All endpoints (except initialization) require JWT authentication.

### Initialization

| Method | Endpoint | Auth Required | Description |
|--------|----------|---------------|-------------|
| POST | `/api/v1/admin/initialization/initialize` | ❌ No | Initialize system (one-time only) |

### User Management

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| GET | `/api/v1/admin/users` | Admin+ | List all users (paginated) |
| POST | `/api/v1/admin/users` | Admin+ | Create new user |
| DELETE | `/api/v1/admin/users/{id}` | SuperAdmin+ | Delete user |

### Role Management

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| GET | `/api/v1/admin/roles` | Admin+ | List all roles |
| POST | `/api/v1/admin/roles` | Admin+ | Create custom role |

### User-Role Assignment

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| POST | `/api/v1/admin/userroles/assign` | Admin+ | Assign role to user |
| DELETE | `/api/v1/admin/userroles/{userId}/roles/{roleId}` | Admin+ | Remove role from user |

### Health Monitoring

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/health` | Full health status |
| GET | `/health/ready` | Readiness probe |
| GET | `/health/live` | Liveness probe |

## Authentication

Include JWT token in all requests (except initialization):

```bash
Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...
```

## Role Hierarchy & Security

### Role Levels

| Role | Level | Permissions |
|------|-------|-------------|
| **SuperAdmin** | 5 | Full system access, can assign any role |
| **Administrator** | 4 | Can manage users, assign User/Manager/Guest roles only |
| **Manager** | 3 | Read-only access to users and roles |
| **User** | 2 | Standard application access |
| **Guest** | 1 | Read-only access |

### Security Restrictions

1. **Privilege Escalation Protection**
   - SuperAdmin role can only be assigned by another SuperAdmin
   - Administrator role can only be assigned by SuperAdmin
   - Cannot elevate your own privileges

2. **Self-Modification Protection**
   - Cannot delete yourself
   - Cannot remove your own privileged roles (SuperAdmin/Administrator)

3. **Last SuperAdmin Protection**
   - Cannot delete the last SuperAdmin in the system
   - Ensures system always has at least one administrator

## Common Workflows

### Creating Additional Administrators

```bash
# 1. Login as SuperAdmin (get token from VelocityCredit.Api)
POST https://localhost:7123/api/v1/authentication/login

# 2. Create user
POST /api/v1/admin/users
Authorization: Bearer <token>

{
  "userName": "newadmin",
  "email": "newadmin@company.com",
  "password": "SecurePassword123!",
  "emailConfirmed": true
}

# 3. Get Administrator role ID
GET /api/v1/admin/roles
Authorization: Bearer <token>

# 4. Assign Administrator role
POST /api/v1/admin/userroles/assign
Authorization: Bearer <token>

{
  "userId": "<user-id-from-step-2>",
  "roleId": "<admin-role-id-from-step-3>"
}
```

### Creating Standard Users

Same workflow as above, but assign "User" role instead of "Administrator".

## Architecture

Follows Clean Architecture with CQRS pattern:

```
VelocityCredit.AdminApi (Presentation)
    ↓ Controllers
VelocityCredit.Application (Business Logic)
    ↓ CQRS Commands/Queries
VelocityCredit.Infrastructure (Data Access)
    ↓ Repositories, DbContext
VelocityCredit.Domain (Core Entities)
```

### Project Structure

```
VelocityCredit.AdminApi/
├── Controllers/
│   ├── InitializationController.cs    # System setup
│   ├── UsersController.cs       # User CRUD
│   ├── RolesController.cs     # Role management
│   └── UserRolesController.cs  # Role assignment
├── Authorization/
│   ├── AdminAuthorizationHandlerExtensions.cs
│   ├── AdminAuthorizationPolicyExtensions.cs
│   ├── AdminPolicyNames.cs
│   ├── Requirements/
│   │   └── AdminRoleRequirement.cs
│   └── Handlers/
│       └── AdminRoleRequirementHandler.cs
├── Middleware/
│   └── GlobalExceptionHandlerMiddleware.cs
├── Program.cs
├── appsettings.json
├── VelocityCredit.AdminApi.http         # HTTP request examples
└── README.md    # This file
```

## Testing the API

### Using Scalar UI

1. Navigate to `https://localhost:7290/scalar/v1`
2. Click "Authorize" and paste JWT token
3. Test endpoints interactively

### Using HTTP Files

The repository includes `VelocityCredit.AdminApi.http` with example requests:

```bash
# Open in Visual Studio
# File location: src/VelocityCredit.AdminApi/VelocityCredit.AdminApi.http
# Execute requests using "Send Request"
```

## Configuration

### JWT Settings

Located in `appsettings.json` (shared with VelocityCredit.Api):

```json
{
  "Jwt": {
    "Secret": "your-secret-key-at-least-32-characters",
    "Issuer": "https://localhost:7001",
    "Audience": "https://localhost:7001"
  }
}
```

**Production:** Use Azure Key Vault or environment variables:
```bash
export Jwt__Secret="production-secret-here"
export ConnectionStrings__velocitycreditdb="production-connection-string"
```

## Security Best Practices

### 1. Protect Super Admin Credentials
- Never commit credentials to source control
- Store in password manager
- Use strong passwords (minimum 12 characters)
- Rotate passwords regularly

### 2. Limit SuperAdmin Accounts
- Only create when absolutely necessary
- Most admin tasks can be done with Administrator role
- Consider temporary elevated access patterns

### 3. Production Deployment
- Use HTTPS only
- Store secrets in Azure Key Vault
- Implement IP whitelisting
- Enable audit logging
- Monitor failed authorization attempts

### 4. Disable Initialization in Production

After setup, secure or disable the initialization endpoint:

```csharp
// In Program.cs
if (app.Environment.IsProduction())
{
    // Don't map initialization controller
}
```

### 5. Rate Limiting (Phase 04 §27.6)

A global per-admin token bucket protects every AdminApi endpoint. The
limiter is intentionally placed **before** `UseAuthorization` so anonymous
or token-less requests are also throttled — otherwise the limiter would
only see traffic that already passed authentication, defeating the
abuse-bounding intent. Configure via `RateLimiting:Admin` in
`appsettings.json`. Webhook intake is not rate-limited (Razorpay manages
delivery cadence).

## Troubleshooting

### "System is already initialized"

**Cause:** Initialization endpoint already called (users exist in database).

**Solution:** Use super admin credentials to login. Initialization is one-time only.

### "JWT Secret is not configured"

**Cause:** Missing JWT secret in configuration.

**Solution:** Verify `appsettings.Development.json` has JWT secret configured (should be preset).

### "401 Unauthorized"

**Solutions:**
1. Include JWT token in Authorization header
2. Verify token hasn't expired (15 minutes default)
3. Get new token via VelocityCredit.Api login endpoint

### "403 Forbidden"

**Cause:** User lacks required role (SuperAdmin or Administrator).

**Solution:** Verify role assignment via `/api/v1/admin/userroles/{userId}`.

## API Response Format

Standard response wrapper:

```json
{
  "success": true,
  "message": "Operation completed successfully",
  "data": {
    // Response data
  }
}
```

**Pagination Response:**
```json
{
  "success": true,
  "data": {
    "items": [...],
    "pageNumber": 1,
    "pageSize": 10,
    "totalCount": 50,
    "totalPages": 5
  }
}
```

## Related Projects

- **VelocityCredit.Api** - Main API with authentication endpoints
- **VelocityCredit.Application** - Business logic and CQRS handlers
- **VelocityCredit.Infrastructure** - Data access and repository implementations
- **VelocityCredit.Domain** - Core entities (User, Role, UserRole)
- **VelocityCredit.Contracts** - DTOs and request/response models

## Additional Resources

- **Scalar UI**: `https://localhost:7290/scalar/v1` (when running)
- **OpenAPI Spec**: `https://localhost:7290/openapi/v1.json`
- **HTTP Examples**: `VelocityCredit.AdminApi.http` (30+ requests)
- **GitHub**: [https://github.com/chethandvg/velocity_credit](https://github.com/chethandvg/velocity_credit)
---

**Version**: 1.2  
**Last Updated**: 2025-01-23  
**Target Framework**: .NET 10.0  
**License**: MIT

---

## 🏦 Lending Admin API (Sub-Phase 2D)

The Lending module adds three new admin controller groups for KYC review, application processing, and loan disbursement. All endpoints require at minimum **Administrator** or **Manager** role.

### Authorization Model

Lending admin policies use `AdminRoleRequirement` — each policy names the minimum roles allowed. The table below shows the role gates:

| Policy | Minimum Roles | Purpose |
|--------|---------------|---------|
| `Admin.Lending.ViewBorrowers` | SuperAdmin, Administrator, Manager | View borrower profiles |
| `Admin.Lending.ReviewKyc` | SuperAdmin, Administrator, Manager | Verify / reject KYC |
| `Admin.Lending.ViewApplicationQueue` | SuperAdmin, Administrator, Manager | Browse application queue |
| `Admin.Lending.ReviewApplications` | SuperAdmin, Administrator, Manager | Pick up + approve/reject |
| `Admin.Lending.DisburseLoan` | SuperAdmin, **Administrator** only | Mark loan as disbursed |
| `Admin.Lending.ReviewDocuments` | SuperAdmin, Administrator, Manager | Verify / reject documents |

> 💡 **DisburseLoan is intentionally restricted to Administrator+** — disbursing money is a high-stakes operation that Managers cannot perform.

### Borrower KYC Review — `/api/v1/admin/borrowers`

| Method | Endpoint | Required Policy | Description |
|--------|----------|-----------------|-------------|
| `GET` | `/api/v1/admin/borrowers` | `Lending.ViewBorrowers` | Paged borrower queue (filter by `kycStatus`, free-text `search` across name / email / phone / PAN) |
| `GET` | `/api/v1/admin/borrowers/{id}` | `Lending.ViewBorrowers` | Full borrower profile (KYC status + metadata) |
| `POST` | `/api/v1/admin/borrowers/{id}/kyc/verify` | `Lending.ReviewKyc` | Verify KYC (Submitted → Verified) |
| `POST` | `/api/v1/admin/borrowers/{id}/kyc/reject` | `Lending.ReviewKyc` | Reject KYC with reason (Submitted → Rejected) |

> ⚠️ Authorization policies are declared **per-action** on this controller; the
> class-level `[Authorize]` only requires authentication. A class-level policy
> here would stack additively with method-level policies and force callers to
> satisfy both, which is why read vs. mutate policies are pinned on each
> action individually.

Queue-response ordering: rows in `KycStatus.Submitted` surface first (pending
review bubbles up), then `KycSubmittedAt DESC`, with `CreatedAtUtc DESC` as the
final tiebreaker for profiles that have never been submitted.

```json
// POST /api/v1/admin/borrowers/{id}/kyc/reject
{
  "rejectionReason": "PAN card image is blurry. Please re-upload a clear copy."
}
```

**KYC state transitions:**
```
Pending ──submit──► Submitted ──verify──► Verified
                        │
                     ──reject──► Rejected ──re-submit──► Submitted
```

### Application Review Queue — `/api/v1/admin/applications`

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| `GET` | `/api/v1/admin/applications` | Admin+ | Application queue (rich filters + sort) |
| `GET` | `/api/v1/admin/applications/{id}` | Admin+ | Full detail with borrower profile |
| `POST` | `/api/v1/admin/applications/{id}/pick-up` | Admin+ | Assign to self (Submitted → UnderReview) |
| `POST` | `/api/v1/admin/applications/{id}/review` | Admin+ | Approve or reject |

**Queue filter parameters** (all optional):

| Param | Type | Default | Description |
|-------|------|---------|-------------|
| `status` | enum | — | Filter by `ApplicationStatus` |
| `dateFrom` | DateTime | — | Created after this date |
| `dateTo` | DateTime | — | Created before this date |
| `minAmount` | decimal | — | Minimum requested amount |
| `maxAmount` | decimal | — | Maximum requested amount |
| `sortBy` | string | `CreatedAt` | Sort field |
| `ascending` | bool | `false` | Sort direction |
| `pageNumber` | int | `1` | Page number |
| `pageSize` | int | `20` | Page size (max 100) |

**Review request:**
```json
// POST /api/v1/admin/applications/{id}/review
{
  "approve": true,
  "notes": "Strong income profile, low DTI.",
  "approvedAmount": 450000,
  "approvedTenureMonths": 24,
  "approvalConditions": "Submit salary slips for last 3 months."
}

// Rejection:
{
  "approve": false,
  "rejectionReason": "DTI ratio exceeds 50% threshold."
}
```

**Admin detail** (`AdminApplicationDetailDto`) extends the borrower-facing DTO with:
- Full `BorrowerProfileDto` (including unmasked PAN)
- `DtiRatio` — computed debt-to-income ratio
- `ProposedEmi` — EMI at requested amount/tenure

### Loan Management — `/api/v1/admin/loans`

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| `POST` | `/api/v1/admin/loans/{id}/disburse` | **Administrator+** | Mark loan as disbursed (Sanctioned → Active) |
| `POST` | `/api/v1/admin/loans/{id}/documents/{did}/verify` | Admin+ | Verify document |
| `POST` | `/api/v1/admin/loans/{id}/documents/{did}/reject` | Admin+ | Reject document with reason |

```json
// POST /api/v1/admin/loans/{id}/disburse
{
  "disbursementTransactionId": "TXN20260412001",
  "disbursedAt": "2026-04-12T10:30:00Z"
}
// disbursedAt is optional — defaults to UtcNow
```

**Disbursement triggers:**
1. Loan status: `Sanctioned → Active`
2. EMI schedule generated (all installments with due dates)
3. First EMI due date = `DisbursedAt + 30 days`

```json
// POST /api/v1/admin/loans/{id}/documents/{did}/reject
{
  "rejectionReason": "Document appears to be expired. Please upload a valid copy."
}
```

### New Files Added (Sub-Phase 2D)

```
VelocityCredit.AdminApi/
├── Authorization/
│   ├── AdminPolicyNames.cs                     ← Added: Lending nested class (6 policies)
│   └── AdminAuthorizationPolicyExtensions.cs   ← Added: ConfigureLendingPolicies()
└── Controllers/
    ├── AdminBorrowersController.cs             ← NEW: KYC verify + reject
    ├── AdminApplicationsController.cs          ← NEW: Queue, detail, pick-up, review
    └── AdminLoansController.cs                 ← NEW: Disburse + document verify/reject
```

### Known Gotchas

| # | Gotcha | Detail |
|---|--------|--------|
| 1 | `AdminPolicyNames` already had a `Permissions` class — do not add another | Adding a second `Permissions` class causes CS0102 duplicate member error |
| 2 | `AdminAuthorizationPolicyExtensions.cs` closing braces are fragile | Always read the full file before editing; `edit_file` on CRLF files eats braces |
| 3 | `DisburseLoan` policy excludes `Manager` role | Intentional — disbursing funds is Administrator-only |
| 4 | Admin document-download endpoints scope documents to their route context | `/admin/borrowers/{id}/...` enforces `OwnerType=Borrower ∧ OwnerId=id`; `/admin/applications/{id}/...` and `/admin/loans/{id}/...` enforce the application-id match. Mismatches return 404 (not 403) to avoid leaking document IDs across review contexts. |
| 5 | Admin document-download endpoints do **not** set `FileDownloadName` | MVC's file-result executor uses it to emit `Content-Disposition: attachment`, which would override the manually set `inline` disposition used for previewable types (images/PDF). |
| 6 | `DocumentStorage:BasePath` **must** match the public API's value and be absolute | Both APIs read from the same folder; a relative path would resolve differently per process once they run on separate hosts. |

## 🤖 AI Administration (Phase 4)

Admin endpoints for AI model management, credit score overrides, and anomaly detection.

### AI Admin Endpoints — `/api/v1/admin/ai`

| Method | Endpoint | Policy | Description |
|--------|----------|--------|-------------|
| `GET` | `/api/v1/admin/ai/dashboard` | ViewDashboard | AI model performance dashboard |
| `GET` | `/api/v1/admin/ai/credit-scores` | ViewCreditScores | List all credit assessments (paginated) |
| `GET` | `/api/v1/admin/ai/credit-scores/{id}` | ViewCreditScores | Get a specific credit assessment |
| `PUT` | `/api/v1/admin/ai/credit-scores/{id}/override` | OverrideCreditScore | Record an admin override with reason (Admin only) |
| `POST` | `/api/v1/admin/ai/anomalies/run` | ManageAnomalies | Trigger anomaly detection for a borrower |

### AI Admin Policies

| Policy | Roles |
|--------|-------|
| `Admin.AI.ViewDashboard` | SuperAdmin, Administrator, Manager |
| `Admin.AI.ViewCreditScores` | SuperAdmin, Administrator, Manager |
| `Admin.AI.OverrideCreditScore` | SuperAdmin, Administrator |
| `Admin.AI.ManageAnomalies` | SuperAdmin, Administrator, Manager |
| `Admin.AI.ViewHealthAssessments` | SuperAdmin, Administrator, Manager |
| `Admin.AI.ViewChatbotUsage` | SuperAdmin, Administrator, Manager |

## 📋 Phase 5: Admin Pipeline & Background Jobs

### Phase 5 Authorization Policies

Phase 5 adds three new policy groups configured via `AdminAuthorizationPolicyExtensions.Phase5.cs`:

| Policy | Minimum Roles | Purpose |
|--------|---------------|---------|
| `Admin.Dashboard.View` | SuperAdmin, Administrator, Manager | View dashboard KPIs and charts |
| `Admin.Dashboard.Refresh` | SuperAdmin, Administrator | Force dashboard snapshot refresh |
| `Admin.Reconciliation.View` | SuperAdmin, Administrator, Manager | View reconciliation reports |
| `Admin.Reconciliation.Run` | SuperAdmin, Administrator | Execute new reconciliation |
| `Admin.Reconciliation.Resolve` | SuperAdmin, Administrator | Resolve reconciliation items |
| `Admin.Reconciliation.Manage` | SuperAdmin, Administrator | Full reconciliation management |
| `Admin.AuditLog.View` | SuperAdmin, Administrator, Manager | View audit log entries |
| `Admin.AuditLog.Export` | SuperAdmin | Export audit log (restricted to SuperAdmin) |

### AdminAuditBehaviour Integration

The AdminApi MediatR pipeline includes `AdminAuditBehaviour<,>`:

```csharp
cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
cfg.AddOpenBehavior(typeof(IdempotencyBehavior<,>));
cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
cfg.AddOpenBehavior(typeof(AdminAuditBehaviour<,>));  // ← Phase 5
cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
```

Commands implementing `IAuditableAdminCommand` are automatically audit-logged with before/after state snapshots, correlation IDs, timing, and IP address.

### Phase 5 Background Jobs

The following background jobs are registered via `AddPhase5AdminServices()` when `enableBackgroundJobs = true`:

| Job | Schedule | Purpose |
|-----|----------|---------|
| `DashboardSnapshotJob` | Daily 1:00 AM IST | Pre-computes dashboard metrics snapshot |
| `ReconciliationJob` | Daily 2:00 AM IST | Reconciles yesterday's payments with Razorpay |
| `NpaClassificationJob` | Daily 3:00 AM IST | Classifies 90+ DPD loans as NPA |
| `AdminAlertJob` | Every 15 minutes | Checks alert conditions (high-risk apps, recon mismatches, disbursement failures) |
| `AuditLogArchiveJob` | Monthly 1st at 5:00 AM IST | Archives audit logs older than 12 months |

### Phase 5 New Controllers

#### Admin Dashboard — `/api/v1/admin/dashboard`

| Method | Endpoint | Policy | Description |
|--------|----------|--------|-------------|
| `GET` | `/stats` | Dashboard.View | KPI statistics snapshot |
| `GET` | `/charts/{metric}` | Dashboard.View | Chart data for a specific metric |
| `POST` | `/refresh` | Dashboard.Refresh | Force dashboard snapshot refresh |

**Chart metrics:** `ApplicationFunnel`, `MonthlyDisbursement`, `PortfolioQuality`, `CollectionEfficiency`, `RevenueBreakdown`, `NpaTrend`

#### Reconciliation — `/api/v1/admin/reconciliation`

| Method | Endpoint | Policy | Description |
|--------|----------|--------|-------------|
| `GET` | `/reports` | Reconciliation.View | List reconciliation reports (paginated) |
| `GET` | `/reports/{id}` | Reconciliation.View | Report detail with items |
| `POST` | `/reports/run` | Reconciliation.Run | Run a new reconciliation for a date range |
| `PUT` | `/items/{id}/resolve` | Reconciliation.Resolve | Resolve a reconciliation item |
| `GET` | `/reports/{id}/export` | Reconciliation.View | Export report as CSV |
| `POST` | `/reports/upload-settlement` | Reconciliation.Run | Upload Razorpay settlement CSV |

#### Audit Log — `/api/v1/admin/audit-log`

| Method | Endpoint | Policy | Description |
|--------|----------|--------|-------------|
| `GET` | `/` | AuditLog.View | Paginated audit log with filters |
| `GET` | `/export` | AuditLog.Export | Export audit log as CSV (SuperAdmin only) |

#### Enhanced Application Review — `/api/v1/admin/applications` (new endpoints)

| Method | Endpoint | Policy | Description |
|--------|----------|--------|-------------|
| `GET` | `/{id}/full` | ViewApplicationQueue | Complete application review data |
| `POST` | `/batch-review` | ReviewApplications | Batch approve/reject (max 50) |
| `POST` | `/{id}/assign` | AssignApplications | Assign to reviewer |
| `POST` | `/{id}/request-info` | ReviewApplications | Request more documents |

### Phase 5 Error Codes

| Code | HTTP | Description |
|------|------|-------------|
| `RECON_PERIOD_TOO_LONG` | 422 | Reconciliation period exceeds 90 days |
| `RECON_IN_PROGRESS` | 409 | Reconciliation already running |
| `BATCH_TOO_LARGE` | 422 | Batch size exceeds 50 items |
| `INVALID_RETRY_STATE` | 422 | Entity not in failed state |
| `MAX_RETRIES_EXCEEDED` | 422 | Maximum retry attempts exceeded |
| `CHART_RANGE_TOO_LONG` | 422 | Chart date range exceeds 2 years |
| `DATE_RANGE_REQUIRED` | 422 | Date range required for export |
| `REFRESH_THROTTLED` | 429 | Dashboard refreshed recently |
| `ALREADY_ASSIGNED` | 409 | Application already assigned |

### Behaviour Notes (review-feedback hardening)

- `POST /batch-review` reports real per-item outcomes: `Succeeded`/`Failed`/`Results[].Success` reflect what the command actually applied. Use the `ErrorMessage` on each item to show the caller why a specific application was skipped (not found, wrong status, missing rejection reason, etc.).
- `POST /batch-review` with `Decision = ApproveWithConditions` requires a non-empty `Conditions` list — otherwise returns **422 Unprocessable Entity**. Conditions are joined with `"; "` and stored on the domain entity.
- `POST /reports/run` returns **200 OK** with `Status = Completed` because the reconciliation command is executed synchronously (no 202 Accepted polling needed).
- `PUT /items/{id}/resolve` returns the authoritative persisted `MatchStatus` / `Resolution` / `ResolvedBy` / `ResolvedAt` / `Notes` from the handler — never values recomputed from the request.
- `POST /{id}/request-info` sets `NotificationSent = false` when no `ApplicationUser` id can be resolved for the borrower (previously it silently targeted the borrower entity id, which is not a user id).
