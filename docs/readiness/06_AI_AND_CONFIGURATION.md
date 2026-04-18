# 06 — AI Configuration Readiness

> **Status:** 🟢 Implemented — `/health/ai` now publishes a single, aggregated AI-readiness signal (ONNX integrity + OpenAI key + Semantic Kernel build) with a shared memoised cache in front of the ONNX SHA-256 check so routine probes stay cheap, the Chatbot and Credit Assessment pages render friendly degradation banners instead of silently misbehaving, the 14 hardcoded credit-score features are now populated from existing borrower data (with remaining prototype placeholders clearly marked and `Gender.Other` clamped to the model's binary-trained domain), personalised chatbot plugins surface the signed-in borrower's profile / applications / active loans / latest credit score, and `.gitattributes` protects the committed ONNX binaries from Git line-ending normalisation.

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
- `ModelIntegrityCache` memoises `ModelIntegrityVerifier.VerifyAllModels()` and is shared between `/health/ai`, `/api/v1/ai/status`, and the startup warmup, so repeated probes don't re-hash tens-of-MB ONNX files on every request. Invalidates on file length / timestamp change, with a short debounce window to avoid stat storms (§2.1).
- `GET /api/v1/ai/status` exposes a non-sensitive snapshot of AI configuration for the Blazor UI (§2.2).
- `ChatbotPage.razor` renders a yellow "FAQ-only mode" banner when no LLM is configured (§2.2).
- `CreditAssessment.razor` renders a yellow "scoring offline" banner and disables the **Get AI Credit Score** button when ONNX models are missing (§2.2).
- `GetCreditScoreQueryHandler` now derives `Gender` (clamped to the model's binary-trained 0/1 domain — `Gender.Other` → 0), an `EmploymentTenureYears` proxy, `ActiveTradeLines`, `TotalTradeLines`, `TimesDelinquent`, and `TotalEnquiries (90d)` from the borrower's existing loans and applications (§2.3).
- `BorrowerProfilePlugin` (Semantic Kernel) bridges the chatbot to the signed-in borrower's data — profile summary, recent applications, active loans, and latest credit-score assessment — with `ICurrentUser` enforcement server-side (the LLM never supplies a user id as a tool argument). The **Chatbot** page surfaces suggestion chips for each personalised question when the LLM is available (§2.4).
- ONNX distribution: **Option A** confirmed (models live under `src/VelocityCredit.Infrastructure/AI/Models/`, `CopyToOutputDirectory=PreserveNewest` already set); `.gitattributes` now forces `*.onnx → binary` to prevent LF/CRLF normalisation from corrupting the committed SHA-256 hashes (§2.5).

🟡 **Remaining (deferred by design)**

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

The ONNX SHA-256 check goes through `ModelIntegrityCache` (a thin memoisation wrapper on `ModelIntegrityVerifier`), so `/health/ai`, `/api/v1/ai/status`, and the startup warmup all share a single cached verification. The cache invalidates as soon as any tracked model file's length or last-write timestamp changes, and falls back to re-hashing on the next probe; a short debounce window prevents stat storms when the endpoint is polled aggressively. Failures are cached the same way so a missing file does not re-throw the expensive path on every probe.

Unit tests: `tests/VelocityCredit.UnitTests/Infrastructure/HealthChecks/AiReadinessHealthCheckTests.cs` cover all-good, missing OpenAI key (→ `Degraded`, **not** `Unhealthy`), Ollama fallback, and missing ONNX files. `tests/VelocityCredit.UnitTests/Infrastructure/AI/Security/ModelIntegrityCacheTests.cs` cover the cache-hit / file-change / debounce / failure-cached paths.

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
- Maps `Borrower.Gender` onto the `Gender` feature, **clamped to the model's trained 0/1 domain** — `Male → 0`, `Female → 1`, `Other → 0` (majority class). The training distribution is binary; feeding `2` for `Gender.Other` would be out-of-domain and could destabilise the model's output for that user segment. Documented in `GetCreditScoreQueryHandler.NormalizeGenderForModel` and covered by a `Theory` test.
- Maps `Borrower.EmploymentType` onto an `EmploymentTenureYears` proxy (Salaried/Self-Employed → 3, Business → 5, Retired → 10, Student/Unemployed → 0) — a conservative replacement for the previous hard-coded zero.

The five remaining features — `EducationLevel`, `MaritalStatus`, `UnsecuredTradeLines`, `SecuredTradeLines`, `CreditProductTypeCount` — plus the per-bucket `TimesPastDue30 / TimesPastDue60` counts **intentionally stay at zero / neutral defaults** for the prototype:

- Education and marital status fields are not captured on `Borrower` today.
- Secured vs unsecured loan-type splits are not modelled on `Loan`/`LoanProduct` today.
- 30/60-day past-due counts require scanning each loan's EMI schedule — an N+1 fetch that is not worth the cost for a prototype when NPA-class defaults are already reported via `TimesDelinquent`.

Each placeholder is annotated inline so future work (a real CIBIL integration, extended `Borrower` demographics) has a clear landing zone. The existing `GetCreditScoreQueryHandlerTests` were updated to mock the new `Loans` / `LoanApplications` reads.

### 2.4 Personalised chatbot plugins ✅

`src/VelocityCredit.Infrastructure/AI/Chatbot/Plugins/BorrowerProfilePlugin.cs` registers four Semantic Kernel functions (wired in `ChatbotKernelFactory` under the `BorrowerProfile` plugin):

| Function | What it returns |
|----------|-----------------|
| `get_my_profile_summary` | KYC status, age, employment type, monthly income, existing EMI, DTI, CIBIL score. Never exposes PAN / Aadhaar / phone / email. |
| `get_my_loan_applications` | The five most recent loan applications — application number, requested amount, tenure, effective status. |
| `get_my_active_loans` | Active (disbursed) loans — loan number, outstanding balance, EMI, next EMI due date, overdue EMI count. |
| `get_my_latest_credit_score` | Most recent `CreditAssessment` — VelocityScore, risk level, default probability, assessed-at timestamp; guides the user to the Credit Assessment page when no assessment exists. |

**Security model.** Every function resolves the borrower from `ICurrentUser` on the server — the LLM never supplies a user id / borrower id as a tool argument. Unauthenticated callers get a polite sign-in prompt and the repositories are never touched (enforced by a unit test). Error paths return a friendly message instead of leaking exception details.

The **Chatbot** page surfaces the four personalised questions as suggestion chips ("My profile", "My applications", "My active loans", "My credit score") when the LLM provider is configured; the chips are hidden in FAQ-only mode because the fallback doesn't invoke Kernel plugins.

Unit tests: `tests/VelocityCredit.UnitTests/Infrastructure/AI/Chatbot/Plugins/BorrowerProfilePluginTests.cs` — authentication guard, PII redaction, CIBIL-missing / income-zero edge cases, empty-state guidance, and repo-query shape.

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

Each check's `status` field is one of `Healthy` / `Degraded` / `Unhealthy`. The `data` object on the `ai-readiness` entry carries the per-signal explanations plus an aggregated `reasons` list:

```jsonc
// GET /health/ai — shape (abridged)
{
  "status": "Degraded",
  "totalDuration": "…",
  "entries": {
    "ai-readiness": {
      "status": "Degraded",
      "description": "AI is running with reduced functionality: …",
      "data": {
        "onnxModels": "Verified",
        "onnxModelsPath": "AI/Models",
        "openAiApiKey": "Not configured",
        "semanticKernel": "FAQ-only (no provider configured)",
        "chatbotMode": "FaqFallback",   // also "OpenAI" or "Ollama" when configured
        "reasons": [
          "AI:OpenAI:ApiKey is not configured — chatbot runs in FAQ-only fallback …",
          "Semantic Kernel is running in FAQ-only mode because no chat-completion provider is configured"
        ]
      }
    }
  }
}
```

---

## 4. Workaround for manual testing **today**

- `/health/ai` gives testers an immediate green / yellow / red signal before they start the scripted flow — start there.
- If ONNX files are missing (`/health/ai` shows `onnxModels = "Missing or tampered"`), the Credit Assessment page now shows a banner and disables **Get AI Credit Score**. Testers can safely skip the AI credit-score / health / recommendation / anomaly steps and mark them "blocked".
- If no OpenAI key is available (`/health/ai` shows `openAiApiKey = "Not configured"` and the `ai-readiness` entry's data includes `chatbotMode = "FaqFallback"`):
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
