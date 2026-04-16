# Document 1: Prerequisites, Setup & Authentication Testing

## Table of Contents

1. [Prerequisites](#1-prerequisites)
2. [Starting the Application](#2-starting-the-application)
3. [Verifying Services Are Running](#3-verifying-services-are-running)
4. [User Registration Testing](#4-user-registration-testing)
5. [User Login Testing](#5-user-login-testing)
6. [Token Management Testing](#6-token-management-testing)
7. [Password Management Testing](#7-password-management-testing)
8. [Borrower Profile & KYC Testing](#8-borrower-profile--kyc-testing)

---

## 1. Prerequisites

### Software Requirements

| Tool | Version | Purpose |
|------|---------|---------|
| .NET SDK | 10.0+ | Build and run the application |
| Docker Desktop | Latest | SQL Server container (recommended) |
| IDE | VS 2022 / Rider / VS Code | Code editing and debugging |
| Web Browser | Chrome / Edge / Firefox | UI testing |
| API Testing Tool | Scalar (built-in) or Postman/curl | API endpoint testing |

### Optional (for AI Chatbot)

| Tool | Purpose |
|------|---------|
| OpenAI API Key | Required for AI chatbot with GPT models |
| Ollama (local) | Alternative: free local LLM for chatbot testing |

### Verify .NET SDK

```bash
dotnet --version
# Expected: 10.0.x or higher
```

### Verify Docker

```bash
docker --version
docker ps
# Docker Desktop must be running
```

---

## 2. Starting the Application

### Option A: Using Aspire (Recommended)

```bash
# From repository root
dotnet run --project src/VelocityCredit.AppHost
```

**What starts automatically:**
1. 🐳 SQL Server container (with persistent volume)
2. 🔧 Main API (`VelocityCredit.Api`) — dynamic port
3. 👨‍💼 Admin API (`VelocityCredit.AdminApi`) — dynamic port
4. 🌐 Blazor frontend (`VelocityCredit.Web`) — dynamic port
5. 📊 Aspire Dashboard — http://localhost:15001

### Option B: Using Local SQL Server

```bash
# Set environment variable first
export VELOCITYCREDIT_USE_LOCAL_DB=true
dotnet run --project src/VelocityCredit.AppHost
```

> **Note:** Update connection string in `src/VelocityCredit.Api/appsettings.Development.json` if using local SQL Server.

### Run Database Migrations (if needed)

```bash
cd src/VelocityCredit.Infrastructure
dotnet ef database update
```

---

## 3. Verifying Services Are Running

### Step 3.1: Open Aspire Dashboard

1. Open browser → navigate to **http://localhost:15001**
2. **Verify** you see three resources listed:
   - `api` — Status: Running (green)
   - `admin-api` — Status: Running (green)
   - `web` — Status: Running (green)
3. **Note down** the dynamic port URLs for each service

### Step 3.2: Verify API Health

1. Click the `api` endpoint URL in Aspire Dashboard
2. Navigate to `/scalar/v1` for interactive API documentation
3. **Expected:** Scalar API documentation page loads with all endpoint groups visible

### Step 3.3: Verify Web App

1. Click the `web` endpoint URL in Aspire Dashboard
2. **Expected:** Landing page of VelocityCredit loads
3. **Verify:** Navigation bar shows Login/Register options

### Step 3.4: Verify Admin API

1. Click the `admin-api` endpoint URL in Aspire Dashboard
2. Navigate to `/scalar/v1`
3. **Expected:** Admin API Scalar documentation loads

---

## 4. User Registration Testing

### Test 4.1: Register a New User (UI)

**Steps:**
1. Open the web app URL from Aspire Dashboard
2. Click **Sign Up** or navigate to `/register`
3. Fill in the registration form:
   - **Username:** `testuser1` (3–50 characters)
   - **Email:** `testuser1@example.com`
   - **Password:** `TestPassword123!` (min 8 characters)
4. Click **Create Account**

**Expected Result:**
- ✅ User is registered and automatically logged in
- ✅ Redirected to home page
- ✅ User menu appears in the top-right navigation bar
- ✅ Username is displayed in the navigation

### Test 4.2: Register a New User (API — via Scalar/curl)

**Request:**
```http
POST /api/v1/authentication/register
Content-Type: application/json

{
  "email": "apiuser@example.com",
  "password": "ApiPassword123!",
  "userName": "apiuser"
}
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "message": "Registration successful",
  "data": {
    "accessToken": "<JWT token>",
    "refreshToken": "<refresh token>",
    "expiresIn": 3600,
    "tokenType": "Bearer",
    "user": {
      "id": "<guid>",
      "userName": "apiuser",
      "email": "apiuser@example.com",
      "emailConfirmed": false,
      "roles": ["Borrower"]
    }
  }
}
```

**What to verify:**
- ✅ `accessToken` is a valid JWT (decode at jwt.io to inspect claims)
- ✅ `refreshToken` is returned
- ✅ `expiresIn` is approximately 3600 seconds (1 hour)
- ✅ `user.roles` contains `"Borrower"`
- ✅ `emailConfirmed` is `false` (no email service configured by default)

### Test 4.3: Duplicate Registration (Negative Test)

**Steps:**
1. Try registering with the same email `testuser1@example.com` again

**Expected Result:**
- ❌ Returns 400 Bad Request
- ❌ Error message indicates user already exists

### Test 4.4: Invalid Registration Data (Negative Test)

**Test Cases:**

| Scenario | Input | Expected |
|----------|-------|----------|
| Empty email | `email: ""` | 400 — validation error |
| Invalid email format | `email: "notanemail"` | 400 — validation error |
| Short password | `password: "Ab1!"` | 400 — password too short |
| Empty username | `userName: ""` | 400 — validation error |

---

## 5. User Login Testing

### Test 5.1: Login with Valid Credentials (UI)

**Steps:**
1. Navigate to `/login`
2. Enter:
   - **Email:** `testuser1@example.com`
   - **Password:** `TestPassword123!`
3. Click **Sign In**

**Expected Result:**
- ✅ Redirected to home page (or return URL if navigated from protected page)
- ✅ User menu visible in top-right navigation
- ✅ JWT token stored in browser (check browser DevTools → Application → Local Storage)

### Test 5.2: Login with Valid Credentials (API)

**Request:**
```http
POST /api/v1/authentication/login
Content-Type: application/json

{
  "email": "testuser1@example.com",
  "password": "TestPassword123!"
}
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "message": "Login successful",
  "data": {
    "accessToken": "<JWT token>",
    "refreshToken": "<refresh token>",
    "expiresIn": 3600,
    "tokenType": "Bearer",
    "user": {
      "id": "<guid>",
      "userName": "testuser1",
      "email": "testuser1@example.com",
      "emailConfirmed": false,
      "roles": ["Borrower"]
    }
  }
}
```

**Important:** Save the `accessToken` value — you will need it for all subsequent authenticated API calls.

### Test 5.3: Login with Invalid Credentials (Negative Test)

| Scenario | Expected |
|----------|----------|
| Wrong password | 401 Unauthorized |
| Non-existent email | 401 Unauthorized |
| Empty email | 401 or 400 |
| Empty password | 401 or 400 |

### Test 5.4: Protected Route Redirect

**Steps:**
1. Log out (or use incognito/private window)
2. Navigate directly to a protected page, e.g., `/dashboard`
3. **Expected:** Redirected to `/login?returnUrl=/dashboard`
4. Log in with valid credentials
5. **Expected:** Redirected back to `/dashboard` after login

---

## 6. Token Management Testing

### Test 6.1: Refresh Token

**Steps:**
1. Login and save the `refreshToken` from the response
2. Make a refresh request:

```http
POST /api/v1/authentication/refresh-token
Content-Type: application/json

{
  "refreshToken": "<your-refresh-token>"
}
```

**Expected Response (200 OK):**
- ✅ New `accessToken` returned
- ✅ New `refreshToken` returned (old one is invalidated)
- ✅ `expiresIn` is approximately 3600

### Test 6.2: Use Expired/Invalid Refresh Token (Negative)

```http
POST /api/v1/authentication/refresh-token
Content-Type: application/json

{
  "refreshToken": "invalid-token-here"
}
```

**Expected:** 401 Unauthorized

### Test 6.3: Logout

**Request:**
```http
POST /api/v1/authentication/logout
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "message": "Logged out successfully"
}
```

**Verify:**
- ✅ After logout, the refresh token should no longer work
- ✅ Attempting to use the old refresh token returns 401

---

## 7. Password Management Testing

### Test 7.1: Change Password

**Prerequisites:** User must be logged in.

**Request:**
```http
POST /api/v1/authentication/change-password
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "currentPassword": "TestPassword123!",
  "newPassword": "NewPassword456!"
}
```

**Expected (200 OK):**
- ✅ Password changed successfully
- ✅ Can log in with new password
- ✅ Old password no longer works

### Test 7.2: Forgot Password

**Request:**
```http
POST /api/v1/authentication/forgot-password
Content-Type: application/json

{
  "email": "testuser1@example.com"
}
```

**Expected (200 OK):**
- ✅ Always returns success (prevents email enumeration)
- ✅ Message: "If your email exists in our system, you will receive a password reset link."
- ⚠️ **Note:** In local dev, actual email sending may not be configured. Check console/logs for the reset token.

### Test 7.3: Reset Password

> **Note:** This requires a valid reset token, which is normally sent via email. In dev, check application logs for the token.

**Request:**
```http
POST /api/v1/authentication/reset-password
Content-Type: application/json

{
  "email": "testuser1@example.com",
  "resetToken": "<token-from-email-or-logs>",
  "newPassword": "ResetPassword789!"
}
```

**Expected (200 OK):** Password reset successfully

### Test 7.4: Email Confirmation

**Request:**
```http
POST /api/v1/authentication/confirm-email
Content-Type: application/json

{
  "userId": "<user-guid-from-registration>",
  "confirmationToken": "<token-from-email-or-logs>"
}
```

**Expected (200 OK):** Email confirmed successfully

> ⚠️ **Testing Limitation:** Email confirmation tokens are typically sent via email. In local development, these may be logged to the console or may need to be extracted from the database directly.

---

## 8. Borrower Profile & KYC Testing

> **Important:** After registering and logging in, you must create a Borrower Profile before you can apply for loans or use most features.

### Test 8.1: Get Profile (Before Creation)

**Request:**
```http
GET /api/v1/borrower/profile
Authorization: Bearer <your-access-token>
```

**Expected (404 Not Found):**
```json
{
  "success": false,
  "message": "Borrower profile not found. Complete onboarding first."
}
```

### Test 8.2: Create Borrower Profile (UI)

**Steps:**
1. Navigate to `/onboarding` (or the Borrower Onboarding page)
2. Fill in all required fields:
   - **First Name:** Rahul
   - **Last Name:** Sharma
   - **Date of Birth:** 1990-05-15
   - **Gender:** Male
   - **PAN Number:** ABCDE1234F (valid PAN format)
   - **Aadhaar Number:** 123456789012 (12 digits)
   - **Phone Number:** +919876543210
   - **Email:** testuser1@example.com
   - **Address Line 1:** 123 MG Road
   - **City:** Bengaluru
   - **State:** Karnataka
   - **Pin Code:** 560001
   - **Employment Type:** Salaried
   - **Employer Name:** TCS
   - **Monthly Income:** 75000
   - **Existing EMI Amount:** 5000
3. Submit the form

**Expected Result:**
- ✅ Profile created successfully
- ✅ Redirected to dashboard or profile page
- ✅ Profile data is displayed correctly

### Test 8.3: Create Borrower Profile (API)

**Request:**
```http
POST /api/v1/borrower/profile
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "firstName": "Rahul",
  "lastName": "Sharma",
  "dateOfBirth": "1990-05-15",
  "gender": "Male",
  "panNumber": "ABCDE1234F",
  "aadhaarNumber": "123456789012",
  "phoneNumber": "+919876543210",
  "email": "testuser1@example.com",
  "addressLine1": "123 MG Road",
  "addressLine2": "",
  "city": "Bengaluru",
  "state": "Karnataka",
  "pinCode": "560001",
  "employmentType": "Salaried",
  "employerName": "TCS",
  "monthlyIncome": 75000,
  "existingEmiAmount": 5000
}
```

**Expected (201 Created):**
- ✅ Borrower profile object with generated `id`
- ✅ KYC status is `Pending`
- ✅ Aadhaar is hashed (never returned in plaintext)
- ✅ `rowVersion` included for optimistic concurrency

### Test 8.4: Get Profile (After Creation)

**Request:**
```http
GET /api/v1/borrower/profile
Authorization: Bearer <your-access-token>
```

**Expected (200 OK):** Full borrower profile with all fields populated

### Test 8.5: Update Borrower Profile

**Request:**
```http
PUT /api/v1/borrower/profile
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "firstName": "Rahul",
  "lastName": "Sharma",
  "dateOfBirth": "1990-05-15",
  "gender": "Male",
  "phoneNumber": "+919876543211",
  "email": "testuser1@example.com",
  "addressLine1": "456 Brigade Road",
  "addressLine2": "Near Forum Mall",
  "city": "Bengaluru",
  "state": "Karnataka",
  "pinCode": "560025",
  "employmentType": "Salaried",
  "employerName": "Infosys",
  "monthlyIncome": 85000,
  "existingEmiAmount": 8000,
  "rowVersion": "<rowVersion-from-get-response>"
}
```

**Expected (200 OK):**
- ✅ Profile updated
- ✅ New `rowVersion` returned
- ⚠️ Note: PAN and Aadhaar **cannot** be changed after creation
- ⚠️ Updating key fields may reset KYC status

### Test 8.6: Submit KYC for Verification

**Request:**
```http
POST /api/v1/borrower/kyc/submit
Authorization: Bearer <your-access-token>
```

**Expected (200 OK):**
- ✅ KYC status transitions from `Pending` → `Submitted`
- ✅ Profile returned with updated KYC status

**Negative Test:**
- Submitting KYC when already `Submitted` or `Verified` → 400 Bad Request

---

## Quick Reference: Authentication Headers

For all subsequent tests in Documents 2–5, use this header format:

```
Authorization: Bearer <your-access-token>
```

Replace `<your-access-token>` with the JWT obtained from the Login response (Test 5.2).

> 💡 **Tip:** The access token expires in ~1 hour. If you get 401 errors during testing, use the Refresh Token endpoint (Test 6.1) to get a new token.

---

**Next:** [Document 2: Log Analyzer & Financial Statements Testing](02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md)
