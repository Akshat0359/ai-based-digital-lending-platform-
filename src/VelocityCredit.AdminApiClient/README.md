# VelocityCredit.AdminApiClient

A .NET 10 typed HTTP client library for the VelocityCredit Admin API. Built on `HttpClientFactory` with Polly resilience policies and structured logging.

## Architecture

`VelocityCredit.AdminApiClient` is a **thin companion** to `VelocityCredit.ApiClient`. It adds admin-specific typed HTTP clients that target the Admin API host, and **reuses** the entire authentication stack from `VelocityCredit.ApiClient`:

- `ITokenStorage` (browser `localStorage` or in-memory)
- `ITokenManager`
- `AuthenticationMessageHandler` (attaches `Bearer` header)
- `AuthenticationStateProvider` (Blazor auth state)
- `IAuthenticationService` (login/logout/register)

This means a single login flow populates the token for both API clients, and there is exactly one registration of each DI service.

> **Prerequisite:** Consumers MUST call `AddApiClientForWasm` / `AddApiClientForServer` **before** calling the corresponding Admin extension. The Admin extension only registers the admin HTTP clients; all auth services come from `VelocityCredit.ApiClient`.

## Configuration

Add the following to `appsettings.json`:

```json
{
  "ApiClient": {
    "BaseUrl": "",
    "TimeoutSeconds": 30
  },
  "AdminApiClient": {
    "BaseUrl": "",
    "TimeoutSeconds": 30,
    "RetryCount": 3,
    "ApiVersion": "v1",
    "EnableRetryPolicy": true,
    "EnableCircuitBreaker": true
  },
  "Authentication": {
    "AutoAttachToken": true,
    "UseBrowserStorage": true
  }
}
```

> **Note:** When running under Aspire, leave `BaseUrl` empty for both clients. `ApiClientOptionsPostConfigure` and `AdminApiClientOptionsPostConfigure` in AdminWeb resolve URLs from Aspire service discovery keys. Fallbacks match each API's `launchSettings.json` (`https://localhost:7123` for the main API, `https://localhost:7290` for the Admin API).

## Registration

### Blazor WebAssembly

```csharp
// Required: register auth + main API clients first
builder.Services.AddApiClientForWasm(builder.Configuration);

// Then: register the admin typed HTTP clients (reuses auth from above)
builder.Services.AddAdminApiClientForWasm(builder.Configuration);
```

### Blazor Server

```csharp
builder.Services.AddApiClientForServer(builder.Configuration);
builder.Services.AddAdminApiClientForServer(builder.Configuration);
```

### HttpClient Name Collisions

Four interface names overlap between `VelocityCredit.ApiClient` and `VelocityCredit.AdminApiClient` (`IAdminApplicationsApiClient`, `IAdminDashboardApiClient`, `IAdminReconciliationApiClient`, `IAdminAuditLogApiClient`). The default `AddHttpClient<T>()` derives the client factory name from the short type name, which would collide when both libraries are registered together. AdminApiClient registers its HttpClients using the fully qualified type name (e.g. `VelocityCredit.AdminApiClient.Services.IAdminApplicationsApiClient`) to guarantee uniqueness. This is handled automatically by the DI extension.

## Available Clients

| Client | Endpoint Prefix |
|--------|----------------|
| `IAdminUsersApiClient` | `/api/v1/admin/users` |
| `IAdminRolesApiClient` | `/api/v1/admin/roles` |
| `IAdminUserRolesApiClient` | `/api/v1/admin/user-roles` |
| `IAdminPermissionsApiClient` | `/api/v1/admin/permissions` |
| `IAdminRolePermissionsApiClient` | `/api/v1/admin/role-permissions` |
| `IAdminUserPermissionsApiClient` | `/api/v1/admin/user-permissions` |
| `IAdminBorrowersApiClient` | `/api/v1/admin/borrowers` |
| `IAdminLoansApiClient` | `/api/v1/admin/loans` |
| `IAdminApplicationsApiClient` | `/api/v1/admin/applications` |
| `IAdminDisbursementsApiClient` | `/api/v1/admin/disbursements` |
| `IAdminPaymentsApiClient` | `/api/v1/admin/payments` |
| `IAdminNotificationsApiClient` | `/api/v1/admin/notifications` |
| `IAdminDashboardApiClient` | `/api/v1/admin/dashboard` |
| `IAdminReconciliationApiClient` | `/api/v1/admin/reconciliation` |
| `IAdminAuditLogApiClient` | `/api/v1/admin/audit-log` |
| `IAdminAiApiClient` | `/api/v1/admin/ai` |
| `IAdminAnalyticsApiClient` | `/api/v1/admin/analytics` |
| `IAdminInitializationApiClient` | `/api/v1/admin/initialization` |

### `IAdminBorrowersApiClient` operations

| Method | Purpose |
|--------|---------|
| `GetBorrowersAsync(kycStatus?, search?, pageNumber, pageSize, ct)` | Paged borrower queue — filter by `KycStatus`, free-text search across name / email / phone / PAN. |
| `GetBorrowerAsync(id, ct)` | Full borrower profile by ID. |
| `VerifyKycAsync(id, ct)` | Verify KYC (Submitted → Verified). |
| `RejectKycAsync(id, request, ct)` | Reject KYC with a reason (Submitted → Rejected). |

### `IAdminAnalyticsApiClient` operations

| Method | Purpose |
|--------|---------|
| `GetBorrowerFinancialStatementsAsync(borrowerId, pageNumber, pageSize, ct)` | Paged list of a borrower's uploaded bank-statement logs. Only logs with `ParseStatus = Parsed` or `PartiallyParsed` have an associated statement. |
| `GetFinancialStatementAsync(logId, ct)` | Full `FinancialStatementDto` for a transaction log. |

> 💡 All client methods accept a `CancellationToken` — pass one down from
> the caller (e.g. Blazor component lifetimes or per-request CTS) when you
> need to cancel superseded requests.

## Tests

```bash
dotnet test tests/VelocityCredit.AdminApiClient.Tests
```
