# Document 3: AI Features & Chatbot Testing

## Table of Contents

1. [AI Module Overview](#1-ai-module-overview)
2. [AI Configuration & Setup](#2-ai-configuration--setup)
3. [AI Credit Scoring Testing](#3-ai-credit-scoring-testing)
4. [Financial Health Assessment Testing](#4-financial-health-assessment-testing)
5. [Loan Recommendations Testing](#5-loan-recommendations-testing)
6. [Anomaly Detection Testing](#6-anomaly-detection-testing)
7. [AI Chatbot Testing](#7-ai-chatbot-testing)
8. [Admin AI Dashboard Testing](#8-admin-ai-dashboard-testing)
9. [Negative & Edge Case Testing](#9-negative--edge-case-testing)

---

## 1. AI Module Overview

The AI module in VelocityCredit provides five core features powered by ONNX machine learning models and Semantic Kernel for the chatbot:

| Feature | Model Type | Purpose |
|---------|-----------|---------|
| **Credit Scoring** | ONNX (credit_scoring_v1.onnx) | Generate VelocityScore (0–1000) for loan decisions |
| **Financial Health** | ONNX (financial_health_v3_rf_processed_input.onnx) | Assess borrower's financial health category |
| **Loan Recommendations** | ONNX (loan_recommendation_v1.onnx) | Recommend suitable loan products |
| **Anomaly Detection** | ONNX (anomaly_detection_v1.onnx) | Flag suspicious transactions |
| **AI Chatbot** | Semantic Kernel + OpenAI/Ollama | Conversational assistant for users |

### Prerequisites for AI Testing

- ✅ User is registered, logged in, and has valid JWT token (Document 1)
- ✅ Borrower profile created with KYC submitted (Document 1, Section 8)
- ✅ At least one bank statement uploaded and parsed (Document 2)
- ✅ At least one loan product exists in the system (seed data or admin creation)

---

## 2. AI Configuration & Setup

### ONNX Models

AI models are located in the `AI/Models` directory relative to the API project. These are auto-loaded on startup.

### Chatbot Configuration

The chatbot requires an API key for full functionality. Configure in `appsettings.json` or environment variables:

#### Option A: OpenAI (Recommended for Production-like Testing)

```json
{
  "AI": {
    "Chatbot": {
      "Provider": "OpenAI",
      "ModelId": "gpt-4o-mini",
      "ApiKey": "<your-openai-api-key>",
      "MaxTokens": 1024,
      "Temperature": 0.3
    }
  }
}
```

#### Option B: Ollama (Free Local Testing)

1. Install Ollama: https://ollama.ai
2. Pull a model: `ollama pull llama3.1:8b`
3. Configure:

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

#### Option C: No API Key (Fallback Mode)

If no API key is configured, the chatbot operates in **FAQ fallback mode**:
- It uses keyword matching against built-in FAQ entries
- No LLM calls are made
- EMI calculator plugin still works
- Useful for basic testing without external dependencies

**To verify configuration:**
- Check the startup logs in the Aspire Dashboard for messages like:
  - `"Chatbot configured for OpenAI model gpt-4o-mini"` — OpenAI is active
  - `"Chatbot configured for Ollama at http://localhost:11434"` — Ollama is active
  - `"OpenAI API key not configured. Chatbot will use FAQ fallback responses."` — Fallback mode

---

## 3. AI Credit Scoring Testing

### Test 3.1: Request Credit Score

**Prerequisites:**
- BorrowerId from profile creation
- A LoanProductId (obtain from `GET /api/v1/loan-products`)
- Proposed loan details

**Step 1: Get a Loan Product ID**

```http
GET /api/v1/loan-products?pageNumber=1&pageSize=10
Authorization: Bearer <your-access-token>
```

Save a `loanProductId` from the response.

**Step 2: Request Credit Score**

```http
POST /api/v1/ai/credit-score
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "borrowerId": "<your-borrower-id>",
  "loanProductId": "<loan-product-id>",
  "loanAmount": 500000,
  "tenureMonths": 36,
  "proposedEmi": 16000
}
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "assessmentId": "<guid>",
    "velocityScore": 720,
    "riskLevel": "Low",
    "defaultProbability": 0.08,
    "riskFactors": [
      "Moderate DTI ratio",
      "Limited credit history"
    ],
    "improvementSuggestions": [
      "Maintain timely EMI payments",
      "Reduce existing EMI obligations"
    ],
    "approvalProbability": 0.85,
    "modelVersion": "credit_scoring_v1",
    "assessedAt": "2026-04-16T..."
  }
}
```

**What to verify:**
- ✅ `velocityScore` is between 0–1000
- ✅ `riskLevel` is one of: `Low`, `Medium`, `High`, `VeryHigh`
- ✅ `defaultProbability` is between 0.0–1.0
- ✅ `riskFactors` provides explanatory factors
- ✅ `improvementSuggestions` provides actionable advice
- ✅ `assessmentId` is a valid GUID (stored in DB for future reference)
- ✅ `modelVersion` identifies the ONNX model used

### Test 3.2: Retrieve Credit Assessment by Borrower

```http
GET /api/v1/ai/credit-score/{borrowerId}
Authorization: Bearer <your-access-token>
```

**Expected (200 OK):** Latest credit assessment for the borrower

### Test 3.3: Retrieve Credit Assessment by Application

If a loan application exists and has been assessed:

```http
GET /api/v1/ai/credit-score/application/{applicationId}
Authorization: Bearer <your-access-token>
```

**Expected:** Credit assessment linked to the specific application

### Test 3.4: Credit Score UI Page

**Steps:**
1. Navigate to `/ai/credit-assessment` (Credit Assessment page)
2. **Verify:** Page displays credit score gauge, risk level, factors, and suggestions
3. **Verify:** Score visualization (circular gauge or similar) renders correctly

---

## 4. Financial Health Assessment Testing

### Test 4.1: Get Financial Health

```http
GET /api/v1/ai/financial-health/{borrowerId}
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "borrowerId": "<guid>",
    "healthCategory": "Healthy",
    "healthScore": 78,
    "delinquencyProbability": 0.05,
    "recommendations": [
      "Consider building an emergency fund of 6 months' expenses",
      "Your savings rate is good — maintain or increase"
    ],
    "topRiskFactors": [
      {
        "feature": "dti_ratio",
        "contribution": 0.15,
        "description": "Debt-to-Income ratio"
      }
    ],
    "savingsRate": 35.06,
    "dtiRatio": 22.67,
    "assessedAt": "2026-04-16T...",
    "modelVersion": "financial_health_v3",
    "thresholdsUsed": {
      "healthyMax": 0.10,
      "atRiskMax": 0.50
    }
  }
}
```

**What to verify:**
- ✅ `healthCategory` is one of: `Healthy`, `AtRisk`, `Critical`
- ✅ `healthScore` is between 0–100
- ✅ `delinquencyProbability` is between 0.0–1.0
- ✅ `recommendations` provide meaningful financial advice
- ✅ `topRiskFactors` list contributing features with SHAP contributions
- ✅ `savingsRate` and `dtiRatio` reflect the borrower's actual data
- ✅ `thresholdsUsed` shows the model's classification thresholds

### Health Category Mapping

| Delinquency Probability | Category |
|------------------------|----------|
| < 0.10 (10%) | Healthy |
| 0.10 – 0.50 | AtRisk |
| > 0.50 | Critical |

### Test 4.2: Financial Health UI Page

**Steps:**
1. Navigate to `/ai/financial-insights` (Financial Insights page)
2. **Verify:** Health score displayed with category label
3. **Verify:** Recommendations are visible
4. **Verify:** Risk factors are listed

---

## 5. Loan Recommendations Testing

### Test 5.1: Get Loan Recommendations

```http
GET /api/v1/ai/recommendations/{borrowerId}
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "borrowerId": "<guid>",
    "recommendations": [
      {
        "loanProductId": "<product-guid>",
        "productCode": "PL001",
        "productName": "Personal Loan",
        "probability": 0.85,
        "isEligible": true,
        "ineligibilityReason": null,
        "reasoning": "Strong income profile with low DTI ratio",
        "minAmount": 50000,
        "maxAmount": 2500000,
        "interestRateRange": "10.5% - 18%"
      },
      {
        "loanProductId": "<product-guid>",
        "productCode": "EL001",
        "productName": "Emergency Loan",
        "probability": 0.72,
        "isEligible": true,
        "ineligibilityReason": null,
        "reasoning": "Good credit profile for emergency loans",
        "minAmount": 10000,
        "maxAmount": 500000,
        "interestRateRange": "15% - 24%"
      }
    ],
    "generatedAt": "2026-04-16T...",
    "expiresAt": "2026-04-17T..."
  }
}
```

**What to verify:**
- ✅ Multiple loan products recommended (sorted by probability)
- ✅ Each recommendation includes product details and eligibility
- ✅ `probability` scores are between 0.0–1.0
- ✅ `isEligible` flag indicates whether the borrower qualifies
- ✅ `ineligibilityReason` provides explanation when not eligible
- ✅ `expiresAt` is ~24 hours from `generatedAt` (configurable)
- ✅ Products with probability below threshold (0.05) are excluded

### Test 5.2: Loan Recommendations UI Page

**Steps:**
1. Navigate to `/ai/loan-recommendations` (Loan Recommendations page)
2. **Verify:** Recommended products displayed as cards
3. **Verify:** Each card shows product name, probability, eligibility, and "Apply" CTA

---

## 6. Anomaly Detection Testing

### Test 6.1: Get Anomaly Alerts

```http
GET /api/v1/ai/anomalies/{borrowerId}?page=1&pageSize=20
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": [
    {
      "id": "<alert-guid>",
      "alertType": "UnusualAmount",
      "severity": "High",
      "title": "Unusually Large Transaction Detected",
      "description": "Transaction of ₹50,000 on 2026-03-15 exceeds your typical spending pattern",
      "anomalyScore": 0.82,
      "transactionRecordId": "<transaction-guid>",
      "transactionDate": "2026-03-15T...",
      "transactionAmount": 50000.00,
      "status": "Active",
      "detectedAt": "2026-04-16T..."
    }
  ]
}
```

**What to verify:**
- ✅ Alerts include severity, type, and description
- ✅ `anomalyScore` indicates confidence (0.0–1.0, higher = more anomalous)
- ✅ Linked to specific transaction records when applicable
- ✅ Status is `Active` for new alerts

### Test 6.2: Filter Anomaly Alerts by Status

```http
GET /api/v1/ai/anomalies/{borrowerId}?status=Active
Authorization: Bearer <your-access-token>
```

**Expected:** Only active (non-dismissed) alerts returned

### Test 6.3: Dismiss an Anomaly Alert

```http
POST /api/v1/ai/anomalies/{alertId}/dismiss
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "dismissalReason": "This was an expected large purchase for a family event"
}
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": true,
  "message": "Anomaly alert dismissed"
}
```

**Verify:**
- ✅ Alert status changes to `Dismissed`
- ✅ Dismissed alert no longer appears in Active filter
- ✅ Dismissal reason is stored

### Test 6.4: Admin Trigger Anomaly Detection

**Request (Admin API):**
```http
POST /api/v1/admin/ai/anomalies/run
Authorization: Bearer <admin-access-token>
Content-Type: application/json

{
  "borrowerId": "<borrower-id>",
  "transactionLogId": "<log-id>"
}
```

> **Note:** The endpoint is `POST /api/v1/admin/ai/anomalies/run` (defined in `AdminAiController.RunAnomalyDetection`).

**Expected:** Anomaly detection triggered for the specified borrower's transactions

---

## 7. AI Chatbot Testing

### Test 7.1: Send First Message (New Conversation)

**Request:**
```http
POST /api/v1/chatbot/message
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "message": "What is the minimum CIBIL score needed for a personal loan?",
  "conversationId": null,
  "history": null
}
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "conversationId": "<new-conversation-guid>",
    "message": "The minimum CIBIL score for a Personal Loan at VelocityCredit is 650. For other products: Business Loan ≥ 700, Education Loan ≥ 600, Emergency Loan ≥ 550.",
    "toolsUsed": ["FAQ.search_faq"],
    "timestamp": "2026-04-16T..."
  }
}
```

**What to verify:**
- ✅ New `conversationId` is created (save for subsequent messages)
- ✅ Response is relevant and helpful
- ✅ `toolsUsed` shows which Semantic Kernel plugins were invoked
- ✅ Response is in English with ₹ currency format

### Test 7.2: Continue Conversation

**Request:**
```http
POST /api/v1/chatbot/message
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "message": "Can you calculate EMI for a loan of 5 lakhs at 12% for 3 years?",
  "conversationId": "<conversation-guid-from-7.1>"
}
```

**Expected Response:**
```json
{
  "success": true,
  "data": {
    "conversationId": "<same-conversation-guid>",
    "message": "EMI: ₹16,607 | Total Payable: ₹5,97,843 | Total Interest: ₹97,843 | Principal: ₹5,00,000 | Rate: 12% p.a. | Tenure: 36 months",
    "toolsUsed": ["EmiCalculator.calculate_emi"],
    "timestamp": "2026-04-16T..."
  }
}
```

**What to verify:**
- ✅ Uses the same `conversationId` (continuing the conversation)
- ✅ EMI Calculator plugin was invoked (`toolsUsed` contains "EmiCalculator")
- ✅ Calculation is mathematically correct
- ✅ Response uses ₹ INR formatting

### Test 7.3: Test Various Chat Topics

| # | Message | Expected Tool | Expected Behavior |
|---|---------|--------------|-------------------|
| 1 | "What documents do I need for a personal loan?" | FAQ | Document requirements returned |
| 2 | "What are the interest rates?" | FAQ | Rate ranges for each product type |
| 3 | "Calculate EMI for 10 lakhs at 10.5% for 5 years" | EmiCalculator | EMI calculation result |
| 4 | "How long does processing take?" | FAQ | Processing timelines by product type |
| 5 | "What happens if I miss a payment?" | FAQ | Late payment consequences |
| 6 | "How can I improve my credit score?" | FAQ | CIBIL improvement tips |
| 7 | "What is DTI ratio?" | FAQ | Debt-to-income explanation |
| 8 | "Tell me about prepayment" | FAQ | Foreclosure/prepayment policies |

### Test 7.4: List Conversations

**Request:**
```http
GET /api/v1/chatbot/conversations?page=1&pageSize=20
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": [
    {
      "id": "<conversation-guid>",
      "title": "What is the minimum CIBIL score...",
      "startedAt": "2026-04-16T...",
      "lastMessageAt": "2026-04-16T...",
      "messageCount": 4
    }
  ]
}
```

**What to verify:**
- ✅ Conversations listed with most recent first
- ✅ Title auto-generated from first message
- ✅ Message count is accurate
- ✅ Pagination works

### Test 7.5: Get Conversation Messages

**Request:**
```http
GET /api/v1/chatbot/conversations/{conversationId}/messages?page=1&pageSize=50
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": [
    {
      "id": "<message-guid>",
      "role": "user",
      "content": "What is the minimum CIBIL score needed for a personal loan?",
      "sentAt": "2026-04-16T...",
      "toolsUsed": null
    },
    {
      "id": "<message-guid>",
      "role": "assistant",
      "content": "The minimum CIBIL score for a Personal Loan...",
      "sentAt": "2026-04-16T...",
      "toolsUsed": ["FAQ.search_faq"]
    }
  ]
}
```

**What to verify:**
- ✅ Messages ordered chronologically
- ✅ System role messages are excluded (only user + assistant shown)
- ✅ `toolsUsed` shows plugin invocations on assistant messages
- ✅ Pagination works for long conversations

### Test 7.6: Chatbot UI Page

**Steps:**
1. Navigate to `/chatbot` (AI Chatbot page)
2. **Verify page layout:**
   - Left sidebar: conversation list with "New Chat" button
   - Main area: message thread with input field
3. Type a message and press Enter or click Send
4. **Verify:** Message appears in the thread, loading spinner shows, then assistant reply appears
5. Start a new conversation using "New Chat" button
6. **Verify:** New conversation appears in sidebar, old one is preserved
7. Click on old conversation in sidebar
8. **Verify:** Previous messages are loaded and displayed

### Test 7.7: Chatbot Without API Key (Fallback Mode)

If no OpenAI/Ollama is configured:

**Request:**
```http
POST /api/v1/chatbot/message
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "message": "What interest rates do you offer?"
}
```

**Expected:** Falls back to FAQ keyword matching. Response should still be helpful, using the built-in FAQ database.

---

## 8. Admin AI Dashboard Testing

> **Prerequisites:** Admin API credentials required.

### Test 8.1: AI Dashboard Overview

**Request (Admin API):**
```http
GET /api/v1/admin/ai/dashboard
Authorization: Bearer <admin-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "models": [
      {
        "name": "Credit Scoring",
        "version": "credit_scoring_v1",
        "status": "Active",
        "lastUsed": "2026-04-16T...",
        "totalPredictions": 15,
        "averageInferenceMs": 12.5,
        "reportedMetrics": {}
      }
    ],
    "chatbotUsage": {
      "totalConversations": 5,
      "totalMessages": 20,
      "estimatedMonthlyCost": 0.50,
      "mostUsedTools": [
        { "tool": "FAQ.search_faq", "count": 12 },
        { "tool": "EmiCalculator.calculate_emi", "count": 8 }
      ]
    },
    "recentAlerts": {
      "totalActiveAlerts": 3,
      "highSeverity": 1,
      "mediumSeverity": 1,
      "lowSeverity": 1
    }
  }
}
```

**What to verify:**
- ✅ All ONNX models listed with their statuses
- ✅ Prediction counts and inference times reported
- ✅ Chatbot usage statistics (conversations, messages, tools)
- ✅ Alert severity summary

### Test 8.2: List All Credit Assessments (Admin)

**Request (Admin API):**
```http
GET /api/v1/admin/ai/credit-scores?page=1&pageSize=20
Authorization: Bearer <admin-access-token>
```

**Expected:** Paginated list of all borrowers' credit assessments

### Test 8.3: Override Credit Assessment (Admin)

**Request (Admin API):**
```http
PUT /api/v1/admin/ai/credit-scores/{assessmentId}/override
Authorization: Bearer <admin-access-token>
Content-Type: application/json

{
  "overrideReason": "Manual review indicates strong repayment history not captured by model"
}
```

> **Note:** This endpoint uses **PUT** (not POST). Defined as `[HttpPut("credit-scores/{id:guid}/override")]` in `AdminAiController.OverrideCreditScore`.

**Expected:** Assessment flagged with admin override

### Test 8.4: Admin AI Dashboard UI

**Steps:**
1. Navigate to Admin AI Dashboard page
2. **Verify:** Model status cards showing health of each ONNX model
3. **Verify:** Chatbot usage statistics displayed
4. **Verify:** Recent alert counts by severity

---

## 9. Negative & Edge Case Testing

### Test 9.1: Credit Score Without Borrower Profile

Request credit score for a non-existent borrower:
```http
POST /api/v1/ai/credit-score
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "borrowerId": "00000000-0000-0000-0000-000000000000",
  "loanProductId": "<valid-product-id>",
  "loanAmount": 500000,
  "tenureMonths": 36,
  "proposedEmi": 16000
}
```
**Expected:** 400 Bad Request — borrower not found

### Test 9.2: Recommendations Without Financial Data

If a borrower has no uploaded bank statements:
```http
GET /api/v1/ai/recommendations/{borrowerId}
Authorization: Bearer <your-access-token>
```
**Expected:** Recommendations may be limited or based on profile data only

### Test 9.3: Chatbot Rate Limiting

Send many messages rapidly:
```http
POST /api/v1/chatbot/message  (x 20 rapid requests)
```
**Expected:** After exceeding limit, 400 Bad Request with rate limit error

### Test 9.4: Chatbot Empty Message

```http
POST /api/v1/chatbot/message
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "message": "",
  "conversationId": null
}
```
**Expected:** 400 Bad Request — validation error

### Test 9.5: Access Another User's AI Data

Login as User B, try to access User A's borrower AI data:
```http
GET /api/v1/ai/credit-score/{userA-borrowerId}
Authorization: Bearer <userB-access-token>
```
**Expected:** 400 Bad Request — access denied

### Test 9.6: Invalid Loan Amount for Credit Score

```http
POST /api/v1/ai/credit-score
{
  "borrowerId": "<valid>",
  "loanProductId": "<valid>",
  "loanAmount": -1000,
  "tenureMonths": 0,
  "proposedEmi": -500
}
```
**Expected:** 400 Bad Request — validation error

---

**Previous:** [Document 2: Log Analyzer & Financial Statements](02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md)
**Next:** [Document 4: Orchestration Flow & End-to-End Testing](04_ORCHESTRATION_AND_E2E_TESTING.md)
