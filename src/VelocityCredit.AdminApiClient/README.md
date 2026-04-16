# VelocityCredit.AdminApiClient

A .NET 10 typed HTTP client library for the VelocityCredit Admin API. Built on `HttpClientFactory` with Polly resilience policies, structured logging, and JWT authentication.

## Authentication & Token Storage

The AdminApiClient **shares the same authentication token** as the primary `VelocityCredit.ApiClient`. Both libraries read/write the same browser `localStorage` key (`velocitycredit_auth_token`).

**Important:** The user authenticates via the regular API's `/api/v1/authentication/login` endpoint (handled by `VelocityCredit.ApiClient`). The JWT token returned is valid for both the regular API and the Admin API since they share the same JWT secret and Identity database. The AdminApiClient's `AuthenticationMessageHandler` reads the stored token and attaches it as a `Bearer` header to all outgoing admin API requests.

## Configuration

Add the following to your `appsettings.json`:

```json
{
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

> **Note:** When running under Aspire, leave `BaseUrl` empty. The `AdminApiClientOptionsPostConfigure` in AdminWeb resolves the URL from Aspire service discovery keys (`services:admin-api:https:0`). When running without Aspire, the fallback is `https://localhost:7290` (matching the Admin API's `launchSettings.json`).

## Registration

### Blazor WebAssembly

```csharp
builder.Services.AddAdminApiClientForWasm(builder.Configuration);
```

### Blazor Server

```csharp
builder.Services.AddAdminApiClientForServer(builder.Configuration);
```

### Dual Registration with ApiClient

AdminWeb registers **both** `AddApiClientForWasm` (for shared UI authentication) and `AddAdminApiClientForWasm` (for admin operations). Four interface names overlap between the two libraries (`IAdminApplicationsApiClient`, `IAdminDashboardApiClient`, `IAdminReconciliationApiClient`, `IAdminAuditLogApiClient`). To avoid `HttpClient` factory name collisions, AdminApiClient registers its HttpClients using the fully qualified type name (e.g. `VelocityCredit.AdminApiClient.Services.IAdminApplicationsApiClient`) instead of the default short name. This is handled automatically by the DI extensions.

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

## Tests

```bash
dotnet test tests/VelocityCredit.AdminApiClient.Tests
```
