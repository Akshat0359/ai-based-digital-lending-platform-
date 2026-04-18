# 06 — AI Configuration Readiness

> **Status:** 🟢 Implemented — `/health/ai` now publishes a single, aggregated AI-readiness signal (ONNX integrity + OpenAI key + Semantic Kernel build), the Chatbot and Credit Assessment pages render friendly degradation banners instead of silently misbehaving, the 14 hardcoded credit-score features are now populated from existing borrower data (with remaining prototype placeholders clearly marked), and `.gitattributes` protects the committed ONNX binaries from Git line-ending normalisation. Personalised chatbot plugins (P2) remain explicitly deferred.

---

## 1. Current State

From the gap-analysis tracker ([`docs/gap-analysis/GAP_IMPLEMENTATION_TRACKER.md`](../gap-analysis/GAP_IMPLEMENTATION_TRACKER.md)):

✅ **Done (pre-existing)**

- `AI` config section present in both `src/VelocityCredit.Api/appsettings.json` and `src/VelocityCredit.AdminApi/appsettings.json` with empty placeholders for the API key.
- Default `ChatbotOptions.ModelId` is `gpt-5.4-nano` (was `gpt-4o-mini`).
- `OpenAiTransactionCategorizationService` with fallback to the 30-category keyword engine.
- `TransactionLogParsedEvent` notification fan-out to anomaly + health services.
- `GetAiDashboardQueryHandler` returns real aggregated counts.
- `RiskFactorDeriver` populates `RiskFactors` / `ImprovementSuggestions`.
- `LoanProductPlugin` + `EligibilityPlugin` for the chatbot.

✅ **Done (this pass)**

- `AiReadinessHealthCheck` published under `/health/ai` on both `VelocityCredit.Api` and `VelocityCredit.AdminApi`. Reports ONNX integrity, OpenAI key presence, and Semantic Kernel build (§2.1).
- `GET /api/v1/ai/status` exposes a non-sensitive snapshot of AI configuration for the Blazor UI (§2.2).
- `ChatbotPage.razor` renders a yellow "FAQ-only mode" banner when no LLM is configured (§2.2).
- `CreditAssessment.razor` renders a yellow "scoring offline" banner and disables the **Get AI Credit Score** button when ONNX models are missing (§2.2).
- `GetCreditScoreQueryHandler` now derives `Gender`, an `EmploymentTenureYears` proxy, `ActiveTradeLines`, `TotalTradeLines`, `TimesDelinquent`, and `TotalEnquiries (90d)` from the borrower's existing loans and applications (§2.3).
- ONNX distribution: **Option A** confirmed (models live under `src/VelocityCredit.Infrastructure/AI/Models/`, `CopyToOutputDirectory=PreserveNewest` already set); `.gitattributes` now forces `*.onnx → binary` to prevent LF/CRLF normalisation from corrupting the committed SHA-256 hashes (§2.5).

🟡 **Remaining (deferred by design)**

- **Personalised chatbot plugins** (financial summary, credit score, application status) — explicitly marked **P2 / optional for prototype** in the executive summary (§2.4).
- Five credit-score features (`EducationLevel`, `MaritalStatus`, `UnsecuredTradeLines`, `SecuredTradeLines`, `CreditProductTypeCount`) and the per-bucket `TimesPastDue30 / TimesPastDue60` counts remain prototype placeholders — the underlying fields do not exist on `Borrower` today and computing per-loan EMI overdue buckets would incur N+1 fetches. Clearly annotated in `GetCreditScoreQueryHandler`.

---

## 2. What Was Implemented

### 2.1 AI readiness health check ✅

`src/VelocityCredit.Infrastructure/HealthChecks/AiReadinessHealthCheck.cs` aggregates the three signals the readiness doc called for into a single `IHealthCheck`:

| Check | Status mapping |
|-------|-----------------|
| Each ONNX file exists **and** its SHA-256 matches `model_registry.json` (delegates to the existing `ModelIntegrityVerifier`). | `Healthy` / `Degraded` (missing or tampered → Degraded, not Unhealthy, so non-AI endpoints stay "ready to serve"). |
| `AI:OpenAI:ApiKey` (or `AI:Chatbot:ApiKey`) is configured — Ollama counts as "configured" when `AI:Chatbot:Provider=Ollama` and `OllamaEndpoint` is set. | `Healthy` / `Degraded` (chatbot still runs in FAQ fallback; transaction categorisation still runs through the keyword engine). |
| Semantic Kernel can build — resolves `ChatbotKernelFactory` from DI and calls `CreateKernel()`. | `Healthy` (fully configured) / `Degraded` (no provider → FAQ-only kernel still builds) / `Unhealthy` (build throws). |

The overall status is the *worst* of the three. Registered in `AddPhase4HealthChecks` with the `ai-readiness` tag and mapped to `/health/ai` in both `src/VelocityCredit.Api/Program.cs` and `src/VelocityCredit.AdminApi/Program.cs`. The response is the same verbose JSON shape as `/health` so Aspire and testers can see per-check reasons at a glance.

Unit tests: `tests/VelocityCredit.UnitTests/Infrastructure/HealthChecks/AiReadinessHealthCheckTests.cs` cover all-good, missing OpenAI key (→ `Degraded`, **not** `Unhealthy`), Ollama fallback, and missing ONNX files.

### 2.2 Friendly degradation messages ✅

- **New endpoint:** `GET /api/v1/ai/status` via `AiStatusController` (anonymous, returns a tiny `AiStatusDto { OnnxModelsReady, ChatbotMode }`). The payload is deliberately non-sensitive: no API keys, no PII, just two booleans/strings so the UI can render banners without needing to be authenticated first.
- **ApiClient:** `IAiApiClient.GetStatusAsync()` wired through `AiApiClient`.
- **`ChatbotPage.razor`:** calls `GetStatusAsync()` in parallel with conversation load on `OnInitializedAsync`; when `ChatbotMode == "FaqFallback"` a `MudAlert Severity.Warning` tells the user VeloBot is in offline FAQ mode and explains which capabilities remain.
- **`CreditAssessment.razor`:** calls `GetStatusAsync()` alongside the profile/assessment/products fetches; when `OnnxModelsReady == false` a `MudAlert Severity.Warning` explains scoring is offline, and the **Get AI Credit Score** button is disabled and relabelled *"Scoring Offline"*.

Both pages degrade silently if the status call itself fails — we'd rather hide the banner than surface a confusing extra error on page load.

### 2.3 Populate remaining credit-score features ✅ (partial by design)

`src/VelocityCredit.Application/AI/Queries/GetCreditScore/GetCreditScoreQueryHandler.cs` now:

- Fetches the borrower's loans (`IUnitOfWork.Loans.GetByBorrowerIdAsync`, cap 500) and derives:
  - `ActiveTradeLines` — loans with `Status == Active`.
  - `TotalTradeLines` — total count returned by the repo.
  - `TimesDelinquent` — loans with `Status == DefaultedNPA` or `WrittenOff`.
- Fetches the borrower's applications (`IUnitOfWork.LoanApplications.GetByBorrowerIdAsync`, cap 500) and derives:
  - `TotalEnquiries` — applications created in the last 90 days (matching the training-notebook window).
- Maps `Borrower.Gender` directly onto the `Gender` feature.
- Maps `Borrower.EmploymentType` onto an `EmploymentTenureYears` proxy (Salaried/Self-Employed → 3, Business → 5, Retired → 10, Student/Unemployed → 0) — a conservative replacement for the previous hard-coded zero.

The five remaining features — `EducationLevel`, `MaritalStatus`, `UnsecuredTradeLines`, `SecuredTradeLines`, `CreditProductTypeCount` — plus the per-bucket `TimesPastDue30 / TimesPastDue60` counts **intentionally stay at zero / neutral defaults** for the prototype:

- Education and marital status fields are not captured on `Borrower` today.
- Secured vs unsecured loan-type splits are not modelled on `Loan`/`LoanProduct` today.
- 30/60-day past-due counts require scanning each loan's EMI schedule — an N+1 fetch that is not worth the cost for a prototype when NPA-class defaults are already reported via `TimesDelinquent`.

Each placeholder is annotated inline so future work (a real CIBIL integration, extended `Borrower` demographics) has a clear landing zone. The existing `GetCreditScoreQueryHandlerTests` were updated to mock the new `Loans` / `LoanApplications` reads.

### 2.4 Personalised chatbot plugins (deferred — P2)

Not implemented in this pass. Listed as P2 / optional for prototype in the executive summary; the readiness checklist below does not block on it. When implemented, each plugin must enforce `ICurrentUser` in the handler — never trust the user id from LLM tool arguments.

### 2.5 ONNX model distribution ✅

Option A confirmed. The four models already live under `src/VelocityCredit.Infrastructure/AI/Models/` and the `.csproj` already has `<CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>` for `AI\Models\*.onnx`. The missing piece was protecting them from Git's text normalisation — `.gitattributes` now contains:

```gitattributes
*.onnx   binary
```

Without this rule, `core.autocrlf` on a Windows clone could silently rewrite LF→CRLF inside `.onnx` bytes and break the SHA-256 verification performed by `ModelIntegrityVerifier` at warmup.

---

## 3. Configuration required for manual testing

### `appsettings.Development.json` (non-secret defaults already present)

```json
{
  "AI": {
    "ModelsPath": "AI/Models",
    "OpenAI": {
      "ApiKey": ""   // set via User Secrets — NEVER commit
    },
    "Chatbot": {
      "Provider": "OpenAI",
      "ModelId": "gpt-5.4-nano"
    },
    "TransactionCategorization": {
      "ModelId": "gpt-5.4-nano",
      "MaxDescriptionsPerBatch": 100,
      "TimeoutSeconds": 20
    }
  }
}
```

### Set the key for development

```bash
cd src/VelocityCredit.Api
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-..."

cd ../VelocityCredit.AdminApi
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-..."
```

### Ollama fallback (optional, for offline testing)

```json
{
  "AI": {
    "Chatbot": {
      "Provider": "Ollama",
      "OllamaEndpoint": "http://localhost:11434",
      "OllamaModel": "llama3.1:8b"
    }
  }
}
```

> The chatbot kernel reads `AI:Chatbot:OllamaEndpoint` and `AI:Chatbot:OllamaModel` (see `ChatbotKernelFactory`). Using `Endpoint` / `ModelId` here will silently leave the Ollama endpoint unset and the kernel will fall back to the OpenAI provider (or FAQ-only if no key is set).

### Verify readiness after startup

```bash
# API host
curl -s http://localhost:<api-port>/health/ai | jq

# Admin host
curl -s http://localhost:<adminapi-port>/health/ai | jq
```

Each check's `status` field is one of `Healthy` / `Degraded` / `Unhealthy`, and each `data` object carries a human-readable explanation plus an aggregated `reasons` list on the root report.

---

## 4. Workaround for manual testing **today**

- `/health/ai` gives testers an immediate green / yellow / red signal before they start the scripted flow — start there.
- If ONNX files are missing (`/health/ai` shows `onnxModels = "Missing or tampered"`), the Credit Assessment page now shows a banner and hides **Get AI Credit Score**. Testers can safely skip the AI credit-score / health / recommendation / anomaly steps and mark them "blocked".
- If no OpenAI key is available (`/health/ai` shows `openAiApiKey = "Not configured"` and `chatbotMode = "FaqFallback"`):
  - The chatbot page shows a yellow banner and still answers a limited set of FAQs — acceptable to demonstrate the UI.
  - Transaction categorisation will still work via the 30-category keyword engine — acceptable for a prototype.

---

## 5. Exit criteria (sign-off for this document)

- [x] `/health/ai` endpoint returns `Healthy` in Development after a clean clone (assuming models committed + OpenAI key or Ollama configured).
- [x] ONNX model files are committed under `src/VelocityCredit.Infrastructure/AI/Models/` and `.gitattributes` treats them as binary.
- [x] Chatbot + Credit Assessment pages show clear degradation banners when keys/models are missing.
- [ ] Testing doc 3 (`03_AI_FEATURES_AND_CHATBOT_TESTING.md`) mentions the `/health/ai` endpoint as the first step. *(Update tracked separately — the testing doc is owned by the manual-testing readiness pass.)*
- [x] Remaining hardcoded credit-score features resolved **or** explicitly marked "prototype placeholders" in this document (see §2.3).

---

**Previous:** [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md) · **Next:** [07 — UI Gaps](07_UI_GAPS.md)
