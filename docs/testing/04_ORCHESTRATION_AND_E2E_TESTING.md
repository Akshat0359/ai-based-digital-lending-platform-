# Document 4: Orchestration Flow & End-to-End Testing

## Table of Contents

1. [Orchestration Design Overview](#1-orchestration-design-overview)
2. [End-to-End Flow: Complete Loan Journey](#2-end-to-end-flow-complete-loan-journey)
3. [E2E Test: Registration Through Credit Assessment](#3-e2e-test-registration-through-credit-assessment)
4. [E2E Test: Log Analyzer → Financial Statement → AI Analysis](#4-e2e-test-log-analyzer--financial-statement--ai-analysis)
5. [E2E Test: Loan Application → Review → Approval](#5-e2e-test-loan-application--review--approval)
6. [E2E Test: Loan → Payment → Dashboard](#6-e2e-test-loan--payment--dashboard)
7. [E2E Test: Chatbot → EMI Calculation → Loan Application](#7-e2e-test-chatbot--emi-calculation--loan-application)
8. [Module Connection Verification](#8-module-connection-verification)
9. [Lending System Testing](#9-lending-system-testing)
10. [Admin Workflow Testing](#10-admin-workflow-testing)

---

## 1. Orchestration Design Overview

VelocityCredit uses an **orchestration-based design** where the modules connect through the MediatR (CQRS) pipeline. Each API request flows through:

```
HTTP Request → Controller → MediatR Command/Query
                                    ↓
                           Validation Behavior
                                    ↓
                           Performance Behavior
                                    ↓
                           Handler (Business Logic)
                                    ↓
                           Unit of Work + Repositories
                                    ↓
                           Database / External Services
```

### Module Connections

```
┌─────────────────────────────────────────────────────────────────────┐
│                        ORCHESTRATION LAYER                         │
│                    (MediatR CQRS Pipeline)                         │
├───────────┬──────────────┬──────────────┬──────────────────────────┤
│           │              │              │                          │
│ AUTH      │ LOG ANALYZER │ AI MODULE    │ LENDING SYSTEM           │
│ MODULE    │ MODULE       │              │                          │
│           │              │              │                          │
│ ✓ Register│ ✓ Upload CSV │ ✓ Credit     │ ✓ Loan Products          │
│ ✓ Login   │ ✓ Parse      │   Scoring    │ ✓ Applications           │
│ ✓ JWT     │ ✓ Categorize │ ✓ Financial  │ ✓ Review/Approve         │
│ ✓ Profile │ ✓ Financial  │   Health     │ ✓ Disbursement           │
│ ✓ KYC     │   Statement  │ ✓ Loan Reco  │ ✓ EMI Payments           │
│           │ ✓ Income/    │ ✓ Anomaly    │ ✓ Foreclosure            │
│           │   Expense/   │   Detection  │ ✓ Auto-Debit             │
│           │   Savings    │ ✓ AI Chatbot │                          │
├───────────┴──────┬───────┴──────────────┴──────────────────────────┤
│                  │                                                  │
│     DATA FLOW: Financial Statement feeds into AI Credit Scoring     │
│     DATA FLOW: AI Credit Score used in Loan Application Review     │
│     DATA FLOW: Borrower Profile connects all modules via UserId    │
│                                                                     │
└─────────────────────────────────────────────────────────────────────┘
```

### Key Orchestration Points

| From Module | To Module | Data Flow |
|-------------|-----------|-----------|
| Auth → All | User ID and JWT claims propagated to all requests |
| Auth → Lending | Borrower profile required for loan applications |
| Log Analyzer → AI | Financial Statement feeds into credit scoring model |
| Log Analyzer → AI | Transaction records feed into anomaly detection |
| AI → Lending | Credit assessment used during application review |
| AI → Lending | Loan recommendations suggest suitable products |
| Lending → Payment | Approved loans generate EMI schedules |
| Chatbot → All | Chatbot can query loan products and calculate EMIs |

---

## 2. End-to-End Flow: Complete Loan Journey

This is the complete happy-path flow a borrower goes through. Test each step sequentially.

```
Step 1: Register Account
        ↓
Step 2: Login (get JWT)
        ↓
Step 3: Create Borrower Profile
        ↓
Step 4: Submit KYC
        ↓
Step 5: Upload Bank Statement (Log Analyzer)
        ↓
Step 6: View Financial Statement (auto-generated)
        ↓
Step 7: Review Income/Expense/Savings Analysis
        ↓
Step 8: Get AI Credit Score
        ↓
Step 9: Get Financial Health Assessment
        ↓
Step 10: Get Loan Recommendations
        ↓
Step 11: Browse Loan Products
        ↓
Step 12: Check Product Eligibility
        ↓
Step 13: Calculate EMI
        ↓
Step 14: Create Loan Application (Draft)
        ↓
Step 15: Upload Documents
        ↓
Step 16: Submit Application
        ↓
Step 17: [Admin] Pick Up Application for Review
        ↓
Step 18: [Admin] Review Credit Assessment
        ↓
Step 19: [Admin] Approve/Reject Application
        ↓
Step 20: View Loan (if approved)
        ↓
Step 21: View Repayment Schedule
        ↓
Step 22: Make EMI Payment
        ↓
Step 23: View Payment History
        ↓
Step 24: View Dashboard Summary
```

---

## 3. E2E Test: Registration Through Credit Assessment

This test validates the connection from Auth → Profile → Log Analyzer → AI.

### Step-by-Step

**Step 1: Register**
```http
POST /api/v1/authentication/register
{
  "email": "e2e_test@example.com",
  "password": "E2eTestPassword123!",
  "userName": "e2etester"
}
```
✅ Save `accessToken` and `user.id`

**Step 2: Create Borrower Profile**
```http
POST /api/v1/borrower/profile
Authorization: Bearer <token>
{
  "firstName": "E2E",
  "lastName": "Tester",
  "dateOfBirth": "1988-06-15",
  "gender": "Male",
  "panNumber": "TESTK1234L",
  "aadhaarNumber": "999988887777",
  "phoneNumber": "+919999888877",
  "email": "e2e_test@example.com",
  "addressLine1": "456 Test Street",
  "city": "Mumbai",
  "state": "Maharashtra",
  "pinCode": "400001",
  "employmentType": "Salaried",
  "employerName": "Test Corp",
  "monthlyIncome": 100000,
  "existingEmiAmount": 10000
}
```
✅ Save `borrowerId`

**Step 3: Submit KYC**
```http
POST /api/v1/borrower/kyc/submit
Authorization: Bearer <token>
```
✅ Verify KYC status is `Submitted`

**Step 4: Upload Bank Statement**
```http
POST /api/v1/analytics/upload
Authorization: Bearer <token>
Content-Type: multipart/form-data
file: sample_bank_statement.csv
bankName: "SBI"
```
✅ Save `transactionLogId`

**Step 5: Verify Financial Statement Was Generated**
```http
GET /api/v1/analytics/logs/{logId}/statement
Authorization: Bearer <token>
```
✅ Verify `totalIncome`, `totalExpenses`, `netSavings` are populated

**Step 6: Get AI Credit Score**
```http
POST /api/v1/ai/credit-score
Authorization: Bearer <token>
{
  "borrowerId": "<borrowerId>",
  "loanProductId": "<any-product-id>",
  "loanAmount": 500000,
  "tenureMonths": 36,
  "proposedEmi": 16000
}
```
✅ Verify `velocityScore`, `riskLevel`, `riskFactors` returned

**Step 7: Get Financial Health**
```http
GET /api/v1/ai/financial-health/{borrowerId}
Authorization: Bearer <token>
```
✅ Verify `healthCategory`, `healthScore`, `recommendations` returned

**Step 8: Get Loan Recommendations**
```http
GET /api/v1/ai/recommendations/{borrowerId}
Authorization: Bearer <token>
```
✅ Verify recommendations list returned with product details

### Verification Checklist

- [ ] Registration creates a user with Borrower role
- [ ] Borrower profile is linked to the user
- [ ] Bank statement upload triggers automatic parsing
- [ ] Financial statement is auto-generated from parsed transactions
- [ ] AI credit score uses borrower profile + financial data
- [ ] Financial health assessment uses the same data
- [ ] Loan recommendations consider borrower eligibility

---

## 4. E2E Test: Log Analyzer → Financial Statement → AI Analysis

This test validates the data pipeline from raw upload to AI consumption.

### Step-by-Step

**Step 1: Upload a CSV with 3+ months of data** (use the sample from Document 2)

**Step 2: Verify parsing completed**
```http
GET /api/v1/analytics/logs
```
✅ Check `parseStatus` is `Parsed` and `recordCount` > 0

**Step 3: Verify transactions are categorized**
```http
GET /api/v1/analytics/logs/{logId}/transactions?page=1&pageSize=100
```
✅ Each transaction has a `category` assigned
✅ `isRecurring` is true for repeated transactions (Salary, Rent, EMI)
✅ Both Credit and Debit transactions are present

**Step 4: Verify Financial Statement**
```http
GET /api/v1/analytics/logs/{logId}/statement
```
✅ `incomeBreakdown` contains categorized income sources
✅ `expenseBreakdown` contains categorized expenses
✅ `monthlyTrends` has entries for each month
✅ `incomeStabilityScore` is populated (requires 3+ months)

**Step 5: Verify Income Analysis pulls from the statement**
```http
GET /api/v1/analytics/logs/{logId}/income
```
✅ `totalIncome` matches the statement

**Step 6: Verify Expense Analysis pulls from the statement**
```http
GET /api/v1/analytics/logs/{logId}/expenses
```
✅ `totalExpenses` matches the statement

**Step 7: Verify Savings Analysis pulls from the statement**
```http
GET /api/v1/analytics/logs/{logId}/savings
```
✅ `netSavings` = `totalIncome` - `totalExpenses` from statement

**Step 8: Verify AI consumes financial data**
```http
POST /api/v1/ai/credit-score
{
  "borrowerId": "<borrowerId>",
  "loanProductId": "<productId>",
  "loanAmount": 300000,
  "tenureMonths": 24,
  "proposedEmi": 14000
}
```
✅ Credit score considers financial statement data (income, expenses, DTI)

---

## 5. E2E Test: Loan Application → Review → Approval

This test validates the lending workflow with admin orchestration.

### Borrower Steps

**Step 1: Get loan product**
```http
GET /api/v1/loan-products?pageNumber=1&pageSize=10
```
✅ Save a `loanProductId`

**Step 2: Check eligibility**
```http
GET /api/v1/loan-products/{productId}/eligibility
Authorization: Bearer <borrower-token>
```
✅ Verify eligibility result (eligible or reasons for ineligibility)

**Step 3: Calculate EMI**
```http
GET /api/v1/loan-products/calculator?principal=500000&ratePerAnnum=12.5&tenureMonths=36
```
✅ Verify EMI amount, total payable, total interest returned

**Step 4: Create loan application**
```http
POST /api/v1/applications
Authorization: Bearer <borrower-token>
{
  "loanProductId": "<product-id>",
  "requestedAmount": 500000,
  "requestedTenureMonths": 36,
  "purpose": "Home renovation"
}
```
✅ Application created in `Draft` status
✅ Save `applicationId`

**Step 5: Save wizard steps (optional)**
```http
PUT /api/v1/applications/{applicationId}/step
Authorization: Bearer <borrower-token>
{
  "stepNumber": 1,
  "stepData": "{\"personalInfo\":\"completed\"}"
}
```

**Step 6: Upload documents**
```http
POST /api/v1/documents/upload
Authorization: Bearer <borrower-token>
Content-Type: multipart/form-data
file: salary_slip.pdf
ownerId: <applicationId>
ownerType: LoanApplication
documentType: SalarySlip
```
✅ Document uploaded with 201 Created

**Step 7: Submit application**
```http
POST /api/v1/applications/{applicationId}/submit
Authorization: Bearer <borrower-token>
```
✅ Status transitions: `Draft` → `Submitted`

### Admin Steps

**Step 8: Admin views application queue**
```http
GET /api/v1/admin/applications?status=Submitted
Authorization: Bearer <admin-token>
```
✅ Submitted application appears in queue

**Step 9: Admin picks up application**
```http
POST /api/v1/admin/applications/{applicationId}/pick-up
Authorization: Bearer <admin-token>
```
✅ Status transitions: `Submitted` → `UnderReview`

**Step 10: Admin reviews credit assessment**
```http
GET /api/v1/ai/credit-score/{borrowerId}
Authorization: Bearer <admin-token>
```
✅ AI credit assessment available for review

**Step 11: Admin approves application**
```http
POST /api/v1/admin/applications/{applicationId}/review
Authorization: Bearer <admin-token>
{
  "approve": true,
  "notes": "Good credit profile, stable income",
  "approvedAmount": 500000,
  "approvedTenureMonths": 36,
  "approvalConditions": "Subject to document verification"
}
```
✅ Status transitions: `UnderReview` → `Approved`

### Verification Checklist

- [ ] Application status lifecycle: Draft → Submitted → UnderReview → Approved
- [ ] Admin can see application in review queue
- [ ] Admin can view borrower's AI credit assessment during review
- [ ] Approved amount and conditions are recorded
- [ ] Borrower sees updated status in their applications list

---

## 6. E2E Test: Loan → Payment → Dashboard

This test validates post-approval flow including payments.

### Step 1: View Approved Loan

```http
GET /api/v1/loans/my
Authorization: Bearer <borrower-token>
```
✅ Approved/disbursed loan appears in the list

### Step 2: View Loan Detail

```http
GET /api/v1/loans/{loanId}
Authorization: Bearer <borrower-token>
```
✅ Loan details include amount, tenure, interest rate, status

### Step 3: View Repayment Schedule

```http
GET /api/v1/loans/{loanId}/schedule
Authorization: Bearer <borrower-token>
```
✅ EMI schedule lists all installments with due dates, principal, interest, balance

### Step 4: Create Payment Order

```http
POST /api/v1/payments/create-order
Authorization: Bearer <borrower-token>
{
  "loanId": "<loan-id>",
  "emiId": "<first-emi-id>",
  "amount": 16607.00
}
```
⚠️ Requires `Razorpay:KeyId` / `Razorpay:KeySecret` to be configured (see [01 — Payments & Razorpay § 3](../readiness/01_PAYMENTS_AND_RAZORPAY.md#3-configuration-required-for-manual-testing)). When configured against the Razorpay sandbox, the endpoint returns a Razorpay order ID that the UI feeds into Razorpay Checkout.

> **Note:** The `CreatePaymentOrderCommandHandler` now talks to the real Razorpay API via `IRazorpayService` — the previous "requires Razorpay SDK integration" stub has been replaced. If Razorpay credentials are missing the handler surfaces a descriptive 400 explaining the misconfiguration rather than a 500.

### Step 5: View Payment History

```http
GET /api/v1/payments/history?loanId={loanId}
Authorization: Bearer <borrower-token>
```
✅ Payment records listed

### Step 6: View Dashboard Summary

```http
GET /api/v1/loans/dashboard
Authorization: Bearer <borrower-token>
```
✅ Dashboard shows:
- KYC status
- Active loan count
- Next EMI due date and amount
- Overdue summary

---

## 7. E2E Test: Chatbot → EMI Calculation → Loan Application

This test validates how the chatbot connects to other modules.

### Step 1: Ask Chatbot About Products

```http
POST /api/v1/chatbot/message
Authorization: Bearer <borrower-token>
{
  "message": "What types of loans do you offer and what are the interest rates?"
}
```
✅ Chatbot returns loan product information using FAQ plugin

### Step 2: Ask for EMI Calculation

```http
POST /api/v1/chatbot/message
Authorization: Bearer <borrower-token>
{
  "message": "Calculate EMI for a personal loan of 5 lakhs at 12% for 3 years",
  "conversationId": "<conversation-id>"
}
```
✅ Chatbot uses EmiCalculator plugin and returns accurate calculation

### Step 3: Ask About Eligibility

```http
POST /api/v1/chatbot/message
Authorization: Bearer <borrower-token>
{
  "message": "What are the eligibility requirements for a personal loan?",
  "conversationId": "<conversation-id>"
}
```
✅ Chatbot returns eligibility criteria using FAQ plugin

### Step 4: Navigate to Loan Application

After gathering info from chatbot, apply for a loan:
```http
POST /api/v1/applications
Authorization: Bearer <borrower-token>
{
  "loanProductId": "<personal-loan-product-id>",
  "requestedAmount": 500000,
  "requestedTenureMonths": 36,
  "purpose": "Based on chatbot recommendation"
}
```
✅ Application created — chatbot data informed the decision

---

## 8. Module Connection Verification

Use this checklist to verify all module connections work correctly:

### Auth → All Modules

| Test | Action | Expected |
|------|--------|----------|
| Auth → Analytics | Upload bank statement with valid token | 201 Created |
| Auth → AI | Request credit score with valid token | 200 OK |
| Auth → Chatbot | Send chatbot message with valid token | 200 OK |
| Auth → Lending | Create loan application with valid token | 201 Created |
| Auth → Payments | View payment history with valid token | 200 OK |
| No Auth → Protected | Access any protected endpoint without token | 401 Unauthorized |

### Log Analyzer → AI

| Test | Action | Expected |
|------|--------|----------|
| Statement → Credit Score | Request credit score after uploading statement | Score considers income/expense data |
| Statement → Financial Health | Request health after uploading statement | Health considers savings rate |
| Transactions → Anomaly Detection | Run anomaly detection on uploaded transactions | Anomalies flagged if present |

### AI → Lending

| Test | Action | Expected |
|------|--------|----------|
| Credit Score → Application | View credit assessment during application review | Assessment available |
| Recommendations → Products | Recommended products match actual product catalog | Valid product IDs |

### Lending → Payments

| Test | Action | Expected |
|------|--------|----------|
| Approved Loan → EMI Schedule | View schedule for approved loan | Schedule with installments |
| Active Loan → Payment | Create payment order for active loan | Razorpay order created |

---

## 9. Lending System Testing

### Test 9.1: Browse Loan Products (Public)

```http
GET /api/v1/loan-products
```
✅ Returns active products (no auth required)

### Test 9.2: Loan Product Detail

```http
GET /api/v1/loan-products/{id}
```
✅ Product details with interest rate, tenure range, max amount

### Test 9.3: EMI Calculator

```http
GET /api/v1/loan-products/calculator?principal=1000000&ratePerAnnum=10.5&tenureMonths=60
```
✅ EMI = ₹21,494 (approximately) for ₹10L at 10.5% for 5 years

### Test 9.4: Eligibility Check

```http
GET /api/v1/loan-products/{id}/eligibility
Authorization: Bearer <borrower-token>
```
✅ Returns eligible/not eligible with reasons

### Test 9.5: Application Lifecycle

| Step | Endpoint | Status Before | Status After |
|------|----------|--------------|--------------|
| Create | POST /applications | (none) | Draft |
| Save Step | PUT /applications/{id}/step | Draft | Draft |
| Add Guarantor | POST /applications/{id}/guarantors | Draft | Draft |
| Submit | POST /applications/{id}/submit | Draft | Submitted |
| [Admin] Pick Up | POST /admin/applications/{id}/pick-up | Submitted | UnderReview |
| [Admin] Approve | POST /admin/applications/{id}/review | UnderReview | Approved |
| [Admin] Reject | POST /admin/applications/{id}/review | UnderReview | Rejected |
| Cancel | POST /applications/{id}/cancel | Draft/Submitted/Approved | Cancelled |

### Test 9.6: Guarantor Management

**Add guarantor:**
```http
POST /api/v1/applications/{applicationId}/guarantors
Authorization: Bearer <borrower-token>
{
  "name": "Priya Sharma",
  "relationship": "Spouse",
  "phoneNumber": "+919876543210",
  "email": "priya@example.com",
  "panNumber": "BCDEG5678H",
  "employmentType": "Salaried",
  "monthlyIncome": 65000
}
```
✅ Guarantor added (max 2 per application)

**Remove guarantor:**
```http
DELETE /api/v1/applications/{applicationId}/guarantors/{guarantorId}
Authorization: Bearer <borrower-token>
```
✅ Guarantor removed (only in Draft status)

---

## 10. Admin Workflow Testing

### Test 10.1: Admin Dashboard

Access the Admin Dashboard page to verify:
- ✅ Total applications by status
- ✅ Recent application activity
- ✅ System health metrics

### Test 10.2: Application Review Workflow (Admin UI)

1. Navigate to Admin Applications Queue page
2. Filter by `Submitted` status
3. Click on an application to review
4. **Verify:** Borrower profile, documents, and AI credit assessment displayed
5. Approve or reject with notes

### Test 10.3: Admin Borrower Analytics

```http
GET /api/v1/admin/borrowers/{borrowerId}/financial-statements
Authorization: Bearer <admin-token>
```
✅ Admin can see borrower's financial statements for due diligence

---

**Previous:** [Document 3: AI Features & Chatbot Testing](03_AI_FEATURES_AND_CHATBOT_TESTING.md)
**Next:** [Document 5: Gap Analysis & Missing Features](05_GAP_ANALYSIS_AND_MISSING_FEATURES.md)
