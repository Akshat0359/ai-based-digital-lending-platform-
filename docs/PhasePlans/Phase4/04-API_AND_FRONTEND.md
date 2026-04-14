# Phase 4: API & Frontend Layer

> **Part 4 of 5** — Covers API Endpoints & Contracts, Error Handling & Edge Cases, Admin API Endpoints, and all 5 Frontend Screens & UX Flows.
>
> **Prerequisite:** Read Parts 1–3 first.

---

## Table of Contents

18. [API Layer — User-Facing Endpoints](#18-api-layer--user-facing-endpoints)
19. [API Layer — Admin Endpoints](#19-api-layer--admin-endpoints)
20. [API Layer — Error Handling & Edge Cases](#20-api-layer--error-handling--edge-cases)
21. [Frontend — Screens & UX Flows](#21-frontend--screens--ux-flows)

---

## 18. API Layer — User-Facing Endpoints

### 18.1 Credit Assessment Endpoints (`AiController`)

**File:** `VelocityCredit.Api/Controllers/v1/AiController.cs`

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/ai/credit-score` | User | Get AI credit score for a loan application |
| `GET` | `/api/v1/ai/credit-score/{borrowerId}` | User | Get latest credit assessment for a borrower |
| `GET` | `/api/v1/ai/credit-score/application/{applicationId}` | User | Get assessment linked to a specific application |

**Request/Response:**

```
POST /api/v1/ai/credit-score
Request:
{
    "borrowerId": "guid",
    "loanProductId": "guid",
    "loanAmount": 500000,
    "tenureMonths": 24,
    "proposedEmi": 23537
}

Response (200 OK):
{
    "success": true,
    "data": {
        "assessmentId": "guid",
        "velocityScore": 742,
        "riskLevel": "Low",
        "riskFactors": [
            "Limited credit history diversity (2 credit types)",
            "Employment tenure less than 3 years"
        ],
        "improvementSuggestions": [
            "Consider diversifying credit types (e.g., credit card if only loans exist)",
            "Longer employment tenure would improve your profile"
        ],
        "approvalProbability": 0.85,
        "modelVersion": "credit_scoring_v1",
        "assessedAt": "2026-04-14T08:00:00Z"
    }
}
```

**Note:** `defaultProbability` is NOT included in user-facing response — only available to admin.

### 18.2 Loan Recommendation Endpoints (`AiController`)

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/ai/recommendations/{borrowerId}` | User | Get loan product recommendations |

**Response (200 OK):**

```json
{
    "success": true,
    "data": {
        "borrowerId": "guid",
        "recommendations": [
            {
                "loanProductId": "guid",
                "productCode": "PERSONAL",
                "productName": "Personal Loan",
                "probability": 0.72,
                "isEligible": true,
                "ineligibilityReason": null,
                "reasoning": "Your income profile and credit history are well-suited for personal loans",
                "minAmount": 50000,
                "maxAmount": 2500000,
                "interestRateRange": "10%–18%"
            },
            {
                "loanProductId": "guid",
                "productCode": "BUSINESS",
                "productName": "Business Loan",
                "probability": 0.18,
                "isEligible": false,
                "ineligibilityReason": "CIBIL score below minimum (700 required, yours is 650)",
                "reasoning": "Business loans require higher credit scores and income",
                "minAmount": 100000,
                "maxAmount": 5000000,
                "interestRateRange": "12%–22%"
            }
        ],
        "generatedAt": "2026-04-14T08:00:00Z",
        "expiresAt": "2026-04-15T08:00:00Z"
    }
}
```

### 18.3 Chatbot Endpoints (`ChatbotController`)

**File:** `VelocityCredit.Api/Controllers/v1/ChatbotController.cs`

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/chatbot/message` | User | Send a message to the AI chatbot |
| `GET` | `/api/v1/chatbot/conversations` | User | List user's conversations |
| `GET` | `/api/v1/chatbot/conversations/{id}/messages` | User | Get messages in a conversation |

**Request/Response for POST message:**

```
POST /api/v1/chatbot/message
Request:
{
    "message": "What loan products do you offer?",
    "conversationId": "guid-or-null"
}

Response (200 OK):
{
    "success": true,
    "data": {
        "conversationId": "guid",
        "message": "We offer four loan products:\n\n1. **Personal Loan** — ₹50,000 to ₹25,00,000 at 10-18% p.a.\n2. **Business Loan** — ₹1,00,000 to ₹50,00,000 at 12-22% p.a.\n3. **Education Loan** — ₹1,00,000 to ₹20,00,000 at 8-15% p.a.\n4. **Emergency Loan** — ₹10,000 to ₹5,00,000 at 14-28% p.a.\n\nWould you like to check your eligibility for any of these?",
        "toolsUsed": ["get_loan_products"],
        "timestamp": "2026-04-14T08:00:00Z"
    }
}
```

### 18.4 Anomaly Detection Endpoints (`AiController`)

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/ai/anomalies/{borrowerId}` | User | Get anomaly alerts for a borrower |
| `POST` | `/api/v1/ai/anomalies/{alertId}/dismiss` | User | Dismiss an anomaly alert |

**Response for GET anomalies:**

```json
{
    "success": true,
    "data": {
        "borrowerId": "guid",
        "alerts": [
            {
                "id": "guid",
                "alertType": "UnusualAmount",
                "severity": "High",
                "title": "Unusually large transaction detected",
                "description": "A transaction of ₹48,500 was detected at 2:30 AM, which is significantly higher than your average transaction of ₹3,200 and occurred at an unusual time.",
                "anomalyScore": -0.72,
                "transactionRecordId": "guid",
                "transactionDate": "2026-04-13T02:30:00Z",
                "transactionAmount": 48500,
                "status": "New",
                "detectedAt": "2026-04-13T06:00:00Z"
            }
        ],
        "totalAlerts": 3,
        "page": 1,
        "pageSize": 20
    }
}
```

### 18.5 Financial Health Endpoints (`AiController`)

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/ai/financial-health/{borrowerId}` | User | Get financial health assessment |

**Response (200 OK):**

```json
{
    "success": true,
    "data": {
        "borrowerId": "guid",
        "healthCategory": "AtRisk",
        "healthScore": 62,
        "delinquencyProbability": 0.38,
        "recommendations": [
            "Your savings rate is below recommended levels. Aim for 20% of monthly income.",
            "Reduce credit card utilization to below 30%.",
            "Maintain your CIBIL score by ensuring all EMIs are paid on time."
        ],
        "topRiskFactors": [
            {
                "feature": "Credit Utilization",
                "contribution": 0.35,
                "description": "Your credit utilization (72%) is high. Keep it below 30% for better financial health."
            },
            {
                "feature": "Past Due Payments",
                "contribution": 0.28,
                "description": "You have 2 past-due payment events. Maintaining on-time payments will improve your score."
            }
        ],
        "savingsRate": 0.08,
        "dtiRatio": 0.45,
        "assessedAt": "2026-04-14T08:00:00Z",
        "modelVersion": "financial_health_v3",
        "thresholdsUsed": {
            "healthyMax": 0.10,
            "atRiskMax": 0.50
        }
    }
}
```

---

## 19. API Layer — Admin Endpoints

### 19.1 Admin AI Dashboard (`AdminAiController`)

**File:** `VelocityCredit.AdminApi/Controllers/v1/AdminAiController.cs`

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/admin/ai/dashboard` | Admin | AI model performance dashboard |
| `GET` | `/api/v1/admin/ai/credit-scores` | Admin | List all credit assessments (paginated) |
| `GET` | `/api/v1/admin/ai/credit-scores/{id}` | Admin | Get assessment with full details (including DefaultProbability + SHAP) |
| `PUT` | `/api/v1/admin/ai/credit-scores/{id}/override` | Admin | Override credit assessment |
| `GET` | `/api/v1/admin/ai/anomalies` | Admin | List all anomaly alerts across all borrowers |
| `POST` | `/api/v1/admin/ai/anomalies/run` | Admin | Trigger anomaly detection for a borrower |
| `GET` | `/api/v1/admin/ai/health-assessments` | Admin | List all financial health assessments |
| `GET` | `/api/v1/admin/ai/chatbot/usage` | Admin | Chatbot usage statistics |

### 19.2 AI Dashboard Response

```json
{
    "success": true,
    "data": {
        "models": [
            {
                "name": "credit_scoring",
                "version": "v1",
                "status": "Active",
                "lastUsed": "2026-04-14T07:55:00Z",
                "totalPredictions": 1523,
                "averageInferenceMs": 4.2,
                "reportedMetrics": {
                    "auc_roc": 0.78,
                    "f1_default": 0.55
                }
            },
            {
                "name": "anomaly_detection",
                "version": "v1",
                "status": "Active",
                "lastUsed": "2026-04-14T06:00:00Z",
                "totalPredictions": 45200,
                "averageInferenceMs": 1.8,
                "reportedMetrics": {
                    "auc_roc": 0.92,
                    "f1": 0.60
                }
            }
        ],
        "chatbotUsage": {
            "totalConversations": 892,
            "totalMessages": 4512,
            "estimatedMonthlyCost": 45.00,
            "mostUsedTools": [
                { "tool": "get_loan_products", "count": 1203 },
                { "tool": "calculate_emi", "count": 987 },
                { "tool": "search_faq", "count": 856 },
                { "tool": "check_eligibility", "count": 234 }
            ]
        },
        "recentAlerts": {
            "totalActiveAlerts": 45,
            "highSeverity": 8,
            "mediumSeverity": 22,
            "lowSeverity": 15
        }
    }
}
```

### 19.3 Credit Assessment Override

Allows an admin to manually override an AI credit assessment (e.g., when the model produces an obviously incorrect result):

```
PUT /api/v1/admin/ai/credit-scores/{id}/override
Request:
{
    "overrideReason": "Borrower has 15+ years of salary account history with the bank, model underweights relationship history",
    "adjustedRiskLevel": "Low",
    "adjustedVelocityScore": 800
}
```

**Rules:**
- `overrideReason` is required (min 20 chars)
- Original assessment is preserved (`AssessedBySystem = true`) alongside the override
- Audit log entry created with `OverriddenByAdminId`, timestamp, and reason
- Override does NOT change the model — it overrides the specific assessment instance

---

## 20. API Layer — Error Handling & Edge Cases

### 20.1 Model Unavailability

If an ONNX model file is missing or corrupted:

| Scenario | HTTP Status | Error Code | Message |
|---|---|---|---|
| Model file not found at startup | 503 | `AI_MODEL_UNAVAILABLE` | "Credit scoring service is temporarily unavailable" |
| Model inference throws exception | 500 | `AI_INFERENCE_FAILED` | "Unable to process your request. Please try again." |
| Input features invalid | 400 | `AI_INVALID_FEATURES` | Specific validation error message |
| Chatbot LLM API unavailable | 200* | — | "I'm temporarily unavailable. Please try again in a moment." |

*Chatbot returns 200 with fallback message (not 500) because the UI should still function.

### 20.2 Rate Limiting

| Endpoint | Limit | Window | Reason |
|---|---|---|---|
| `POST /ai/credit-score` | 5 per minute per user | Sliding window | Prevent ONNX model abuse |
| `POST /chatbot/message` | 10 per minute per user | Sliding window | Prevent LLM cost abuse |
| `GET /ai/recommendations` | 10 per minute per user | Sliding window | Cached (24h) — rarely hit |
| `POST /admin/ai/anomalies/run` | 3 per minute per admin | Sliding window | Heavy computation |

### 20.3 Input Sanitization

| Input | Sanitization Rule |
|---|---|
| Chat message | HTML-encode before storage; strip Aadhaar patterns before LLM |
| Override reason | HTML-encode, trim whitespace |
| Dismissal reason | HTML-encode, trim whitespace |
| All GUIDs | Parse with `Guid.TryParse()`, reject empty GUIDs |
| Amounts | Must be positive, max 8 decimal digits, use `MoneyConstants.Round()` |

### 20.4 Authorization Matrix

| Endpoint | Borrower (own data) | Borrower (other data) | Admin |
|---|---|---|---|
| `POST /ai/credit-score` | ✅ | ❌ 403 | ✅ |
| `GET /ai/credit-score/{borrowerId}` | ✅ (own only) | ❌ 403 | ✅ |
| `GET /ai/recommendations/{borrowerId}` | ✅ (own only) | ❌ 403 | ✅ |
| `POST /chatbot/message` | ✅ | N/A | ✅ |
| `GET /ai/anomalies/{borrowerId}` | ✅ (own only) | ❌ 403 | ✅ |
| `POST /ai/anomalies/{id}/dismiss` | ✅ (own only) | ❌ 403 | ✅ |
| `GET /ai/financial-health/{borrowerId}` | ✅ (own only) | ❌ 403 | ✅ |
| `PUT /admin/ai/credit-scores/{id}/override` | ❌ 403 | ❌ 403 | ✅ |
| `GET /admin/ai/dashboard` | ❌ 403 | ❌ 403 | ✅ |

---

## 21. Frontend — Screens & UX Flows

### 21.1 Screen Map (5 AI Screens + 1 Admin)

| # | Screen | Route | Component | Description |
|---|---|---|---|---|
| 33 | Credit Assessment | `/ai/credit-score` | `CreditAssessment.razor` | AI credit score, risk factors, suggestions |
| 34 | Loan Recommendations | `/ai/recommendations` | `LoanRecommendations.razor` | AI-recommended products with eligibility |
| 35 | Chatbot Widget | *(floating)* | `ChatbotWidget.razor` | Floating chat bubble on every page |
| 36 | Chatbot Full Page | `/ai/chat` | `ChatbotPage.razor` | Full-page chat interface with conversation history |
| 37 | Financial Insights | `/ai/insights` | `FinancialInsights.razor` | Health score, anomaly alerts, recommendations |
| 46 | Admin AI Dashboard | `/admin/ai-dashboard` | `AdminAiDashboard.razor` | Model metrics, chatbot usage, alerts |

### 21.2 Screen 33: Credit Assessment (`/ai/credit-score`)

**Layout:**
```
┌────────────────────────────────────────────────┐
│                Credit Assessment                │
│                                                 │
│  ┌──────────────────────────────────────────┐  │
│  │         Your VelocityCredit Score         │  │
│  │                                           │  │
│  │          ┌───────────────────┐            │  │
│  │          │                   │            │  │
│  │          │    ◕ 742 / 1000   │            │  │
│  │          │   (circular gauge)│            │  │
│  │          └───────────────────┘            │  │
│  │                                           │  │
│  │  Risk Level: ■ Low                        │  │
│  │  Approval Probability: 85%                │  │
│  └──────────────────────────────────────────┘  │
│                                                 │
│  ┌──────────────┐  ┌──────────────────────┐    │
│  │ Risk Factors  │  │ How to Improve       │    │
│  │ ─────────── │  │ ─────────────────── │    │
│  │ ⚠ Limited    │  │ ✓ Diversify credit   │    │
│  │   credit mix │  │   types              │    │
│  │ ⚠ Short emp  │  │ ✓ Increase emp       │    │
│  │   tenure     │  │   tenure             │    │
│  └──────────────┘  └──────────────────────┘    │
│                                                 │
│  ┌──────────────────────────────────────────┐  │
│  │ Get Score for a Loan Application          │  │
│  │                                           │  │
│  │ Loan Product:  [Personal ▼]               │  │
│  │ Loan Amount:   [₹ 5,00,000      ]        │  │
│  │ Tenure:        [24 months        ]        │  │
│  │                                           │  │
│  │        [ Get AI Credit Score ]             │  │
│  └──────────────────────────────────────────┘  │
└────────────────────────────────────────────────┘
```

**UX Flow:**
1. Page loads → If existing assessment exists, display it
2. User selects loan product + enters amount + tenure
3. Click "Get AI Credit Score" → API call → Loading spinner (max 5s)
4. Display score gauge with animation (0 → actual score)
5. Risk factors and suggestions appear below
6. Color coding: Low=Green, Medium=Yellow, High=Orange, VeryHigh=Red

**Error States:**
- No CIBIL score: "Complete your CIBIL verification first" with link to KYC page
- Model unavailable: "Credit assessment is temporarily unavailable. Please try again later."
- Rate limited: "Please wait a moment before requesting another assessment."

### 21.3 Screen 34: Loan Recommendations (`/ai/recommendations`)

**Layout:**
```
┌────────────────────────────────────────────────┐
│             AI Loan Recommendations              │
│  Personalized for your financial profile         │
│                                                  │
│  ┌─────────────────────┐  ┌──────────────────┐  │
│  │ ⭐ #1 Personal Loan │  │ #2 Business Loan │  │
│  │                      │  │                   │  │
│  │ Match: 72%           │  │ Match: 18%        │  │
│  │ ₹50K – ₹25L         │  │ ₹1L – ₹50L       │  │
│  │ 10% – 18% p.a.      │  │ 12% – 22% p.a.   │  │
│  │                      │  │                   │  │
│  │ ✅ You're eligible!  │  │ ❌ Not eligible   │  │
│  │                      │  │ CIBIL 700 needed  │  │
│  │ [Apply Now]          │  │ [View Details]    │  │
│  └─────────────────────┘  └──────────────────┘  │
│                                                  │
│  ┌─────────────────────┐  ┌──────────────────┐  │
│  │ #3 Emergency Loan   │  │ #4 Education Loan │  │
│  │ Match: 7%           │  │ Match: 3%         │  │
│  │ ...                 │  │ ...               │  │
│  └─────────────────────┘  └──────────────────┘  │
│                                                  │
│  Recommendations expire in 23h 45m. Refresh ↻    │
└────────────────────────────────────────────────┘
```

**UX Flow:**
1. Page loads → Check for cached recommendations (< 24h old)
2. If cached, display immediately
3. If expired/missing, auto-request new recommendations → Loading spinner
4. Cards sorted by match probability
5. Eligible products have green "Apply Now" CTA → navigates to `/loans/apply/personal-info`
6. Ineligible products show reason + "View Details" for improvement tips
7. Countdown timer shows time until recommendations expire

### 21.4 Screen 35: Chatbot Widget (Floating)

**Implementation:** A floating bubble component visible on every authenticated page.

```
┌──────────────┐
│  Ask VeloBot │  ← Floating button (bottom-right corner)
│     💬       │
└──────────────┘

── On click, expands to: ──

┌────────────────────────────┐
│ VeloBot AI Assistant    ✕  │
│ ─────────────────────────  │
│                            │
│ 🤖 Hi! I'm VeloBot. I can │
│    help you with:          │
│    • Loan products         │
│    • EMI calculations      │
│    • Eligibility checks    │
│    • Application FAQs      │
│                            │
│ You: What personal loan    │
│      products do you offer?│
│                            │
│ 🤖 We offer Personal Loans │
│    from ₹50,000 to ₹25L   │
│    at 10-18% p.a. ...      │
│                            │
│ ┌────────────────────────┐ │
│ │ Type a message...   📤 │ │
│ └────────────────────────┘ │
│                            │
│     [Open Full Chat →]     │
└────────────────────────────┘
```

**Behavior:**
- Shows last 5 messages in compact view
- "Open Full Chat" navigates to `/ai/chat` with conversation context
- Widget state persists across page navigations (Blazor circuit)
- Collapsed by default on mobile (show only bubble)
- Badge shows unread count if assistant responded while collapsed

### 21.5 Screen 36: Chatbot Full Page (`/ai/chat`)

**Layout:**
```
┌────────────────────────────────────────────────┐
│ AI Chat                                         │
│                                                 │
│ ┌──────────┐  ┌──────────────────────────────┐ │
│ │Conversn's│  │                               │ │
│ │──────────│  │ 🤖 Welcome! How can I help?   │ │
│ │ Loan Q&A │  │                               │ │
│ │ Apr 14   │  │ You: Can I get a 5L personal  │ │
│ │          │  │      loan at 12%?             │ │
│ │ EMI Help │  │                               │ │
│ │ Apr 13   │  │ 🤖 Let me calculate that for  │ │
│ │          │  │    you!                        │ │
│ │ Docs FAQ │  │    📊 EMI: ₹23,537/month      │ │
│ │ Apr 12   │  │    Total: ₹5,64,888           │ │
│ │          │  │    Interest: ₹64,888           │ │
│ │ + New    │  │                               │ │
│ │          │  │ You: Am I eligible?            │ │
│ │          │  │                               │ │
│ │          │  │ 🤖 Checking your eligibility...│ │
│ │          │  │    ✅ You're eligible!          │ │
│ │          │  │    VelocityScore: 720 (Good)   │ │
│ │          │  │    DTI: 35% (max: 50%)        │ │
│ │          │  │                               │ │
│ │          │  │ ┌──────────────────────────┐  │ │
│ │          │  │ │ Type a message...     📤 │  │ │
│ │          │  │ └──────────────────────────┘  │ │
│ └──────────┘  └──────────────────────────────┘ │
└────────────────────────────────────────────────┘
```

**UX Flow:**
1. Left sidebar: conversation list (most recent first)
2. Right panel: active conversation messages
3. New message → POST to `/chatbot/message` → Typing indicator → Response rendered
4. Tool usage shown as inline badges (e.g., `📊 calculate_emi`)
5. Markdown rendering in assistant responses (bold, lists, code blocks)
6. "New conversation" button starts fresh context
7. Conversation auto-titled from first message

**Mobile:** Single-column layout — conversation list accessible via hamburger menu

### 21.6 Screen 37: Financial Insights (`/ai/insights`)

**Layout:**
```
┌────────────────────────────────────────────────┐
│              Financial Insights                  │
│                                                  │
│  ┌──────────────────────────────────────────┐   │
│  │  Your Financial Health                    │   │
│  │                                           │   │
│  │  ┌─────────┐  Category: ■ AtRisk          │   │
│  │  │  62/100  │  Savings Rate: 8%            │   │
│  │  │ (gauge)  │  DTI Ratio: 45%              │   │
│  │  └─────────┘                               │   │
│  │                                           │   │
│  │  Recommendations:                         │   │
│  │  • Aim for 20% savings rate               │   │
│  │  • Reduce credit card utilization (<30%)  │   │
│  │  • Ensure all EMIs paid on time           │   │
│  └──────────────────────────────────────────┘   │
│                                                  │
│  ┌──────────────────────────────────────────┐   │
│  │  Risk Factor Analysis                     │   │
│  │  ┌──────────────────────────────┐         │   │
│  │  │ Credit Utilization ████████░ 35% │     │   │
│  │  │ Past Due Payments  ██████░░░ 28% │     │   │
│  │  │ DTI Ratio          ████░░░░░ 18% │     │   │
│  │  │ Income Level       ██░░░░░░░ 10% │     │   │
│  │  │ Other              ██░░░░░░░  9% │     │   │
│  │  └──────────────────────────────┘         │   │
│  └──────────────────────────────────────────┘   │
│                                                  │
│  ┌──────────────────────────────────────────┐   │
│  │  Spending Anomaly Alerts (3 active)       │   │
│  │                                           │   │
│  │  🔴 Unusual ₹48,500 transaction at 2 AM  │   │
│  │     Apr 13 · High severity                │   │
│  │     [View] [Dismiss]                      │   │
│  │                                           │   │
│  │  🟡 Frequent transactions: 24 in 1 day    │   │
│  │     Apr 12 · Medium severity              │   │
│  │     [View] [Dismiss]                      │   │
│  │                                           │   │
│  │  🟢 New merchant category detected        │   │
│  │     Apr 10 · Low severity                 │   │
│  │     [View] [Dismiss]                      │   │
│  └──────────────────────────────────────────┘   │
└────────────────────────────────────────────────┘
```

**UX Flow:**
1. Page loads → Fetch financial health assessment + anomaly alerts
2. Health gauge renders with animation
3. Risk factor bars use horizontal bar chart (MudBlazor Charts)
4. Anomaly alerts sorted by severity (High → Medium → Low)
5. "Dismiss" opens modal for dismissal reason (min 10 chars)
6. "View" navigates to transaction detail in Phase 3 analytics
7. Health score color: Healthy=Green (70–100), AtRisk=Yellow (40–69), Critical=Red (0–39)

### 21.7 Screen 46 (Admin): AI Dashboard (`/admin/ai-dashboard`)

**Layout:**
```
┌────────────────────────────────────────────────┐
│             Admin AI Dashboard                   │
│                                                  │
│  ┌───────┐  ┌───────┐  ┌───────┐  ┌──────────┐│
│  │Models │  │Active │  │Monthly│  │  Alerts  ││
│  │   4   │  │Convo's│  │  Cost │  │  45 ⚠️   ││
│  │       │  │  892  │  │ $45   │  │  8 🔴    ││
│  └───────┘  └───────┘  └───────┘  └──────────┘│
│                                                  │
│  ┌──────────────────────────────────────────┐   │
│  │  Model Performance                        │   │
│  │                                           │   │
│  │  Model              Version  Status  Pred │   │
│  │  ───────────────────────────────────────  │   │
│  │  Credit Scoring     v1       ✅ OK   1523 │   │
│  │  Loan Recommend.    v1       ✅ OK    892 │   │
│  │  Anomaly Detection  v1       ✅ OK  45200 │   │
│  │  Financial Health   v3       ✅ OK    234 │   │
│  └──────────────────────────────────────────┘   │
│                                                  │
│  ┌──────────────────────────────────────────┐   │
│  │  Chatbot Usage (Top Tools)                │   │
│  │  get_loan_products  ████████████ 1203     │   │
│  │  calculate_emi      ██████████░  987      │   │
│  │  search_faq         ████████░░░  856      │   │
│  │  check_eligibility  ███░░░░░░░░  234      │   │
│  └──────────────────────────────────────────┘   │
│                                                  │
│  ┌──────────────────────────────────────────┐   │
│  │  Recent Credit Assessment Overrides       │   │
│  │  (List of admin overrides with reasons)   │   │
│  └──────────────────────────────────────────┘   │
└────────────────────────────────────────────────┘
```

---

## Next Document

Continue to [05-CROSS_CUTTING_CONCERNS.md](05-CROSS_CUTTING_CONCERNS.md) for security, testing strategy, performance, observability, corner cases, recommendations, implementation order, and glossary.
