# Velocity Credit API



Main API for the Velocity Credit application providing authentication, product management, and core business services.

## Overview

The Velocity Credit API is built using ASP.NET Core 10.0 and follows Clean Architecture principles with CQRS pattern. It provides:

- **🔐 Authentication & Authorization** - JWT-based authentication with refresh tokens
- **👤 User Account Management** - Registration, login, password management, email verification
- **📦 Product Catalog** - Full CRUD operations with role-based access control
- **🏥 Health Monitoring** - Application and database health checks
- **📊 API Documentation** - Comprehensive OpenAPI/Scalar documentation

## Getting Started

### Prerequisites

- .NET 10 SDK
- SQL Server (local or Docker)
- Visual Studio 2022 or VS Code with C# DevKit

### Quick Start

1. **Configure Database Connection**

   Update `appsettings.Development.json`:
   ```json
   {
     "ConnectionStrings": {
       "velocitycreditdb": "Server=localhost;Database=VelocityCreditDb;Trusted_Connection=True;TrustServerCertificate=True;"
     }
   }
   ```

2. **Run Database Migrations**

   ```bash
   cd src/VelocityCredit.Infrastructure
   dotnet ef database update --startup-project ../VelocityCredit.Api
   ```

3. **Start the API**

   ```bash
 cd src/VelocityCredit.Api
   dotnet run
   ```

4. **Access API Documentation**

   Open your browser to:
   - **Scalar UI**: `https://localhost:7123/scalar/v1`
   - **OpenAPI JSON**: `https://localhost:7123/openapi/v1.json`

## API Endpoints

### Authentication

All authentication endpoints are public (no JWT required):

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/v1/authentication/register` | Register new user account |
| POST | `/api/v1/authentication/login` | Login with email/password |
| POST | `/api/v1/authentication/refresh-token` | Refresh expired access token |
| POST | `/api/v1/authentication/logout` | Logout and invalidate refresh token |
| POST | `/api/v1/authentication/change-password` | Change password (authenticated) |
| POST | `/api/v1/authentication/forgot-password` | Request password reset token |
| POST | `/api/v1/authentication/reset-password` | Reset password with token |
| POST | `/api/v1/authentication/confirm-email` | Confirm email address |

### Products

Product endpoints require authentication and specific roles:

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| GET | `/api/v1/products` | User+ | List all products (paginated) |
| GET | `/api/v1/products/{id}` | User+ | Get product by ID |
| POST | `/api/v1/products` | Manager+ | Create new product |
| PUT | `/api/v1/products/{id}` | Manager+ | Update existing product |
| DELETE | `/api/v1/products/{id}` | Admin | Delete product (soft delete) |

### Health

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/health` | Full health status (all checks) |
| GET | `/health/ready` | Readiness probe |
| GET | `/health/live` | Liveness probe |

## Authentication Flow

### 1. Registration

```bash
POST /api/v1/authentication/register
Content-Type: application/json

{
  "userName": "johndoe",
  "email": "john@example.com",
  "password": "SecurePassword123!"
}
```

**Response:**
```json
{
  "success": true,
  "message": "Registration successful",
  "data": {
    "userId": "guid-here",
    "userName": "johndoe",
    "email": "john@example.com",
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "refreshToken": "refresh-token-here",
    "expiresAt": "2025-01-23T12:00:00Z"
  }
}
```

### 2. Login

```bash
POST /api/v1/authentication/login
Content-Type: application/json

{
  "email": "john@example.com",
  "password": "SecurePassword123!"
}
```

### 3. Using JWT Token

Include the access token in the Authorization header:

```bash
GET /api/v1/products
Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...
```

### 4. Refreshing Tokens

When access token expires (default: 1 hour):

```bash
POST /api/v1/authentication/refresh-token
Content-Type: application/json

{
  "refreshToken": "your-refresh-token"
}
```

## Role-Based Access Control

The API uses a hierarchical role system:

| Role | Permissions |
|------|-------------|
| **Guest** | Read-only access to public resources |
| **User** | Can view products, manage own account |
| **Manager** | Can create/update products, User permissions |
| **Administrator** | Can delete products, all lower permissions |
| **SuperAdmin** | Full system access (managed via Admin API) |

## Configuration

### JWT Settings

Located in `appsettings.json`:

```json
{
  "Jwt": {
    "Secret": "your-secret-key-at-least-32-characters",
    "Issuer": "https://localhost:7123",
    "Audience": "https://localhost:7123",
    "AccessTokenExpirationMinutes": 60,
    "RefreshTokenExpirationDays": 7
  }
}
```

**Production:** Use environment variables or Azure Key Vault:
```bash
export Jwt__Secret="production-secret-here"
```

### CORS Configuration

Development mode allows all origins for Blazor WebAssembly:

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorWasm", policy =>
    {
        policy.AllowAnyOrigin()
       .AllowAnyMethod()
     .AllowAnyHeader();
    });
});
```

**Production:** Restrict to specific origins.

## Testing the API

### Using Scalar UI (Recommended)

1. Run the API
2. Navigate to `https://localhost:7123/scalar/v1`
3. Click "Authorize" and paste your JWT token
4. Test endpoints interactively

### Using HTTP Files

The repository includes `VelocityCredit.Api.http` with 40+ example requests:

```bash
# Open in Visual Studio
# File location: src/VelocityCredit.Api/VelocityCredit.Api.http
# Click "Send Request" next to any request
```

### Using curl

```bash
# Register
curl -X POST https://localhost:7123/api/v1/authentication/register \
  -H "Content-Type: application/json" \
  -d '{"userName":"test","email":"test@example.com","password":"Test123!"}'

# Login
curl -X POST https://localhost:7123/api/v1/authentication/login \
  -H "Content-Type: application/json" \
  -d '{"email":"test@example.com","password":"Test123!"}'

# Get Products (with token)
curl -X GET https://localhost:7123/api/v1/products \
  -H "Authorization: Bearer your-jwt-token"
```

## Architecture

The API follows Clean Architecture principles:

```
VelocityCredit.Api (Presentation Layer)
    ↓ Controllers
VelocityCredit.Application (Business Logic)
    ↓ CQRS (Commands/Queries)
VelocityCredit.Infrastructure (Data Access)
    ↓ Repositories, DbContext
VelocityCredit.Domain (Core Business Entities)
```

### Project Structure

```
VelocityCredit.Api/
├── Controllers/
│   ├── AuthenticationController.cs    # User authentication & account management
│   └── ProductsController.cs          # Product catalog CRUD operations
├── Authorization/
│   ├── AuthorizationHandlerExtensions.cs
│   ├── AuthorizationPolicies.cs  # Policy definitions
│   ├── AuthorizationPolicyExtensions.cs
│   ├── PolicyNames.cs           # Policy name constants
│   ├── Requirements/
│   │   ├── AuthorizationRequirements.cs
│   │   └── ResourceOwnerRequirement.cs
│   └── Handlers/
│       └── ResourceOwnerRequirementHandler.cs
├── Health/
│ └── DatabaseHealthCheck.cs      # EF Core health check
├── Middleware/
│   └── GlobalExceptionHandlerMiddleware.cs  # Centralized error handling
├── Program.cs                 # Application startup & configuration
├── appsettings.json            # Configuration
├── appsettings.Development.json
├── VelocityCredit.Api.http    # HTTP request examples
└── README.md  # This file
```

## API Response Format

All endpoints return a standardized response wrapper:

```json
{
  "success": true,
  "message": "Operation completed successfully",
  "data": {
    // Response data here
  }
}
```

**Error Response:**
```json
{
  "success": false,
  "message": "Error description",
  "data": null
}
```

## Common HTTP Status Codes

| Code | Meaning | When It Occurs |
|------|---------|----------------|
| 200 | OK | Successful GET, PUT, DELETE |
| 201 | Created | Successful POST (resource created) |
| 400 | Bad Request | Validation error or invalid request |
| 401 | Unauthorized | Missing or invalid JWT token |
| 403 | Forbidden | Insufficient permissions for action |
| 404 | Not Found | Resource doesn't exist |
| 409 | Conflict | Concurrency conflict (optimistic locking) |
| 500 | Server Error | Unexpected server error |

## Security Best Practices

### 1. JWT Token Management

- **Access tokens**: Short-lived (1 hour default)
- **Refresh tokens**: Longer-lived (7 days default)
- Store tokens securely (avoid localStorage for sensitive apps)
- Implement token refresh before expiration
- Clear tokens on logout

### 2. Password Requirements

- Minimum 8 characters
- Maximum 100 characters
- Additional complexity enforced by ASP.NET Core Identity

### 3. Production Deployment

- Use HTTPS only
- Store secrets in Azure Key Vault or environment variables
- Enable rate limiting
- Configure proper CORS policies
- Monitor authentication failures

## Troubleshooting

### "Unable to connect to database"

**Solution:** Verify connection string and ensure SQL Server is running:
```bash
# Test connection
dotnet ef database update --startup-project src/VelocityCredit.Api
```

### "JWT Secret is not configured"

**Solution:** Set JWT secret in `appsettings.Development.json` or environment variables:
```json
{
  "Jwt": {
    "Secret": "your-secret-at-least-32-characters-long"
  }
}
```

### "401 Unauthorized on protected endpoints"

**Solutions:**
1. Ensure JWT token is included in Authorization header
2. Verify token hasn't expired
3. Use refresh token to get new access token
4. Check token format: `Bearer <token>`

### "403 Forbidden"

**Solution:** User doesn't have required role. Check role assignments in Admin API.

## Development Workflows

### Adding New Endpoints

1. Create request/response DTOs in `VelocityCredit.Contracts`
2. Create command/query in `VelocityCredit.Application`
3. Add controller endpoint in `VelocityCredit.Api/Controllers`
4. Add authorization policy if needed
5. Test with HTTP file or Scalar UI

### Database Changes

1. Modify entities in `VelocityCredit.Domain`
2. Update DbContext in `VelocityCredit.Infrastructure`
3. Create migration:
   ```bash
   cd src/VelocityCredit.Infrastructure
   dotnet ef migrations add MigrationName --startup-project ../VelocityCredit.Api
   ```
4. Apply migration:
   ```bash
   dotnet ef database update --startup-project ../VelocityCredit.Api
   ```

## Related Projects

- **VelocityCredit.AdminApi** - Administrative API for user/role management
- **VelocityCredit.Ui** - Blazor WebAssembly frontend
- **VelocityCredit.ApiClient** - Typed HTTP client for API consumption
- **VelocityCredit.Application** - Business logic and CQRS handlers
- **VelocityCredit.Infrastructure** - Data access and infrastructure services
- **VelocityCredit.Domain** - Core business entities and interfaces

## Additional Resources

- **OpenAPI Documentation**: Available at `/scalar/v1` when running
- **HTTP Request Examples**: `VelocityCredit.Api.http` (40+ examples)
- **GitHub Repository**: [https://github.com/chethandvg/velocity_credit](https://github.com/chethandvg/velocity_credit)
- **Clean Architecture**: [Microsoft Docs](https://docs.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)
---

**Version**: 1.0  
**Last Updated**: 2025-01-23  
**Target Framework**: .NET 10.0  
**License**: MIT

---

## 🏦 Lending API (Sub-Phase 2D)

The Lending module adds five new controller groups covering the full borrower journey — from KYC onboarding through loan disbursement and repayment.

### Authorization Model

Lending endpoints use simple **authenticated-user policies** — the API only verifies the user is logged in. Fine-grained ownership checks (e.g. "can this user view this loan?") are enforced inside the CQRS handlers, not in the controller.

| Policy | Requirement | Used By |
|--------|-------------|---------|
| `Borrower.ManageOwn` | Authenticated | Borrower profile & KYC |
| `LoanApplications.ManageOwn` | Authenticated | Loan applications & guarantors |
| `Loans.ViewOwn` | Authenticated | Loans & repayment schedule |
| `Documents.ManageOwn` | Authenticated | Document upload |

### Borrower Profile & KYC — `/api/v1/borrower`

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| `GET` | `/api/v1/borrower/profile` | ✅ | Get current user's borrower profile |
| `POST` | `/api/v1/borrower/profile` | ✅ | Create borrower profile (onboarding) |
| `PUT` | `/api/v1/borrower/profile` | ✅ | Update profile (PAN/Aadhaar immutable) |
| `POST` | `/api/v1/borrower/kyc/submit` | ✅ | Submit KYC for admin review |

**Security notes:**
- Aadhaar is SHA-256 hashed on arrival — never persisted in plaintext
- PAN is masked in all responses (`ABCXX1234X`)
- `RowVersion` is required on `PUT` for optimistic concurrency

```json
// POST /api/v1/borrower/profile
{
  "firstName": "Ravi",
  "lastName": "Kumar",
  "dateOfBirth": "1990-05-15",
  "gender": "Male",
  "panNumber": "ABCDE1234F",
  "aadhaarNumber": "123456789012",
  "phoneNumber": "9876543210",
  "email": "ravi@example.com",
  "addressLine1": "42 MG Road",
  "city": "Bengaluru",
  "state": "Karnataka",
  "pinCode": "560001",
  "employmentType": "Salaried",
  "employerName": "Acme Corp",
  "monthlyIncome": 80000,
  "existingEmiAmount": 5000
}
```

### Loan Products — `/api/v1/loan-products`

These endpoints are **public** (no auth required) except eligibility check.

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| `GET` | `/api/v1/loan-products` | ❌ | Paginated active product list |
| `GET` | `/api/v1/loan-products/{id}` | ❌ | Product detail |
| `GET` | `/api/v1/loan-products/calculator` | ❌ | EMI calculator |
| `GET` | `/api/v1/loan-products/{id}/eligibility` | ✅ | Eligibility check for current borrower |

**EMI calculator** — query params: `principal`, `ratePerAnnum`, `tenureMonths`

```
GET /api/v1/loan-products/calculator?principal=500000&ratePerAnnum=12.5&tenureMonths=24
```

```
EMI formula: r = ratePerAnnum/12/100
EMI = P × r × (1+r)^n / ((1+r)^n - 1)
```

### Loan Applications — `/api/v1/applications`

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| `GET` | `/api/v1/applications/my` | ✅ | My applications (paginated, filterable by status) |
| `GET` | `/api/v1/applications/{id}` | ✅ | Application detail |
| `POST` | `/api/v1/applications` | ✅ | Create application (→ Draft) |
| `PUT` | `/api/v1/applications/{id}/step` | ✅ | Auto-save wizard step |
| `POST` | `/api/v1/applications/{id}/submit` | ✅ | Submit for review (Draft → Submitted) |
| `POST` | `/api/v1/applications/{id}/cancel` | ✅ | Cancel application |
| `POST` | `/api/v1/applications/{id}/guarantors` | ✅ | Add guarantor (max 2) |
| `DELETE` | `/api/v1/applications/{id}/guarantors/{gid}` | ✅ | Remove guarantor |

**Application state machine:**
```
Draft ──submit──► Submitted ──pick-up──► UnderReview
                                              │
                              ┌───────────────┤
                              ▼               ▼
                           Approved       Rejected
                              │
                           (Loan created → Sanctioned)
  
  [Any non-terminal state] ──cancel──► Cancelled
```

### Loans — `/api/v1/loans`

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| `GET` | `/api/v1/loans/my` | ✅ | My loans (paginated, filterable by status) |
| `GET` | `/api/v1/loans/{id}` | ✅ | Loan detail with EMI schedule |
| `GET` | `/api/v1/loans/{id}/schedule` | ✅ | Full EMI repayment schedule |
| `GET` | `/api/v1/loans/dashboard` | ✅ | Borrower dashboard summary |

**Dashboard** returns: KYC status, active loan count, next EMI due, overdue summary, recent applications.

### Documents — `/api/v1/documents`

| Method | Endpoint | Auth | Content-Type | Description |
|--------|----------|------|--------------|-------------|
| `POST` | `/api/v1/documents/upload` | ✅ | `multipart/form-data` | Upload document |

**Upload form fields:**

| Field | Type | Description |
|-------|------|-------------|
| `file` | IFormFile | The file (PDF, JPEG, PNG — max 5 MB) |
| `ownerId` | Guid | Borrower or Application ID |
| `ownerType` | enum | `Borrower` or `LoanApplication` |
| `documentType` | enum | `PanCard`, `AadhaarCard`, `IncomeProof`, etc. |

**HTTP status codes for upload:**

| Code | Cause |
|------|-------|
| `201` | Uploaded successfully |
| `400` | Missing file or validation error |
| `413` | File exceeds 5 MB |
| `415` | File type not allowed (only PDF/JPEG/PNG) |

### New Files Added (Sub-Phase 2D)

```
VelocityCredit.Api/
├── Authorization/
│   ├── PolicyNames.cs                  ← Added: Borrower, LoanApplications, Loans, Documents nested classes
│   └── AuthorizationPolicyExtensions.cs ← Added: ConfigureLendingPolicies()
└── Controllers/
    ├── BorrowerController.cs           ← NEW: Profile CRUD + KYC submit
    ├── LoanProductsController.cs       ← NEW: Catalogue + EMI calculator + eligibility
    ├── LoanApplicationsController.cs   ← NEW: Application lifecycle + guarantors
    ├── LoansController.cs              ← NEW: Loan detail + schedule + dashboard
    └── DocumentsController.cs          ← NEW: Multipart upload + metadata/download (inline preview for images/PDF)
```

### Known Gotchas

| # | Gotcha | Detail |
|---|--------|--------|
| 1 | `[AllowAnonymous]` on controller action overrides class-level `[Authorize]` | Used on `LoanProductsController` for public catalogue endpoints |
| 2 | Document upload streams `IFormFile.OpenReadStream()` directly to the command | Stream is disposed after the request; handler must read before returning |
| 3 | `413 PayloadTooLarge` is checked **before** the command — avoids wasted allocations | Handler also validates size as a defence-in-depth measure |
| 4 | `SubmitLoanApplicationCommand(Guid ApplicationId)` — note param name is `ApplicationId`, not `Id` | Matches command record definition |
| 5 | Document download endpoints do **not** set `FileDownloadName` | MVC's file-result executor uses it to emit `Content-Disposition: attachment`, which would override the manually set `inline` disposition used for previewable types (images/PDF) |
| 6 | `DocumentStorage:BasePath` **must** be an absolute path shared by the public API and the Admin API | A relative path won't resolve to the same directory once the two processes run on separate hosts — uploads from the public API would be unreadable to the admin API |

## 🤖 AI & Chatbot API (Phase 4)

AI-powered credit assessment, loan recommendations, anomaly detection, financial health, and chatbot endpoints.

### AI Endpoints — `/api/v1/ai`

All AI endpoints require authentication. Ownership checks are enforced in handlers.

| Method | Endpoint | Description |
|--------|----------|-------------|
| `POST` | `/api/v1/ai/credit-score` | Run AI credit scoring for a borrower |
| `GET` | `/api/v1/ai/credit-score/{borrowerId}` | Get latest credit assessment by borrower |
| `GET` | `/api/v1/ai/credit-score/application/{applicationId}` | Get assessment for a loan application |
| `GET` | `/api/v1/ai/recommendations/{borrowerId}` | Get AI loan recommendations |
| `GET` | `/api/v1/ai/anomalies/{borrowerId}` | Get anomaly alerts (paginated) |
| `POST` | `/api/v1/ai/anomalies/{alertId}/dismiss` | Dismiss an anomaly alert |
| `GET` | `/api/v1/ai/financial-health/{borrowerId}` | Get financial health assessment |

### Chatbot Endpoints — `/api/v1/chatbot`

| Method | Endpoint | Description |
|--------|----------|-------------|
| `POST` | `/api/v1/chatbot/message` | Send a message to the AI chatbot |
| `GET` | `/api/v1/chatbot/conversations` | List user's conversations (paginated) |
| `GET` | `/api/v1/chatbot/conversations/{id}/messages` | Get messages in a conversation |

