# API REFERENCE

> **LoanFlow Platform** — Complete API Documentation  
> Base URL: `https://localhost:7123/api/v1`  
> All responses wrapped in `ApiResponse<T>` envelope  
> Authentication: JWT Bearer token (except where noted)

---

## Response Envelope

```json
// Success
{
  "success": true,
  "message": "Operation completed successfully",
  "data": { ... }
}

// Failure
{
  "success": false,
  "message": "Error description",
  "data": null
}
```

## HTTP Status Codes

| Code | Meaning |
|---|---|
| 200 | Success |
| 201 | Resource created |
| 400 | Validation error or business rule violation |
| 401 | Missing or invalid JWT token |
| 403 | Insufficient role/permission |
| 404 | Resource not found |
| 409 | Conflict (optimistic concurrency) |
| 413 | Payload too large (webhook body > 64KB) |
| 429 | Rate limit exceeded |
| 500 | Unhandled server error |

---

## Authentication Endpoints

### `POST /api/v1/authentication/register`

**Auth:** None (public)  
**Used by:** Customer Web — Register page  

**Input:**
```json
{
  "email": "user@example.com",
  "password": "SecurePass123!",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

**Validation:**
- `email`: required, valid email format, unique in system
- `password`: 8–100 characters, complexity rules per PasswordPolicyOptions
- `firstName`, `lastName`: required, max 100 chars

**Output (200):**
```json
{
  "data": {
    "userId": "guid",
    "email": "user@example.com",
    "accessToken": "eyJ...",
    "refreshToken": "opaque-token",
    "expiresAt": "2026-06-11T08:00:00Z"
  }
}
```

**Errors:** 400 (email already registered), 400 (validation)

---

### `POST /api/v1/authentication/login`

**Auth:** None (public)  

**Input:**
```json
{
  "email": "user@example.com",
  "password": "SecurePass123!"
}
```

**Output (200):**
```json
{
  "data": {
    "userId": "guid",
    "email": "user@example.com",
    "accessToken": "eyJ...",
    "refreshToken": "opaque-token",
    "expiresAt": "2026-06-11T08:00:00Z",
    "roles": ["Borrower"]
  }
}
```

**Errors:** 400 (invalid credentials)

---

### `POST /api/v1/authentication/refresh-token`

**Auth:** None (public — uses refresh token)  

**Input:**
```json
{
  "refreshToken": "opaque-refresh-token"
}
```

**Output (200):** New token pair (same shape as login)  
**Errors:** 400 (token expired, revoked, or not found)

---

### `POST /api/v1/authentication/logout`

**Auth:** Bearer token required  

**Input:**
```json
{
  "refreshToken": "opaque-refresh-token"
}
```

**Output (200):** `{ "data": true }`  
**Errors:** 401

---

### `POST /api/v1/authentication/forgot-password`

**Auth:** None (public)  

**Input:** `{ "email": "user@example.com" }`  
**Output (200):** Always success (to prevent email enumeration)

---

### `POST /api/v1/authentication/reset-password`

**Auth:** None (public)  

**Input:**
```json
{
  "email": "user@example.com",
  "token": "reset-token-from-email",
  "newPassword": "NewSecurePass123!"
}
```

**Output (200):** `{ "data": true }`  
**Errors:** 400 (invalid or expired token), 400 (password policy violation)

---

### `POST /api/v1/authentication/change-password`

**Auth:** Bearer token required  

**Input:**
```json
{
  "currentPassword": "OldPass123!",
  "newPassword": "NewPass456!"
}
```

**Output (200):** `{ "data": true }`  
**Errors:** 400 (current password wrong), 400 (password policy)

---

### `POST /api/v1/authentication/confirm-email`

**Auth:** None (public)  

**Input:** `{ "userId": "guid", "token": "email-confirmation-token" }`  
**Output (200):** `{ "data": true }`

---

## Borrower Endpoints

### `POST /api/v1/borrowers`

**Auth:** Bearer (Borrower role)  
**Used by:** BorrowerOnboarding page  

**Input:**
```json
{
  "firstName": "Jane",
  "lastName": "Doe",
  "dateOfBirth": "1990-05-15",
  "gender": "Female",
  "panNumber": "ABCDE1234F",
  "aadhaarNumber": "123456789012",
  "phoneNumber": "+919876543210",
  "addressLine1": "123 Main Street",
  "city": "Mumbai",
  "state": "Maharashtra",
  "pinCode": "400001",
  "employmentType": "Salaried",
  "employerName": "Tech Corp",
  "monthlyIncome": 75000,
  "existingEmiAmount": 5000
}
```

**Validation:**
- `panNumber`: regex `^[A-Z]{3}[PCHABGJLFT][A-Z][0-9]{4}[A-Z]$`
- `aadhaarNumber`: 12-digit (stored as SHA-256 hash + last 4 digits)
- `phoneNumber`: `+91XXXXXXXXXX` format
- `pinCode`: 6-digit Indian PIN code
- `monthlyIncome`: > 0
- `dateOfBirth`: must be 18–70 years old

**Output (200):** Borrower profile DTO  
**Errors:** 400 (validation), 409 (borrower profile already exists)

---

### `GET /api/v1/borrowers/me`

**Auth:** Bearer (Borrower role)  
**Output (200):** Full borrower profile (Aadhaar masked)

---

### `POST /api/v1/borrowers/submit-kyc`

**Auth:** Bearer (Borrower role)  
**Input:** None (uses current user's borrower profile)  
**Output (200):** `{ "data": true }`  
**Errors:** 400 (KYC already submitted or verified)

---

## Bureau Endpoints

### `POST /api/v1/bureau/check-score`

**Auth:** Bearer (Borrower role)  
**Rate Limit:** 3 requests per minute per user  
**Used by:** CreditAssessment page, pre-application flow  

**Input:** None (uses current user's borrower profile)  

**Output (200):**
```json
{
  "data": {
    "cibilScore": 750,
    "source": "Mock",
    "checkedAt": "2026-06-11T07:30:00Z",
    "expiresAt": "2026-09-11T07:30:00Z",
    "providerReference": "INQ-123456"
  }
}
```

**Errors:** 429 (rate limit), 400 (no borrower profile)

---

## Loan Products Endpoints

### `GET /api/v1/loan-products`

**Auth:** Bearer  
**Output (200):** List of available loan products

---

### `GET /api/v1/loan-products/{id}`

**Auth:** Bearer  
**Output (200):** Single loan product detail  
**Errors:** 404

---

## Loan Application Endpoints

### `POST /api/v1/loan-applications`

**Auth:** Bearer (Borrower role, KYC Verified required)  

**Input:**
```json
{
  "loanProductId": "guid",
  "requestedAmount": 500000,
  "requestedTenureMonths": 24,
  "purpose": "Home renovation"
}
```

**Validation:**
- Borrower KYC must be Verified
- No active pending application
- `requestedAmount` within product min/max limits
- `requestedTenureMonths` within product range

**Output (200):** Loan application DTO with status "Submitted"  
**Errors:** 400 (KYC not verified), 409 (active application exists)

---

### `GET /api/v1/loan-applications`

**Auth:** Bearer  
**Query params:** `pageNumber`, `pageSize`, `status`  
**Output (200):** Paged list of borrower's loan applications

---

### `GET /api/v1/loan-applications/{id}`

**Auth:** Bearer  
**Output (200):** Full application detail with status history  
**Errors:** 404

---

## Loans Endpoints

### `GET /api/v1/loans`

**Auth:** Bearer  
**Output (200):** All loans for current borrower

---

### `GET /api/v1/loans/{id}`

**Auth:** Bearer  
**Output (200):** Full loan detail with current outstanding, EMI schedule summary  
**Errors:** 404

---

### `GET /api/v1/loans/{id}/emi-schedule`

**Auth:** Bearer  
**Output (200):** Full EMI installment list with status (Upcoming/Paid/Overdue)

---

## Payment Endpoints

### `POST /api/v1/payments/create-order`

**Auth:** Bearer (Borrower, owns loan)  
**Used by:** PayEmi page  

**Input:**
```json
{
  "loanId": "guid",
  "emiId": "guid",
  "amount": 15000.00
}
```

**Output (200):**
```json
{
  "data": {
    "razorpayOrderId": "order_xxx",
    "amount": 1500000,
    "currency": "INR",
    "razorpayKey": "rzp_test_xxx",
    "receipt": "EMI-001"
  }
}
```

**Errors:** 400 (EMI already paid, loan closed, amount mismatch)

---

### `POST /api/v1/payments/verify`

**Auth:** Bearer  
**Used by:** PayEmi page (after Razorpay checkout callback)  

**Input:**
```json
{
  "razorpayOrderId": "order_xxx",
  "razorpayPaymentId": "pay_xxx",
  "razorpaySignature": "hmac-sha256-signature"
}
```

**Output (200):** Payment verification result  
**Errors:** 400 (invalid signature, payment already processed)

---

### `POST /api/v1/payments/webhook`

**Auth:** None (anonymous — HMAC verified via `X-Razorpay-Signature` header)  
**Body size limit:** 64KB (returns 413 if exceeded)  
**Used by:** Razorpay webhook delivery  

**Input:** Raw Razorpay webhook JSON body  
**Output (200):** Empty OK response  
**Errors:** 400 (invalid signature), 413 (body too large)

---

### `GET /api/v1/payments/history`

**Auth:** Bearer  
**Query params:** `loanId` (optional), `status` (optional), `pageNumber`, `pageSize`  
**Output (200):** Paged payment history

---

### `GET /api/v1/payments/{id}`

**Auth:** Bearer  
**Output (200):** Full payment detail  
**Errors:** 404

---

### `GET /api/v1/payments/{id}/receipt`

**Auth:** Bearer  
**Output (200):** Payment receipt data (for PDF rendering)  
**Errors:** 404 (not found or not yet captured)

---

### `POST /api/v1/payments/foreclosure/create-order`

**Auth:** Bearer  
**Input:** `{ "loanId": "guid", "amount": 450000.00 }`  
**Output (200):** Razorpay order for foreclosure amount  
**Errors:** 400 (loan not active)

---

### `POST /api/v1/payments/foreclosure/complete`

**Auth:** Bearer  
**Input:**
```json
{
  "loanId": "guid",
  "razorpayPaymentId": "pay_xxx",
  "razorpaySignature": "hmac-sha256"
}
```

**Output (200):** Final loan closure confirmation  
**Errors:** 400 (signature invalid, loan not in foreclosure)

---

### `GET /api/v1/payments/disbursements/by-loan/{loanId}`

**Auth:** Bearer  
**Output (200):** Disbursement transfer status for the loan  
**Errors:** 404

---

### `GET /api/v1/payments/auto-debit/{loanId}`

**Auth:** Bearer  
**Output (200):** Auto-debit mandate status and details

---

### `POST /api/v1/payments/auto-debit/{loanId}/setup`

**Auth:** Bearer  
**Output (200):** `{ "authorizationUrl": "https://razorpay.com/..." }`  
**Errors:** 400 (existing active mandate)

---

### `DELETE /api/v1/payments/auto-debit/{mandateId}`

**Auth:** Bearer  
**Output (200):** `{ "data": true }` — mandate cancelled

---

### `POST /api/v1/payments/auto-debit/{mandateId}/pause`

**Auth:** Bearer  
**Input (optional):** `{ "reason": "Temporary cash flow issue" }`  
**Output (200):** `{ "data": true }` — mandate paused

---

### `POST /api/v1/payments/auto-debit/{mandateId}/resume`

**Auth:** Bearer  
**Output (200):** `{ "data": true }` — mandate resumed

---

### `GET /api/v1/payments/auto-debit/{loanId}/charges`

**Auth:** Bearer  
**Query params:** `pageNumber`, `pageSize`  
**Output (200):** Paged list of auto-debit charge attempts

---

### `GET /api/v1/payments/{paymentId}/refunds`

**Auth:** Bearer  
**Output (200):** List of refunds for a payment

---

## AI Endpoints

### `POST /api/v1/ai/credit-score`

**Auth:** Bearer (Borrower)  
**Used by:** CreditAssessment page  

**Output (200):**
```json
{
  "data": {
    "score": 72,
    "confidence": 0.85,
    "riskFactors": ["High DTI ratio", "Short employment history"],
    "suggestions": ["Reduce existing EMI obligations"],
    "cibilScore": 750,
    "assessedAt": "2026-06-11T07:30:00Z"
  }
}
```

---

### `GET /api/v1/ai/credit-score/latest`

**Auth:** Bearer  
**Output (200):** Most recent credit assessment for current borrower

---

### `POST /api/v1/ai/recommendations`

**Auth:** Bearer  
**Output (200):** List of recommended loan products with fit scores

---

### `POST /api/v1/ai/anomaly-detection`

**Auth:** Bearer  
**Output (200):** Anomaly detection result for recent transactions

---

### `POST /api/v1/ai/financial-health`

**Auth:** Bearer  
**Output (200):** Holistic financial health assessment

---

## Chatbot Endpoints

### `POST /api/v1/chatbot/send`

**Auth:** Bearer  

**Input:**
```json
{
  "conversationId": "guid-or-null-for-new",
  "message": "What is my outstanding loan balance?"
}
```

**Output (200):**
```json
{
  "data": {
    "conversationId": "guid",
    "response": "Your outstanding balance is ₹3,45,000...",
    "timestamp": "2026-06-11T07:30:00Z"
  }
}
```

---

### `GET /api/v1/chatbot/history/{conversationId}`

**Auth:** Bearer  
**Output (200):** Full chat message history for a conversation

---

## Analytics Endpoints

### `POST /api/v1/analytics/upload-transactions`

**Auth:** Bearer  
**Content-Type:** `multipart/form-data` (CSV file)  
**Output (200):** Transaction log summary with categorized breakdown

---

### `GET /api/v1/analytics/transactions`

**Auth:** Bearer  
**Query params:** `logId`, `category`, `pageNumber`, `pageSize`  
**Output (200):** Paged transaction records

---

### `GET /api/v1/analytics/expense-analysis`

**Auth:** Bearer  
**Output (200):** Expense breakdown by category with charts data

---

### `GET /api/v1/analytics/income-analysis`

**Auth:** Bearer  
**Output (200):** Income patterns and recurring income sources

---

### `GET /api/v1/analytics/savings-analysis`

**Auth:** Bearer  
**Output (200):** Savings rate, trends, and projections

---

### `GET /api/v1/analytics/financial-statement`

**Auth:** Bearer  
**Output (200):** Consolidated income/expense statement

---

## Products Endpoints (Generic Catalog)

### `GET /api/v1/products`

**Auth:** Bearer  
**Output (200):** Paged product list

---

### `GET /api/v1/products/{id}`

**Auth:** Bearer  
**Output (200):** Product detail

---

### `POST /api/v1/products`

**Auth:** Bearer (Manager or Admin role)  
**Output (201):** Created product

---

### `PUT /api/v1/products/{id}`

**Auth:** Bearer (Manager or Admin role)  
**Output (200):** Updated product  
**Errors:** 409 (concurrent modification — RowVersion mismatch)

---

### `DELETE /api/v1/products/{id}`

**Auth:** Bearer (Admin role only)  
**Output (200):** `{ "data": true }`  
**Note:** Soft delete — record remains in DB with IsDeleted = 1

---

## Notifications Endpoints

### `GET /api/v1/notifications`

**Auth:** Bearer  
**Output (200):** List of unread notifications

---

### `POST /api/v1/notifications/{id}/read`

**Auth:** Bearer  
**Output (200):** `{ "data": true }` — notification marked as read

---

## Health Check Endpoints

### `GET /health`

**Auth:** None  
**Output (200):**
```json
{
  "status": "Healthy",
  "checks": [
    { "name": "sql-server", "status": "Healthy", "duration": "00:00:00.012" },
    { "name": "application-db-context", "status": "Healthy", "duration": "00:00:00.005" },
    { "name": "razorpay", "status": "Healthy", "duration": "00:00:00.234" },
    { "name": "ai-readiness", "status": "Healthy", "duration": "00:00:00.001" }
  ],
  "totalDuration": "00:00:00.301"
}
```

---

### `GET /health/ready`

**Auth:** None  
**Output:** 200 (ready) or 503 (not ready)

---

### `GET /health/live`

**Auth:** None  
**Output:** 200 (application is running)

---

### `GET /health/razorpay`

**Auth:** None  
**Output:** Razorpay health check detail

---

### `GET /health/ai`

**Auth:** None  
**Output:** AI model health (ONNX integrity + OpenAI key + Semantic Kernel)

---

## Interactive API Documentation

When running locally, the Scalar API UI is available at:
- **Customer API:** `https://localhost:7123/scalar/v1`
- **Admin API:** `https://localhost:7124/scalar/v1`

40+ example HTTP requests are in:
- `src/VelocityCredit.Api/VelocityCredit.Api.http`
- `src/VelocityCredit.AdminApi/VelocityCredit.AdminApi.http`

---

*All endpoints return `ApiResponse<T>`. All endpoints except `/health*`, `/api/v1/authentication/register`, `/api/v1/authentication/login`, `/api/v1/authentication/refresh-token`, `/api/v1/authentication/forgot-password`, `/api/v1/authentication/reset-password`, `/api/v1/authentication/confirm-email`, and `/api/v1/payments/webhook` require a valid JWT Bearer token.*
