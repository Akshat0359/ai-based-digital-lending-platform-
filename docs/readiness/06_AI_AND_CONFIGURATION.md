# 06 — AI Configuration Readiness

> **Status:** 🟡 Mixed — Phase 4 AI plumbing (ONNX + Semantic Kernel + GPT categorisation) is largely built per `GAP_IMPLEMENTATION_TRACKER.md`, but the prototype still requires explicit configuration and a few promised plugins to be testable end-to-end.

---

## 1. Current State

From the gap-analysis tracker ([`docs/gap-analysis/GAP_IMPLEMENTATION_TRACKER.md`](../gap-analysis/GAP_IMPLEMENTATION_TRACKER.md)):

✅ **Done**

- `AI` config section present in both `src/VelocityCredit.Api/appsettings.json` and `src/VelocityCredit.AdminApi/appsettings.json` with empty placeholders for the API key.
- Default `ChatbotOptions.ModelId` is `gpt-5.4-nano` (was `gpt-4o-mini`).
- `OpenAiTransactionCategorizationService` with fallback to the 30-category keyword engine.
- `TransactionLogParsedEvent` notification fan-out to anomaly + health services.
- `GetAiDashboardQueryHandler` returns real aggregated counts.
- `RiskFactorDeriver` populates `RiskFactors` / `ImprovementSuggestions`.
- `LoanProductPlugin` + `EligibilityPlugin` for the chatbot.

🟡 **Still open for prototype readiness**

- **ONNX model files** (`credit_scoring_v1.onnx`, `financial_health_v3_rf_processed_input.onnx`, `anomaly_detection_v1.onnx`, `loan_recommendation_v1.onnx`) must be present at runtime under `AI:ModelsPath`. The AI warmup service logs clearly on missing files — but the behaviour is "endpoint returns 500" rather than a friendly "AI disabled" message.
- **OpenAI API key** (`AI:OpenAI:ApiKey`) must be configured via User Secrets or env var. If missing, the chatbot silently degrades to FAQ-only mode and GPT categorisation falls back to keyword matching. This is a **silent degradation** that testers may not notice.
- **Credit-score features partially hardcoded** (per `GAP_03 §2.1`) — 14 of 18 features still use placeholder values. Not a blocker for the prototype, but results are not as accurate as they look.
- **Personalised chatbot plugins** (financial summary, credit score, application status) — listed as P2 in the gap executive summary; not yet implemented.
- **`AiModelWarmupService`** pre-loads models but there is no health-check failure when they're missing.

---

## 2. What Remains to Implement

### 2.1 AI readiness health check (P0 for prototype)

Add `AiReadinessHealthCheck` to `VelocityCredit.Infrastructure` that reports:

| Check | Status |
|-------|--------|
| Each ONNX file exists + SHA-256 matches registry | `Healthy` / `Degraded` |
| `AI:OpenAI:ApiKey` configured | `Healthy` / `Degraded` (not `Unhealthy` — the chatbot still works in fallback) |
| Semantic Kernel build succeeded | `Healthy` / `Unhealthy` |

Publish it under `/health/ai` and surface it in the Aspire dashboard. The moment a tester starts Aspire they should see a clear green / yellow / red indicator for AI.

### 2.2 Friendly degradation messages (P1)

- When OpenAI key is missing and the user opens `ChatbotPage.razor`, display a yellow banner: *"AI chatbot is running in FAQ-only mode. Set `AI:OpenAI:ApiKey` to enable GPT-5.4-Nano responses."*
- When an ONNX model is missing and a user visits `CreditAssessment.razor`, display a yellow banner and hide the "Generate Score" button.

### 2.3 Populate remaining credit-score features (P1)

- Per `GAP_03 §2.1`, finish populating the 14 hardcoded features inside `GetCreditScoreQueryHandler`:
  - Borrower demographic fields (age-derived, employment-tenure, residence-tenure).
  - Existing-debt obligations (sum of active EMIs).
  - Recent application velocity (count of applications in the last 30/90 days).
- This is a purely data-binding task — the ONNX model already accepts them.

### 2.4 Personalised chatbot plugins (P2 — optional for prototype)

- `FinancialSummaryPlugin` — reads the borrower's latest `FinancialStatement` (expanded-category breakdown) and answers "what did I spend on groceries last month?".
- `CreditScorePlugin` — returns the latest `CreditAssessment` for the signed-in user.
- `ApplicationStatusPlugin` — returns the status + timeline of the user's most recent `LoanApplication`.

Each plugin must enforce `ICurrentUser` in the handler — never trust the user id from the LLM tool arguments.

### 2.5 ONNX model distribution (P0)

- Decide how models are obtained:
  - **Option A:** commit them to the repo under `src/VelocityCredit.Infrastructure/AI/Models/` (simplest, large-ish binaries).
  - **Option B:** download them at first run from a configured URL with hash verification.
- For the prototype, Option A is simpler; make sure `.gitattributes` marks them as `binary` and `Copy to output` is set in the `.csproj`.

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

---

## 4. Workaround for manual testing **today**

- If ONNX files are missing, the testing plan should **skip** the AI credit-score / health / recommendation / anomaly steps and call them out as "blocked" in the run summary.
- If no OpenAI key is available:
  - Chatbot will still answer a limited set of FAQs — acceptable to demonstrate the UI.
  - Transaction categorisation will still work via the 30-category keyword engine — acceptable for a prototype. Output quality will be lower than GPT (noted in gap executive summary §"Approach Change").

---

## 5. Exit criteria (sign-off for this document)

- [ ] `/health/ai` endpoint returns Healthy in Development after a clean clone.
- [ ] ONNX model files are either committed or downloadable via a documented command.
- [ ] Chatbot + Credit Assessment pages show clear degradation banners when keys/models are missing.
- [ ] Testing doc 3 (`03_AI_FEATURES_AND_CHATBOT_TESTING.md`) mentions the `/health/ai` endpoint as the first step.
- [ ] Remaining 14 hardcoded credit-score features resolved **or** explicitly marked "prototype placeholders" in the testing doc.

---

**Previous:** [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md) · **Next:** [07 — UI Gaps](07_UI_GAPS.md)
