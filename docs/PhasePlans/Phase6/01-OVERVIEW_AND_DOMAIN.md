# Phase 6 — Profile & Settings: Part 1 — Overview & Domain Model

> **Audience:** Developers implementing Phase 6  
> **Prerequisites:** Phase 1 (Foundation) ✅, Phase 2 (Core Lending) ✅, Phase 3 (Payments & Analytics) ✅, Phase 4 (AI Features) ✅, Phase 5 (Admin Panel) ✅  
> **Companion documents:**  
> [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) · [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) · [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md)

---

## Document Index

| # | File | Covers |
|---|------|--------|
| 1 | **01-OVERVIEW_AND_DOMAIN.md** (this file) | Executive summary, new entities, enums, value objects, domain rules, state machines |
| 2 | [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) | CQRS handlers, validators, services (storage, TOTP, notification), EF Core config, background jobs |
| 3 | [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) | API endpoints, DTOs, 4 frontend screens with wireframes, UX flows |
| 4 | [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) | Security, testing, performance, observability, implementation order, corner cases, recommendations |

---

## 1. Executive Summary

### 1.1 What Phase 6 Delivers

Phase 6 adds the **self-service profile and settings** layer — the features every authenticated user needs to manage their identity, security, preferences, and documents. It comprises 4 frontend screens and their corresponding backend.

| # | Capability | Screens | Key Outcome |
|---|-----------|---------|-------------|
| 1 | **User Profile Management** | `/profile` | Users can view/edit personal information, upload avatar, see KYC badge & credit score |
| 2 | **Security Settings** | `/settings/security` | Change password, enable TOTP 2FA, view/revoke sessions, login history |
| 3 | **Notification Preferences** | `/settings/notifications` | Toggle Email/SMS/Push per event type with channel-level controls |
| 4 | **Document Vault** | `/profile/documents` | Categorised grid of all personal documents; preview, download, re-upload, expiry alerts |

**Total new/modified artefacts:**

| Layer | New | Modified |
|-------|-----|----------|
| Domain Entities | 5 | 2 |
| Enums | 4 | 1 |
| Commands | 14 | 0 |
| Queries | 9 | 0 |
| API Endpoints | 25 | 0 |
| Frontend Screens | 4 | 1 (Dashboard — links) |
| Background Jobs | 3 | 0 |
| EF Configurations | 5 | 2 |
| Migrations | 2 | 0 |

### 1.2 What Phase 6 Does NOT Include

- ❌ Admin-facing user management (delivered in Phase 5)
- ❌ KYC verification workflow (admin-side; delivered in Phase 2/5)
- ❌ AI chatbot or financial insights (Phase 4)
- ❌ Payment processing (Phase 3)
- ❌ Push notification infrastructure (deferred; only preferences are stored)
- ❌ Biometric authentication (out of scope)
- ❌ SSO / social login (potential future enhancement)

### 1.3 Phase 6 Dependencies on Earlier Phases

| Dependency | Phase | What We Reuse |
|-----------|-------|---------------|
| `ApplicationUser` entity with JWT auth | Phase 1 | User identity, `TwoFactorEnabled` flag, `RefreshToken`, lockout fields |
| `Borrower` entity (1:1 with User) | Phase 2 | Profile data (name, PAN, Aadhaar, employment, KYC status) |
| `Document` entity + storage | Phase 2 | Document upload/download, verification status |
| `Notification` entity + `INotificationSender` | Phase 3 | Notification delivery pipeline, channel types |
| `CreditAssessment` (AI score) | Phase 4 | Display VelocityScore on profile |
| `AdminAuditLog` | Phase 5 | Audit logging pattern for security-sensitive operations |
| `ICurrentUser` service | Phase 1 | Claims extraction for current authenticated user |
| `IPasswordValidator` + `IPasswordHasher` | Phase 1 | Password change validation and hashing |
| `IJwtTokenService` | Phase 1 | Token invalidation on security events |

### 1.4 Existing Patterns to Follow

| Pattern | Existing Example | Phase 6 Usage |
|---------|-----------------|---------------|
| Factory method on entity | `ApplicationStatusHistory.Create(...)` | `LoginHistory.Create(...)`, `UserSession.Create(...)` |
| State machine with validated transitions | `LoanApplication.TransitionStatus(...)` | `UserSession.Revoke(...)` |
| AuditLogEntity base class | `ApplicationStatusHistory`, `PaymentStatusHistory` | `LoginHistory` (append-only) |
| Soft delete exemption | `PaymentStatusHistory` (no soft delete) | `LoginHistory`, `UserSession` (no soft delete) |
| Value object pattern | `Money`, `PaymentOrchestrationContext` | `DeviceInfo` |
| IUnitOfWork with specific repositories | `IPaymentRepository`, `IBorrowerRepository` | `IUserProfileRepository`, `IUserSessionRepository` |
| `AsNoTracking()` for reads | All query handlers | Profile reads, session lists |
| `MoneyConstants.Round()` | Payment calculations | Not applicable (no monetary data in Phase 6) |
| `RowVersion` concurrency | All entities via `BaseEntity` | Optimistic locking on profile updates |

---

## 2. Domain Model — New Entities

### 2.1 UserAvatar

> **Purpose:** Stores metadata about the user's profile picture. Actual file bytes are stored in file storage (Azure Blob / local FS); this entity only holds the reference.  
> **File:** `VelocityCredit.Domain/Entities/Identity/UserAvatar.cs`  
> **Base class:** `BaseEntity`

| Property | Type | Constraints | Notes |
|----------|------|------------|-------|
| `UserId` | `Guid` | Required, FK → `ApplicationUser`, Unique | One avatar per user (1:1) |
| `FileName` | `string` | Required, MaxLength 255 | Original uploaded file name (display only) |
| `StoredFileName` | `string` | Required, MaxLength 100 | UUID-based file name (e.g., `a1b2c3d4.jpg`) |
| `ContentType` | `string` | Required, MaxLength 50 | MIME type: `image/jpeg`, `image/png`, `image/webp` |
| `FileSizeBytes` | `long` | Required, > 0, ≤ 2 MB | Maximum 2 MB for avatars |
| `StoragePath` | `string` | Required, MaxLength 500 | Relative path: `avatars/{userId}/{storedFileName}` |
| `Width` | `int` | Required, > 0 | Image width in pixels (after resize) |
| `Height` | `int` | Required, > 0 | Image height in pixels (after resize) |
| `ThumbnailPath` | `string?` | MaxLength 500 | Path to 64×64 thumbnail variant |

**Navigation Properties:**
- `User` → `ApplicationUser` (required)

**Domain Methods:**

```
UserAvatar.Create(userId, fileName, storedFileName, contentType, fileSizeBytes, storagePath, width, height):
  Preconditions:
    - fileSizeBytes > 0 AND ≤ 2_097_152 (2 MB)
    - contentType IN ("image/jpeg", "image/png", "image/webp")
    - width > 0 AND height > 0
    - fileName is not null/empty
  Returns: new UserAvatar with all properties set, CreatedAtUtc = DateTime.UtcNow
```

**Corner Cases:**
- If user already has an avatar, the old file is deleted from storage and the entity is replaced (upsert pattern)
- Transparent PNG images must be preserved (no forced JPEG conversion)
- Animated GIF/WebP: reject — only static images accepted
- SVG: reject — XSS risk from embedded scripts

---

### 2.2 UserSession

> **Purpose:** Tracks active JWT refresh token sessions. Each login creates a session; sessions can be listed and individually revoked from Security Settings.  
> **File:** `VelocityCredit.Domain/Entities/Identity/UserSession.cs`  
> **Base class:** `BaseEntity` (no soft delete — sessions are never truly deleted but revoked)

| Property | Type | Constraints | Notes |
|----------|------|------------|-------|
| `UserId` | `Guid` | Required, FK → `ApplicationUser`, Indexed | User who owns this session |
| `RefreshTokenHash` | `string` | Required, MaxLength 256 | SHA-256 hash of the refresh token (never store raw token) |
| `DeviceType` | `string?` | MaxLength 50 | Parsed from User-Agent: `Desktop`, `Mobile`, `Tablet`, `Unknown` |
| `Browser` | `string?` | MaxLength 100 | Parsed from User-Agent: e.g., `Chrome 125`, `Firefox 128` |
| `OperatingSystem` | `string?` | MaxLength 100 | Parsed from User-Agent: e.g., `Windows 11`, `macOS 15`, `Android 16` |
| `IpAddress` | `string?` | MaxLength 45 | IPv4 or IPv6 (masked for display: `192.168.x.x`) |
| `Location` | `string?` | MaxLength 200 | Geo-IP resolved city/country (e.g., `Bangalore, India`) — best effort, nullable |
| `IsActive` | `bool` | Required, Default: `true` | `false` when session is revoked |
| `LastActivityAtUtc` | `DateTime` | Required | Updated on each token refresh |
| `ExpiresAtUtc` | `DateTime` | Required | When the refresh token expires |
| `RevokedAtUtc` | `DateTime?` | Nullable | Set when user or admin revokes this session |
| `RevokedReason` | `string?` | MaxLength 200 | `"UserRevoked"`, `"PasswordChanged"`, `"AdminRevoked"`, `"Expired"` |
| `IsCurrent` | `bool` | Computed (not stored) | `true` if this session matches the requester's current token |

**Navigation Properties:**
- `User` → `ApplicationUser` (required)

**Domain Methods:**

```
UserSession.Create(userId, refreshTokenHash, ipAddress, userAgent, expiresAtUtc):
  Preconditions:
    - userId is not Guid.Empty
    - refreshTokenHash is not null/empty
    - expiresAtUtc > DateTime.UtcNow
  Action:
    - Parse userAgent → DeviceType, Browser, OperatingSystem
    - Set IsActive = true
    - Set LastActivityAtUtc = DateTime.UtcNow
  Returns: new UserSession

UserSession.Revoke(reason):
  Preconditions:
    - IsActive == true
  Action:
    - IsActive = false
    - RevokedAtUtc = DateTime.UtcNow
    - RevokedReason = reason
  Post-condition:
    - Session cannot be used for token refresh

UserSession.UpdateActivity():
  Preconditions:
    - IsActive == true
  Action:
    - LastActivityAtUtc = DateTime.UtcNow

UserSession.IsExpired():
  Returns: ExpiresAtUtc <= DateTime.UtcNow
```

**State Machine:**

```
  Active ──→ Revoked (by user, password change, admin, or expiry)
  
  Active:
    - Can refresh token
    - Can be listed in "Active Sessions"
    - UpdateActivity() on each token refresh
  
  Revoked:
    - Cannot refresh token
    - Still visible in session list (greyed out)
    - Immutable after revocation
```

**Corner Cases:**
- When user changes password → all sessions EXCEPT current are revoked (reason: `"PasswordChanged"`)
- When user enables 2FA → all sessions revoked, user must re-authenticate (reason: `"TwoFactorEnabled"`)
- When admin disables user account → all sessions revoked (reason: `"AdminRevoked"`)
- Expired sessions are NOT automatically deleted — they naturally become inactive; a background job cleans up sessions older than 90 days
- Geo-IP resolution is best-effort — if service unavailable, `Location` remains null
- Maximum 10 active sessions per user; creating an 11th revokes the oldest

---

### 2.3 LoginHistory

> **Purpose:** Immutable audit log of all login attempts (successful and failed). Used for the "Login History" section in Security Settings.  
> **File:** `VelocityCredit.Domain/Entities/Identity/LoginHistory.cs`  
> **Base class:** `AuditLogEntity` (append-only, NO soft delete, NO updates)

| Property | Type | Constraints | Notes |
|----------|------|------------|-------|
| `UserId` | `Guid` | Required, FK → `ApplicationUser`, Indexed | Target user account |
| `Success` | `bool` | Required | `true` = login succeeded, `false` = failed attempt |
| `FailureReason` | `string?` | MaxLength 200 | Null on success; on failure: `"InvalidPassword"`, `"AccountLocked"`, `"EmailNotConfirmed"`, `"Invalid2faCode"`, `"Expired2faCode"`, `"AccountDisabled"` |
| `IpAddress` | `string?` | MaxLength 45 | IPv4 or IPv6 |
| `UserAgent` | `string?` | MaxLength 500 | Raw User-Agent header |
| `DeviceType` | `string?` | MaxLength 50 | Parsed: `Desktop`, `Mobile`, `Tablet`, `Unknown` |
| `Browser` | `string?` | MaxLength 100 | Parsed browser name + version |
| `OperatingSystem` | `string?` | MaxLength 100 | Parsed OS name + version |
| `Location` | `string?` | MaxLength 200 | Geo-IP city/country (best effort) |
| `TwoFactorUsed` | `bool` | Required, Default: `false` | `true` if 2FA was required and verified |
| `AuthenticationMethod` | `string` | Required, MaxLength 50 | `"Password"`, `"RefreshToken"`, `"TwoFactor"` |
| `SessionId` | `Guid?` | Nullable, FK → `UserSession` | Links to the session created on successful login |

**Factory Method:**

```
LoginHistory.Create(userId, success, ipAddress, userAgent, authMethod, failureReason?, twoFactorUsed, sessionId?):
  Preconditions:
    - If success == false, failureReason must not be null
    - If success == true, failureReason must be null
  Action:
    - Parse userAgent → DeviceType, Browser, OperatingSystem
    - CreatedAtUtc = DateTime.UtcNow
  Returns: new LoginHistory (immutable after creation)
```

**Retention Policy:**
- Login history records retained for **365 days**
- Background job (`LoginHistoryCleanupJob`) deletes records older than retention period
- No manual deletion allowed
- No updates allowed (append-only)

**Corner Cases:**
- Bot/scraper login attempts: still logged (IP + User-Agent visible to admin)
- Failed attempts from locked-out accounts: logged with `FailureReason = "AccountLocked"`
- Refresh token rotation: NOT logged as a new login (only `UserSession.UpdateActivity()`)
- Multiple rapid failures from same IP: logged individually (rate limiting happens at API layer)

---

### 2.4 TotpSecret

> **Purpose:** Stores the encrypted TOTP secret used for Time-based One-Time Password (2FA) verification. Separated from `ApplicationUser` for security isolation.  
> **File:** `VelocityCredit.Domain/Entities/Identity/TotpSecret.cs`  
> **Base class:** `BaseEntity`

| Property | Type | Constraints | Notes |
|----------|------|------------|-------|
| `UserId` | `Guid` | Required, FK → `ApplicationUser`, Unique | One TOTP secret per user (1:1) |
| `EncryptedSecret` | `string` | Required, MaxLength 512 | AES-256 encrypted Base32 TOTP secret (encrypted via `IDataProtector`) |
| `IsActive` | `bool` | Required, Default: `false` | `true` after successful verification; `false` during setup or after disable |
| `ActivatedAtUtc` | `DateTime?` | Nullable | When user completed 2FA setup |
| `LastUsedAtUtc` | `DateTime?` | Nullable | When the TOTP was last used to login (replay prevention) |
| `LastUsedCounter` | `long?` | Nullable | TOTP counter of last-used token (RFC 6238 replay prevention) |
| `BackupCodesHash` | `string?` | MaxLength 2000 | JSON array of bcrypt-hashed single-use backup codes |
| `BackupCodesRemainingCount` | `int` | Default: 0 | Count of unused backup codes (0–10) |
| `BackupCodesGeneratedAtUtc` | `DateTime?` | Nullable | When backup codes were last generated |

**Navigation Properties:**
- `User` → `ApplicationUser` (required)

**Domain Methods:**

```
TotpSecret.Create(userId, encryptedSecret):
  Preconditions:
    - userId is not Guid.Empty
    - encryptedSecret is not null/empty
  Action:
    - IsActive = false (pending verification)
    - BackupCodesRemainingCount = 0
  Returns: new TotpSecret

TotpSecret.Activate(backupCodesHash, backupCodesCount):
  Preconditions:
    - IsActive == false
    - backupCodesCount == 10
  Action:
    - IsActive = true
    - ActivatedAtUtc = DateTime.UtcNow
    - BackupCodesHash = backupCodesHash
    - BackupCodesRemainingCount = backupCodesCount
    - BackupCodesGeneratedAtUtc = DateTime.UtcNow

TotpSecret.RecordUsage(counter):
  Preconditions:
    - IsActive == true
    - counter > LastUsedCounter (prevents replay)
  Action:
    - LastUsedAtUtc = DateTime.UtcNow
    - LastUsedCounter = counter

TotpSecret.UseBackupCode():
  Preconditions:
    - IsActive == true
    - BackupCodesRemainingCount > 0
  Action:
    - BackupCodesRemainingCount -= 1
  Post-condition:
    - If BackupCodesRemainingCount <= 2 → trigger "Low backup codes" warning

TotpSecret.Deactivate():
  Preconditions:
    - IsActive == true
  Action:
    - IsActive = false
    - EncryptedSecret is cleared/overwritten
    - BackupCodesHash = null
    - BackupCodesRemainingCount = 0
  Post-condition:
    - User must re-enrol to re-enable 2FA
```

**Security Requirements:**
- `EncryptedSecret` MUST be encrypted at rest using ASP.NET Core Data Protection API (`IDataProtector` with purpose string `"TotpSecret"`)
- Raw TOTP secret is NEVER logged, stored in plain text, or returned in API responses after initial setup
- Backup codes are displayed ONLY once during setup — hashed with bcrypt before storage
- When 2FA is disabled, the encrypted secret is overwritten with zeros before entity deletion (defence in depth)

---

### 2.5 NotificationPreference

> **Purpose:** Stores per-user, per-event-type, per-channel notification preferences. The toggle matrix from the roadmap.  
> **File:** `VelocityCredit.Domain/Entities/Notifications/NotificationPreference.cs`  
> **Base class:** `BaseEntity`

| Property | Type | Constraints | Notes |
|----------|------|------------|-------|
| `UserId` | `Guid` | Required, FK → `ApplicationUser`, Indexed | Preference owner |
| `EventType` | `NotificationEventType` | Required, Enum | Which event this preference controls |
| `Channel` | `NotificationChannel` | Required, Enum | `Email`, `SMS`, `Push` |
| `IsEnabled` | `bool` | Required, Default: `true` | Whether the user wants this notification |

**Composite Unique Constraint:** `(UserId, EventType, Channel)` — one preference per combination.

**Domain Methods:**

```
NotificationPreference.Create(userId, eventType, channel, isEnabled):
  Preconditions:
    - eventType is a valid NotificationEventType
    - channel is a valid NotificationChannel
  Returns: new NotificationPreference

NotificationPreference.Toggle():
  Action:
    - IsEnabled = !IsEnabled
```

**Default Preferences (created on first access):**

| Event Type | Email | SMS | Push |
|-----------|-------|-----|------|
| `EmiDueReminder` | ✅ On | ✅ On | ✅ On |
| `PaymentConfirmation` | ✅ On | ❌ Off | ✅ On |
| `LoanStatusChange` | ✅ On | ✅ On | ✅ On |
| `AiInsights` | ✅ On | ❌ Off | ✅ On |
| `SecurityAlert` | ✅ On | ✅ On | ✅ On |
| `DocumentExpiry` | ✅ On | ❌ Off | ✅ On |
| `KycStatusUpdate` | ✅ On | ✅ On | ✅ On |
| `LoanApproval` | ✅ On | ✅ On | ✅ On |
| `ApplicationUpdate` | ✅ On | ❌ Off | ✅ On |
| `SystemAnnouncement` | ✅ On | ❌ Off | ✅ On |

**Lazy Initialisation Strategy:**
- Preferences are NOT pre-seeded for every user at registration
- When user first opens Notification Preferences screen → if no rows exist for that user, create defaults in bulk (single transaction)
- Subsequent visits read existing preferences
- This avoids wasting DB rows for users who never visit settings

**Corner Cases:**
- `SecurityAlert` channel preferences: Email CANNOT be disabled (always sent). SMS and Push can be toggled.
- When a new `NotificationEventType` is added in a future release, it automatically uses the default (enabled) for all channels until user explicitly changes it
- Push channel: preferences are stored even before push notification infrastructure exists (Phase 6 stores preference; delivery is deferred)

---

## 3. Domain Model — Modifications to Existing Entities

### 3.1 ApplicationUser (Modify)

> **File:** `VelocityCredit.Domain/Entities/Identity/ApplicationUser.cs`

**New Navigation Properties:**

| Property | Type | Notes |
|----------|------|-------|
| `Avatar` | `UserAvatar?` | 1:1 optional relationship |
| `Sessions` | `ICollection<UserSession>` | All sessions (active + revoked) |
| `LoginHistory` | `ICollection<LoginHistory>` | Audit trail of logins |
| `TotpSecret` | `TotpSecret?` | 1:1 optional TOTP 2FA config |
| `NotificationPreferences` | `ICollection<NotificationPreference>` | User's notification toggles |

**New Computed Property:**

```
ApplicationUser.Has2FaEnabled:
  Returns: TotpSecret != null AND TotpSecret.IsActive == true
```

> **Note:** The existing `TwoFactorEnabled` bool property on `ApplicationUser` is kept in sync with `TotpSecret.IsActive` for backward compatibility and fast JWT claim checks.

### 3.2 Borrower (No Structural Changes — Usage Enhancement)

No schema changes to `Borrower`. Phase 6 exposes an **edit profile** UI that writes to the existing `Borrower` entity via new commands. Fields editable in Phase 6:

| Field | Editable? | Notes |
|-------|-----------|-------|
| `FirstName` | ✅ | Only before KYC is Verified |
| `LastName` | ✅ | Only before KYC is Verified |
| `PhoneNumber` | ✅ | Always (requires OTP verification — deferred to future) |
| `Email` | ❌ | Changed via separate email change flow |
| `AddressLine1/2`, `City`, `State`, `PinCode` | ✅ | Always editable |
| `EmployerName` | ✅ | Only if `EmploymentType == Salaried` |
| `MonthlyIncome` | ✅ | Update triggers credit reassessment flag |
| `ExistingEmiAmount` | ✅ | Update triggers credit reassessment flag |
| `PanNumber` | ❌ | Immutable after KYC submission |
| `AadhaarNumberHash` | ❌ | Immutable after KYC submission |
| `DateOfBirth` | ❌ | Immutable after KYC submission |
| `Gender` | ❌ | Immutable after KYC submission |
| `EmploymentType` | ❌ | Immutable after KYC verification |

**Business Rule:** When `MonthlyIncome` or `ExistingEmiAmount` changes and the user has an active loan, a `CreditReassessmentRequired` domain event is raised (handled asynchronously to recompute AI credit score).

---

## 4. Domain Model — New Enums

### 4.1 NotificationEventType

> **File:** `VelocityCredit.Domain/Enums/NotificationEventType.cs`

| Value | Int | Description |
|-------|-----|-------------|
| `EmiDueReminder` | 0 | EMI due date approaching (3 days, 1 day, due day) |
| `PaymentConfirmation` | 1 | EMI payment captured successfully |
| `LoanStatusChange` | 2 | Loan status transition (e.g., Active → Closed) |
| `AiInsights` | 3 | AI-generated financial insight or recommendation |
| `SecurityAlert` | 4 | Login from new device, password changed, 2FA modified |
| `DocumentExpiry` | 5 | Uploaded document nearing expiry (e.g., salary slip > 3 months) |
| `KycStatusUpdate` | 6 | KYC verification status changed |
| `LoanApproval` | 7 | Loan application approved/rejected |
| `ApplicationUpdate` | 8 | Loan application status change |
| `SystemAnnouncement` | 9 | Platform-wide announcements (maintenance, new features) |

### 4.2 LoginFailureReason

> **File:** `VelocityCredit.Domain/Enums/LoginFailureReason.cs`

| Value | Int | Description |
|-------|-----|-------------|
| `InvalidPassword` | 0 | Incorrect password |
| `AccountLocked` | 1 | Account locked due to too many failed attempts |
| `EmailNotConfirmed` | 2 | Email address not verified yet |
| `Invalid2faCode` | 3 | Incorrect TOTP code or backup code |
| `AccountDisabled` | 4 | Account disabled by admin |
| `Expired2faCode` | 5 | TOTP code expired (outside ±1 step window) |

### 4.3 SessionRevokedReason

> **File:** `VelocityCredit.Domain/Enums/SessionRevokedReason.cs`

| Value | Int | Description |
|-------|-----|-------------|
| `UserRevoked` | 0 | User manually revoked from Security Settings |
| `PasswordChanged` | 1 | All other sessions revoked after password change |
| `TwoFactorEnabled` | 2 | All sessions revoked when 2FA is enabled |
| `TwoFactorDisabled` | 3 | All sessions revoked when 2FA is disabled |
| `AdminRevoked` | 4 | Admin revoked user's session |
| `Expired` | 5 | Session expired naturally |
| `LogoutAll` | 6 | User chose "Logout from all devices" |

### 4.4 AuthenticationMethod

> **File:** `VelocityCredit.Domain/Enums/AuthenticationMethod.cs`

| Value | Int | Description |
|-------|-----|-------------|
| `Password` | 0 | Standard email + password login |
| `RefreshToken` | 1 | Token refresh (silent re-auth) |
| `TwoFactor` | 2 | 2FA TOTP verification step |
| `BackupCode` | 3 | 2FA backup code used |

### 4.5 Modify Existing NotificationChannel Enum

> **File:** `VelocityCredit.Domain/Enums/NotificationChannel.cs`

**Current values:** `Email = 0`, `SMS = 1`  
**Add:** `Push = 2`

> **Note:** Push notification delivery is NOT implemented in Phase 6 — only the preference toggle is stored. Actual push delivery infrastructure (FCM/APNs) is deferred to a future phase.

---

## 5. Domain Model — Value Objects

### 5.1 DeviceInfo

> **Purpose:** Parsed representation of User-Agent string for display in session list and login history. Immutable value object.  
> **File:** `VelocityCredit.Domain/ValueObjects/DeviceInfo.cs`

| Property | Type | Notes |
|----------|------|-------|
| `DeviceType` | `string` | `"Desktop"`, `"Mobile"`, `"Tablet"`, `"Unknown"` |
| `Browser` | `string` | e.g., `"Chrome 125"`, `"Safari 18"`, `"Firefox 128"` |
| `OperatingSystem` | `string` | e.g., `"Windows 11"`, `"macOS 15"`, `"Android 16"`, `"iOS 19"` |
| `RawUserAgent` | `string` | Original User-Agent header (for debugging) |

**Parsing Logic:**

```
DeviceInfo.Parse(userAgentString):
  - Use UAParser library (or lightweight custom regex) to extract:
    - Browser family + major version
    - OS family + major version
    - Device type (mobile/tablet/desktop)
  - If parsing fails for any component → use "Unknown"
  - If userAgentString is null/empty → all fields = "Unknown"
  Returns: DeviceInfo record
```

**Recommendation:** Use the `UAParser` NuGet package (MIT licensed, regex-based, no native dependencies) for reliable User-Agent parsing. Avoid writing custom regex — User-Agent strings are notoriously varied and new browsers appear frequently.

---

## 6. Domain Rules & Business Logic

### 6.1 Profile Edit Rules

| Rule | Enforcement | Error |
|------|-------------|-------|
| First/Last name editable only if `KycStatus != Verified` | `UpdateBorrowerProfileCommand` validator | `"Name cannot be changed after KYC verification"` |
| PAN, Aadhaar, DOB, Gender immutable after KYC submission | `UpdateBorrowerProfileCommand` validator | `"Field is locked after KYC submission"` |
| EmploymentType immutable after KYC verification | `UpdateBorrowerProfileCommand` validator | `"Employment type cannot be changed after KYC verification"` |
| Phone number format: `+91XXXXXXXXXX` (10 digits after code) | FluentValidation regex | `"Invalid Indian mobile number"` |
| Address fields: PinCode must be 6 digits | FluentValidation regex `^\d{6}$` | `"Invalid PIN code"` |
| State must be a valid Indian state/UT | FluentValidation `.Must()` with enum or allowlist | `"Invalid state"` |
| Avatar file size ≤ 2 MB | API + domain validation | `"Avatar file size exceeds 2 MB limit"` |
| Avatar content type: JPEG, PNG, WebP only | API + domain validation | `"Unsupported image format"` |
| Avatar dimensions: min 100×100, max 2048×2048 | Server-side image read after upload | `"Image dimensions out of range"` |

### 6.2 Password Change Rules

| Rule | Enforcement | Error |
|------|-------------|-------|
| Old password must match current hash | `ChangePasswordCommandHandler` | `"Current password is incorrect"` |
| New password must pass `IPasswordValidator` rules | FluentValidation + `IPasswordValidator` | Detailed validation errors (strength, length, etc.) |
| New password must differ from old password | Handler comparison | `"New password must be different from current password"` |
| New password must not be same as last 3 passwords | Future enhancement (not Phase 6) | Deferred |
| On success: revoke all sessions except current | Handler post-action | — |
| On success: log `SecurityAlert` notification | Handler post-action | — |

### 6.3 Two-Factor Authentication (TOTP) Rules

| Rule | Enforcement | Error |
|------|-------------|-------|
| TOTP secret: 20-byte random, Base32 encoded | `ITotpService.GenerateSecret()` | — |
| QR code URI: `otpauth://totp/VelocityCredit:{email}?secret={base32}&issuer=VelocityCredit&digits=6&period=30` | `ITotpService.GenerateQrCodeUri()` | — |
| Verification window: current step ± 1 step (30-second steps) | `ITotpService.VerifyCode()` with `OtpNet.Totp` | `"Invalid verification code"` |
| Replay prevention: code cannot be used twice | `TotpSecret.LastUsedCounter` check | `"Code already used. Wait for next code."` |
| Backup codes: 10 alphanumeric codes, 8 chars each | Generated on activation | — |
| Backup codes stored hashed (bcrypt) | `ITotpService.HashBackupCode()` | — |
| Backup code usage: single-use, decrement count | `TotpSecret.UseBackupCode()` | `"Invalid backup code"` |
| Low backup code warning: when ≤ 2 remaining | Domain event → notification | — |
| Disable 2FA: requires current TOTP code OR backup code | `Disable2faCommand` validator | `"Valid code required to disable 2FA"` |
| After enabling: all existing sessions revoked | Handler post-action | — |
| After disabling: all existing sessions revoked | Handler post-action | — |

### 6.4 Session Management Rules

| Rule | Enforcement | Error |
|------|-------------|-------|
| Maximum 10 active sessions per user | `CreateSessionCommand` handler | Auto-revokes oldest session (no error) |
| User can revoke any active session except "Cannot revoke if it's the only session" | Validation | `"Cannot revoke: no sessions would remain"` → Actually, allow revoking last session (it logs user out) |
| Session expiry matches refresh token expiry (configurable, default 7 days) | `UserSession.ExpiresAtUtc` set from config | — |
| Revoking current session = logout | Handler returns logout indicator | Frontend redirects to login |
| Admin can revoke any user's session (via Phase 5 admin tools) | Admin command with audit | — |
| Expired session cleanup: > 90 days old | Background job | — |

### 6.5 Document Vault Rules

| Rule | Enforcement | Error |
|------|-------------|-------|
| Documents are shared across applications automatically | Query scoped to `OwnerId = borrowerId` | — |
| File size limit: 5 MB per document | API + validator | `"File size exceeds 5 MB limit"` |
| Allowed content types: `image/jpeg`, `image/png`, `application/pdf` | MIME sniffing (magic bytes) | `"Unsupported file format"` |
| File stored with UUID name (never original name) | `Document.StoredFileName = Guid.NewGuid()` | — |
| Preview URL: signed, 15-minute expiry | `IDocumentStorageService.GetSignedUrlAsync()` | — |
| Download URL: signed, 5-minute expiry | `IDocumentStorageService.GetSignedUrlAsync()` | — |
| Direct blob URL never exposed to client | All access via signed URLs | — |
| Virus scan before making file accessible | Quarantine → scan → available OR rejected | `"File failed security scan"` |
| Re-upload: supersedes the active document version; the prior physical file/blob is **retained** for compliance (not deleted from storage); the prior DB row is soft-deleted and signed URL issuance is blocked for it | Supersede logic in handler: soft-delete old `Document` row, create new row, retain old blob | — |
| Document expiry: salary slips > 3 months, bank statements > 6 months | Background job checks `CreatedAtUtc` | Triggers `DocumentExpiry` notification |
| Access logging: every preview/download logged | `DocumentAccessLog` (in Phase 2 — reuse) | — |

### 6.6 Notification Preference Rules

| Rule | Enforcement | Error |
|------|-------------|-------|
| `SecurityAlert` email cannot be disabled | Validator blocks `IsEnabled = false` for `(SecurityAlert, Email)` | `"Security alert emails cannot be disabled"` |
| `SystemAnnouncement` email cannot be disabled | Validator blocks toggle | `"System announcement emails cannot be disabled"` |
| Preferences lazy-initialised on first access | Query handler creates defaults if none exist | — |
| Toggle is immediate (no confirmation needed) | Command handler updates single row | — |
| Bulk update supported (e.g., "Disable all SMS") | Batch command | — |

---

## 7. Domain Events

Phase 6 introduces the following domain events for cross-cutting async operations:

| Event | Raised When | Consumed By |
|-------|-------------|-------------|
| `PasswordChangedEvent` | User changes password | Session revocation handler, notification handler |
| `TwoFactorEnabledEvent` | User completes 2FA setup | Session revocation handler, notification handler |
| `TwoFactorDisabledEvent` | User disables 2FA | Session revocation handler, notification handler |
| `ProfileUpdatedEvent` | Borrower profile fields changed | Credit reassessment handler (if income/EMI changed) |
| `AvatarUpdatedEvent` | User uploads/changes avatar | Cache invalidation (CDN/avatar URL) |
| `SuspiciousLoginEvent` | Login from new device/location | Security alert notification handler |
| `BackupCodesLowEvent` | Backup codes ≤ 2 remaining | Notification handler (warn user to regenerate) |
| `SessionRevokedEvent` | Any session revoked | Notification handler (if `SecurityAlert` enabled) |

**Implementation:** Use MediatR `INotification` for in-process domain events. Each event has one or more `INotificationHandler<T>` implementations.

---

## 8. Entity Relationship Summary

```
ApplicationUser (1:1)
├── UserAvatar? (optional profile picture)
├── TotpSecret? (optional 2FA configuration)
├── UserSession* (0..N active/revoked sessions)
├── LoginHistory* (0..N audit records)
├── NotificationPreference* (0..N preference toggles)
├── Borrower (1:1, from Phase 2)
│   └── Document* (KYC documents, from Phase 2)
└── Notification* (sent notifications, from Phase 3)
```

**New foreign keys:**
- `UserAvatar.UserId` → `ApplicationUser.Id` (1:1, cascade delete)
- `UserSession.UserId` → `ApplicationUser.Id` (cascade delete)
- `LoginHistory.UserId` → `ApplicationUser.Id` (restrict — never delete history)
- `LoginHistory.SessionId` → `UserSession.Id` (set null on delete)
- `TotpSecret.UserId` → `ApplicationUser.Id` (cascade delete)
- `NotificationPreference.UserId` → `ApplicationUser.Id` (cascade delete)

---

> **Continue to** [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) for CQRS handlers, validators, services, and EF Core configuration.
