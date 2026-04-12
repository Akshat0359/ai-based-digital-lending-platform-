# Quick Start Guide — Velocity Credit

> **Note**: The codebase uses `Archu.*` namespaces (inherited from the foundational Clean Architecture). These will be refactored to `VelocityCredit.*` in a future update.

## Prerequisites

- .NET 9 SDK (and .NET 8 SDK for Aspire AppHost)
- Docker Desktop (for SQL Server container)
- Visual Studio 2022 / JetBrains Rider / VS Code

## Running the Application

### Option 1: Using Aspire (Recommended)

**Start the entire application stack with one command:**

```sh
dotnet run --project src\Archu.AppHost
```

**What happens:**
1. 🐳 SQL Server container starts with persistent storage
2. 🔧 Main API (`Archu.Api`) starts on a dynamic port
3. 👨‍💼 Admin API (`Archu.AdminApi`) starts on a dynamic port
4. 🌐 Blazor frontend (`Archu.Web`) starts on a dynamic port
5. 📊 Aspire Dashboard opens in browser

**Access:**
- **Aspire Dashboard**: http://localhost:15001
  - View all service statuses
  - Monitor logs in real-time
  - Inspect request traces
  - Check resource usage
- **Web Application**: Click the "web" endpoint in the Aspire Dashboard
- **API Documentation (Scalar)**: Click the "api" endpoint, then navigate to `/scalar/v1`

### Option 2: Using a Local SQL Server

If you prefer your own SQL Server instance:

```powershell
# PowerShell
$env:ARCHU_USE_LOCAL_DB="true"
dotnet run --project src\Archu.AppHost
```

```bash
# Linux / macOS
export ARCHU_USE_LOCAL_DB=true
dotnet run --project src/Archu.AppHost
```

**Requirements:**
- SQL Server running locally
- Update connection string in `src\Archu.Api\appsettings.Development.json`
- Run migrations: `dotnet ef database update --project src\Archu.Infrastructure`

---

## First-Time Setup

### 1. Run Database Migrations

```sh
cd src\Archu.Infrastructure
dotnet ef database update
```

### 2. Start the Application

```sh
# From repository root
dotnet run --project src\Archu.AppHost
```

### 3. Register a User

1. Open the web app from the Aspire Dashboard
2. Click **Sign Up** or navigate to `/register`
3. Fill in:
   - **Username**: yourname (3–50 characters)
   - **Email**: your@email.com
   - **Password**: YourPassword123! (min 8 characters)
4. Click **Create Account** — you'll be automatically logged in

### 4. Explore the Application

**Available now:**

1. **Home Page** (`/`)
   - Landing page for the application

2. **Authentication** (`/login`, `/register`)
   - Register a new account
   - Log in with email/password
   - JWT-secured sessions

3. **Products** (`/products`) — *requires login*
   - Browse product catalogue (foundation CRUD — will evolve into Loan Products)
   - Create new products

4. **Sample Pages** (`/counter`, `/fetchdata`)
   - Blazor demonstration pages from the foundation scaffold

**Planned features (not yet implemented):**

- 📋 **Dashboard** (`/dashboard`) — Credit Score, Active Loans, EMI Due cards
- 📋 **Loan Application** (`/loans`) — Multi-step wizard for loan applications
- 📋 **My Loans** (`/my-loans`) — Loan tracking and repayment schedule
- 📋 **Payments** (`/payments`) — Pay EMIs via Razorpay Checkout
- 📋 **Log Analyzer** (`/analytics`) — Upload bank statements, view smart financial statements
- 🔮 **AI Features** (`/ai`) — Credit assessment, chatbot, financial insights

---

## Application URLs

When running with Aspire, all service ports are dynamic. Find them in the **Aspire Dashboard** (http://localhost:15001):

| Service | Typical URL |
|---------|-------------|
| Aspire Dashboard | http://localhost:15001 |
| Web App | https://localhost:50xx |
| API | https://localhost:51xx |
| Admin API | https://localhost:52xx |

---

## Development Workflow

### Make Changes to Code

1. Stop the application (`Ctrl+C`)
2. Make your changes
3. Restart: `dotnet run --project src\Archu.AppHost`
4. Aspire hot-reloads most changes automatically

### View Logs

**In Aspire Dashboard:**
1. Click on a service (api, web, admin-api)
2. Click the **Logs** tab
3. See real-time logs with filtering

### Debug in Visual Studio

1. Open `Archana.sln`
2. Set `Archu.AppHost` as the startup project
3. Press **F5** to start debugging
4. Set breakpoints in any project — Aspire supports multi-project debugging

### Debug in VS Code

1. Open the workspace folder
2. Install the **C# Dev Kit** extension
3. Open `src\Archu.AppHost\Program.cs`
4. Press **F5** and select ".NET Core Launch"

---

## Testing Authentication

### Login Flow

1. Navigate to `/login`
2. Enter credentials and click **Sign In**
3. Redirected to home — user menu appears in top-right

### Protected Routes

Try accessing a protected route (e.g., `/products`) without logging in:
1. You'll be redirected to `/login?returnUrl=/products`
2. After login, you'll be redirected back

### Logout

1. Click the user icon (top-right)
2. Click **Logout**
3. Token cleared, redirected to home

---

## API Testing (Scalar)

1. Open the Aspire Dashboard
2. Click the "api" endpoint
3. Navigate to `/scalar/v1`
4. Use interactive docs with authentication support

### Sample Requests

**Register:**
```http
POST https://localhost:51xx/api/v1/authentication/register
Content-Type: application/json

{
  "email": "test@example.com",
  "password": "TestPassword123!",
  "userName": "testuser"
}
```

**Login:**
```http
POST https://localhost:51xx/api/v1/authentication/login
Content-Type: application/json

{
  "email": "test@example.com",
  "password": "TestPassword123!"
}
```

---

## Troubleshooting

### "Docker Desktop is not running"
```sh
# Start Docker Desktop, then:
dotnet run --project src\Archu.AppHost
```
Or use local SQL Server with `ARCHU_USE_LOCAL_DB=true`.

### "Port already in use"
```sh
Ctrl+C
taskkill /F /IM dotnet.exe  # Windows
dotnet run --project src\Archu.AppHost
```

### "Database connection failed"
```sh
# Check Docker container
docker ps --filter "name=sql"

# Restart Aspire (recreates container)
dotnet run --project src\Archu.AppHost
```

### "Login not working"
1. Check API is running in Aspire Dashboard
2. Open browser console (F12) for errors
3. Clear browser storage: F12 → Application → Local Storage → Delete all → Refresh

---

## Project Structure

```
velocity_credit/
├── src/
│   ├── Archu.AppHost/          # .NET Aspire orchestration & hosting
│   ├── Archu.Api/              # Main REST API (loan, auth, analytics)
│   ├── Archu.AdminApi/         # Administrative REST API
│   ├── Archu.Web/              # Blazor WebAssembly frontend
│   ├── Archu.ApiClient/        # Typed HTTP client library
│   ├── Archu.Application/      # CQRS handlers & business logic (MediatR)
│   ├── Archu.Contracts/        # Shared request/response DTOs
│   ├── Archu.Domain/           # Domain entities & value objects
│   ├── Archu.Infrastructure/   # Persistence, EF Core, Razorpay (Planned)
│   ├── Archu.ServiceDefaults/  # Shared Aspire configuration
│   └── Archu.Ui/               # Shared MudBlazor UI components
├── tests/
│   ├── Archu.IntegrationTests/ # API integration test suite
│   ├── Archu.ApiClient.Tests/  # API client unit tests
│   ├── Archu.Ui.Tests/         # UI accessibility tests
│   └── Archu.UnitTests/        # Domain & application unit tests
├── docs/                       # Comprehensive documentation hub
├── README.md                   # Project overview
└── QUICKSTART.md               # This file
```

---

## Next Steps

1. **Explore the Codebase**
   - Review Clean Architecture layers in `src/`
   - Study authentication implementation in `Archu.Api` and `Archu.Application`
   - Check API client patterns in `Archu.ApiClient`

2. **Plan Lending Features** (see [docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md))
   - Add `Loan`, `LoanApplication`, `Borrower`, `EMI`, `Payment` domain entities
   - Implement CQRS handlers for the loan lifecycle
   - Build multi-step Loan Application wizard in Blazor

3. **Integrate Razorpay** (see [docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md))
   - Add Razorpay SDK to `Archu.Infrastructure`
   - Implement webhook handler for payment verification

4. **Add Log Analyzer**
   - Upload endpoint for CSV/XLS/PDF files
   - Transaction categorisation (rule-based initially, AI-enhanced later)

5. **Deploy**
   - See [docs/GETTING_STARTED.md](docs/GETTING_STARTED.md) for full deployment options
   - Azure Container Apps ready via Aspire

---

## Documentation

| Document | Purpose |
|----------|---------|
| [docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md) | High-level architecture for Velocity Credit |
| [docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md) | 6-phase delivery roadmap |
| [docs/FRONTEND_SCREENS_MAP.md](docs/FRONTEND_SCREENS_MAP.md) | All 48 planned UI screens |
| [docs/AUTHENTICATION_GUIDE.md](docs/AUTHENTICATION_GUIDE.md) | JWT setup and security |
| [docs/API_GUIDE.md](docs/API_GUIDE.md) | API endpoints reference |
| [tests/TESTING_GUIDE.md](tests/TESTING_GUIDE.md) | Testing strategy |

---

**Quick Commands:**

```sh
# Start everything
dotnet run --project src\Archu.AppHost

# Use local database
$env:ARCHU_USE_LOCAL_DB="true"
dotnet run --project src\Archu.AppHost

# Run migrations
cd src\Archu.Infrastructure
dotnet ef database update

# Build solution
dotnet build

# Run all tests
dotnet test
```

**Happy Coding! 🚀**

---

**Last Updated**: 2026-04-12  
**Maintained by**: Velocity Credit Development Team
