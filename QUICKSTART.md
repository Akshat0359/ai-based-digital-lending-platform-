<div align="center">

# ⚡ Velocity Credit — Quick Start

### From `git clone` to a running AI‑driven lending stack in **under 10 minutes**

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Aspire](https://img.shields.io/badge/Aspire-One_Command-7B2FBE?style=flat-square&logo=microsoft&logoColor=white)](src/VelocityCredit.AppHost)
[![OpenAI](https://img.shields.io/badge/OpenAI-GPT--5.4_Nano-412991?style=flat-square&logo=openai&logoColor=white)](#-3-configure-the-openai-api-key-chatbot--categorization)
[![ONNX](https://img.shields.io/badge/ONNX-4_models-005CED?style=flat-square&logo=onnx&logoColor=white)](#-6-run-the-four-ai-models)

**[🛠 Prerequisites](#-1-prerequisites)** · **[🚀 Run](#-4-run-the-whole-stack)** · **[📥 Log Analyzer](#-5-upload--analyze-a-bank-statement)** · **[🧠 Models](#-6-run-the-four-ai-models)** · **[💬 Chatbot](#-7-talk-to-the-chatbot)** · **[🔗 Orchestration](#-8-how-the-orchestration-is-triggered)** · **[🩺 Troubleshoot](#-troubleshooting)**

</div>

---

## 🗺️ What You'll Achieve

<table>
<tr>
<td width="25%" align="center" valign="top">

### 📥
**Upload a statement**

CSV · XLS · PDF → auto‑categorized

</td>
<td width="25%" align="center" valign="top">

### 📊
**See a smart statement**

Income · Expenses · Savings

</td>
<td width="25%" align="center" valign="top">

### 🧠
**Get AI decisions**

Score · Recommendation · Anomalies · Health

</td>
<td width="25%" align="center" valign="top">

### 💬
**Chat with the bot**

*"What's my score and why?"*

</td>
</tr>
</table>

---

## 🛠️ 1. Prerequisites

| Tool | Why |
|---|---|
| [**.NET 10 SDK**](https://dotnet.microsoft.com/download/dotnet/10.0) | Builds and runs every project |
| **Docker Desktop** *(recommended)* | Aspire spins up a SQL Server container automatically |
| **OpenAI API key** *(for chatbot + GPT categorization)* | `sk-…` key from [platform.openai.com](https://platform.openai.com/api-keys) |
| Visual Studio 2022 / Rider / VS Code | Your editor of choice |

> 💡 **No Docker? No problem.** Use a local SQL Server — see [Option B](#-option-b--use-a-local-sql-server).

---

## 📦 2. Clone the Repo

```bash
git clone https://github.com/chethandvg/velocity_credit.git
cd velocity_credit
```

---

## 🔑 3. Configure the OpenAI API Key (Chatbot + Categorization)

Both the **chatbot** and the **GPT‑powered transaction categorizer** share one key under `AI:OpenAI:ApiKey`.

### 🧪 Development — .NET User Secrets

```bash
cd src/VelocityCredit.Api
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-your-openai-key-here"
cd ../..
```

### 🚀 Production / CI — Environment Variable

```bash
# Linux / macOS
export AI__OpenAI__ApiKey="sk-your-openai-key-here"

# Windows PowerShell
$env:AI__OpenAI__ApiKey="sk-your-openai-key-here"
```

> ⚠️ **Never commit a real key.** Placeholders in `appsettings.json` stay empty strings.

**Without a key?** The app still runs — the chatbot switches to FAQ‑only mode and categorization falls back to the keyword engine. `/health/ai` will report **Degraded**.

---

## 🚀 4. Run the Whole Stack

### ▶️ Option A — Aspire (Recommended)

```bash
dotnet run --project src/VelocityCredit.AppHost
```

**What Aspire starts for you:**

| # | Service | Purpose |
|---|---|---|
| 1 | 🐳 SQL Server container | Persistent DB with volume mount |
| 2 | 🔧 `VelocityCredit.Api` | Main borrower REST API |
| 3 | 👨‍💼 `VelocityCredit.AdminApi` | Loan officer / admin REST API |
| 4 | 🌐 `VelocityCredit.Web` | Blazor WebAssembly borrower UI |
| 5 | 🛠️ `VelocityCredit.AdminWeb` | Blazor WebAssembly admin UI |
| 6 | 📊 **Aspire Dashboard** | Logs · Traces · Metrics · Health |

**Open** → [http://localhost:15001](http://localhost:15001) and click each endpoint (ports are dynamic).

### ▶️ Option B — Use a Local SQL Server

```bash
# Linux / macOS
export VELOCITYCREDIT_USE_LOCAL_DB=true
dotnet run --project src/VelocityCredit.AppHost
```

```powershell
# Windows PowerShell
$env:VELOCITYCREDIT_USE_LOCAL_DB="true"
dotnet run --project src\VelocityCredit.AppHost
```

Then:

```bash
cd src/VelocityCredit.Infrastructure
dotnet ef database update
```

---

## 📥 5. Upload & Analyze a Bank Statement

This is the **Log Analyzer → Smart Statement** flow — steps 1–3 of the orchestration pipeline.

<table>
<tr>
<td width="50%" valign="top">

### 🖱️ From the UI
1. Register / log in at the Web endpoint
2. Go to **Analytics → Upload Statement**
3. Drop a `.csv` bank statement (**CSV is the only supported format today** — see _Future Models_ in `docs/PRESENTATION_OUTLINE.md` for XLS/PDF on the roadmap)
4. Watch the pipeline:
   - ✅ Parsed *(N rows)*
   - ✅ Categorized *(30 categories · GPT‑5.4 Nano or rule fallback)*
   - ✅ Smart Statement ready
5. See **Income · Expenses · Savings** with top merchants & trends

</td>
<td width="50%" valign="top">

### 🛠️ From the API

```http
POST /api/v1/analytics/upload
Content-Type: multipart/form-data

file=@statement.csv

201 Created
{
  "success": true,
  "message": "Statement uploaded and parsed",
  "data": {
    "id": "…",
    "fileName": "statement.csv",
    "recordCount": 142,
    "parseStatus": "Parsed",
    "bankName": "HDFC"
  }
}
```

> 🔔 Under the hood, a successful upload publishes `TransactionLogParsedEvent`, which fans out to **anomaly detection** and **financial health** automatically.

```http
GET /api/v1/analytics/logs/{logId}/statement

200 OK
{
  "success": true,
  "data": {
    "id": "…",
    "transactionLogId": "…",
    "periodStart": "2026-01-01",
    "periodEnd": "2026-03-31",
    "totalIncome": 82500,
    "totalExpenses": 64320,
    "netSavings": 18180,
    "savingsRate": 0.22,
    "averageMonthlyIncome": 27500,
    "averageMonthlyExpenses": 21440,
    "incomeBreakdown":   "[{\"category\":\"Salary\",\"amount\":78000}]",
    "expenseBreakdown":  "[{\"category\":\"Rent\",\"amount\":22000},{\"category\":\"Groceries\",\"amount\":12400}]",
    "monthlyTrends":     "[{\"month\":\"2026-01\",\"income\":27500,\"expenses\":21440,\"savings\":6060}]",
    "topExpenseCategories": "[{\"category\":\"Rent\",\"amount\":22000}]",
    "transactionCount": 142
  }
}
```

> The JSON-string fields (`incomeBreakdown`, `monthlyTrends`, …) are persisted as serialized JSON strings — deserialize them client-side to render charts.

```http
GET /api/v1/analytics/logs/{logId}/income
GET /api/v1/analytics/logs/{logId}/expenses
GET /api/v1/analytics/logs/{logId}/savings
```

</td>
</tr>
</table>

---

## 🧠 6. Run the Four AI Models

All four models ship as **ONNX** files under
[`docs/PhasePlans/Phase4PartialPlan/notebooks/`](docs/PhasePlans/Phase4PartialPlan/notebooks/) and load on startup.

<table>
<tr>
<th>#</th><th>Model</th><th>Call it via</th><th>Typical use</th>
</tr>
<tr>
<td>1</td>
<td>🎯 <b>Credit Scoring</b><br/><code>credit_scoring_v1.onnx</code></td>
<td><code>POST /api/v1/ai/credit-score</code><br/><code>GET&nbsp; /api/v1/ai/credit-score/{borrowerId}</code><br/><code>GET&nbsp; /api/v1/ai/credit-score/application/{applicationId}</code></td>
<td>Decision input — persisted as a <code>CreditAssessment</code> linked to the <code>LoanApplicationId</code>; risk factors & improvement suggestions auto-derived</td>
</tr>
<tr>
<td>2</td>
<td>🛍️ <b>Loan Recommendation</b><br/><code>loan_recommendation_v1.onnx</code></td>
<td><code>GET /api/v1/ai/recommendations/{borrowerId}</code></td>
<td>Powers the <code>/loan-recommendations</code> page and the chatbot's <code>LoanProductPlugin</code></td>
</tr>
<tr>
<td>3</td>
<td>🚨 <b>Anomaly Detection</b><br/><code>anomaly_detection_v1.onnx</code></td>
<td><code>GET&nbsp; /api/v1/ai/anomalies/{borrowerId}</code><br/><code>POST /api/v1/ai/anomalies/{alertId}/dismiss</code></td>
<td>Auto-runs on statement upload via <code>TransactionLogParsedEvent</code>; underwriter dismisses false positives</td>
</tr>
<tr>
<td>4</td>
<td>❤️ <b>Financial Health</b><br/><code>financial_health_v3_rf_processed_input.onnx</code></td>
<td><code>GET /api/v1/ai/financial-health/{borrowerId}</code></td>
<td>Borrower <code>FinancialInsights.razor</code> + chatbot answers + Admin AI Dashboard aggregation</td>
</tr>
</table>

### 🩺 AI Readiness Probe

```bash
curl https://localhost:<api>/health/ai
```
```json
{
  "status": "Healthy",
  "checks": [
    { "name": "openai",             "status": "Healthy" },
    { "name": "onnx.creditScoring", "status": "Healthy" },
    { "name": "onnx.loanRecommendation", "status": "Healthy" },
    { "name": "onnx.anomalyDetection",   "status": "Healthy" },
    { "name": "onnx.financialHealth",    "status": "Healthy" },
    { "name": "chatbot",            "status": "Healthy" }
  ],
  "totalDuration": "00:00:00.0123456"
}
```

> If any model is missing or tampered with (SHA‑256 mismatch), the probe reports **Degraded** — non‑AI endpoints stay up.

---

## 💬 7. Talk to the Chatbot

<table>
<tr>
<td width="50%" valign="top">

### 🖱️ From the UI
1. Open the Web endpoint → **`/ai/chat`**
2. Try:
   - *"What's my latest credit score?"*
   - *"Show my active loans"*
   - *"EMI for ₹5 L at 14% over 36 months?"*
   - *"Anything unusual in my last statement?"*
3. The chatbot resolves **your** borrower profile from the JWT — it never trusts LLM‑supplied IDs.

</td>
<td width="50%" valign="top">

### 🛠️ From the API

```http
POST /api/v1/chatbot/message
{
  "conversationId": null,
  "message": "What's my EMI for 500000 over 36 months at 14%?"
}

200 OK
{
  "success": true,
  "message": "Chat response generated successfully",
  "data": {
    "conversationId": "…",
    "message": "Your EMI would be ₹17,088…",
    "toolsUsed": ["calculate_emi"],
    "timestamp": "2026-04-18T19:46:47Z"
  }
}
```

</td>
</tr>
</table>

**Plugins available to the LLM:**

| Plugin | Example trigger |
|---|---|
| 🧮 `EmiCalculatorPlugin` | *"Calculate EMI for ₹3 L / 24 mo / 13%"* |
| 📚 `FaqPlugin` | *"What documents do I need?"* |
| 👤 `BorrowerProfilePlugin` | *"Show my profile summary"* |
| 🛍️ `LoanProductPlugin` | *"What business loans do you offer?"* |
| ✅ `EligibilityPlugin` | *"Am I eligible for a ₹5 L personal loan?"* |

📖 Full plugin reference: [`docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md`](docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md)

---

## 🔗 8. How the Orchestration Is Triggered

Velocity Credit uses **event-driven MediatR orchestration** rather than a single monolithic pipeline call. Two flows make this visible end-to-end:

### 8a. Statement upload → auto AI fan-out

```
POST /api/v1/analytics/upload
   └─ UploadTransactionLogCommandHandler persists the log
      └─ publishes TransactionLogParsedEvent (MediatR INotification)
         ├─ RunAiAssessmentsOnParsedLogHandler → DetectAnomaliesCommand
         └─ RunAiAssessmentsOnParsedLogHandler → GetFinancialHealthQuery
```

AI failures in the fan-out are **logged, never propagated** — the upload stays persisted.

### 8b. Loan application → on-demand AI calls

```http
POST /api/v1/applications                # create
POST /api/v1/applications/{id}/submit    # submit

# Then, linked to the same applicationId:
POST /api/v1/ai/credit-score             # runs credit scoring, persists
                                         # CreditAssessment with LoanApplicationId
GET  /api/v1/ai/recommendations/{borrowerId}
GET  /api/v1/ai/credit-score/application/{applicationId}
```

Every handler emits an **OpenTelemetry span**. Open the Aspire Dashboard → **Traces** to see the full timeline (all API + AdminApi + DB + ONNX + OpenAI calls).

📖 Design: [`docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md`](docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md)

---

## 🧪 9. Run the Tests

```bash
dotnet test                                         # everything
dotnet test tests/VelocityCredit.UnitTests          # domain + handlers
dotnet test tests/VelocityCredit.IntegrationTests   # full HTTP → DB (needs Docker)
dotnet test tests/VelocityCredit.ApiClient.Tests    # typed HTTP client
dotnet test tests/VelocityCredit.Ui.Tests           # Blazor WCAG 2.1
```

---

## 🧭 Development Workflow

<table>
<tr>
<td width="50%" valign="top">

### 🔁 Typical loop
1. `Ctrl+C` to stop the Aspire run
2. Edit code
3. `dotnet run --project src/VelocityCredit.AppHost`
4. Aspire hot‑reloads most changes

</td>
<td width="50%" valign="top">

### 🔍 Observability
- **Logs** — per‑service in the Aspire Dashboard
- **Traces** — end‑to‑end OpenTelemetry spans
- **Metrics** — request rate, latency, error rate
- **Health** — `/health` and `/health/ai`

</td>
</tr>
</table>

### 🐞 Debug in VS / VS Code / Rider
1. Open `VelocityCredit.sln`
2. Set **`VelocityCredit.AppHost`** as the startup project
3. **F5** — multi‑project debugging works across Api, AdminApi, Web

---

## 🌐 Service URLs

With Aspire, every port is dynamic — always check the **Aspire Dashboard** (http://localhost:15001).

| Service | Where |
|---|---|
| Aspire Dashboard | `http://localhost:15001` |
| Web App (borrower) | Click **web** in dashboard |
| Admin Web | Click **admin-web** in dashboard |
| Borrower API (Scalar docs) | Click **api** → append `/scalar/v1` |
| Admin API (Scalar docs) | Click **admin-api** → append `/scalar/v1` |
| AI Chatbot | `/ai/chat` on the Web endpoint |
| Log Analyzer | `/analytics/upload` on the Web endpoint |

---

## 🩺 Troubleshooting

<details>
<summary><b>❌ "Docker Desktop is not running"</b></summary>

```bash
# Start Docker Desktop, then:
dotnet run --project src/VelocityCredit.AppHost
# Or use local SQL Server:
export VELOCITYCREDIT_USE_LOCAL_DB=true
```
</details>

<details>
<summary><b>❌ "Port already in use"</b></summary>

```bash
Ctrl+C
# Windows
taskkill /F /IM dotnet.exe
# macOS / Linux — find the PID and kill it explicitly
dotnet run --project src/VelocityCredit.AppHost
```
</details>

<details>
<summary><b>❌ "Database connection failed"</b></summary>

```bash
docker ps --filter "name=sql"
# If the container is missing, restart Aspire — it'll recreate it
dotnet run --project src/VelocityCredit.AppHost
```
</details>

<details>
<summary><b>⚠️ "/health/ai returns Degraded"</b></summary>

Check each sub‑status:

- `openAi: Degraded` → no API key set or the key is invalid. Re‑run `dotnet user-secrets set "AI:OpenAI:ApiKey" …`
- `onnxModels.<name>: Degraded` → a model file is missing, moved, or its SHA‑256 no longer matches the manifest. Restore it from `docs/PhasePlans/Phase4PartialPlan/notebooks/`.
- `chatbot: Degraded` → Semantic Kernel could not build the chat client; usually downstream of `openAi: Degraded`.

**The app keeps serving non‑AI endpoints when the probe is Degraded** — this is by design for graceful degradation.
</details>

<details>
<summary><b>⚠️ "Chatbot keeps replying only from the FAQ"</b></summary>

This is the **graceful‑fallback mode** — it means no OpenAI key was detected. Set one with User Secrets (dev) or the `AI__OpenAI__ApiKey` env var (prod) and restart.
</details>

<details>
<summary><b>⚠️ "Login not working"</b></summary>

1. Check the API is green in the Aspire Dashboard.
2. Open browser DevTools (F12) → Console for fetch errors.
3. Clear browser storage: **Application → Local Storage → Clear** → refresh.
</details>

---

## 🗂️ Project Structure

```
velocity_credit/
├── src/
│   ├── VelocityCredit.AppHost/          # .NET Aspire entry — run this!
│   ├── VelocityCredit.Api/              # Borrower REST API
│   ├── VelocityCredit.AdminApi/         # Admin/officer REST API
│   ├── VelocityCredit.Web/              # Blazor WebAssembly borrower UI
│   ├── VelocityCredit.AdminWeb/         # Blazor WebAssembly admin UI
│   ├── VelocityCredit.ApiClient/        # Typed HTTP client (borrower)
│   ├── VelocityCredit.AdminApiClient/   # Typed HTTP client (admin)
│   ├── VelocityCredit.Application/      # CQRS handlers · MediatR behaviors · event orchestration
│   ├── VelocityCredit.Contracts/        # DTOs shared across the wire
│   ├── VelocityCredit.Domain/           # Entities · Value Objects · Result<T>
│   ├── VelocityCredit.Infrastructure/   # EF Core · Razorpay · ONNX · SK · OpenAI · Reconciliation
│   ├── VelocityCredit.ServiceDefaults/  # Shared Aspire config
│   ├── VelocityCredit.SharedKernel/     # Cross-cutting constants & primitives
│   ├── VelocityCredit.Ui/               # Shared MudBlazor borrower components
│   └── VelocityCredit.AdminUi/          # Shared MudBlazor admin components
├── tests/
│   ├── VelocityCredit.UnitTests/
│   ├── VelocityCredit.IntegrationTests/
│   ├── VelocityCredit.ApiClient.Tests/
│   └── VelocityCredit.Ui.Tests/
├── docs/
│   ├── PRESENTATION_OUTLINE.md          # 🎤 Slide-by-slide PPT outline
│   ├── PROJECT_ROADMAP.md               # 6-phase plan
│   ├── SYSTEM_ARCHITECTURE_OVERVIEW.md
│   ├── gap-analysis/                    # Requirement-vs-build analyses
│   └── PhasePlans/Phase4PartialPlan/
│       └── notebooks/                   # 4 Colab notebooks + ONNX models
├── README.md
└── QUICKSTART.md                        # ← you are here
```

---

## 🧰 Useful Commands

```bash
# Start everything
dotnet run --project src/VelocityCredit.AppHost

# Add / apply a DB migration
cd src/VelocityCredit.Infrastructure
dotnet ef migrations add YourMigrationName
dotnet ef database update

# Build & test
dotnet build
dotnet test

# Deploy to Azure via Aspire
azd init && azd up
```

---

## 🧭 Next Steps

1. **Explore the four AI notebooks** →
   [`docs/PhasePlans/Phase4PartialPlan/notebooks/`](docs/PhasePlans/Phase4PartialPlan/notebooks/)
2. **Read the orchestration design** →
   [`docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md`](docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md)
3. **Prepare the stakeholder deck** →
   [`docs/PRESENTATION_OUTLINE.md`](docs/PRESENTATION_OUTLINE.md) *(slide outline + future roadmap)*
4. **Plan the next model** → check the "Futuristic Roadmap" in the presentation outline.

---

<div align="center">

**Happy Coding!** 🚀

**Maintained by** · Velocity Credit Development Team &nbsp;·&nbsp; **Last Updated** · 2026‑04‑18

</div>
