# Phase 6 — Profile & Settings: Part 2 — Application & Infrastructure

> **Audience:** Developers implementing Phase 6  
> **Prerequisites:** Read [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) first  
> **Companion documents:**  
> [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) · [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) · [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md)

---

## 9. Application Layer — CQRS Handlers

### 9.1 Profile Commands

#### 9.1.1 `UpdateBorrowerProfileCommand`

> **Purpose:** Update editable borrower profile fields (name, phone, address, employment, income).
>
> **Relationship to existing command:** The codebase already has `VelocityCredit.Application.Lending.Commands.Borrower.UpdateBorrowerProfileCommand` with required (non-nullable) fields and a required `RowVersion`. Phase 6 **extends** the existing command rather than creating a new one. The existing command's required fields and `RowVersion` contract remain intact; Phase 6 adds KYC-aware field-locking logic and the `ProfileUpdatedEvent` domain event to the existing handler.

| Field | Type | Notes |
|-------|------|-------|
| `FirstName` | `string` | Required; only accepted if KycStatus != Verified |
| `LastName` | `string` | Required; only accepted if KycStatus != Verified |
| `DateOfBirth` | `DateOnly` | Required; immutable after KYC submission (handler rejects changes) |
| `Gender` | `Gender` | Required; immutable after KYC submission (handler rejects changes) |
| `PhoneNumber` | `string` | Required; format: +91XXXXXXXXXX |
| `Email` | `string` | Required; immutable (handler rejects changes) |
| `AddressLine1` | `string` | Required, MaxLength 200 |
| `AddressLine2` | `string?` | MaxLength 200 |
| `City` | `string` | Required, MaxLength 100 |
| `State` | `string` | Required; valid Indian state |
| `PinCode` | `string` | Required; 6 digits |
| `EmploymentType` | `EmploymentType` | Required; immutable after KYC verification |
| `EmployerName` | `string?` | Required when EmploymentType == Salaried |
| `MonthlyIncome` | `decimal` | Required, positive value |
| `ExistingEmiAmount` | `decimal` | Required, non-negative value |
| `RowVersion` | `byte[]` | **Required.** Optimistic concurrency token from the last profile read. Client must supply the `BorrowerProfileDto.RowVersion` value unchanged. |

**Action Steps:**
1. Get current user ID from `ICurrentUser`
2. Load `Borrower` by `UserId` with tracking enabled
3. Validate editable field constraints (KYC status checks — reject changes to locked fields)
4. Attach the client-supplied `RowVersion` as the expected concurrency token on the loaded entity
5. Apply field updates (reject immutable fields; apply mutable fields)
6. If `MonthlyIncome` or `ExistingEmiAmount` changed AND user has active loan → raise `ProfileUpdatedEvent`
7. Call `IUnitOfWork.SaveChangesAsync()` — EF Core translates any `RowVersion` mismatch into `DbUpdateConcurrencyException`, which the handler maps to HTTP 409

**Returns:** `Result<BorrowerProfileDto>`

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| Borrower not found for current user | 404 | `"Borrower profile not found"` |
| Attempt to edit locked field (PAN, Aadhaar, etc.) | 422 | `"Field '{name}' cannot be changed after KYC {submission/verification}"` |
| Name edit after KYC verified | 422 | `"Name cannot be changed after KYC verification"` |
| Concurrency conflict | 409 | `"Profile was modified by another request. Please reload and try again."` |
| Invalid phone format | 400 | `"Invalid Indian mobile number format"` |
| Invalid PinCode | 400 | `"PIN code must be exactly 6 digits"` |

---

#### 9.1.2 `UploadAvatarCommand`

> **Purpose:** Upload or replace the user's profile picture.

| Field | Type | Notes |
|-------|------|-------|
| `File` | `Stream` | Image file stream |
| `FileName` | `string` | Original file name |
| `ContentType` | `string` | MIME type from upload |
| `FileSizeBytes` | `long` | File size |

**Action Steps:**
1. Validate content type (JPEG, PNG, WebP only) via magic bytes sniffing, NOT just the Content-Type header
2. Validate file size ≤ 2 MB
3. Read image to validate dimensions (min 100×100, max 2048×2048)
4. Resize to standard sizes: 256×256 (main), 64×64 (thumbnail) — maintain aspect ratio, crop to square
5. Generate UUID stored file name
6. Upload main image to `avatars/{userId}/{uuid}.{ext}` via `IFileStorageService`
7. Upload thumbnail to `avatars/{userId}/{uuid}_thumb.{ext}`
8. If existing avatar → delete old files from storage
9. Upsert `UserAvatar` entity (load existing or create new)
10. Raise `AvatarUpdatedEvent`
11. Save via `IUnitOfWork`

**Returns:** `Result<AvatarDto>` with signed URL for immediate display

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| File is empty | 400 | `"No file uploaded"` |
| Invalid content type (magic bytes mismatch) | 415 | `"Unsupported image format. Allowed: JPEG, PNG, WebP"` |
| File too large | 413 | `"File size exceeds 2 MB limit"` |
| Dimensions too small | 422 | `"Image must be at least 100×100 pixels"` |
| Dimensions too large | 422 | `"Image must not exceed 2048×2048 pixels"` |
| Storage service failure | 503 | `"File upload temporarily unavailable"` |

---

#### 9.1.3 `DeleteAvatarCommand`

> **Purpose:** Remove the user's profile picture (revert to default/initials).

**Action Steps:**
1. Load `UserAvatar` for current user
2. If no avatar exists → return success (idempotent)
3. Delete main and thumbnail files from storage
4. Delete `UserAvatar` entity
5. Save via `IUnitOfWork`

**Returns:** `Result<Unit>`

---

### 9.2 Security Commands

#### 9.2.1 `ChangePasswordCommand`

| Field | Type | Notes |
|-------|------|-------|
| `CurrentPassword` | `string` | Required |
| `NewPassword` | `string` | Required, must pass IPasswordValidator |
| `ConfirmPassword` | `string` | Must match NewPassword |

**Action Steps:**
1. Load `ApplicationUser` for current user
2. Verify `CurrentPassword` against stored hash using `IPasswordHasher.VerifyPassword()`
3. Verify `NewPassword` != `CurrentPassword`
4. Validate `NewPassword` using `IPasswordValidator`
5. Hash new password using `IPasswordHasher.HashPassword()`
6. Update `ApplicationUser.PasswordHash`
7. Update `ApplicationUser.SecurityStamp` (invalidates refresh-token/session continuation; see Section 25.3 for scope)
8. Revoke ALL sessions except current (reason: `"PasswordChanged"`)
9. Send `SecurityAlert` notification (email always, SMS/Push per preferences)
10. Raise `PasswordChangedEvent` (captured via `AdminAuditLog` or a dedicated security audit trail — NOT via `LoginHistory`, which is reserved for login attempts only)
11. Save via `IUnitOfWork` (single transaction)

**Returns:** `Result<Unit>`

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| Current password incorrect | 400 | `"Current password is incorrect"` |
| New password same as current | 422 | `"New password must be different from current password"` |
| New password too weak | 422 | Detailed validation errors from IPasswordValidator |
| Confirm password mismatch | 400 | `"Passwords do not match"` |

---

#### 9.2.2 `Setup2faCommand`

> **Purpose:** Initiate 2FA setup — generate TOTP secret and QR code.

**Action Steps:**
1. Check if user already has an active `TotpSecret` → error
2. If user has an inactive `TotpSecret` (abandoned setup) → delete it
3. Generate 20-byte random secret using `RandomNumberGenerator`
4. Encode to Base32
5. Encrypt using `IDataProtector` with purpose `TotpProtectionPurpose` (constant: `"VelocityCredit.TotpSecret.v1"`)
6. Create `TotpSecret` entity (IsActive = false)
7. Generate QR code URI: `otpauth://totp/VelocityCredit:{email}?secret={base32}&issuer=VelocityCredit&digits=6&period=30`
8. Generate QR code PNG image using `QRCoder`
9. Save entity via `IUnitOfWork`

> **Note:** Define and reuse a single constant `TotpProtectionPurpose = "VelocityCredit.TotpSecret.v1"` across all encrypt/decrypt flows (Setup, Verify, Disable, Login). Never use a different purpose string for TOTP secrets.

**Returns:** `Result<Setup2faDto>` containing:
- `QrCodeImageBase64` — PNG as Base64 (for `<img>` tag)
- `ManualEntryCode` — Base32 secret (for manual entry fallback)
- `SetupExpiresAtUtc` — 10 minutes from now (setup must be completed within this window)

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| 2FA already active | 409 | `"Two-factor authentication is already enabled. Disable it first to re-configure."` |

---

#### 9.2.3 `Verify2faSetupCommand`

> **Purpose:** Complete 2FA setup by verifying a TOTP code from the user's authenticator app.

| Field | Type | Notes |
|-------|------|-------|
| `Code` | `string` | 6-digit TOTP code from authenticator |

**Action Steps:**
1. Load `TotpSecret` for current user where `IsActive == false`
2. If not found → error (setup not initiated or expired)
3. Check setup age (must be within 10 minutes of creation)
4. Decrypt secret using `IDataProtector`
5. Verify TOTP code using `OtpNet` library (window ± 1 step)
6. Generate 10 backup codes (8 alphanumeric chars each, cryptographically random)
7. Hash each backup code with bcrypt
8. Activate: `TotpSecret.Activate(hashedCodes, 10)`
9. Set `ApplicationUser.TwoFactorEnabled = true`
10. Revoke ALL sessions except current (reason: `"TwoFactorEnabled"`)
11. Raise `TwoFactorEnabledEvent`
12. Send `SecurityAlert` notification
13. Save via `IUnitOfWork` (single transaction)

**Returns:** `Result<Verify2faDto>` containing:
- `BackupCodes` — array of 10 plain-text backup codes (displayed ONCE, never stored)
- `Message` — `"Two-factor authentication enabled successfully. Save your backup codes securely."`

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| No pending 2FA setup | 404 | `"No pending 2FA setup found. Please start setup again."` |
| Setup expired (> 10 min) | 410 | `"2FA setup expired. Please start again."` |
| Invalid TOTP code | 400 | `"Invalid verification code. Ensure your authenticator app time is synchronised."` |

---

#### 9.2.4 `Disable2faCommand`

| Field | Type | Notes |
|-------|------|-------|
| `Code` | `string` | Current TOTP code OR backup code |

**Action Steps:**
1. Load `TotpSecret` for current user where `IsActive == true`
2. Try verifying as TOTP code first
3. If TOTP fails, try matching against backup code hashes
4. If neither matches → error
5. Deactivate: `TotpSecret.Deactivate()` — clears encrypted secret and backup codes
6. Set `ApplicationUser.TwoFactorEnabled = false`
7. Revoke ALL sessions except current (reason: `"TwoFactorDisabled"`)
8. Raise `TwoFactorDisabledEvent`
9. Send `SecurityAlert` notification
10. Save via `IUnitOfWork`

**Returns:** `Result<Unit>`

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| 2FA not enabled | 404 | `"Two-factor authentication is not enabled"` |
| Invalid code | 400 | `"Invalid code. Provide a valid TOTP code or backup code."` |

---

#### 9.2.5 `RegenerateBackupCodesCommand`

> **Purpose:** Generate new set of backup codes (invalidates old ones).

| Field | Type | Notes |
|-------|------|-------|
| `Code` | `string` | Current TOTP code (must verify identity) |

**Action Steps:**
1. Load active `TotpSecret`
2. Verify TOTP code
3. Generate 10 new backup codes
4. Hash and store, overwriting old hashes
5. Update `BackupCodesRemainingCount = 10`
6. Update `BackupCodesGeneratedAtUtc = DateTime.UtcNow`
7. Send `SecurityAlert` notification
8. Save via `IUnitOfWork`

**Returns:** `Result<BackupCodesDto>` with 10 new plain-text codes (shown once)

---

#### 9.2.6 `RevokeSessionCommand`

| Field | Type | Notes |
|-------|------|-------|
| `SessionId` | `Guid` | ID of session to revoke |

**Action Steps:**
1. Load `UserSession` by ID, verify it belongs to current user
2. Verify session `IsActive == true`
3. Call `UserSession.Revoke("UserRevoked")`
4. If revoking current session → also invalidate current refresh token
5. Raise `SessionRevokedEvent`
6. Save via `IUnitOfWork`

**Returns:** `Result<Unit>` — includes `IsCurrentSession: bool` flag so frontend knows to redirect to login

---

#### 9.2.7 `RevokeAllSessionsCommand`

> **Purpose:** Logout from all devices (including current).

**Action Steps:**
1. Load all active sessions for current user
2. Revoke each with reason `"LogoutAll"`
3. Clear `ApplicationUser.RefreshToken`
4. Send `SecurityAlert` notification
5. Save via `IUnitOfWork`

**Returns:** `Result<Unit>` — frontend always redirects to login

---

### 9.3 Notification Preference Commands

#### 9.3.1 `UpdateNotificationPreferenceCommand`

| Field | Type | Notes |
|-------|------|-------|
| `EventType` | `NotificationEventType` | Which event |
| `Channel` | `NotificationChannel` | Which channel |
| `IsEnabled` | `bool` | Toggle value |

**Action Steps:**
1. Validate: `SecurityAlert + Email` cannot be disabled
2. Validate: `SystemAnnouncement + Email` cannot be disabled
3. Load or create preference row for `(UserId, EventType, Channel)`
4. Update `IsEnabled`
5. Save via `IUnitOfWork`

**Returns:** `Result<NotificationPreferenceDto>`

---

#### 9.3.2 `BulkUpdateNotificationPreferencesCommand`

| Field | Type | Notes |
|-------|------|-------|
| `Preferences` | `List<PreferenceUpdate>` | Array of `{ EventType, Channel, IsEnabled }` |

**Action Steps:**
1. Validate each item (same rules as single update)
2. Load all existing preferences for user
3. Upsert in batch
4. Save via `IUnitOfWork` (single transaction)

**Returns:** `Result<List<NotificationPreferenceDto>>`

---

#### 9.3.3 `ResetNotificationPreferencesCommand`

> **Purpose:** Reset all preferences to defaults.

**Action Steps:**
1. Delete all existing preferences for current user
2. Create default preferences (lazy-init defaults from Section 2.5 in Part 1)
3. Save via `IUnitOfWork`

**Returns:** `Result<List<NotificationPreferenceDto>>`

---

### 9.4 Document Vault Commands

#### 9.4.1 `UploadPersonalDocumentCommand`

| Field | Type | Notes |
|-------|------|-------|
| `File` | `Stream` | Document file stream |
| `FileName` | `string` | Original file name |
| `ContentType` | `string` | MIME type |
| `FileSizeBytes` | `long` | File size |
| `DocumentType` | `DocumentType` | Type of document (PanCard, Aadhaar, etc.) |

**Action Steps:**
1. Validate content type via magic bytes (JPEG, PNG, PDF only)
2. Validate file size ≤ 5 MB
3. Generate UUID stored file name
4. Upload to `documents/{borrowerId}/{year}/{uuid}.{ext}` via `IFileStorageService`
5. If virus scan enabled → set `VerificationStatus = Pending` (quarantine)
6. Create `Document` entity with `OwnerType = Borrower`, `OwnerId = borrowerId`
7. If document of same `DocumentType` already exists for this borrower → mark old as replaced (soft delete)
8. Save via `IUnitOfWork`

**Returns:** `Result<DocumentDto>`

> **Note:** This reuses the existing `Document` entity from Phase 2. The vault is a *view* over existing documents, not a separate entity.

---

#### 9.4.2 `DeletePersonalDocumentCommand`

| Field | Type | Notes |
|-------|------|-------|
| `DocumentId` | `Guid` | Document to delete |

**Action Steps:**
1. Load `Document` by ID
2. Verify ownership: `OwnerId == current borrowerId` and `OwnerType == Borrower`
3. Verify not linked to an active loan application (status: Submitted, UnderReview, Approved)
4. Soft-delete the document entity
5. **Do NOT** delete the physical file (retention required for compliance) — just make it inaccessible via vault
6. Save via `IUnitOfWork`

**Returns:** `Result<Unit>`

**Error Scenarios:**

| Condition | HTTP | Error |
|-----------|------|-------|
| Document not found | 404 | `"Document not found"` |
| Not owner | 403 | `"You do not have access to this document"` |
| Linked to active application | 422 | `"Cannot delete document while it is linked to an active loan application"` |

---

## 10. Application Layer — Queries

### 10.1 Profile Queries

#### 10.1.1 `GetMyProfileQuery`

> **Purpose:** Get complete profile data for the current authenticated user.

**Action Steps:**
1. Load `Borrower` with `AsNoTracking()` by current user's ID
2. Load `UserAvatar` for the user
3. Load latest `CreditAssessment` for the borrower (if exists)
4. Compose `MyProfileDto`:
   - Personal info from Borrower
   - KYC status with badge color
   - Avatar signed URL (if exists)
   - VelocityScore from CreditAssessment (if exists)
   - Linked bank accounts count (from `TransactionLog` distinct sources)

**Returns:** `Result<MyProfileDto>`

---

#### 10.1.2 `GetMyAvatarQuery`

> **Purpose:** Get the current user's avatar signed URL.

**Returns:** `Result<AvatarDto>` with `AvatarUrl` (signed, 1-hour expiry for caching) and `ThumbnailUrl`

---

### 10.2 Security Queries

#### 10.2.1 `GetSecuritySettingsQuery`

> **Purpose:** Get current security settings state.

**Returns:** `Result<SecuritySettingsDto>` containing:
- `Is2faEnabled` (bool)
- `BackupCodesRemaining` (int, 0 if 2FA not enabled)
- `TwoFactorEnabledAt` (DateTime?, null if not enabled)
- `PasswordLastChangedAt` (DateTime) — from `ApplicationUser.ModifiedAtUtc` or dedicated field
- `ActiveSessionCount` (int)
- `LastLoginAt` (DateTime?) — from most recent successful `LoginHistory`
- `LastLoginLocation` (string?) — from most recent successful `LoginHistory`

---

#### 10.2.2 `GetActiveSessionsQuery`

> **Purpose:** List all active sessions for the current user.

**Action Steps:**
1. Load `UserSession` where `UserId == currentUserId AND IsActive == true`, ordered by `LastActivityAtUtc DESC`
2. Read `ICurrentUser.SessionId` (from the `"sid"` JWT claim) and flag the matching session as `IsCurrent = true`

**Returns:** `Result<List<SessionDto>>` — each entry includes:
- `SessionId`
- `DeviceType`, `Browser`, `OperatingSystem`
- `IpAddress` (masked: `192.168.x.x`)
- `Location`
- `LastActivityAtUtc`
- `IsCurrent` (bool)
- `CreatedAtUtc`

---

#### 10.2.3 `GetLoginHistoryQuery`

> **Purpose:** Paginated login history for the current user.

| Parameter | Type | Default | Notes |
|-----------|------|---------|-------|
| `Page` | `int` | 1 | Pagination |
| `PageSize` | `int` | 20 | Max 100 |
| `SuccessOnly` | `bool?` | null | Filter: null=all, true=success, false=failed |

**Returns:** `Result<PagedResult<LoginHistoryDto>>` — sorted by `CreatedAtUtc DESC`

Each entry includes:
- `Success`, `FailureReason`
- `IpAddress` (masked), `Location`
- `DeviceType`, `Browser`, `OperatingSystem`
- `TwoFactorUsed`
- `AuthenticationMethod`
- `CreatedAtUtc`

---

### 10.3 Notification Preference Queries

#### 10.3.1 `GetNotificationPreferencesQuery`

> **Purpose:** Get all notification preferences for the current user (with lazy initialisation).

**Action Steps:**
1. Load all `NotificationPreference` where `UserId == currentUserId`
2. If no rows exist → create defaults (from Section 2.5 defaults table), save, and return
3. If rows exist but missing new `NotificationEventType` values added since last access → add defaults for missing types
4. Return structured as matrix: `{ EventType → { Channel → IsEnabled } }`

**Returns:** `Result<NotificationPreferencesDto>` — matrix structure

---

### 10.4 Document Vault Queries

#### 10.4.1 `GetMyDocumentsQuery`

> **Purpose:** Get all documents in the user's vault, categorised.

| Parameter | Type | Default | Notes |
|-----------|------|---------|-------|
| `Category` | `string?` | null | Filter: `"identity"`, `"financial"`, `"loan"`, null=all |

**Action Steps:**
1. Load all `Document` where `OwnerId == borrowerId AND OwnerType == Borrower`, with `AsNoTracking()`
2. Also load documents where `OwnerType == LoanApplication` for applications belonging to this borrower
3. Group by category:
   - **Identity Proofs:** AadhaarCard, PanCard, AddressProof, Photo
   - **Financial Documents:** PaySlip, BankStatement, ITReturn, IncomeProof
   - **Loan Agreements:** LoanAgreement, EmploymentLetter
4. For each document, compute:
   - `IsExpiring` (salary slip > 3 months, bank statement > 6 months)
   - `ExpiryMessage` if applicable
5. Generate signed preview URLs on demand (NOT preloaded — lazy via separate endpoint)

**Returns:** `Result<DocumentVaultDto>` with categorised documents

---

#### 10.4.2 `GetDocumentPreviewUrlQuery`

| Field | Type | Notes |
|-------|------|-------|
| `DocumentId` | `Guid` | Document to preview |

**Action Steps:**
1. Load `Document` by ID
2. Verify ownership
3. Generate signed URL with 15-minute expiry via `IFileStorageService`
4. Log access to `DocumentAccessLog` (if exists from Phase 2)

**Returns:** `Result<DocumentUrlDto>` with `Url` and `ExpiresAtUtc`

---

#### 10.4.3 `GetDocumentDownloadUrlQuery`

Same as preview but with 5-minute expiry and `Content-Disposition: attachment` flag.

---

## 11. Application Layer — Validators

### 11.1 Validation Rules Table

| Command | Property | Rule | Error Message |
|---------|----------|------|---------------|
| `UpdateBorrowerProfileCommand` | `PhoneNumber` | Matches `^\+91\d{10}$` | `"Invalid Indian mobile number format"` |
| `UpdateBorrowerProfileCommand` | `PinCode` | Matches `^\d{6}$` | `"PIN code must be exactly 6 digits"` |
| `UpdateBorrowerProfileCommand` | `State` | In `IndianStates` allowlist (36 states + UTs) | `"Invalid state"` |
| `UpdateBorrowerProfileCommand` | `MonthlyIncome` | `> 0` when provided | `"Monthly income must be positive"` |
| `UpdateBorrowerProfileCommand` | `ExistingEmiAmount` | `>= 0` when provided | `"Existing EMI amount cannot be negative"` |
| `UpdateBorrowerProfileCommand` | `FirstName` | MaxLength 100, no digits | `"Invalid first name"` |
| `UpdateBorrowerProfileCommand` | `LastName` | MaxLength 100, no digits | `"Invalid last name"` |
| `UpdateBorrowerProfileCommand` | `AddressLine1` | MaxLength 200, not empty when provided | `"Address line 1 is required"` |
| `UpdateBorrowerProfileCommand` | `City` | MaxLength 100, not empty when provided | `"City is required"` |
| `UploadAvatarCommand` | `ContentType` | In `["image/jpeg", "image/png", "image/webp"]` | `"Unsupported image format"` |
| `UploadAvatarCommand` | `FileSizeBytes` | `> 0 AND <= 2_097_152` | `"Avatar file size must be between 1 byte and 2 MB"` |
| `UploadAvatarCommand` | `FileName` | Not empty, MaxLength 255 | `"File name is required"` |
| `ChangePasswordCommand` | `CurrentPassword` | Not empty | `"Current password is required"` |
| `ChangePasswordCommand` | `NewPassword` | Not empty, passes `IPasswordValidator` | Validator-specific errors |
| `ChangePasswordCommand` | `ConfirmPassword` | Equals `NewPassword` | `"Passwords do not match"` |
| `Setup2faCommand` | — | No inputs to validate | — |
| `Verify2faSetupCommand` | `Code` | Matches `^\d{6}$` | `"Code must be exactly 6 digits"` |
| `Disable2faCommand` | `Code` | Not empty, 6–8 chars (TOTP = 6 digits, backup = 8 alphanumeric) | `"Invalid code format"` |
| `RegenerateBackupCodesCommand` | `Code` | Matches `^\d{6}$` | `"Valid TOTP code required"` |
| `RevokeSessionCommand` | `SessionId` | Not `Guid.Empty` | `"Session ID is required"` |
| `UpdateNotificationPreferenceCommand` | `EventType` | Valid `NotificationEventType` enum value | `"Invalid event type"` |
| `UpdateNotificationPreferenceCommand` | `Channel` | Valid `NotificationChannel` enum value | `"Invalid notification channel"` |
| `BulkUpdateNotificationPreferencesCommand` | `Preferences` | Not empty, max 30 items | `"At least one preference required"` / `"Maximum 30 preferences per request"` |
| `UploadPersonalDocumentCommand` | `ContentType` | In `["image/jpeg", "image/png", "application/pdf"]` | `"Unsupported file format"` |
| `UploadPersonalDocumentCommand` | `FileSizeBytes` | `> 0 AND <= 5_242_880` | `"File size must be between 1 byte and 5 MB"` |
| `UploadPersonalDocumentCommand` | `DocumentType` | Valid `DocumentType` enum value | `"Invalid document type"` |
| `DeletePersonalDocumentCommand` | `DocumentId` | Not `Guid.Empty` | `"Document ID is required"` |

### 11.2 Custom Validator: Indian States Allowlist

```
Valid states/UTs (36 values):
  "Andhra Pradesh", "Arunachal Pradesh", "Assam", "Bihar", "Chhattisgarh",
  "Goa", "Gujarat", "Haryana", "Himachal Pradesh", "Jharkhand", "Karnataka",
  "Kerala", "Madhya Pradesh", "Maharashtra", "Manipur", "Meghalaya", "Mizoram",
  "Nagaland", "Odisha", "Punjab", "Rajasthan", "Sikkim", "Tamil Nadu",
  "Telangana", "Tripura", "Uttar Pradesh", "Uttarakhand", "West Bengal",
  "Andaman and Nicobar Islands", "Chandigarh", "Dadra and Nagar Haveli and Daman and Diu",
  "Delhi", "Jammu and Kashmir", "Ladakh", "Lakshadweep", "Puducherry"
```

> **Recommendation:** Store as a static `HashSet<string>` (case-insensitive comparison) in a shared constants class, not as an enum (names contain spaces and special characters).

---

## 12. Application Layer — DTOs (Request/Response)

### 12.1 Profile DTOs

```
MyProfileDto:
  PersonalInfo:
    FirstName, LastName, DateOfBirth, Gender, PhoneNumber, Email
  Address:
    AddressLine1, AddressLine2, City, State, PinCode
  Employment:
    EmploymentType, EmployerName, MonthlyIncome, ExistingEmiAmount
  KycStatus: string (badge text)
  KycBadgeColor: string ("success", "warning", "error", "info")
  AvatarUrl: string? (signed URL)
  ThumbnailUrl: string? (signed URL)
  VelocityScore: int? (0–1000, null if no assessment)
  RiskLevel: string? ("Low", "Medium", "High", "Very High")
  LinkedBankAccountsCount: int
  CibilScore: int? (300–900)
  MemberSince: DateTime

BorrowerProfileDto:
  Same as MyProfileDto personal fields, returned after update

AvatarDto:
  AvatarUrl: string (signed URL, 1-hour expiry)
  ThumbnailUrl: string (signed URL, 1-hour expiry)
  FileName: string
  FileSizeBytes: long
  UploadedAtUtc: DateTime
```

### 12.2 Security DTOs

```
SecuritySettingsDto:
  Is2faEnabled: bool
  BackupCodesRemaining: int
  TwoFactorEnabledAt: DateTime?
  PasswordLastChangedAt: DateTime
  ActiveSessionCount: int
  LastLoginAt: DateTime?
  LastLoginLocation: string?
  PasswordStrength: string ("Strong", "VeryStrong", etc.)

Setup2faDto:
  QrCodeImageBase64: string (PNG image as Base64)
  ManualEntryCode: string (Base32 secret)
  SetupExpiresAtUtc: DateTime

Verify2faDto:
  BackupCodes: string[] (10 codes, shown once)
  Message: string

BackupCodesDto:
  BackupCodes: string[] (10 codes)
  GeneratedAtUtc: DateTime
  Message: string

SessionDto:
  SessionId: Guid
  DeviceType: string
  Browser: string
  OperatingSystem: string
  IpAddress: string (masked)
  Location: string?
  LastActivityAtUtc: DateTime
  CreatedAtUtc: DateTime
  IsCurrent: bool

LoginHistoryDto:
  Success: bool
  FailureReason: string?
  IpAddress: string (masked)
  Location: string?
  DeviceType: string
  Browser: string
  OperatingSystem: string
  TwoFactorUsed: bool
  AuthenticationMethod: string
  CreatedAtUtc: DateTime
```

### 12.3 Notification Preference DTOs

```
NotificationPreferenceDto:
  EventType: string
  EventTypeDisplayName: string
  Channel: string
  IsEnabled: bool
  IsLocked: bool (true for SecurityAlert+Email)

NotificationPreferencesDto:
  Preferences: List<NotificationPreferenceDto>
  EventTypes: string[] (ordered list for UI rendering)
  Channels: string[] (ordered: Email, SMS, Push)
```

### 12.4 Document Vault DTOs

```
DocumentVaultDto:
  Categories:
    - CategoryName: "Identity Proofs"
      Documents: List<DocumentDto>
    - CategoryName: "Financial Documents"
      Documents: List<DocumentDto>
    - CategoryName: "Loan Agreements"
      Documents: List<DocumentDto>
  TotalDocuments: int
  ExpiringDocumentsCount: int

DocumentDto:
  DocumentId: Guid
  DocumentType: string
  DocumentTypeDisplayName: string
  FileName: string
  ContentType: string
  FileSizeBytes: long
  VerificationStatus: string
  VerificationBadgeColor: string
  UploadedAtUtc: DateTime
  VerifiedAtUtc: DateTime?
  IsExpiring: bool
  ExpiryMessage: string?
  CanDelete: bool (false if linked to active application)
  LinkedApplicationNumber: string? (if linked)

DocumentUrlDto:
  Url: string (signed)
  ExpiresAtUtc: DateTime
  ContentType: string
  FileName: string
```

---

## 13. Infrastructure — Service Interfaces & Implementations

### 13.1 `ITotpService`

> **File:** `VelocityCredit.Application/Abstractions/Services/ITotpService.cs`

```
interface ITotpService:
  GenerateSecret() → byte[] (20 bytes)
  GenerateBase32Secret(byte[] secret) → string
  GenerateQrCodeUri(string email, string base32Secret) → string
  GenerateQrCodeImage(string uri) → byte[] (PNG)
  VerifyCode(string base32Secret, string code) → TotpVerificationResult
  GenerateBackupCodes(int count = 10) → string[]
  HashBackupCode(string code) → string
  VerifyBackupCode(string code, string hash) → bool
  EncryptSecret(string base32Secret) → string
  DecryptSecret(string encryptedSecret) → string
```

> **Implementation:** `TotpService` in `VelocityCredit.Infrastructure/Authentication/`

**Libraries Required:**

| Library | Purpose | NuGet Package | License |
|---------|---------|---------------|---------|
| **Otp.NET** | TOTP generation & verification (RFC 6238) | `Otp.NET` | MIT |
| **QRCoder** | QR code image generation | `QRCoder` | MIT |

**Implementation Details:**
- `VerifyCode()` uses `Otp.NET`'s `Totp` class with `HashMode.Sha1`, step 30 seconds, digits 6
- Verification window: ±1 step (allows 90-second window to account for clock skew)
- `VerifyCode()` returns `TotpVerificationResult { IsValid, TimeStep }` where `TimeStep` is the TOTP counter used (for replay prevention)
- `EncryptSecret()` / `DecryptSecret()` use ASP.NET Core `IDataProtector` with purpose string `"VelocityCredit.TotpSecret.v1"`
- Backup codes: 8 characters, alphanumeric (A-Z, 0-9), excluding ambiguous chars (0/O, 1/I/L)
- Backup code hashing: bcrypt with work factor 12

---

### 13.2 `IFileStorageService`

> **File:** `VelocityCredit.Application/Abstractions/Services/IFileStorageService.cs`

```
interface IFileStorageService:
  UploadAsync(string path, Stream content, string contentType, CancellationToken ct) → string (stored path)
  DeleteAsync(string path, CancellationToken ct) → bool
  GetSignedUrlAsync(string path, TimeSpan expiry, bool isDownload, CancellationToken ct) → string
  ExistsAsync(string path, CancellationToken ct) → bool
  GetFileSizeAsync(string path, CancellationToken ct) → long
```

> **Implementations:**
> - `LocalFileStorageService` — stores files on local disk (development)
> - `AzureBlobStorageService` — Azure Blob Storage (production)

**Local Storage Implementation:**
- Base path: configurable, default `wwwroot/uploads/`
- Signed URLs: generate HMAC-signed query string with expiry timestamp
- URL format: `/files/{path}?sig={hmac}&exp={timestamp}`
- Validation endpoint: middleware that verifies HMAC + expiry before serving file
- For development: signed URLs can be disabled (serve files directly)

**Azure Blob Storage Implementation:**
- Container: `velocity-credit-files`
- Signed URLs: Azure Blob SAS tokens (Read permission, HTTPS only)
- Folder structure: `{container}/{path}` where path is the relative path from upload

**Configuration:**

```json
{
  "FileStorage": {
    "Provider": "Local",           // "Local" or "AzureBlob"
    "LocalBasePath": "wwwroot/uploads",
    "AzureConnectionString": "",   // only for AzureBlob
    "AzureContainerName": "velocity-credit-files",
    "MaxFileSizeBytes": 5242880,   // 5 MB
    "SignedUrlSecret": "..."       // HMAC secret for local signed URLs
  }
}
```

---

### 13.3 `IImageProcessingService`

> **File:** `VelocityCredit.Application/Abstractions/Services/IImageProcessingService.cs`

```
interface IImageProcessingService:
  ValidateDimensionsAsync(Stream image) → ImageDimensions (Width, Height)
  ResizeToSquareAsync(Stream image, int size, string format) → Stream
  GenerateThumbnailAsync(Stream image, int size, string format) → Stream
  GetContentTypeFromMagicBytes(Stream file) → string?
```

> **Implementation:** `ImageProcessingService` using `SkiaSharp` or `ImageSharp`

**Library Recommendation:**

| Library | Pros | Cons | License |
|---------|------|------|---------|
| **SixLabors.ImageSharp** | Pure .NET, cross-platform, excellent API | Slightly slower than native | Apache 2.0 (non-commercial) / Commercial |
| **SkiaSharp** | Fast (native Skia), battle-tested | Native dependency, larger package | MIT |

> **Recommendation:** Use **SixLabors.ImageSharp** for simplicity and cross-platform support. For commercial deployment, verify license compliance (Apache 2.0 for non-commercial; commercial license available).

**Magic Bytes Detection:**

| Format | Magic Bytes | MIME Type |
|--------|-------------|-----------|
| JPEG | `FF D8 FF` | `image/jpeg` |
| PNG | `89 50 4E 47 0D 0A 1A 0A` | `image/png` |
| WebP | `52 49 46 46 ?? ?? ?? ?? 57 45 42 50` | `image/webp` |
| PDF | `25 50 44 46` (`%PDF`) | `application/pdf` |

---

### 13.4 `IGeoIpService`

> **File:** `VelocityCredit.Application/Abstractions/Services/IGeoIpService.cs`

```
interface IGeoIpService:
  ResolveLocationAsync(string ipAddress) → GeoLocation?
```

```
GeoLocation:
  City: string?
  Country: string
  CountryCode: string
  Region: string?
```

> **Implementation Options (choose one):**

| Service | Type | Cost | Accuracy | Notes |
|---------|------|------|----------|-------|
| **MaxMind GeoLite2** | Local DB file | Free (with registration) | Good | GeoLite2-City.mmdb, updated monthly |
| **ip-api.com** | REST API | Free (45 req/min) | Good | No registration needed, rate limited |
| **ipinfo.io** | REST API | Free (50K/month) | Very good | Token required |

> **Recommendation:** Use **MaxMind GeoLite2** local database for zero-latency lookups with no external API dependency. Fall back to a stub (`NullGeoIpService`) that returns null when the database file is not present (graceful degradation).

**Configuration:**

```json
{
  "GeoIp": {
    "Provider": "MaxMind",           // "MaxMind" or "None"
    "MaxMindDatabasePath": "data/GeoLite2-City.mmdb",
    "MaxMindLicenseKey": ""          // for auto-download
  }
}
```

---

### 13.5 `IUserAgentParser`

> **File:** `VelocityCredit.Application/Abstractions/Services/IUserAgentParser.cs`

```
interface IUserAgentParser:
  Parse(string userAgentString) → DeviceInfo
```

> **Implementation:** Wrapper around `UAParser` NuGet package.

---

## 14. Infrastructure — Repository Interfaces

### 14.1 New Repositories

#### `IUserProfileRepository`

> **File:** `VelocityCredit.Application/Abstractions/Repositories/Identity/IUserProfileRepository.cs`

```
interface IUserProfileRepository:
  GetAvatarByUserIdAsync(Guid userId, CancellationToken ct) → UserAvatar?
  UpsertAvatarAsync(UserAvatar avatar, CancellationToken ct)
  DeleteAvatarAsync(Guid userId, CancellationToken ct)
  GetTotpSecretByUserIdAsync(Guid userId, CancellationToken ct) → TotpSecret?
  UpsertTotpSecretAsync(TotpSecret secret, CancellationToken ct)
  DeleteTotpSecretAsync(Guid userId, CancellationToken ct)
```

#### `IUserSessionRepository`

> **File:** `VelocityCredit.Application/Abstractions/Repositories/Identity/IUserSessionRepository.cs`

```
interface IUserSessionRepository:
  GetByIdAsync(Guid sessionId, CancellationToken ct) → UserSession?
  GetActiveSessionsByUserIdAsync(Guid userId, CancellationToken ct) → IReadOnlyList<UserSession>
  GetActiveSessionCountAsync(Guid userId, CancellationToken ct) → int
  AddAsync(UserSession session, CancellationToken ct)
  UpdateAsync(UserSession session, CancellationToken ct)
  GetOldestActiveSessionAsync(Guid userId, CancellationToken ct) → UserSession?
  GetByRefreshTokenHashAsync(string refreshTokenHash, CancellationToken ct) → UserSession?
  DeleteExpiredSessionsAsync(int olderThanDays, CancellationToken ct) → int
```

#### `ILoginHistoryRepository`

> **File:** `VelocityCredit.Application/Abstractions/Repositories/Identity/ILoginHistoryRepository.cs`

```
interface ILoginHistoryRepository:
  AddAsync(LoginHistory entry, CancellationToken ct)
  GetByUserIdPagedAsync(Guid userId, int page, int pageSize, bool? successOnly, CancellationToken ct) → PagedResult<LoginHistory>
  GetLastSuccessfulLoginAsync(Guid userId, CancellationToken ct) → LoginHistory?
  DeleteOlderThanAsync(DateTime cutoff, CancellationToken ct) → int
```

#### `INotificationPreferenceRepository`

> **File:** `VelocityCredit.Application/Abstractions/Repositories/Notifications/INotificationPreferenceRepository.cs`

```
interface INotificationPreferenceRepository:
  GetByUserIdAsync(Guid userId, CancellationToken ct) → IReadOnlyList<NotificationPreference>
  GetByUserIdAndEventAsync(Guid userId, NotificationEventType eventType, NotificationChannel channel, CancellationToken ct) → NotificationPreference?
  AddRangeAsync(IEnumerable<NotificationPreference> preferences, CancellationToken ct)
  UpdateAsync(NotificationPreference preference, CancellationToken ct)
  DeleteByUserIdAsync(Guid userId, CancellationToken ct) → int
  IsChannelEnabledAsync(Guid userId, NotificationEventType eventType, NotificationChannel channel, CancellationToken ct) → bool
```

### 14.2 IUnitOfWork Update

> Add to existing `IUnitOfWork` interface:

```
IUserProfileRepository UserProfiles { get; }
IUserSessionRepository UserSessions { get; }
ILoginHistoryRepository LoginHistories { get; }
INotificationPreferenceRepository NotificationPreferences { get; }
```

---

## 15. Infrastructure — EF Core Configuration

### 15.1 UserAvatarConfiguration

```
Entity: UserAvatar
Table: "UserAvatars"
Schema: default

Properties:
  UserId:          Required, FK → Users(Id), OnDelete: Cascade, Unique index
  FileName:        Required, MaxLength(255)
  StoredFileName:  Required, MaxLength(100)
  ContentType:     Required, MaxLength(50)
  FileSizeBytes:   Required
  StoragePath:     Required, MaxLength(500)
  Width:           Required
  Height:          Required
  ThumbnailPath:   MaxLength(500), Nullable

Indexes:
  IX_UserAvatars_UserId (unique)

Relationships:
  HasOne(User).WithOne(Avatar).HasForeignKey<UserAvatar>(a => a.UserId).OnDelete(Cascade)
```

### 15.2 UserSessionConfiguration

```
Entity: UserSession
Table: "UserSessions"
Schema: default

Properties:
  UserId:            Required, FK → Users(Id), OnDelete: Cascade
  RefreshTokenHash:  Required, MaxLength(256)
  DeviceType:        MaxLength(50), Nullable
  Browser:           MaxLength(100), Nullable
  OperatingSystem:   MaxLength(100), Nullable
  IpAddress:         MaxLength(45), Nullable
  Location:          MaxLength(200), Nullable
  IsActive:          Required, Default(true)
  LastActivityAtUtc: Required
  ExpiresAtUtc:      Required
  RevokedAtUtc:      Nullable
  RevokedReason:     MaxLength(200), Nullable

Indexes:
  IX_UserSessions_UserId_IsActive (filtered: IsActive = true)
  IX_UserSessions_RefreshTokenHash (unique among active sessions)
  IX_UserSessions_ExpiresAtUtc (for cleanup job)

Query Filter:
  None — sessions are NOT soft-deleted. Revoked sessions remain for audit.
```

### 15.3 LoginHistoryConfiguration

```
Entity: LoginHistory
Table: "LoginHistory"
Schema: default

Properties:
  UserId:               Required, FK → Users(Id), OnDelete: Restrict
  Success:              Required
  FailureReason:        MaxLength(200), Nullable
  IpAddress:            MaxLength(45), Nullable
  UserAgent:            MaxLength(500), Nullable
  DeviceType:           MaxLength(50), Nullable
  Browser:              MaxLength(100), Nullable
  OperatingSystem:      MaxLength(100), Nullable
  Location:             MaxLength(200), Nullable
  TwoFactorUsed:        Required, Default(false)
  AuthenticationMethod: Required, MaxLength(50)
  SessionId:            Nullable, FK → UserSessions(Id), OnDelete: SetNull

Indexes:
  IX_LoginHistory_UserId_CreatedAtUtc (composite, for pagination)
  IX_LoginHistory_CreatedAtUtc (for cleanup job)

Query Filter:
  None — LoginHistory inherits from AuditLogEntity. No soft delete. No updates.
```

### 15.4 TotpSecretConfiguration

```
Entity: TotpSecret
Table: "TotpSecrets"
Schema: default

Properties:
  UserId:                      Required, FK → Users(Id), OnDelete: Cascade, Unique
  EncryptedSecret:             Required, MaxLength(512)
  IsActive:                    Required, Default(false)
  ActivatedAtUtc:              Nullable
  LastUsedAtUtc:               Nullable
  LastUsedCounter:             Nullable
  BackupCodesHash:             MaxLength(2000), Nullable
  BackupCodesRemainingCount:   Required, Default(0)
  BackupCodesGeneratedAtUtc:   Nullable

Indexes:
  IX_TotpSecrets_UserId (unique)
```

### 15.5 NotificationPreferenceConfiguration

```
Entity: NotificationPreference
Table: "NotificationPreferences"
Schema: default

Properties:
  UserId:    Required, FK → Users(Id), OnDelete: Cascade
  EventType: Required, stored as int
  Channel:   Required, stored as int
  IsEnabled: Required, Default(true)

Indexes:
  IX_NotificationPreferences_UserId_EventType_Channel (unique composite)

Relationships:
  HasOne(User).WithMany(NotificationPreferences).HasForeignKey(p => p.UserId).OnDelete(Cascade)
```

### 15.6 ApplicationUser Configuration Update

> **Modify existing** `ApplicationUserConfiguration` to add navigation properties:

```
HasOne(Avatar).WithOne(User).HasForeignKey<UserAvatar>(a => a.UserId)
HasMany(Sessions).WithOne(User).HasForeignKey(s => s.UserId)
HasMany(LoginHistory).WithOne(User).HasForeignKey(h => h.UserId)
HasOne(TotpSecret).WithOne(User).HasForeignKey<TotpSecret>(t => t.UserId)
HasMany(NotificationPreferences).WithOne(User).HasForeignKey(p => p.UserId)
```

### 15.7 Migrations

**Migration 1:** `AddProfileAndSecurityEntities`
- Add `UserAvatars` table
- Add `UserSessions` table
- Add `LoginHistory` table
- Add `TotpSecrets` table
- All indexes and foreign keys

**Migration 2:** `AddNotificationPreferences`
- Add `NotificationPreferences` table
- Unique composite index
- Foreign key to Users

**Order:** Migration 1 → Migration 2 (NotificationPreferences can be independent)

---

## 16. Infrastructure — Background Jobs

### 16.1 `ExpiredSessionCleanupJob`

> **Purpose:** Delete `UserSession` records that have been expired for more than 90 days.

**Schedule:** Daily at 03:00 UTC  
**Configuration:**

```json
{
  "BackgroundJobs": {
    "ExpiredSessionCleanup": {
      "Enabled": true,
      "RetentionDays": 90,
      "RunAtUtc": "03:00"
    }
  }
}
```

**Action:**
1. Query `UserSessions` where `ExpiresAtUtc < UtcNow - RetentionDays AND IsActive == false`
2. Delete in batches of 500 (avoid long-running transactions)
3. Log count of deleted sessions

---

### 16.2 `LoginHistoryCleanupJob`

> **Purpose:** Delete `LoginHistory` records older than 365 days.

**Schedule:** Weekly, Sundays at 04:00 UTC  
**Configuration:**

```json
{
  "BackgroundJobs": {
    "LoginHistoryCleanup": {
      "Enabled": true,
      "RetentionDays": 365,
      "RunAtUtc": "04:00",
      "DayOfWeek": "Sunday"
    }
  }
}
```

**Action:**
1. Query `LoginHistory` where `CreatedAtUtc < UtcNow - RetentionDays`
2. Delete in batches of 1000
3. Log count of deleted records

---

### 16.3 `DocumentExpiryNotificationJob`

> **Purpose:** Check for documents nearing expiry and send `DocumentExpiry` notifications.

**Schedule:** Daily at 10:00 UTC (15:30 IST)

**Expiry Rules:**
- Salary slips (`PaySlip`): > 3 months old → expiring
- Bank statements (`BankStatement`): > 6 months old → expiring
- IT Returns (`ITReturn`): > 12 months old → expiring

**Action:**
1. Query `Document` where age exceeds threshold AND no `DocumentExpiry` notification sent in last 7 days
2. For each expiring document → check user's `NotificationPreference` for `DocumentExpiry`
3. If channel enabled → queue `Notification`
4. Save notifications via `IUnitOfWork`

---

## 17. Infrastructure — DI Registration

> **File:** `VelocityCredit.Infrastructure/DependencyInjection.cs` (extend existing)

```
New service registrations:

Singleton:
  IUserAgentParser → UserAgentParser (stateless, thread-safe)
  IGeoIpService → MaxMindGeoIpService OR NullGeoIpService (based on config)

Scoped:
  ITotpService → TotpService
  IImageProcessingService → ImageProcessingService
  IFileStorageService → LocalFileStorageService OR AzureBlobStorageService (based on config)
  IUserProfileRepository → UserProfileRepository
  IUserSessionRepository → UserSessionRepository
  ILoginHistoryRepository → LoginHistoryRepository
  INotificationPreferenceRepository → NotificationPreferenceRepository

Hosted (Background Services):
  ExpiredSessionCleanupJob
  LoginHistoryCleanupJob
  DocumentExpiryNotificationJob
```

**Configuration Sections to Register:**

```
services.Configure<FileStorageOptions>(configuration.GetSection("FileStorage"));
services.Configure<GeoIpOptions>(configuration.GetSection("GeoIp"));
services.Configure<TotpOptions>(configuration.GetSection("Totp"));  // issuer name override
services.Configure<SessionCleanupOptions>(configuration.GetSection("BackgroundJobs:ExpiredSessionCleanup"));
services.Configure<LoginHistoryCleanupOptions>(configuration.GetSection("BackgroundJobs:LoginHistoryCleanup"));
```

---

## 18. Infrastructure — Integration with Existing Auth Flow

### 18.1 Refresh Token Migration (from `ApplicationUser.RefreshToken` to `UserSession`)

> **Background:** The current codebase stores the raw refresh token on `ApplicationUser.RefreshToken` (nullable `nvarchar(512)`) and validates by direct DB lookup (`Users.GetByRefreshTokenAsync`). Phase 6 migrates to the `UserSession`-based approach where only a SHA-256 hash of the refresh token is stored.

**Migration Steps (schema + code):**

1. **Schema migration:** Add `UserSessions` table (see Section 15.2) — this is part of `AddProfileAndSecurityEntities` migration
2. **Code: Login flow** — On successful login, create a `UserSession` row with `RefreshTokenHash = SHA256(refreshToken)` in addition to setting `ApplicationUser.RefreshToken` (dual-write for backward compatibility during rollout)
3. **Code: Refresh flow** — Update `RefreshTokenHandler` to first look up `UserSession` by hash; fall back to legacy `ApplicationUser.RefreshToken` lookup if no session found (graceful migration of existing tokens)
4. **Code: Logout flow** — Revoke `UserSession` row AND clear `ApplicationUser.RefreshToken`
5. **Data backfill** — For existing users with active refresh tokens, create `UserSession` rows on their next token refresh (lazy migration — no bulk backfill needed)
6. **Deprecate legacy field** — After all active refresh tokens have rotated through the new flow (configurable monitoring period, e.g., 30 days), remove the fallback lookup and mark `ApplicationUser.RefreshToken` as deprecated
7. **Final cleanup migration** — In a subsequent release, drop the `RefreshToken` and `RefreshTokenExpiryTime` columns from `ApplicationUser`

> **Key constraint:** During the migration window, both mechanisms must work. The `UserSession` lookup is authoritative; the `ApplicationUser.RefreshToken` lookup is the fallback.

### 18.2 Login Flow Modifications

The existing `AuthenticationService.LoginAsync()` must be extended to:

1. **On failed login attempt** (wrong password, locked account, etc.):
   - Create `LoginHistory` entry immediately: `LoginHistory.Create(userId, false, ip, userAgent, "Password", failureReason, false, null)`

2. **On successful password verification for users WITHOUT 2FA:**
   - Create `UserSession` entry: `UserSession.Create(userId, SHA256(refreshToken), ip, userAgent, expiresAt)`
   - Check active session count ≤ 10; if exceeded, revoke oldest
   - Create `LoginHistory` entry: `LoginHistory.Create(userId, true, ip, userAgent, "Password", null, false, sessionId)`
   - Return full JWT + refresh token

3. **On successful password verification for users WITH 2FA enabled:**
   - Do **NOT** create `LoginHistory` or `UserSession` yet (password correct ≠ fully authenticated)
   - Return partial JWT (short-lived, 5 min, with `"2fa_pending": "true"` claim and `"pending_user_id"` claim)
   - `LoginHistory` and `UserSession` are created only after successful 2FA verification (see Section 18.5)

4. **Detect suspicious login** (new device/location) — evaluated only after full authentication:
   - Compare `IpAddress` and `DeviceType+Browser+OS` against recent `LoginHistory`
   - If no match in last 30 days → raise `SuspiciousLoginEvent`

### 18.3 Token Refresh Flow Modifications

The existing `RefreshTokenHandler` must be extended to:

1. **Find `UserSession` by refresh token hash** (primary lookup); fall back to legacy `ApplicationUser.RefreshToken` during migration window
2. **If session not found or inactive** → reject refresh
3. **Update `UserSession.UpdateActivity()`** — updates `LastActivityAtUtc`
4. **Rotate refresh token** → update `UserSession.RefreshTokenHash` with new hash

### 18.4 Logout Flow Modifications

The existing `AuthenticationService.LogoutAsync()` must be extended to:

1. **Revoke the current `UserSession`** with reason `"UserRevoked"`

### 18.5 2FA Login Flow (New)

When `ApplicationUser.TwoFactorEnabled == true`:

1. Standard login (email + password) succeeds → return **partial** JWT:
   - Short-lived (5 minutes)
   - Contains claims `"2fa_pending": "true"` and `"pending_user_id": "{userId}"`
   - Does NOT contain role/permission claims
   - **No `LoginHistory` or `UserSession` created at this stage** (user is not yet fully authenticated)
2. Frontend detects `2fa_pending` claim → redirects to `/login/verify-2fa`
3. User enters 6-digit TOTP code
4. POST `/api/v1/authentication/verify-2fa` with code + partial JWT
5. Server verifies TOTP → on success:
   - Create `UserSession` entry (as in normal login)
   - Write a **new** `LoginHistory` entry with `TwoFactorUsed = true` and `Success = true` (append-only — no updates to any existing record)
   - Issue **full** JWT with all claims + `SessionId` claim (see Section 18.6)
6. On TOTP failure → write `LoginHistory` entry with `Success = false`, `FailureReason = "Invalid2faCode"` or `"Expired2faCode"`

> **Important:** `LoginHistory` is append-only (`AuditLogEntity`). Login events are only written, never updated. For 2FA users, a single successful `LoginHistory` entry is created after full authentication (not before), preserving audit integrity.

### 18.6 Session Identification in JWT

> **Problem:** The `GetActiveSessionsQuery` needs to identify which session belongs to the current request (for the "THIS DEVICE" badge). However, the sessions endpoint is authenticated via bearer access token, which does not include the refresh token.

**Solution:** Include a `session_id` claim in the JWT access token at issuance time:

1. When creating a `UserSession` on login (or after 2FA verification), include the `UserSession.Id` as a JWT claim: `"sid": "{sessionId}"`
2. `GetActiveSessionsQuery` reads `ICurrentUser.SessionId` (extracted from the `"sid"` claim) to flag `IsCurrent = true` on the matching session
3. `RevokeSessionCommand` can compare `SessionId` from the command with `ICurrentUser.SessionId` to detect "revoking current session" without needing the refresh token

> This avoids requiring the refresh token in API requests and provides a stable, reliable linkage between access token and session.

---

> **Continue to** [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) for API endpoint specifications, DTOs, and frontend screen designs.
