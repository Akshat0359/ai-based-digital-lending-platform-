# VelocityCredit.AdminWeb

A Blazor WebAssembly admin portal for the VelocityCredit platform. Consumes both the regular API (for authentication) and the Admin API (for admin operations).

## Architecture

AdminWeb depends on **two API client libraries**:

| Library | Purpose | Target API |
|---------|---------|------------|
| `VelocityCredit.ApiClient` | Login / register / logout (shared UI components in `VelocityCredit.Ui`) | Regular API (`api`) |
| `VelocityCredit.AdminApiClient` | Admin operations (users, roles, loans, payments, reconciliation, etc.) | Admin API (`admin-api`) |

### Shared Authentication Token

`VelocityCredit.AdminApiClient` depends on `VelocityCredit.ApiClient` and reuses its authentication infrastructure (`ITokenStorage`, `AuthenticationMessageHandler`, `AuthenticationStateProvider`, `IAuthenticationService`). There is exactly one registration of each DI service, and a single login populates the JWT token used by both API clients. The Admin API accepts the token because both APIs share the same JWT secret and Identity database.

**Registration order matters** — `AddApiClientForWasm` must be called **before** `AddAdminApiClientForWasm` because the latter relies on the auth services registered by the former.

## Running with Aspire (Recommended)

```bash
cd src/VelocityCredit.AppHost
dotnet run
```

The AppHost wires up both API references:

```csharp
var adminWeb = builder.AddProject<Projects.VelocityCredit_AdminWeb>("admin-web")
    .WithReference(adminApi)  // Admin API URL → services:admin-api:https:0
    .WithReference(api)       // Regular API URL → services:api:https:0
    .WithExternalHttpEndpoints();
```

`AdminApiClientOptionsPostConfigure` and `ApiClientOptionsPostConfigure` resolve the base URLs from Aspire service discovery keys at runtime.

## Running without Aspire

When running standalone (`dotnet run`), the PostConfigure classes fall back to development URLs:

| Client | Fallback URL | Source |
|--------|-------------|--------|
| Admin API | `https://localhost:7290` | `AdminApi/Properties/launchSettings.json` |
| Regular API | `https://localhost:7123` | `Api/Properties/launchSettings.json` |

## Configuration

AdminWeb's `wwwroot/appsettings.json`:

```json
{
  "ApiClient": {
    "BaseUrl": "",
    "TimeoutSeconds": 30,
    "RetryCount": 3,
    "ApiVersion": "v1",
    "EnableRetryPolicy": true,
    "EnableCircuitBreaker": true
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

> **Note:** Leave `BaseUrl` empty when running under Aspire — the PostConfigure pipeline resolves the URLs at runtime.
