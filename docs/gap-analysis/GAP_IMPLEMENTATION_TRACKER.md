# Gap Analysis — Implementation Progress Tracker

> **Scope of this tracker:** Tracks the implementation progress of the three focused items from the current work order:
> 1. Add AI config to `appsettings.json`
> 2. Implement GPT Categorization Service
> 3. Update keyword engine to 30 categories (fallback)
>
> Context documents: [`GAP_00_EXECUTIVE_SUMMARY`](./GAP_00_EXECUTIVE_SUMMARY.md), [`GAP_01_TRANSACTION_LOG_ANALYZER`](./GAP_01_TRANSACTION_LOG_ANALYZER.md), [`GAP_04_AI_CHATBOT_OPENAI`](./GAP_04_AI_CHATBOT_OPENAI.md).
>
> **Last updated:** 2026-04-17 (upload orchestration + AI-lending linkage update)

---

## Legend

| Symbol | Meaning |
|--------|---------|
| ✅ | Completed |
| 🔄 | In progress |
| ⏳ | Not started (planned) |
| ⛔ | Blocked |
| ➖ | Out of scope for this work order (tracked only for visibility) |

---

## 1. High-Level Status

| # | Work Item | Target Gap Reference | Status |
|---|----------|----------------------|--------|
| 1 | AI configuration section in `appsettings.json` (API + AdminApi) | [GAP_04 §2.1](./GAP_04_AI_CHATBOT_OPENAI.md#21--no-ai-configuration-in-appsettings-files) | ✅ |
| 1a | Default `ChatbotOptions.ModelId` updated to `gpt-5.4-nano` | [GAP_04 §2.2](./GAP_04_AI_CHATBOT_OPENAI.md#22--default-model-id-needs-update-to-gpt-54-nano) | ✅ |
| 1b | New `TransactionCategorizationOptions` + shared `OpenAIOptions` | [GAP_04 §2.3](./GAP_04_AI_CHATBOT_OPENAI.md#23--gpt-based-transaction-categorization-service-new) | ✅ |
| 2 | `ITransactionCategorizationAiService` contract + DTOs (Application) | [GAP_01 §2A.5](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a5--gpt-categorization-service--technical-specification) | ✅ |
| 2a | 30-category taxonomy constant (Application) | [GAP_01 §2A.2](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a2--expanded-category-taxonomy) | ✅ |
| 2b | `OpenAiTransactionCategorizationService` (Infrastructure) | [GAP_01 §3.4](./GAP_01_TRANSACTION_LOG_ANALYZER.md#34-gpt-categorization-service-not-yet-implemented) | ✅ |
| 2c | DI registration in `AddPhase4AiServices()` | [GAP_01 §3.4](./GAP_01_TRANSACTION_LOG_ANALYZER.md#34-gpt-categorization-service-not-yet-implemented) | ✅ |
| 3 | Expand keyword engine to 30 categories (fallback) | [GAP_01 §3.5](./GAP_01_TRANSACTION_LOG_ANALYZER.md#35-keyword-based-engine-needs-role-change) | ✅ |
| 3a | Credit/debit aware disambiguation in keyword engine | [GAP_01 §2A.1](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a1--how-it-works) | ✅ |
| 3b | `IsLikelyRecurring` signal in keyword result (parity with GPT contract) | [GAP_01 §2A.3](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a3--how-gpt-categories-enhance-recurrence-detection) | ✅ |
| 4 | Unit tests for new/updated components | [GAP_01 §4](./GAP_01_TRANSACTION_LOG_ANALYZER.md#4-test-coverage-gaps) | ✅ |
| 5 | README / docs updates | — | ✅ |
| 6 | Auto-regenerate `FinancialStatement` after manual category override | [GAP_02 §2.2](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) | ✅ |
| 7 | `TransactionLogParsedEvent` + MediatR notification handler (auto-run anomaly + health on parse) | [GAP_05 §3.2](./GAP_05_ORCHESTRATION_DESIGN.md) | ✅ |
| 8 | `GetAiDashboardQueryHandler` aggregates live counts from each AI module | [GAP_03 §2.4](./GAP_03_AI_LOAN_DECISIONS.md) | ✅ |
| 9 | `RiskFactorDeriver` → populated `RiskFactors` / `ImprovementSuggestions` on credit assessment | [GAP_03 §2.5](./GAP_03_AI_LOAN_DECISIONS.md) | ✅ |
| 10 | Chatbot `LoanProductPlugin` + `EligibilityPlugin` (chatbot ↔ lending) | [GAP_04 §2.4](./GAP_04_AI_CHATBOT_OPENAI.md) | ✅ |

---

## 2. Detailed Task Breakdown

### Task 1 — AI Configuration in `appsettings.json`

| Sub-task | File(s) | Status | Notes |
|----------|---------|--------|-------|
| Add `AI` section (non-secret values) | `src/VelocityCredit.Api/appsettings.json` | ✅ | Includes `OpenAI.ApiKey=""` placeholder, `Chatbot`, `TransactionCategorization`, `ModelsPath`, and ONNX model filenames |
| Add `AI` section | `src/VelocityCredit.AdminApi/appsettings.json` | ✅ | Mirrors API config |
| Document User Secrets / env var overrides | `README.md` / `docs/` | ✅ | `AI:OpenAI:ApiKey` is the **shared** secret |
| Add `OpenAIOptions` (shared API key) | `src/VelocityCredit.Infrastructure/Options/AiOptions.cs` | ✅ | New options class |
| Add `TransactionCategorizationOptions` | `src/VelocityCredit.Infrastructure/Options/AiOptions.cs` | ✅ | ModelId, MaxTokens, Temperature, TimeoutSeconds, MaxDescriptionsPerBatch |
| Update `ChatbotOptions.ModelId` default → `gpt-5.4-nano` | `src/VelocityCredit.Infrastructure/Options/AiOptions.cs` | ✅ | Keeps backward compat |
| Chatbot kernel falls back to shared `AI:OpenAI:ApiKey` | `src/VelocityCredit.Infrastructure/AI/Chatbot/ChatbotKernelFactory.cs` | ✅ | Resolution order: `Chatbot.ApiKey` → `OpenAI.ApiKey` |

**Security note:** the actual OpenAI API key is **not** committed. Values in `appsettings*.json` are placeholders only. Real keys are configured via:

```bash
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-..."
# or
export AI__OpenAI__ApiKey="sk-..."
```

### Task 2 — GPT Categorization Service

| Sub-task | File(s) | Status | Notes |
|----------|---------|--------|-------|
| `ITransactionCategorizationAiService` interface | `src/VelocityCredit.Application/Abstractions/AI/ITransactionCategorizationAiService.cs` | ✅ | Returns `null` on failure to trigger fallback |
| `TransactionDescriptionInput` record | (same file) | ✅ | `(Description, IsCredit)` |
| `GptCategorizationResult` record | (same file) | ✅ | Category, SubCategory, Confidence, IsLikelyRecurring, IsIncome |
| 30-category taxonomy constant | `src/VelocityCredit.Application/Analytics/TransactionCategoryTaxonomy.cs` | ✅ | Shared between GPT service, keyword engine, and future statement generator |
| `OpenAiTransactionCategorizationService` | `src/VelocityCredit.Infrastructure/AI/Services/OpenAiTransactionCategorizationService.cs` | ✅ | Uses Semantic Kernel + OpenAI JSON mode; deduplicates inputs; applies batch size limit; timeout-aware |
| DI registration | `src/VelocityCredit.Infrastructure/DependencyInjection.cs` | ✅ | Singleton (stateless, thread-safe) |

### Task 3 — Keyword Engine — Expand to 30 Categories (Fallback)

| Sub-task | File(s) | Status | Notes |
|----------|---------|--------|-------|
| Expand categories to full 30-entry taxonomy | `src/VelocityCredit.Application/Analytics/TransactionCategorizationEngine.cs` | ✅ | Uses category names from `TransactionCategoryTaxonomy` |
| Credit/debit aware rules (ambiguous terms) | (same file) | ✅ | `Categorise(description, isCredit)` — uses flag to disambiguate `INTEREST`, `INSURANCE`, `FD`, etc. |
| `IsLikelyRecurring` flag | (same file) | ✅ | Parity with GPT contract, based on inherently recurring category list |
| Keep existing `Categorise(description)` overload | (same file) | ✅ | Backward compatibility; defaults `isCredit = false` (expense) |
| Update tests for expanded taxonomy | `tests/VelocityCredit.UnitTests/Application/Analytics/TransactionCategorizationEngineTests.cs` | ✅ | Verify new category names, credit/debit disambiguation, `IsLikelyRecurring` |

### Task 4 — Unit Tests

| Component | Test File | Status |
|-----------|-----------|--------|
| 30-category taxonomy (counts + uniqueness) | `tests/VelocityCredit.UnitTests/Application/Analytics/TransactionCategoryTaxonomyTests.cs` | ✅ |
| `OpenAiTransactionCategorizationService` — not configured returns `null` | `tests/VelocityCredit.UnitTests/Infrastructure/AI/Services/OpenAiTransactionCategorizationServiceTests.cs` | ✅ |
| `OpenAiTransactionCategorizationService` — empty input returns empty list | (same) | ✅ |
| `OpenAiTransactionCategorizationService` — dedup logic | (same) | ✅ |
| `OpenAiTransactionCategorizationService` — invalid JSON returns `null` | (same) | ✅ |
| Expanded keyword engine category mapping | updated `TransactionCategorizationEngineTests` | ✅ |

### Task 5 — README / Docs Updates

| Doc | Status | Notes |
|-----|--------|-------|
| Root `README.md` | ✅ | New "AI & OpenAI Integration" subsection (config + keys + GPT categorization summary) |
| This tracker (`GAP_IMPLEMENTATION_TRACKER.md`) | ✅ | Kept up-to-date as work progresses |

---

## 3. Out of Scope (tracked only)

These are documented in the gap analysis but are **not** part of this work order — listed for visibility so the next iteration can pick them up.

| Item | Status | Reference |
|------|--------|-----------|
| `UploadTransactionLogCommandHandler` end-to-end implementation | ✅ | [GAP_01 §2](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2-the-critical-gap--uploadtransactionlogcommandhandler) |
| `FinancialStatementGenerator` expanded-category breakdowns | ➖ | [GAP_02 §2.3](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) |
| Link `CreditAssessment` → `LoanApplication` | ✅ | [GAP_03 §2.3](./GAP_03_AI_LOAN_DECISIONS.md) |
| Additional chatbot plugins (`LoanProductPlugin`, `EligibilityPlugin`, …) | ➖ | [GAP_04 §2.4](./GAP_04_AI_CHATBOT_OPENAI.md) |
| Cross-module orchestration (domain events, TransactionLogParsed) | ➖ | [GAP_05](./GAP_05_ORCHESTRATION_DESIGN.md) |

---

## 4. Verification Checklist

- [x] `dotnet build` succeeds with **0 errors**
- [x] `dotnet test` — all existing tests remain green (1990 passed, 1 skipped)
- [x] New unit tests added for GPT service, taxonomy, and updated keyword engine are green
- [x] No real OpenAI API keys committed
- [ ] `parallel_validation` (code review + CodeQL) run and feedback addressed
