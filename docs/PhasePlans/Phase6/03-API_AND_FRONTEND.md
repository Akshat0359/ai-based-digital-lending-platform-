# Phase 6 — Profile & Settings: Part 3 — API & Frontend

> **Audience:** Developers implementing Phase 6  
> **Prerequisites:** Read [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) and [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) first  
> **Companion documents:**  
> [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) · [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) · [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md)

---

## 19. API Layer — Endpoint Matrix

### 19.1 Profile Endpoints

> **Route compatibility note:** The codebase already exposes borrower profile endpoints at `/api/v1/borrower/profile` (used by the existing `BorrowerApiClient`). Phase 6 **does not introduce duplicate routes**. The `/api/v1/profile` routes below are convenience aliases that delegate to the same handlers and services as `/api/v1/borrower/profile`. Profile data has a single source of truth (the `Borrower` entity + existing `UpdateBorrowerProfileCommand`).
>
> **Migration strategy:**
> - Implement `/api/v1/profile` and `/api/v1/profile/avatar` as thin controller actions that delegate to the same MediatR handlers used by `/api/v1/borrower/profile`.
> - Keep `/api/v1/borrower/profile` fully supported and unchanged until all API clients are migrated.
> - After all clients have migrated, `/api/v1/borrower/profile` can be formally deprecated in a later phase; this document does not require that change.

| # | Method | Route | Auth | Policy | Description |
|---|--------|-------|------|--------|-------------|
| 1 | `GET` | `/api/v1/profile` | ✅ Bearer | `User` | Alias for `GET /api/v1/borrower/profile`; get current user's full profile |
| 2 | `PUT` | `/api/v1/profile` | ✅ Bearer | `User` | Alias for `PUT /api/v1/borrower/profile`; update profile fields |
| 3 | `GET` | `/api/v1/profile/avatar` | ✅ Bearer | `User` | Get avatar signed URL |
| 4 | `POST` | `/api/v1/profile/avatar` | ✅ Bearer | `User` | Upload/replace avatar |
| 5 | `DELETE` | `/api/v1/profile/avatar` | ✅ Bearer | `User` | Remove avatar |

### 19.2 Security Endpoints

| # | Method | Route | Auth | Policy | Description |
|---|--------|-------|------|--------|-------------|
| 6 | `GET` | `/api/v1/settings/security` | ✅ Bearer | `User` | Get security settings state |
| 7 | `POST` | `/api/v1/settings/security/change-password` | ✅ Bearer | `User` | Change password |
| 8 | `POST` | `/api/v1/settings/security/2fa/setup` | ✅ Bearer | `User` | Initiate 2FA setup (returns QR code) |
| 9 | `POST` | `/api/v1/settings/security/2fa/verify` | ✅ Bearer | `User` | Verify TOTP to complete 2FA setup |
| 10 | `POST` | `/api/v1/settings/security/2fa/disable` | ✅ Bearer | `User` | Disable 2FA |
| 11 | `POST` | `/api/v1/settings/security/2fa/backup-codes/regenerate` | ✅ Bearer | `User` | Regenerate backup codes |
| 12 | `GET` | `/api/v1/settings/security/sessions` | ✅ Bearer | `User` | List active sessions |
| 13 | `DELETE` | `/api/v1/settings/security/sessions/{sessionId}` | ✅ Bearer | `User` | Revoke specific session |
| 14 | `DELETE` | `/api/v1/settings/security/sessions` | ✅ Bearer | `User` | Revoke all sessions (logout all) |
| 15 | `GET` | `/api/v1/settings/security/login-history` | ✅ Bearer | `User` | Get paginated login history |

### 19.3 Authentication Extension (2FA)

| # | Method | Route | Auth | Policy | Description |
|---|--------|-------|------|--------|-------------|
| 16 | `POST` | `/api/v1/authentication/verify-2fa` | ✅ Partial JWT | — | Verify TOTP code during login |

### 19.4 Notification Preferences Endpoints

| # | Method | Route | Auth | Policy | Description |
|---|--------|-------|------|--------|-------------|
| 17 | `GET` | `/api/v1/settings/notifications` | ✅ Bearer | `User` | Get all notification preferences |
| 18 | `PUT` | `/api/v1/settings/notifications` | ✅ Bearer | `User` | Update single preference |
| 19 | `PUT` | `/api/v1/settings/notifications/bulk` | ✅ Bearer | `User` | Bulk update preferences |
| 20 | `POST` | `/api/v1/settings/notifications/reset` | ✅ Bearer | `User` | Reset all to defaults |

### 19.5 Document Vault Endpoints

| # | Method | Route | Auth | Policy | Description |
|---|--------|-------|------|--------|-------------|
| 21 | `GET` | `/api/v1/profile/documents` | ✅ Bearer | `User` | Get categorised document list |
| 22 | `POST` | `/api/v1/profile/documents` | ✅ Bearer | `User` | Upload personal document |
| 23 | `DELETE` | `/api/v1/profile/documents/{id}` | ✅ Bearer | `ResourceOwner` | Delete own document |
| 24 | `GET` | `/api/v1/profile/documents/{id}/preview` | ✅ Bearer | `ResourceOwner` | Get signed preview URL |
| 25 | `GET` | `/api/v1/profile/documents/{id}/download` | ✅ Bearer | `ResourceOwner` | Get signed download URL |

---

## 20. API Layer — Endpoint Specifications

### 20.1 GET `/api/v1/profile`

**Request:** No body. Uses `ICurrentUser.UserId` from JWT.

**Response (200):**

```json
{
  "success": true,
  "data": {
    "personalInfo": {
      "firstName": "Rahul",
      "lastName": "Sharma",
      "dateOfBirth": "1992-05-15",
      "gender": "Male",
      "phoneNumber": "+919876543210",
      "email": "rahul.sharma@example.com"
    },
    "address": {
      "addressLine1": "42, MG Road",
      "addressLine2": "Near Metro Station",
      "city": "Bangalore",
      "state": "Karnataka",
      "pinCode": "560001"
    },
    "employment": {
      "employmentType": "Salaried",
      "employerName": "TechCorp India Pvt Ltd",
      "monthlyIncome": 85000.00,
      "existingEmiAmount": 12500.00
    },
    "kycStatus": "Verified",
    "kycBadgeColor": "success",
    "avatarUrl": "https://storage.example.com/avatars/abc123.jpg?sig=...&exp=...",
    "thumbnailUrl": "https://storage.example.com/avatars/abc123_thumb.jpg?sig=...&exp=...",
    "velocityScore": 742,
    "riskLevel": "Low",
    "linkedBankAccountsCount": 2,
    "cibilScore": 756,
    "memberSince": "2025-11-20T10:30:00Z"
  }
}
```

**Error Responses:**

| HTTP | Condition | Body |
|------|-----------|------|
| 401 | Missing/invalid JWT | Standard 401 |
| 404 | Borrower profile not yet created | `{ "success": false, "error": "Profile not found. Complete KYC onboarding first." }` |

---

### 20.2 PUT `/api/v1/profile`

**Request:**

```json
{
  "firstName": "Rahul",
  "lastName": "Sharma",
  "dateOfBirth": "1992-05-15",
  "gender": "Male",
  "phoneNumber": "+919876543210",
  "email": "rahul.sharma@example.com",
  "addressLine1": "42, MG Road",
  "addressLine2": "Near Metro Station",
  "city": "Bangalore",
  "state": "Karnataka",
  "pinCode": "560001",
  "employmentType": "Salaried",
  "employerName": "TechCorp India Pvt Ltd",
  "monthlyIncome": 90000.00,
  "existingEmiAmount": 10000.00,
  "rowVersion": "AAAAAAAAB9M="
}
```

> **Note:** This delegates to the existing `UpdateBorrowerProfileCommand` which has required (non-nullable) fields and a required `RowVersion` (Base64-encoded `byte[]`). All fields must be provided. The `rowVersion` must match the value from the most recent GET response; a stale value results in HTTP 409. Immutable fields (PAN, Aadhaar, DOB after KYC, etc.) are submitted as-is; the handler validates they haven't changed.

**Response (200):** Same structure as GET `/profile` with updated values.

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 400 | Validation errors (phone format, pin code, etc.) |
| 404 | Borrower not found |
| 409 | Concurrency conflict (stale `RowVersion` — another update occurred since last read) |
| 422 | Attempt to change an immutable field after KYC submission/verification |

---

### 20.3 POST `/api/v1/profile/avatar`

**Request:** `multipart/form-data` with single file field `avatar`

**Response (200):**

```json
{
  "success": true,
  "data": {
    "avatarUrl": "https://storage.example.com/avatars/user123/f47ac10b.jpg?sig=...&exp=...",
    "thumbnailUrl": "https://storage.example.com/avatars/user123/f47ac10b_thumb.jpg?sig=...&exp=...",
    "fileName": "my-photo.jpg",
    "fileSizeBytes": 245760,
    "uploadedAtUtc": "2026-04-15T14:30:00Z"
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 400 | No file uploaded |
| 413 | File exceeds 2 MB |
| 415 | Unsupported image format |
| 422 | Image dimensions out of range |
| 503 | Storage service unavailable |

---

### 20.4 POST `/api/v1/settings/security/change-password`

**Request:**

```json
{
  "currentPassword": "OldP@ssw0rd!",
  "newPassword": "NewStr0ng!P@ss",
  "confirmPassword": "NewStr0ng!P@ss"
}
```

**Response (200):**

```json
{
  "success": true,
  "data": {
    "message": "Password changed successfully. All other sessions have been revoked.",
    "sessionsRevoked": 3
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 400 | Current password incorrect / passwords don't match |
| 422 | New password too weak (returns detailed validation) |

---

### 20.5 POST `/api/v1/settings/security/2fa/setup`

**Request:** No body.

**Response (200):**

```json
{
  "success": true,
  "data": {
    "qrCodeImageBase64": "iVBORw0KGgo...",
    "manualEntryCode": "JBSWY3DPEHPK3PXP",
    "setupExpiresAtUtc": "2026-04-15T14:40:00Z"
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 409 | 2FA already active |

---

### 20.6 POST `/api/v1/settings/security/2fa/verify`

**Request:**

```json
{
  "code": "485623"
}
```

**Response (200):**

```json
{
  "success": true,
  "data": {
    "backupCodes": [
      "A7K2M9X4",
      "B3N8P5Q2",
      "C1R6T4W8",
      "D9F3H7J5",
      "E4G6K2M8",
      "F7L9N3P5",
      "G2Q4S8T6",
      "H5V7X1Z3",
      "J8A2C6E4",
      "K3D5G9H7"
    ],
    "message": "Two-factor authentication enabled successfully. Save your backup codes securely — they will not be shown again."
  }
}
```

> ⚠️ **Critical:** Backup codes are shown ONLY in this response. They are NEVER retrievable again.

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 400 | Invalid TOTP code |
| 404 | No pending setup found |
| 410 | Setup expired (> 10 minutes) |

---

### 20.7 POST `/api/v1/authentication/verify-2fa`

> **Note:** This endpoint extends the existing `AuthenticationController`, not the settings controller.

**Request:**

```json
{
  "code": "485623"
}
```

**Request Headers:**
- `Authorization: Bearer {partial-jwt}` — the partial JWT from login step

**Response (200):**

```json
{
  "success": true,
  "data": {
    "accessToken": "eyJhbG...",
    "refreshToken": "dGhpcyBpcyBhIHJlZnJlc2g...",
    "expiresAtUtc": "2026-04-15T15:30:00Z",
    "requiresTwoFactor": false
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 400 | Invalid TOTP code or backup code |
| 401 | Partial JWT expired (> 5 minutes) or invalid |
| 429 | Too many 2FA attempts (rate limited: 5 per minute) |

---

### 20.8 GET `/api/v1/settings/security/sessions`

**Response (200):**

```json
{
  "success": true,
  "data": [
    {
      "sessionId": "d290f1ee-6c54-4b01-90e6-d701748f0851",
      "deviceType": "Desktop",
      "browser": "Chrome 125",
      "operatingSystem": "Windows 11",
      "ipAddress": "192.168.x.x",
      "location": "Bangalore, India",
      "lastActivityAtUtc": "2026-04-15T14:00:00Z",
      "createdAtUtc": "2026-04-14T09:00:00Z",
      "isCurrent": true
    },
    {
      "sessionId": "a190f1ee-7c54-4b01-80e6-e801748f0852",
      "deviceType": "Mobile",
      "browser": "Safari 18",
      "operatingSystem": "iOS 19",
      "ipAddress": "103.47.x.x",
      "location": "Mumbai, India",
      "lastActivityAtUtc": "2026-04-14T20:30:00Z",
      "createdAtUtc": "2026-04-13T18:00:00Z",
      "isCurrent": false
    }
  ]
}
```

---

### 20.9 GET `/api/v1/settings/security/login-history`

**Query Parameters:**

| Parameter | Type | Default | Notes |
|-----------|------|---------|-------|
| `page` | int | 1 | Min 1 |
| `pageSize` | int | 20 | Max 100 |
| `successOnly` | bool? | null | null=all, true=success, false=failed |

**Response (200):**

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "success": true,
        "failureReason": null,
        "ipAddress": "192.168.x.x",
        "location": "Bangalore, India",
        "deviceType": "Desktop",
        "browser": "Chrome 125",
        "operatingSystem": "Windows 11",
        "twoFactorUsed": false,
        "authenticationMethod": "Password",
        "createdAtUtc": "2026-04-15T14:00:00Z"
      },
      {
        "success": false,
        "failureReason": "InvalidPassword",
        "ipAddress": "45.33.x.x",
        "location": "Unknown",
        "deviceType": "Mobile",
        "browser": "Chrome 123",
        "operatingSystem": "Android 15",
        "twoFactorUsed": false,
        "authenticationMethod": "Password",
        "createdAtUtc": "2026-04-14T22:15:00Z"
      }
    ],
    "totalCount": 47,
    "page": 1,
    "pageSize": 20,
    "hasNextPage": true
  }
}
```

---

### 20.10 GET `/api/v1/settings/notifications`

**Response (200):**

```json
{
  "success": true,
  "data": {
    "preferences": [
      {
        "eventType": "EmiDueReminder",
        "eventTypeDisplayName": "EMI Due Reminder",
        "channel": "Email",
        "isEnabled": true,
        "isLocked": false
      },
      {
        "eventType": "SecurityAlert",
        "eventTypeDisplayName": "Security Alert",
        "channel": "Email",
        "isEnabled": true,
        "isLocked": true
      }
    ],
    "eventTypes": [
      "EmiDueReminder", "PaymentConfirmation", "LoanStatusChange",
      "AiInsights", "SecurityAlert", "DocumentExpiry",
      "KycStatusUpdate", "LoanApproval", "ApplicationUpdate",
      "SystemAnnouncement"
    ],
    "channels": ["Email", "SMS", "Push"]
  }
}
```

---

### 20.11 PUT `/api/v1/settings/notifications`

**Request:**

```json
{
  "eventType": "EmiDueReminder",
  "channel": "SMS",
  "isEnabled": false
}
```

**Response (200):**

```json
{
  "success": true,
  "data": {
    "eventType": "EmiDueReminder",
    "eventTypeDisplayName": "EMI Due Reminder",
    "channel": "SMS",
    "isEnabled": false,
    "isLocked": false
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 422 | Attempt to disable SecurityAlert Email | 

---

### 20.12 GET `/api/v1/profile/documents`

**Query Parameters:**

| Parameter | Type | Default | Notes |
|-----------|------|---------|-------|
| `category` | string? | null | `"identity"`, `"financial"`, `"loan"`, null=all |

**Response (200):**

```json
{
  "success": true,
  "data": {
    "categories": [
      {
        "categoryName": "Identity Proofs",
        "documents": [
          {
            "documentId": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
            "documentType": "PanCard",
            "documentTypeDisplayName": "PAN Card",
            "fileName": "pan-card.pdf",
            "contentType": "application/pdf",
            "fileSizeBytes": 524288,
            "verificationStatus": "Verified",
            "verificationBadgeColor": "success",
            "uploadedAtUtc": "2025-12-01T10:00:00Z",
            "verifiedAtUtc": "2025-12-02T14:00:00Z",
            "isExpiring": false,
            "expiryMessage": null,
            "canDelete": false,
            "linkedApplicationNumber": "VCA-20260301-0001"
          }
        ]
      },
      {
        "categoryName": "Financial Documents",
        "documents": [
          {
            "documentId": "b47ac10b-58cc-4372-a567-0e02b2c3d480",
            "documentType": "PaySlip",
            "documentTypeDisplayName": "Salary Slip",
            "fileName": "salary-dec-2025.pdf",
            "contentType": "application/pdf",
            "fileSizeBytes": 312000,
            "verificationStatus": "Verified",
            "verificationBadgeColor": "success",
            "uploadedAtUtc": "2025-12-15T10:00:00Z",
            "verifiedAtUtc": "2025-12-16T14:00:00Z",
            "isExpiring": true,
            "expiryMessage": "This salary slip is over 3 months old. Consider uploading a recent one.",
            "canDelete": true,
            "linkedApplicationNumber": null
          }
        ]
      },
      {
        "categoryName": "Loan Agreements",
        "documents": []
      }
    ],
    "totalDocuments": 5,
    "expiringDocumentsCount": 1
  }
}
```

---

### 20.13 POST `/api/v1/profile/documents`

**Request:** `multipart/form-data`

| Field | Type | Notes |
|-------|------|-------|
| `file` | File | Document file |
| `documentType` | string | Enum name (e.g., `"PanCard"`, `"PaySlip"`) |

**Response (201):**

```json
{
  "success": true,
  "data": {
    "documentId": "c47ac10b-58cc-4372-a567-0e02b2c3d481",
    "documentType": "PaySlip",
    "documentTypeDisplayName": "Salary Slip",
    "fileName": "salary-jan-2026.pdf",
    "contentType": "application/pdf",
    "fileSizeBytes": 298000,
    "verificationStatus": "Pending",
    "uploadedAtUtc": "2026-04-15T14:30:00Z"
  }
}
```

---

### 20.14 DELETE `/api/v1/profile/avatar`

**Request:** No body. Uses `ICurrentUser.UserId` from JWT.

**Response (200):**

```json
{
  "success": true,
  "data": {
    "message": "Avatar removed successfully."
  }
}
```

**Notes:** Idempotent — returns 200 even if no avatar exists.

---

### 20.15 GET `/api/v1/profile/avatar`

**Response (200):**

```json
{
  "success": true,
  "data": {
    "avatarUrl": "https://storage.example.com/avatars/user123/f47ac10b.jpg?sig=...&exp=...",
    "thumbnailUrl": "https://storage.example.com/avatars/user123/f47ac10b_thumb.jpg?sig=...&exp=...",
    "fileName": "my-photo.jpg",
    "fileSizeBytes": 245760,
    "uploadedAtUtc": "2026-04-15T14:30:00Z"
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 404 | No avatar uploaded |

---

### 20.16 GET `/api/v1/settings/security`

**Response (200):**

```json
{
  "success": true,
  "data": {
    "is2faEnabled": true,
    "backupCodesRemaining": 8,
    "twoFactorEnabledAt": "2026-01-20T12:00:00Z",
    "passwordLastChangedAt": "2026-03-15T10:30:00Z",
    "activeSessionCount": 3,
    "lastLoginAt": "2026-04-15T14:00:00Z",
    "lastLoginLocation": "Bangalore, India",
    "passwordStrength": "Strong"
  }
}
```

---

### 20.17 DELETE `/api/v1/settings/security/sessions/{sessionId}`

**Request:** `sessionId` as route parameter (Guid).

**Response (200):**

```json
{
  "success": true,
  "data": {
    "message": "Session revoked successfully.",
    "isCurrentSession": false
  }
}
```

> If `isCurrentSession == true`, the frontend should redirect to login.

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 404 | Session not found or does not belong to current user |
| 422 | Session already revoked |

---

### 20.18 DELETE `/api/v1/settings/security/sessions`

**Request:** No body. Revokes ALL sessions (including current).

**Response (200):**

```json
{
  "success": true,
  "data": {
    "message": "All sessions revoked. You have been logged out from all devices.",
    "sessionsRevoked": 3
  }
}
```

> Frontend MUST redirect to login page after this response.

---

### 20.19 PUT `/api/v1/settings/notifications/bulk`

**Request:**

```json
{
  "preferences": [
    { "eventType": "EmiDueReminder", "channel": "SMS", "isEnabled": false },
    { "eventType": "PaymentConfirmation", "channel": "SMS", "isEnabled": false },
    { "eventType": "AiInsights", "channel": "SMS", "isEnabled": false }
  ]
}
```

**Response (200):**

```json
{
  "success": true,
  "data": [
    {
      "eventType": "EmiDueReminder",
      "eventTypeDisplayName": "EMI Due Reminder",
      "channel": "SMS",
      "isEnabled": false,
      "isLocked": false
    },
    {
      "eventType": "PaymentConfirmation",
      "eventTypeDisplayName": "Payment Confirmation",
      "channel": "SMS",
      "isEnabled": false,
      "isLocked": false
    },
    {
      "eventType": "AiInsights",
      "eventTypeDisplayName": "AI Insights",
      "channel": "SMS",
      "isEnabled": false,
      "isLocked": false
    }
  ]
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 400 | Empty preferences array or > 30 items |
| 422 | Attempt to disable locked preference (SecurityAlert Email) |

---

### 20.20 POST `/api/v1/settings/notifications/reset`

**Request:** No body.

**Response (200):**

```json
{
  "success": true,
  "data": {
    "message": "All notification preferences reset to defaults.",
    "preferencesReset": 30
  }
}
```

---

### 20.21 DELETE `/api/v1/profile/documents/{id}`

**Request:** `id` as route parameter (Guid).

**Response (200):**

```json
{
  "success": true,
  "data": {
    "message": "Document deleted successfully."
  }
}
```

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 403 | Document does not belong to current user |
| 404 | Document not found |
| 422 | Document linked to an active loan application |

---

### 20.22 GET `/api/v1/profile/documents/{id}/preview`

**Request:** `id` as route parameter (Guid).

**Response (200):**

```json
{
  "success": true,
  "data": {
    "url": "https://storage.example.com/documents/borrower123/2026/f47ac10b.pdf?sig=...&exp=...",
    "expiresAtUtc": "2026-04-15T15:00:00Z",
    "contentType": "application/pdf",
    "fileName": "salary-jan-2026.pdf"
  }
}
```

> Signed URL has 15-minute expiry. `Content-Disposition: inline` (display in browser).

**Error Responses:**

| HTTP | Condition |
|------|-----------|
| 403 | Not document owner |
| 404 | Document not found |

---

### 20.23 GET `/api/v1/profile/documents/{id}/download`

Same as preview but with 5-minute expiry and `Content-Disposition: attachment` (triggers browser download).

**Response (200):**

```json
{
  "success": true,
  "data": {
    "url": "https://storage.example.com/documents/borrower123/2026/f47ac10b.pdf?sig=...&exp=...&dl=1",
    "expiresAtUtc": "2026-04-15T14:35:00Z",
    "contentType": "application/pdf",
    "fileName": "salary-jan-2026.pdf"
  }
}
```

---

## 21. API Layer — Error Handling & Rate Limiting

### 21.1 Rate Limiting Policies

| Endpoint | Limit | Window | Response |
|----------|-------|--------|----------|
| `POST /authentication/verify-2fa` | 5 requests | 1 minute | 429 Too Many Requests |
| `POST /settings/security/change-password` | 3 requests | 5 minutes | 429 |
| `POST /settings/security/2fa/verify` | 5 requests | 1 minute | 429 |
| `POST /settings/security/2fa/disable` | 3 requests | 5 minutes | 429 |
| `POST /profile/avatar` | 5 requests | 1 minute | 429 |
| `POST /profile/documents` | 10 requests | 1 minute | 429 |
| `PUT /profile` | 10 requests | 1 minute | 429 |
| `DELETE /settings/security/sessions` | 3 requests | 5 minutes | 429 |

**429 Response Body:**

```json
{
  "success": false,
  "error": "Too many requests. Please try again later.",
  "retryAfterSeconds": 60
}
```

### 21.2 Sensitive Data Masking

| Field | Display Format | Example |
|-------|---------------|---------|
| IP Address | Last octet replaced: `xxx.xxx.x.x` | `192.168.1.45` → `192.168.x.x` |
| Phone Number | Last 4 visible: `+91XXXXXX3210` | `+919876543210` → `+91XXXXXX3210` |
| Email | Partial: `r***l@example.com` | `rahul@example.com` → `r***l@example.com` |
| Aadhaar | Only last 4: `XXXX XXXX 1234` | Already stored as `AadhaarLastFourDigits` |
| PAN | Partial: `ABCPX****X` | `ABCPD1234X` → `ABCPX****X` |

> **Note:** Masking is applied in the DTO mapping layer, NOT in the entity or repository. Raw values stay intact in the database.

---

## 22. Frontend — Screens & UX Flows

### 22.1 Screen 1: User Profile (`/profile`)

**Purpose:** View and edit personal information, see KYC status, avatar, credit score.

**ASCII Wireframe:**

```
┌──────────────────────────────────────────────────────────┐
│  ◄ Dashboard                                    [⚙ Settings] │
├──────────────────────────────────────────────────────────┤
│                                                          │
│    ┌────────┐   Rahul Sharma                             │
│    │ Avatar │   rahul.sharma@example.com                 │
│    │  📷    │   +91 98765 43210                           │
│    │ Change │   Member since Nov 2025                    │
│    └────────┘                                            │
│                                                          │
│    ┌──────────┐  ┌──────────┐  ┌──────────┐             │
│    │ KYC ✅   │  │ Score    │  │ CIBIL    │             │
│    │ Verified │  │ 742/1000 │  │ 756      │             │
│    └──────────┘  └──────────┘  └──────────┘             │
│                                                          │
│  > ℹ️  **Bureau provenance (post-Phase 6 addendum).**    │
│  > The CIBIL tile is sourced from `IBureauService` —     │
│  > triggered automatically at the end of the bank-       │
│  > statement upload flow (feature flag                   │
│  > `Features:AutoBureauCheckOnStatement`) and exposed    │
│  > manually via `POST /api/v1.0/borrower/bureau-check`.  │
│  > The financial-statement page also renders a bureau    │
│  > card with the score source (Bureau / Mock /           │
│  > AdminManual), checked-at, and a "DEMO" badge when     │
│  > the source is Mock.                                   │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Personal Information                     [Edit ✏️] │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ First Name:  Rahul          Last Name: Sharma    │    │
│  │ DOB:         15 May 1992    Gender:    Male      │    │
│  │ PAN:         ABCPX****X     Aadhaar:   XXXX 1234│    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Address                                  [Edit ✏️] │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ 42, MG Road, Near Metro Station                  │    │
│  │ Bangalore, Karnataka — 560001                    │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Employment & Financial                   [Edit ✏️] │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ Type: Salaried    Employer: TechCorp India       │    │
│  │ Monthly Income: ₹85,000   Existing EMI: ₹12,500 │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Quick Links                                      │    │
│  │  📄 Document Vault (5)    🔒 Security Settings   │    │
│  │  🔔 Notifications         📊 My Loans            │    │
│  └──────────────────────────────────────────────────┘    │
└──────────────────────────────────────────────────────────┘
```

**MudBlazor Components:**

| Component | Usage |
|-----------|-------|
| `MudAvatar` | Profile picture with fallback initials |
| `MudFileUpload` | Avatar upload (hidden, triggered by "Change" button) |
| `MudChip` | KYC status badge (color varies by status) |
| `MudProgressLinear` | Credit score gauge (0–1000) |
| `MudCard` | Sections: Personal Info, Address, Employment |
| `MudIconButton` | Edit buttons (pencil icon) |
| `MudDialog` | Inline edit form (dialog on mobile, inline on desktop) |
| `MudTextField` | Form inputs with validation |
| `MudSelect` | State dropdown (36 options) |
| `MudNumericField` | Income, EMI amount fields |
| `MudSkeleton` | Loading placeholders |

**User Interaction Flows:**

| Action | Trigger | API Call | UI Update |
|--------|---------|----------|-----------|
| Page load | Route navigation | `GET /profile` | Populate all sections |
| Click avatar "Change" | File dialog | `POST /profile/avatar` | Update avatar preview |
| Click "Edit" on Personal Info | Open dialog/inline form | — | Show editable fields |
| Save Personal Info | Submit form | `PUT /profile` | Close form, show updated values |
| Click KYC badge | Navigation | Redirect to `/onboarding/kyc` (if not verified) | — |
| Click "Document Vault" | Navigation | Redirect to `/profile/documents` | — |

**Corner Cases:**

| Scenario | UI Handling |
|----------|-------------|
| No borrower profile yet | Show `MudAlert` with CTA: "Complete your profile" → redirect to KYC onboarding |
| KYC fields locked | Show lock icon next to immutable fields; tooltip explains why |
| Avatar upload fails | Show `MudSnackbar` error; keep previous avatar |
| No credit score yet | Show "Not assessed yet" with muted text |
| Very long address | Truncate with ellipsis; show full on hover |
| Concurrent edit conflict (409) | Show `MudDialog`: "Profile was updated elsewhere. Reload?" |

**Accessibility:**

| Requirement | Implementation |
|-------------|----------------|
| Avatar alt text | `aria-label="Profile picture for {firstName} {lastName}"` |
| Edit button labels | `aria-label="Edit personal information"` |
| Form validation | `aria-invalid="true"` + `aria-describedby` linking to error message |
| Keyboard navigation | All interactive elements focusable; tab order matches visual layout |
| Color contrast | KYC badges meet WCAG 2.1 AA contrast ratios |

---

### 22.2 Screen 2: Security Settings (`/settings/security`)

**Purpose:** Change password, manage 2FA, view/revoke sessions, login history.

**ASCII Wireframe:**

```
┌──────────────────────────────────────────────────────────┐
│  ◄ Profile                            Security Settings   │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Password                                         │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ Last changed: 15 Mar 2026                        │    │
│  │ Strength: ████████░░ Strong                      │    │
│  │                              [Change Password]    │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Two-Factor Authentication                        │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ Status: ✅ Enabled (since 20 Jan 2026)           │    │
│  │ Backup codes remaining: 8/10                     │    │
│  │                                                  │    │
│  │ [Regenerate Backup Codes]   [Disable 2FA]        │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Active Sessions (3)                    [Revoke All] │  │
│  ├──────────────────────────────────────────────────┤    │
│  │ 🖥️ Chrome 125 · Windows 11                       │    │
│  │    192.168.x.x · Bangalore, India                │    │
│  │    Last active: 2 minutes ago        THIS DEVICE  │    │
│  │ ─────────────────────────────────────────────    │    │
│  │ 📱 Safari 18 · iOS 19                            │    │
│  │    103.47.x.x · Mumbai, India                    │    │
│  │    Last active: 18 hours ago         [Revoke]     │    │
│  │ ─────────────────────────────────────────────    │    │
│  │ 💻 Firefox 128 · macOS 15                         │    │
│  │    122.16.x.x · Delhi, India                     │    │
│  │    Last active: 2 days ago           [Revoke]     │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Login History                     [View All →]    │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ ✅ 15 Apr 2026, 14:00 · Chrome · Windows        │    │
│  │    192.168.x.x · Bangalore                       │    │
│  │ ❌ 14 Apr 2026, 22:15 · Chrome · Android         │    │
│  │    45.33.x.x · Unknown · Invalid password        │    │
│  │ ✅ 14 Apr 2026, 09:00 · Safari · iOS             │    │
│  │    103.47.x.x · Mumbai                           │    │
│  └──────────────────────────────────────────────────┘    │
└──────────────────────────────────────────────────────────┘
```

**2FA Setup Flow (when not enabled):**

```
Step 1: Click "Enable 2FA"
  → API: POST /settings/security/2fa/setup
  → Display QR code + manual code in dialog

Step 2: User scans QR with authenticator app

Step 3: User enters 6-digit code from app
  → API: POST /settings/security/2fa/verify
  → Display 10 backup codes in dialog (with "Copy All" and "Download" buttons)
  → Warn: "Save these codes. They will not be shown again."

Step 4: User confirms they saved backup codes (checkbox)
  → Enable "Done" button
  → Close dialog, refresh security settings
```

**Change Password Flow:**

```
Step 1: Click "Change Password"
  → Open dialog with 3 fields: Current, New, Confirm

Step 2: Client-side validation:
  - New password strength indicator (real-time)
  - Confirm matches new

Step 3: Submit
  → API: POST /settings/security/change-password
  → On success: close dialog, show success snackbar
  → On failure: show error in dialog
```

**MudBlazor Components:**

| Component | Usage |
|-----------|-------|
| `MudCard` | Password, 2FA, Sessions, Login History sections |
| `MudProgressLinear` | Password strength bar |
| `MudSwitch` | 2FA enable/disable toggle (triggers flow) |
| `MudChip` | "THIS DEVICE" badge, status chips |
| `MudList` / `MudListItem` | Session list, login history preview |
| `MudDialog` | Change password form, 2FA setup wizard, revoke confirmation |
| `MudTextField` | Password fields (type="password", show/hide toggle) |
| `MudButton` | Action buttons: Change Password, Enable 2FA, Revoke, Revoke All |
| `MudAlert` | Warnings (e.g., "Low backup codes") |
| `MudDataGrid` | Full login history page (with sorting, filtering) |
| `MudIconButton` | "View All" navigation, copy buttons |
| `MudImage` | QR code display during 2FA setup |

**Corner Cases:**

| Scenario | UI Handling |
|----------|-------------|
| Revoking current session | Show confirmation dialog: "This will log you out. Continue?" → redirect to login |
| Revoking all sessions | Show confirmation dialog: "You will be logged out from all devices." |
| 2FA setup timeout (> 10 min) | Show error; auto-close setup dialog; user must restart |
| 2FA setup abandoned | Inactive setup is cleaned up on next setup attempt |
| All backup codes used | Show `MudAlert` warning with "Regenerate" button |
| No login history | Show "No login activity recorded yet" |
| Failed login from unknown location | Highlight in red with warning icon |

---

### 22.3 Screen 3: Notification Preferences (`/settings/notifications`)

**Purpose:** Toggle notification channels per event type.

**ASCII Wireframe:**

```
┌──────────────────────────────────────────────────────────┐
│  ◄ Profile                    Notification Preferences    │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  Manage how you receive notifications for different      │
│  events. Some notifications cannot be disabled.          │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Event                    │ Email │  SMS  │ Push  │    │
│  ├──────────────────────────┼───────┼───────┼───────┤    │
│  │ EMI Due Reminder         │  ☑ ✅ │  ☑ ✅ │  ☑ ✅ │    │
│  │ Payment Confirmation     │  ☑ ✅ │  ☐ ⬜ │  ☑ ✅ │    │
│  │ Loan Status Change       │  ☑ ✅ │  ☑ ✅ │  ☑ ✅ │    │
│  │ AI Insights              │  ☑ ✅ │  ☐ ⬜ │  ☑ ✅ │    │
│  │ Security Alerts  🔒      │  ☑ 🔒 │  ☑ ✅ │  ☑ ✅ │    │
│  │ Document Expiry          │  ☑ ✅ │  ☐ ⬜ │  ☑ ✅ │    │
│  │ KYC Status Update        │  ☑ ✅ │  ☑ ✅ │  ☑ ✅ │    │
│  │ Loan Approval            │  ☑ ✅ │  ☑ ✅ │  ☑ ✅ │    │
│  │ Application Update       │  ☑ ✅ │  ☐ ⬜ │  ☑ ✅ │    │
│  │ System Announcement 🔒   │  ☑ 🔒 │  ☐ ⬜ │  ☑ ✅ │    │
│  └──────────────────────────┴───────┴───────┴───────┘    │
│                                                          │
│  Quick Actions:                                          │
│  [Disable All SMS] [Disable All Push] [Reset to Default] │
│                                                          │
│  🔒 = Cannot be disabled (required for security/legal)   │
│                                                          │
│  ⚠️ Push notifications are coming soon. Your preferences  │
│  will be applied when the feature launches.               │
└──────────────────────────────────────────────────────────┘
```

**MudBlazor Components:**

| Component | Usage |
|-----------|-------|
| `MudSimpleTable` or `MudDataGrid` | Preference matrix |
| `MudCheckBox` | Each toggle cell |
| `MudIcon` | Lock icon for non-disableable channels |
| `MudTooltip` | Explains why a preference is locked |
| `MudButton` | Quick action buttons |
| `MudAlert` | Push notification "coming soon" notice |
| `MudDialog` | Reset confirmation |

**Interaction Flow:**

| Action | API Call | UI Update |
|--------|----------|-----------|
| Toggle any checkbox | `PUT /settings/notifications` | Immediate toggle, snackbar confirmation |
| Click "Disable All SMS" | `PUT /settings/notifications/bulk` | Update all SMS checkboxes |
| Click "Reset to Default" | `POST /settings/notifications/reset` | Reload matrix with defaults |
| Toggle locked preference | — | Show tooltip: "Security alert emails cannot be disabled" |

**Corner Cases:**

| Scenario | UI Handling |
|----------|-------------|
| Preferences not yet initialised | API creates defaults → display defaults (seamless) |
| New event type added (future) | API fills in defaults for new type → appears with default toggles |
| Network error on toggle | Revert checkbox to previous state; show error snackbar |
| Rapid toggling | Debounce: batch updates every 500ms |

---

### 22.4 Screen 4: Document Vault (`/profile/documents`)

**Purpose:** View, upload, preview, download, and manage personal documents.

**ASCII Wireframe:**

```
┌──────────────────────────────────────────────────────────┐
│  ◄ Profile                           Document Vault       │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  📄 5 documents  · ⚠️ 1 expiring                         │
│                                                          │
│  [All] [Identity Proofs] [Financial Docs] [Loan Docs]    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Identity Proofs                                  │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ ┌──────┐ PAN Card               ✅ Verified     │    │
│  │ │ PDF  │ pan-card.pdf · 512 KB                   │    │
│  │ │ icon │ Uploaded 1 Dec 2025                     │    │
│  │ └──────┘           [👁 Preview] [⬇ Download]     │    │
│  │                                                  │    │
│  │ ┌──────┐ Aadhaar Card           ✅ Verified     │    │
│  │ │ IMG  │ aadhaar-front.jpg · 380 KB              │    │
│  │ │ icon │ Uploaded 1 Dec 2025                     │    │
│  │ └──────┘           [👁 Preview] [⬇ Download]     │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Financial Documents                              │    │
│  ├──────────────────────────────────────────────────┤    │
│  │ ┌──────┐ Salary Slip          ⚠️ Expiring       │    │
│  │ │ PDF  │ salary-dec-2025.pdf · 305 KB            │    │
│  │ │ icon │ Uploaded 15 Dec 2025                    │    │
│  │ │      │ ⚠️ Over 3 months old                    │    │
│  │ └──────┘   [👁 Preview] [⬇ Download] [🔄 Replace] [🗑️] │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Loan Agreements                                  │    │
│  │ No documents in this category.                   │    │
│  └──────────────────────────────────────────────────┘    │
│                                                          │
│  ┌──────────────────────────────────────────────────┐    │
│  │ Upload New Document                              │    │
│  │ ┌─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ┐     │    │
│  │   Drag & drop file here, or click to browse      │    │
│  │   Accepted: JPEG, PNG, PDF · Max 5 MB            │    │
│  │ └─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ┘     │    │
│  │ Document Type: [▼ Select type          ]         │    │
│  │                              [Upload]             │    │
│  └──────────────────────────────────────────────────┘    │
└──────────────────────────────────────────────────────────┘
```

**MudBlazor Components:**

| Component | Usage |
|-----------|-------|
| `MudTabs` / `MudChipSet` | Category filter tabs |
| `MudCard` | Document cards with thumbnail preview |
| `MudChip` | Verification status badge, expiry warning |
| `MudFileUpload` | Drag-and-drop upload zone |
| `MudSelect` | Document type dropdown |
| `MudButton` | Preview, download, replace, delete, upload |
| `MudDialog` | Document preview (image or PDF viewer) |
| `MudAlert` | Expiry warnings at top |
| `MudIcon` | File type icons (PDF, image) |
| `MudProgressLinear` | Upload progress bar |
| `MudSkeleton` | Loading state |

**Interaction Flows:**

| Action | API Call | UI Update |
|--------|----------|-----------|
| Page load | `GET /profile/documents` | Populate categorised grid |
| Click "Preview" | `GET /documents/{id}/preview` | Open preview dialog (PDF viewer or image) |
| Click "Download" | `GET /documents/{id}/download` | Browser download from signed URL |
| Click "Replace" | Opens upload flow | Same as new upload but replaces same document type |
| Click "Delete" | Confirmation dialog → `DELETE /documents/{id}` | Remove from grid |
| Upload file | `POST /profile/documents` | Add to grid with "Pending" status |
| Filter by category | Client-side filter | Show/hide categories |

**Corner Cases:**

| Scenario | UI Handling |
|----------|-------------|
| No documents at all | Show empty state: illustration + "Upload your first document" CTA |
| Document linked to active application | Hide delete button; tooltip: "Linked to application VCA-..." |
| Upload in progress | Show progress bar; disable other uploads |
| Upload fails | Show error snackbar; file remains in upload zone for retry |
| Expired document | Show amber warning chip + expiry message |
| PDF preview | Use embedded PDF viewer (`<embed>` or PDF.js) in dialog |
| Image preview | Full-size image in `MudDialog` with zoom |
| Large file selected (> 5 MB) | Client-side validation error before upload |

**Accessibility:**

| Requirement | Implementation |
|-------------|----------------|
| File upload | `aria-label="Upload document"`, keyboard accessible |
| Document list | Each document card is a list item with `role="listitem"` |
| Status badges | `aria-label="Verification status: Verified"` |
| Delete confirmation | Focus trapped in dialog; Escape to dismiss |
| Preview dialog | `aria-label="Document preview: {fileName}"` |

---

## 23. Frontend — Navigation Updates

### 23.1 Main Navigation Additions

| Menu Item | Route | Icon | Placement |
|-----------|-------|------|-----------|
| Profile | `/profile` | `MudBlazor.Icons.Material.Filled.Person` | User menu dropdown |
| Security Settings | `/settings/security` | `MudBlazor.Icons.Material.Filled.Security` | User menu dropdown |
| Notifications | `/settings/notifications` | `MudBlazor.Icons.Material.Filled.Notifications` | User menu dropdown |
| Document Vault | `/profile/documents` | `MudBlazor.Icons.Material.Filled.Folder` | User menu dropdown |

### 23.2 User Menu Dropdown

```
┌─────────────────────┐
│ 👤 Rahul Sharma      │
│ rahul@example.com    │
│ ─────────────────── │
│ 📝 Profile           │
│ 📄 Document Vault    │
│ 🔒 Security          │
│ 🔔 Notifications     │
│ ─────────────────── │
│ 🚪 Logout            │
└─────────────────────┘
```

### 23.3 Dashboard Updates

Add to the existing Dashboard Home:
- **Profile completeness card** — percentage based on filled profile fields + avatar + documents
- **Security status card** — quick view of 2FA status, last login
- **Expiring documents alert** — if any documents are near expiry

---

## 24. Frontend — Shared Components

### 24.1 `AvatarUpload.razor`

> Reusable component for avatar display + upload trigger.

**Props:**
- `AvatarUrl` (string?) — current avatar URL
- `UserInitials` (string) — fallback display (e.g., "RS")
- `OnAvatarChanged` (EventCallback<AvatarDto>) — callback after successful upload
- `Size` (MudBlazor.Size) — default Large

**Behaviour:**
- Shows `MudAvatar` with image or initials
- Click triggers `MudFileUpload` (hidden)
- On file selected → client-side size/type check → `POST /profile/avatar`
- Show loading spinner during upload
- On success → update avatar display, invoke callback

### 24.2 `PasswordStrengthIndicator.razor`

> Real-time password strength display during password input.

**Props:**
- `Password` (string) — current password text
- `OnStrengthChanged` (EventCallback<PasswordStrength>) — emits strength level

**Behaviour:**
- Evaluates password using client-side rules (mirrors server-side `IPasswordValidator`)
- Displays `MudProgressLinear` with colour:
  - VeryWeak: Red (0–29)
  - Weak: Orange (30–49)
  - Fair: Yellow (50–69)
  - Strong: Green (70–89)
  - VeryStrong: Dark Green (90–100)
- Displays text label + suggestions

### 24.3 `BackupCodesDisplay.razor`

> Modal component showing 10 backup codes after 2FA setup.

**Props:**
- `BackupCodes` (string[])
- `OnConfirmed` (EventCallback) — fired when user confirms they saved codes

**Behaviour:**
- Displays codes in 2-column grid (monospace font)
- "Copy All" button → copies to clipboard
- "Download as Text" button → generates and downloads `.txt` file
- Checkbox: "I have saved these backup codes securely"
- "Done" button only enabled after checkbox is checked

---

> **Continue to** [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) for security analysis, testing strategy, implementation order, and recommendations.
