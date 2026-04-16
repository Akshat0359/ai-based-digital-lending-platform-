# GAP 04 — AI Chatbot & OpenAI API Integration

> **Priority:** 🟡 High — Chatbot service is functional with Semantic Kernel but needs configuration, model update, and richer plugins. Additionally, OpenAI is now used for **transaction categorization** as the primary categorization method.  
> **Requirement:** "Integrate an AI chatbot (API key required) for user interaction"  
> **LLM Target:** OpenAI GPT-5.4 Nano  
> **Current Status:** Chatbot works with OpenAI API + Ollama fallback, but is configured for `gpt-4o-mini` by default, has only 2 plugins (EMI Calculator + FAQ), and the `AI` config section is missing from all `appsettings.json` files. The new GPT-based transaction categorization service (see [GAP_01 §2A](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a--gpt-based-transaction-categorization-direct-approach)) also requires OpenAI API access.

---

## 1. What Is Already Built

### 1.1 Semantic Kernel Chatbot Service — ✅ Functional

**File:** `src/VelocityCredit.Infrastructure/AI/Chatbot/SemanticKernelChatbotService.cs` (153 lines)

- Uses Microsoft Semantic Kernel `1.74.0` (central package version in `Directory.Packages.props`)
- Supports OpenAI API and Ollama (OpenAI-compatible endpoint)
- System prompt configured for Indian lending context (₹ currency, CIBIL scores, etc.)
- Automatic function calling via `FunctionChoiceBehavior.Auto()`
- Graceful fallback to FAQ when LLM API is unavailable
- Tool usage tracking (records which plugins were invoked)
- Exception handling for `HttpRequestException` (API down) and general errors

### 1.2 Kernel Factory — ✅ Functional

**File:** `src/VelocityCredit.Infrastructure/AI/Chatbot/ChatbotKernelFactory.cs` (85 lines)

- `IsChatCompletionConfigured` property — returns `true` when Ollama endpoint or OpenAI API key is set
- `CreateKernel()` — builds a Semantic Kernel instance with chat completion + plugins
- Provider routing: Ollama first (if configured), then OpenAI, then graceful degradation

### 1.3 Existing Plugins — ✅ 2 of 2 Functional

| Plugin | File | SK Function | What It Does |
|--------|------|-------------|--------------|
| `EmiCalculatorPlugin` | `src/VelocityCredit.Infrastructure/AI/Chatbot/Plugins/EmiCalculatorPlugin.cs` | `calculate_emi` | Calculates EMI, total payable, total interest using `P × r × (1+r)^n / ((1+r)^n - 1)` |
| `FaqPlugin` | `src/VelocityCredit.Infrastructure/AI/Chatbot/Plugins/FaqPlugin.cs` | `search_faq` | 15 FAQ entries covering CIBIL, documents, rates, processing times, prepayment, etc. |

### 1.4 Chat API & Persistence — ✅ Complete

**File:** `src/VelocityCredit.Api/Controllers/ChatbotController.cs` (115 lines)

| Endpoint | Method | Handler |
|----------|--------|---------|
| `/api/v1/chatbot/message` | POST | `SendChatMessageQueryHandler` — Creates/continues conversation, calls `IChatbotService.ChatAsync()`, persists messages |
| `/api/v1/chatbot/conversations` | GET | `GetChatConversationsQueryHandler` — Lists user's conversations (paginated) |
| `/api/v1/chatbot/conversations/{id}/messages` | GET | `GetChatMessagesQueryHandler` — Returns messages for a conversation |

**Domain Entities:**
- `ChatConversation` — `src/VelocityCredit.Domain/Entities/AI/ChatConversation.cs` (max 100 messages, 50 active per user)
- `ChatMessage` — `src/VelocityCredit.Domain/Entities/AI/ChatMessage.cs` (user: 4000 chars, assistant: 8000 chars, tracks tokens used)

### 1.5 Configuration Structure — ✅ Options Class Exists

**File:** `src/VelocityCredit.Infrastructure/Options/AiOptions.cs`, `ChatbotOptions` (lines 79-97)

```csharp
public sealed class ChatbotOptions
{
    public string Provider { get; set; } = "OpenAI";
    public string ModelId { get; set; } = "gpt-4o-mini";    // ← Needs update
    public string? ApiKey { get; set; }
    public int MaxTokens { get; set; } = 1024;
    public float Temperature { get; set; } = 0.3f;
    public int MaxMessagesPerConversation { get; set; } = 100;
    public int MaxConversationsPerUser { get; set; } = 50;
    public string? OllamaEndpoint { get; set; }
    public string? OllamaModel { get; set; }
}
```

### 1.6 Test Coverage — ✅ Good

- `ChatbotServiceTests` — Configured + unconfigured scenarios
- `EmiCalculatorPluginTests` — Formula validation
- `FaqPluginTests` — Keyword matching accuracy
- `SendChatMessageQueryValidator` — Aadhaar PII detection, length limits

---

## 2. Gaps to Close

### 2.1 🔴 No AI Configuration in appsettings Files

**Current state of all checked appsettings files:**

| File | Has `AI` section? |
|------|-------------------|
| `src/VelocityCredit.Api/appsettings.json` | ❌ No |
| `src/VelocityCredit.Api/appsettings.Development.json` | ❌ No |
| `src/VelocityCredit.AdminApi/appsettings.json` | ❌ No |

**Impact:** Without the `AI` section:
- `ChatbotOptions.ApiKey` is `null` → chatbot falls back to FAQ-only mode (note: API key will migrate from `AI:Chatbot:ApiKey` to shared `AI:OpenAI:ApiKey`)
- `ChatbotOptions.ModelId` defaults to `gpt-4o-mini` instead of `gpt-5.4-nano`
- ONNX `ModelsPath` uses default `"AI/Models"` (happens to be correct, but should be explicit)
- **NEW:** GPT-based transaction categorization service cannot function without an API key — uploads will always fall back to the keyword-based engine

**Required:** Add an `AI` configuration section to `appsettings.json` (with a placeholder for the API key) and a developer-friendly example. **The actual API key must NOT be committed to source control.** Use .NET User Secrets or environment variables.

**Proposed `appsettings.json` addition (non-secret values only):**

```json
{
  "AI": {
    "ModelsPath": "AI/Models",
    "OpenAI": {
      "ApiKey": ""
    },
    "Chatbot": {
      "Provider": "OpenAI",
      "ModelId": "gpt-5.4-nano",
      "MaxTokens": 1024,
      "Temperature": 0.3
    },
    "TransactionCategorization": {
      "ModelId": "gpt-5.4-nano",
      "MaxTokens": 4096,
      "Temperature": 0.1,
      "TimeoutSeconds": 30,
      "MaxDescriptionsPerBatch": 100
    },
    "CreditScoring": {
      "ModelFileName": "credit_scoring_v1.onnx"
    },
    "FinancialHealth": {
      "ModelFileName": "financial_health_v3_rf_processed_input.onnx"
    },
    "AnomalyDetection": {
      "ModelFileName": "anomaly_detection_v1.onnx"
    },
    "LoanRecommendation": {
      "ModelFileName": "loan_recommendation_v1.onnx"
    }
  }
}
```

**API Key Configuration (documented but not in source):**

```bash
# Option 1: .NET User Secrets (Development)
cd src/VelocityCredit.Api
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-your-openai-key-here"

# This shared API key is used by both chatbot and transaction categorization.
# Option 2: Environment Variable (Production / CI)
export AI__OpenAI__ApiKey="sk-your-openai-key-here"
```

### 2.2 🔴 Default Model ID Needs Update to GPT-5.4 Nano

**File:** `src/VelocityCredit.Infrastructure/Options/AiOptions.cs`, line 85

```csharp
public string ModelId { get; set; } = "gpt-4o-mini";    // Current default
```

**Required change:**

```csharp
public string ModelId { get; set; } = "gpt-5.4-nano";   // Target model
```

This also needs to be reflected in:
- `appsettings.json` AI section (see 2.1 above)
- System prompt (optional — current prompt is model-agnostic)
- Documentation
- Transaction categorization service configuration

**GPT-5.4 Nano characteristics relevant to this integration:**
- 272K–400K context window — sufficient for full FAQ + conversation history + tool definitions + batch transaction categorization (200+ descriptions)
- Full function calling support — critical for Semantic Kernel plugins
- Streaming and tool use supported
- Cost: ~$0.20/M input tokens, ~$1.25/M output tokens
- **JSON mode support** — essential for structured transaction categorization responses

### 2.3 🔴 GPT-Based Transaction Categorization Service (NEW)

> **This is a new integration point for OpenAI.** See [GAP_01 §2A](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a--gpt-based-transaction-categorization-direct-approach) for the full categorization specification.

**Current State:** No GPT-based transaction categorization exists. The `TransactionCategorizationEngine` uses keyword matching only.

**What Needs to Be Built:**

1. **`ITransactionCategorizationAiService` interface** — Application layer contract for GPT-based categorization
2. **`OpenAiTransactionCategorizationService` implementation** — Infrastructure layer service that:
   - Accepts a list of unique `(Description, IsCredit)` pairs
   - Constructs a prompt including the full 30-category taxonomy
   - Calls OpenAI GPT-5.4 Nano with JSON mode for structured responses
   - Parses the response into `GptCategorizationResult` objects
   - Handles errors gracefully (returns `null` to trigger keyword fallback)

3. **`TransactionCategorizationOptions` configuration** — New options class for categorization-specific settings:

```csharp
public sealed class TransactionCategorizationOptions
{
    /// <summary>OpenAI model to use for categorization. Defaults to GPT-5.4 Nano.</summary>
    public string ModelId { get; set; } = "gpt-5.4-nano";
    
    /// <summary>Max tokens for the categorization response.</summary>
    public int MaxTokens { get; set; } = 4096;
    
    /// <summary>Temperature for categorization (lower = more deterministic).</summary>
    public float Temperature { get; set; } = 0.1f;
    
    /// <summary>Timeout in seconds for the API call.</summary>
    public int TimeoutSeconds { get; set; } = 30;
    
    /// <summary>Maximum unique descriptions per API call batch.</summary>
    public int MaxDescriptionsPerBatch { get; set; } = 100;
}
```

4. **DI Registration** — Register in `AddPhase4AiServices()` alongside the chatbot service

5. **Shared API Key** — The categorization service reuses the same OpenAI API key as the chatbot (`AI:OpenAI:ApiKey`). This simplifies configuration — a single key enables both chatbot and transaction categorization.

**Key Differences from Chatbot Integration:**

| Aspect | Chatbot | Transaction Categorization |
|--------|---------|---------------------------|
| **Interaction pattern** | Conversational (multi-turn) | Single-shot batch request |
| **Response format** | Free-text + function calls | Structured JSON array |
| **Temperature** | 0.3 (some creativity) | 0.1 (highly deterministic) |
| **Max tokens** | 1024 (short responses) | 4096 (large batch responses) |
| **Fallback** | FAQ-only mode | Keyword-based engine |
| **Frequency** | Per user message | Per file upload |
| **Uses Semantic Kernel?** | Yes (SK plugins) | Optional (can use raw OpenAI client or SK) |

### 2.4 🟡 Missing Chatbot Plugins (Planned in Phase 4 Docs, Not Implemented)

The Phase 4 plan documents (`docs/PhasePlans/Phase4PartialPlan/03-AIChatbot.md`) describe 4 plugins. Only 2 exist:

| Plugin | Status | Priority | Purpose |
|--------|--------|----------|---------|
| `EmiCalculatorPlugin` | ✅ Implemented | — | Calculate EMI from principal, rate, tenure |
| `FaqPlugin` | ✅ Implemented | — | 15 FAQ entries with keyword matching |
| `LoanProductPlugin` | ❌ **Not implemented** | 🟡 P1 | Query available loan products, eligibility criteria, interest rates, limits |
| `EligibilityPlugin` | ❌ **Not implemented** | 🟡 P1 | Check a specific borrower's eligibility for products based on CIBIL, income, age |

**Impact of missing plugins:**
- Users ask "What loans am I eligible for?" → Get a generic FAQ response instead of personalized product recommendations
- Users ask "What is the interest rate for a personal loan?" → Get static FAQ text instead of live data from `LoanProducts` table

**Implementation approach for `LoanProductPlugin`:**
- Register with `IMediator` injected (or `IUnitOfWork`)
- SK function: `get_loan_products()` — returns list of available products with rates, limits
- SK function: `get_product_details(productCode)` — returns detailed info for a specific product

**Implementation approach for `EligibilityPlugin`:**
- Requires the authenticated user's `BorrowerId` (passed to the plugin via SK context or plugin constructor)
- SK function: `check_eligibility(borrowerId)` — returns eligible products with reasons
- Internally calls the existing `CheckProductEligibilityQueryHandler` logic

### 2.5 🟡 Chatbot Has No Access to Borrower's Financial Data

Currently, the chatbot cannot answer personalized questions like:
- "What is my credit score?"
- "How much can I borrow based on my income?"
- "What are my biggest expenses?"

**Reason:** No plugin connects to the borrower's `FinancialStatement`, `CreditAssessment`, or `LoanApplication` data.

**Recommended new plugins (Phase 2 of chatbot enhancement):**

| Plugin | SK Function | Data Source |
|--------|-------------|-------------|
| `FinancialSummaryPlugin` | `get_my_financial_summary()` | `FinancialStatement` via `IUnitOfWork` |
| `CreditScorePlugin` | `get_my_credit_score()` | `CreditAssessment` via `IUnitOfWork` |
| `ApplicationStatusPlugin` | `get_my_application_status()` | `LoanApplication` via `IUnitOfWork` |

**Note:** These plugins must be user-scoped (only return data for the authenticated user). The `ChatbotKernelFactory` would need to accept a `userId` parameter and inject it into the plugins.

**Enhancement from GPT categorization:** With the expanded 30-category taxonomy, the `FinancialSummaryPlugin` can provide much richer responses. For example:
- "Your essential fixed expenses (rent, EMI, insurance, utilities) are ₹35,000/month (47% of income)"
- "You're saving ₹8,000/month via SIP — great savings discipline!"
- "Your discretionary spending (shopping, dining, travel) is ₹12,000/month — there's room to optimize"

### 2.6 🟢 Conversation History Truncation Strategy

**Current:** The system loads the full conversation history (up to 100 messages) and sends it to the LLM. With GPT-5.4 Nano's 272K+ context window, this is unlikely to cause token overflow, but it increases cost.

**Recommendation (future):** Implement a sliding window strategy:
- Send only the last N messages (e.g., 20) as chat history
- Optionally summarize older messages using a cheaper model

This is not a blocker for v1 given GPT-5.4 Nano's large context window and low per-token cost.

---

## 3. OpenAI Integration Points Summary

With the new GPT-based transaction categorization, there are now **two distinct OpenAI integration points** in the system:

| Integration Point | Service | When Called | Prompt Type | Response Format |
|-------------------|---------|------------|-------------|-----------------|
| **Chatbot** | `SemanticKernelChatbotService` | User sends chat message | Conversational (multi-turn with function calling) | Free-text + tool calls |
| **Transaction Categorization** | `OpenAiTransactionCategorizationService` (NEW) | File upload → categorization step | Batch classification (single-shot) | Structured JSON array |

Both share the same OpenAI API key (`AI:OpenAI:ApiKey`) but can be configured with different model parameters (temperature, max tokens) for optimal performance.

---

## 4. Test Coverage Gaps

| Test | Status | Priority |
|------|--------|----------|
| Chatbot configured + unconfigured scenarios | ✅ Complete | — |
| EMI calculator formula validation | ✅ Complete | — |
| FAQ keyword matching | ✅ Complete | — |
| PII (Aadhaar) detection in messages | ✅ Complete | — |
| `OpenAiTransactionCategorizationService` — successful categorization | ❌ Missing (service doesn't exist) | 🔴 P0 |
| `OpenAiTransactionCategorizationService` — API failure fallback | ❌ Missing (service doesn't exist) | 🔴 P0 |
| `OpenAiTransactionCategorizationService` — malformed JSON response handling | ❌ Missing (service doesn't exist) | 🟡 P1 |
| `LoanProductPlugin` unit tests | ❌ Missing (plugin doesn't exist) | 🟡 P1 |
| `EligibilityPlugin` unit tests | ❌ Missing (plugin doesn't exist) | 🟡 P1 |
| Integration test: full chat flow with function calling | ❌ Missing | 🟡 P1 |
| Configuration validation: missing API key graceful fallback | ✅ Complete | — |

---

## 5. Summary of Work Required

| Task | Effort | Priority | Dependencies |
|------|--------|----------|-------------|
| Add `AI` section to `appsettings.json` (including `TransactionCategorization` config) | Small | 🔴 P0 | — |
| Update default `ModelId` to `gpt-5.4-nano` in `ChatbotOptions` | Small | 🔴 P0 | — |
| Document API key setup (User Secrets + env vars) | Small | 🔴 P0 | — |
| **Implement `ITransactionCategorizationAiService` + OpenAI implementation** | **Medium** | **🔴 P0** | AI config |
| **Add `TransactionCategorizationOptions` to `AiOptions`** | **Small** | **🔴 P0** | — |
| **Register categorization service in DI** | **Small** | **🔴 P0** | — |
| Implement `LoanProductPlugin` | Medium | 🟡 P1 | — |
| Implement `EligibilityPlugin` | Medium | 🟡 P1 | — |
| Implement `FinancialSummaryPlugin` (with expanded category data) | Medium | 🟢 P2 | GAP_01 (needs financial statement data) |
| Implement `CreditScorePlugin` | Small | 🟢 P2 | — |
| Implement `ApplicationStatusPlugin` | Small | 🟢 P2 | — |
