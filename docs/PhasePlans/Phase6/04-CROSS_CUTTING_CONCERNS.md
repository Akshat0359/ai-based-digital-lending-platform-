# Phase 6 — Profile & Settings: Part 4 — Cross-Cutting Concerns

> **Audience:** Developers implementing Phase 6  
> **Prerequisites:** Read Parts 1–3 first  
> **Companion documents:**  
> [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) · [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) · [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md)

---

## 25. Security

### 25.1 TOTP Secret Protection

| Layer | Mechanism | Details |
|-------|-----------|---------|
| **Encryption at rest** | ASP.NET Core Data Protection API | `IDataProtector` with purpose string `"VelocityCredit.TotpSecret.v1"`; provides authenticated encryption (concrete algorithms depend on platform/version/configuration — do not pin a specific cipher) |
| **Key management** | Data Protection key ring | Default: file-system key ring in development; Azure Key Vault `DataProtection` key in production |
| **Secret lifecycle** | Overwrite on disable | When 2FA is disabled, `EncryptedSecret` field is overwritten with empty string before entity deletion |
| **Backup code storage** | bcrypt hash | Work factor 12; raw codes shown once during setup, then never retrievable |
| **QR code** | Ephemeral | QR code image is generated in-memory, returned as Base64 in API response, never persisted to disk/DB |
| **Transport** | HTTPS only | TOTP setup endpoints must reject plain HTTP (enforced by HSTS + redirect middleware) |
| **Logging** | No secrets in logs | TOTP secrets, backup codes, and QR URIs must NEVER appear in application logs. Use structured logging with exclusion filters. |

**Data Protection Configuration:**

```json
{
  "DataProtection": {
    "ApplicationName": "VelocityCredit",
    "KeyRingPath": "keys/",                    // development: local folder
    "AzureKeyVaultUri": "",                    // production: Key Vault URI
    "AzureBlobStorageConnectionString": "",     // production: key ring in blob
    "AzureBlobContainerName": "data-protection"
  }
}
```

> **Recommendation:** For production, store Data Protection keys in Azure Blob Storage and protect them with Azure Key Vault. This ensures keys survive app restarts and are accessible across scaled-out instances.

### 25.2 Session Security

| Concern | Implementation |
|---------|---------------|
| **Refresh token storage** | Only SHA-256 hash stored in `UserSession.RefreshTokenHash`. Raw token NEVER stored in DB. |
| **Session cap** | Max 10 active sessions per user. 11th login auto-revokes oldest. Prevents session accumulation from bots/leaked tokens. |
| **IP masking in API responses** | Last octet replaced (`192.168.1.45` → `192.168.x.x`). Full IP stored in DB for admin/security investigation. |
| **Geo-IP privacy** | City-level only. No street/postcode resolution. Comply with privacy regulations. |
| **Session revocation propagation** | Revoking a session sets `IsActive = false`. Next token refresh with that session's hash is rejected, forcing re-login. |
| **Suspicious login detection** | Compare new login's `(DeviceType, Browser, OS, IP prefix)` against user's last 30 days of history. New combination → raise `SuspiciousLoginEvent` → send security alert. |

### 25.3 Password Change Security

| Concern | Implementation |
|---------|---------------|
| **Old password required** | Must provide current password; prevents unauthorized change if device is borrowed |
| **Session revocation** | All sessions EXCEPT current revoked on password change |
| **SecurityStamp rotation** | `ApplicationUser.SecurityStamp` updated to invalidate refresh-token/session continuation. Note: already-issued JWT access tokens are **not** invalidated by stamp rotation alone — the current codebase does not include `SecurityStamp` as a JWT claim or validate it per request. Stamp rotation prevents session renewal via refresh token (the refresh flow checks stamp). To invalidate in-flight access tokens, rely on session revocation + short access token TTL (default 15 min). |
| **Notification** | Security alert email sent (regardless of notification preferences — email always sent for `SecurityAlert`) |
| **Rate limiting** | 3 attempts per 5 minutes to prevent brute-force on current password |

### 25.4 File Upload Security

| Concern | Implementation |
|---------|---------------|
| **Content-type validation** | Server-side magic bytes check, NOT Content-Type header (headers can be spoofed) |
| **File name sanitisation** | UUID-based stored file names. Original file name stored for display but never used in file paths. |
| **Path traversal prevention** | Storage paths are relative and constructed server-side. User input never used in paths. |
| **Size limits** | API-level enforcement: 2 MB for avatars, 5 MB for documents. Applied BEFORE streaming to storage. |
| **Signed URLs** | All file access via time-limited signed URLs. Direct blob/file URLs never exposed. |
| **Virus scanning** | Upload → quarantine → scan → available. Files in quarantine state are not accessible. |
| **Image processing** | Only after validation. Use `ImageSharp`/`SkiaSharp` with memory limits to prevent decompression bomb attacks (set `Configuration.MemoryAllocator` limit). |

> **Decompression bomb protection:** Set max decoded image dimensions to 4096×4096 and max memory allocation to 50 MB in the image processing library configuration. Reject images that exceed these limits during resize.

### 25.5 Authorization Matrix

| Resource | Action | User (Owner) | User (Other) | Manager | Admin |
|----------|--------|-------------|-------------|---------|-------|
| Profile | View own | ✅ | ❌ | ❌ | ✅ (via admin tools) |
| Profile | Edit own | ✅ | ❌ | ❌ | ❌ |
| Avatar | Upload/Delete own | ✅ | ❌ | ❌ | ❌ |
| Security Settings | View own | ✅ | ❌ | ❌ | ❌ |
| Password | Change own | ✅ | ❌ | ❌ | ❌ |
| 2FA | Setup/Disable own | ✅ | ❌ | ❌ | ❌ |
| Sessions | View own | ✅ | ❌ | ❌ | ✅ (via admin tools) |
| Sessions | Revoke own | ✅ | ❌ | ❌ | ✅ |
| Login History | View own | ✅ | ❌ | ❌ | ✅ (via admin tools) |
| Notification Prefs | Manage own | ✅ | ❌ | ❌ | ❌ |
| Document Vault | View own | ✅ | ❌ | ❌ | ✅ (via admin tools) |
| Document | Upload/Delete own | ✅ | ❌ | ❌ | ❌ |
| Document | Preview/Download own | ✅ | ❌ | ❌ | ✅ |

> All Phase 6 endpoints are user-scoped. No new admin endpoints are introduced (admin access to user data is already covered by Phase 5 admin tools).

### 25.6 New Authorization Policies

No new named policies needed. All Phase 6 endpoints use:
- `[Authorize]` — requires valid JWT
- Resource ownership verified in handler (e.g., document belongs to current user's borrower profile)
- The existing `ResourceOwner` policy can be reused for document access

### 25.7 PII Handling

| Data | Classification | Storage | Display | Retention |
|------|---------------|---------|---------|-----------|
| TOTP secret | Critical | Encrypted (AES-256) | Never displayed after setup | Until 2FA disabled |
| Backup codes | Critical | bcrypt hashed | Shown once during setup | Until regenerated or 2FA disabled |
| IP addresses | Sensitive | Plain text in DB | Masked in API responses | Login history: 365 days; Sessions: 90 days after expiry |
| User-Agent | Low | Plain text in DB | Parsed components displayed | Same as IP |
| Geo-IP location | Sensitive | Plain text in DB | City/country only | Same as IP |
| Avatar image | Personal | File storage | Via signed URL | Until replaced or deleted |
| Phone number | Sensitive | Plain text in Borrower | Masked in non-profile contexts | Permanent |

---

## 26. Database Seeding & Initial Data

### 26.1 No Seed Data Required

Phase 6 entities are user-generated:
- `UserAvatar` — created on first avatar upload
- `UserSession` — created on login
- `LoginHistory` — created on login attempts
- `TotpSecret` — created on 2FA setup
- `NotificationPreference` — lazy-initialised on first access

### 26.2 Migration Order

1. **Migration 1:** `AddProfileAndSecurityEntities`
   - `UserAvatars` table + indexes
   - `UserSessions` table + indexes
   - `LoginHistory` table + indexes
   - `TotpSecrets` table + indexes
   
2. **Migration 2:** `AddNotificationPreferences`
   - `NotificationPreferences` table + unique composite index

> Both migrations can be in a single migration if preferred. Split is for logical grouping.

### 26.3 Enum Storage

All enums stored as `int` in SQL Server (default EF Core behaviour). No string conversion needed. This matches the existing pattern used across the codebase.

---

## 27. Testing Strategy

### 27.1 Unit Tests

#### Domain Entity Tests

| Test Class | Test Cases | Key Assertions |
|-----------|-----------|----------------|
| `UserSessionTests` | `Create_SetsActiveAndLastActivity` | IsActive == true, LastActivityAtUtc set |
| | `Revoke_SetsInactiveAndReason` | IsActive == false, RevokedAtUtc set, RevokedReason matches |
| | `Revoke_WhenAlreadyRevoked_Throws` | InvalidOperationException |
| | `UpdateActivity_WhenRevoked_Throws` | InvalidOperationException |
| | `IsExpired_WhenPastExpiry_ReturnsTrue` | Correct expiry detection |
| `TotpSecretTests` | `Create_SetsInactive` | IsActive == false |
| | `Activate_SetsActiveAndBackupCodes` | IsActive == true, BackupCodesRemainingCount == 10 |
| | `Activate_WhenAlreadyActive_Throws` | InvalidOperationException |
| | `RecordUsage_PreventsReplay` | Counter check works |
| | `UseBackupCode_DecrementsCount` | BackupCodesRemainingCount decremented |
| | `UseBackupCode_WhenNoneLeft_Throws` | InvalidOperationException |
| | `Deactivate_ClearsSecret` | EncryptedSecret cleared, IsActive == false |
| `LoginHistoryTests` | `Create_Success_NoFailureReason` | FailureReason == null |
| | `Create_Failure_RequiresReason` | ArgumentException if reason missing |
| | `Create_Immutable` | No update methods available |
| `NotificationPreferenceTests` | `Toggle_FlipsValue` | IsEnabled inverted |
| | `Create_WithDefaults` | Correct defaults per event type |
| `UserAvatarTests` | `Create_ValidatesSize` | Rejects > 2 MB |
| | `Create_ValidatesContentType` | Rejects non-image types |
| | `Create_ValidatesDimensions` | Rejects < 100×100 |

#### Command Handler Tests

| Test Class | Test Cases | Key Assertions |
|-----------|-----------|----------------|
| `ChangePasswordCommandHandlerTests` | `Success_RevokesOtherSessions` | All sessions except current revoked |
| | `WrongCurrentPassword_ReturnsError` | Error result with specific message |
| | `SamePassword_ReturnsError` | Validation error |
| | `WeakPassword_ReturnsValidationErrors` | IPasswordValidator errors |
| | `SendsSecurityAlert` | Notification queued |
| `Setup2faCommandHandlerTests` | `Success_ReturnQrCode` | QR code base64 + manual code |
| | `AlreadyEnabled_ReturnsConflict` | 409 error |
| | `AbandonedSetup_CleansUp` | Old inactive secret deleted |
| `Verify2faSetupCommandHandlerTests` | `ValidCode_ActivatesAndReturnsBackupCodes` | 10 backup codes, IsActive == true |
| | `InvalidCode_ReturnsError` | Error result |
| | `ExpiredSetup_ReturnsGone` | 410 error |
| `Disable2faCommandHandlerTests` | `ValidTotpCode_Deactivates` | TwoFactorEnabled == false |
| | `ValidBackupCode_Deactivates` | Backup code accepted |
| | `InvalidCode_ReturnsError` | Error result |
| | `RevokesAllSessions` | All sessions revoked |
| `UpdateBorrowerProfileCommandHandlerTests` | `UpdatesEditableFields` | Only provided fields changed |
| | `LockedField_AfterKycVerified_ReturnsError` | Validation error |
| | `IncomeChange_RaisesProfileUpdatedEvent` | Domain event published |
| | `ConcurrencyConflict_Returns409` | Correct error |
| `RevokeSessionCommandHandlerTests` | `RevokesOwnSession` | Session revoked |
| | `OtherUsersSession_ReturnsForbidden` | 403 error |
| | `RevokeCurrentSession_IndicatesLogout` | IsCurrentSession flag set |
| `UploadAvatarCommandHandlerTests` | `ValidImage_UploadsAndCreatesEntity` | File stored, entity created |
| | `OversizedFile_ReturnsError` | 413 error |
| | `InvalidMimeType_ReturnsError` | 415 error |
| | `ReplacesExistingAvatar` | Old file deleted, new entity |
| `NotificationPreferenceCommandHandlerTests` | `UpdatesPreference` | IsEnabled toggled |
| | `SecurityAlertEmail_CannotDisable` | Validation error |
| | `BulkUpdate_AppliesAll` | All preferences updated |
| | `Reset_CreatesDefaults` | Default preferences created |

#### Service Tests

| Test Class | Test Cases | Key Assertions |
|-----------|-----------|----------------|
| `TotpServiceTests` | `GenerateSecret_Returns20Bytes` | Correct length |
| | `VerifyCode_ValidCode_ReturnsTrue` | Within ±1 step window |
| | `VerifyCode_ExpiredCode_ReturnsFalse` | Outside window |
| | `EncryptDecrypt_RoundTrip` | Decrypted == original |
| | `GenerateBackupCodes_10UniqueAlphanumeric` | 10 codes, 8 chars each, no ambiguous chars |
| | `HashVerifyBackupCode_RoundTrip` | Verified successfully |
| `ImageProcessingServiceTests` | `ValidateDimensions_ReturnsCorrect` | Width/height match |
| | `ResizeToSquare_CropsAndResizes` | Output is square, correct size |
| | `GetContentTypeFromMagicBytes_DetectsJpeg` | Returns `image/jpeg` |
| | `GetContentTypeFromMagicBytes_DetectsPng` | Returns `image/png` |
| | `GetContentTypeFromMagicBytes_InvalidFile_ReturnsNull` | Returns null |
| `UserAgentParserTests` | `ParseChrome_Desktop` | DeviceType=Desktop, Browser=Chrome |
| | `ParseSafari_Mobile` | DeviceType=Mobile, Browser=Safari |
| | `ParseNull_ReturnsUnknown` | All fields "Unknown" |
| `DeviceInfoTests` | `Parse_ValidUserAgent` | Correctly parsed |
| | `Parse_EmptyString_ReturnsUnknown` | All "Unknown" |

### 27.2 Integration Tests

| Test Class | Test Scenarios | Key Assertions |
|-----------|---------------|----------------|
| `ProfileIntegrationTests` | `GetProfile_ReturnsCompleteData` | All sections populated |
| | `UpdateProfile_PartialUpdate_OnlyChangesSpecified` | Other fields unchanged |
| | `UpdateProfile_LockedField_Returns422` | Error response |
| | `UploadAvatar_ValidImage_Returns200` | Avatar URL in response |
| | `UploadAvatar_TooLarge_Returns413` | Size error |
| | `DeleteAvatar_ReturnsToDefault` | Avatar URL null |
| `SecurityIntegrationTests` | `ChangePassword_Success_RevokesOtherSessions` | Other sessions inactive |
| | `ChangePassword_WrongCurrent_Returns400` | Error response |
| | `Setup2fa_Returns_QrCodeAndManualCode` | Both present |
| | `Verify2fa_ValidCode_EnablesAndReturnsBackupCodes` | 10 codes, 2FA enabled |
| | `Verify2fa_ExpiredSetup_Returns410` | Gone response |
| | `Disable2fa_ValidCode_Disables` | 2FA disabled |
| | `LoginWith2fa_RequiresVerification` | Partial JWT, then full JWT |
| | `ListSessions_ShowsCurrentFlagged` | IsCurrent == true for one |
| | `RevokeSession_MarksInactive` | Session no longer listed as active |
| | `RevokeAllSessions_LogsOut` | All sessions inactive |
| | `LoginHistory_RecordsSuccessAndFailure` | Both types in history |
| `NotificationPreferencesIntegrationTests` | `GetPreferences_LazyInitialises` | Defaults created on first access |
| | `UpdatePreference_TogglesValue` | Updated preference returned |
| | `DisableSecurityAlertEmail_Returns422` | Locked error |
| | `ResetToDefaults_RestoresAllDefaults` | All defaults restored |
| `DocumentVaultIntegrationTests` | `UploadDocument_ReturnsWithPendingStatus` | Status = Pending |
| | `GetDocuments_CategorisedCorrectly` | Categories match document types |
| | `GetPreviewUrl_ReturnsSignedUrl` | URL contains signature |
| | `DeleteDocument_LinkedToApplication_Returns422` | Error response |
| | `DeleteDocument_NotOwner_Returns403` | Forbidden response |

### 27.3 API Client Tests

| Test Class | Test Cases |
|-----------|-----------|
| `ProfileApiClientTests` | `GetMyProfile_Deserialises_Correctly` |
| | `UpdateProfile_Serialises_Correctly` |
| | `UploadAvatar_SendsMultipart` |
| `SecurityApiClientTests` | `ChangePassword_SendsCorrectPayload` |
| | `Setup2fa_Returns_Setup2faDto` |
| | `Verify2fa_Returns_BackupCodes` |
| | `GetSessions_Returns_SessionList` |
| | `GetLoginHistory_Returns_PagedResult` |
| `NotificationPreferencesApiClientTests` | `GetPreferences_Returns_Matrix` |
| | `UpdatePreference_Sends_SingleUpdate` |
| `DocumentVaultApiClientTests` | `GetDocuments_Returns_CategorisedList` |
| | `UploadDocument_SendsMultipart` |
| | `GetPreviewUrl_Returns_SignedUrl` |

### 27.4 UI Component Tests (bUnit)

| Test Class | Test Cases | Key Assertions |
|-----------|-----------|----------------|
| `ProfilePageTests` | `Renders_AllSections` | Personal, Address, Employment visible |
| | `EditMode_ShowsForm` | Form fields displayed on edit click |
| | `LockedFields_ShowLockIcon` | Lock icons for PAN, Aadhaar, DOB, Gender after KYC |
| | `NoProfile_ShowsOnboardingCTA` | Alert with CTA link |
| | `Accessibility_NoViolations` | bUnit axe-core scan passes |
| `SecuritySettingsPageTests` | `Renders_PasswordSection` | Change password button visible |
| | `Renders_2faSection_Enabled` | Shows "Enabled" status, backup codes count |
| | `Renders_2faSection_Disabled` | Shows "Enable" button |
| | `Renders_SessionList` | Sessions listed with device info |
| | `CurrentSession_BadgeDisplayed` | "THIS DEVICE" badge on current session |
| | `RevokeConfirmation_DialogShown` | Confirmation dialog appears |
| `NotificationPreferencesPageTests` | `Renders_ToggleMatrix` | All event types × channels displayed |
| | `LockedCheckbox_ShowsLockIcon` | Lock icon for SecurityAlert Email |
| | `Toggle_CallsApi` | API called on checkbox change |
| | `Accessibility_NoViolations` | WCAG 2.1 AA compliance |
| `DocumentVaultPageTests` | `Renders_CategorisedDocuments` | Three category sections |
| | `ExpiringDocument_ShowsWarning` | Amber warning chip |
| | `UploadZone_AcceptsDragDrop` | File upload zone functional |
| | `DeleteButton_HiddenWhenLinked` | No delete button for linked docs |
| | `EmptyState_ShowsCTA` | "Upload your first document" message |

### 27.5 Test Fixtures

```
ProfileTestFixture:
  - Pre-created ApplicationUser with confirmed email
  - Pre-created Borrower with KYC = Verified
  - Pre-created UserAvatar
  - Pre-created CreditAssessment (VelocityScore = 742)
  - 3 Documents (PanCard, Aadhaar, PaySlip)

SecurityTestFixture:
  - User with 2FA enabled (active TotpSecret)
  - 3 active UserSessions
  - 10 LoginHistory records (mix of success/failure)
  - User with 2FA NOT enabled (for setup tests)

NotificationTestFixture:
  - User with full set of preferences (defaults)
  - User with NO preferences (tests lazy init)
```

---

## 28. Performance & Scalability

### 28.1 Query Performance Targets

| Query | Expected Volume | Target | Optimization |
|-------|----------------|--------|-------------|
| `GetMyProfile` | Per user, per page load | < 50ms | Single query with joins; consider caching avatar URL (1 hour) |
| `GetActiveSessions` | Max 10 per user | < 20ms | Filtered index on `(UserId, IsActive)` |
| `GetLoginHistory` | 20–100 per user per year | < 50ms | Composite index on `(UserId, CreatedAtUtc DESC)`, page size ≤ 100 |
| `GetNotificationPreferences` | ~30 rows per user (10 events × 3 channels) | < 20ms | Composite index; fits in single page |
| `GetMyDocuments` | 5–20 per user | < 30ms | Index on `(OwnerId, OwnerType)` |
| Signed URL generation | Per document access | < 10ms | HMAC computation (local); SAS token (Azure SDK) |

### 28.2 Write Performance Targets

| Operation | Target | Notes |
|-----------|--------|-------|
| Profile update | < 200ms | Single entity update with RowVersion check |
| Avatar upload (incl. resize) | < 2 seconds | Resize 2 images + 2 storage writes |
| Password change | < 500ms | Hash + session revocation (batch update) |
| 2FA setup (QR code gen) | < 500ms | Secret gen + QR code image gen + DB write |
| Preference toggle | < 100ms | Single row upsert |
| Session revoke all | < 300ms | Batch update (max 10 rows) |

### 28.3 Caching Strategy

| Item | Cache Location | TTL | Invalidation |
|------|---------------|-----|-------------|
| Avatar signed URL | Client-side (response header) | 1 hour | On avatar upload (new URL returned) |
| Profile data | No cache (always fresh) | — | Profile edits are infrequent; freshness matters |
| Notification preferences | Client-side (component state) | Page lifetime | Refresh on navigation |
| Active sessions | No cache | — | Changes on every interaction |
| Login history | Client-side (pagination) | Page lifetime | Append-only data |
| GeoIP database (MaxMind) | In-memory singleton | Application lifetime | Reload on database file update (monthly) |
| User-Agent parser regexes | In-memory singleton | Application lifetime | Static data |

### 28.4 Bulk Operations

| Operation | Batch Size | Trigger |
|-----------|-----------|---------|
| Session cleanup (expired) | 500 per batch | Background job, daily |
| Login history cleanup | 1000 per batch | Background job, weekly |
| Preference lazy-init | ~30 rows (one insert) | On first settings access |
| Revoke all sessions | Max 10 (session cap) | User action |

---

## 29. Observability & Monitoring

### 29.1 Structured Logging Events

| Event | Level | Data Fields | When |
|-------|-------|-------------|------|
| `ProfileUpdated` | Information | UserId, ChangedFields[] | Profile update success |
| `AvatarUploaded` | Information | UserId, FileSizeBytes, ContentType | Avatar upload success |
| `AvatarDeleted` | Information | UserId | Avatar removed |
| `PasswordChanged` | Warning | UserId, SessionsRevoked | Password change (elevated visibility) |
| `TwoFactorSetupInitiated` | Information | UserId | 2FA setup started |
| `TwoFactorEnabled` | Warning | UserId, SessionsRevoked | 2FA activated (elevated visibility) |
| `TwoFactorDisabled` | Warning | UserId, SessionsRevoked | 2FA deactivated (elevated visibility) |
| `TwoFactorVerificationFailed` | Warning | UserId, AttemptCount | Invalid TOTP during login |
| `BackupCodeUsed` | Warning | UserId, RemainingCodes | Backup code consumed |
| `BackupCodesRegenerated` | Information | UserId | New codes generated |
| `SessionCreated` | Information | UserId, SessionId, DeviceType, IpAddress | New login session |
| `SessionRevoked` | Information | UserId, SessionId, Reason | Session revoked |
| `AllSessionsRevoked` | Warning | UserId, Count | Bulk session revocation |
| `SuspiciousLogin` | Warning | UserId, IpAddress, DeviceType, Location | Login from unknown device/location |
| `LoginAttemptFailed` | Warning | UserId, FailureReason, IpAddress | Failed login |
| `DocumentUploaded` | Information | UserId, DocumentType, FileSizeBytes | Document uploaded |
| `DocumentDeleted` | Information | UserId, DocumentId, DocumentType | Document removed |
| `DocumentAccessed` | Information | UserId, DocumentId, AccessType(Preview/Download) | Document viewed/downloaded |
| `NotificationPreferenceChanged` | Information | UserId, EventType, Channel, NewValue | Preference toggled |
| `ExpiredSessionsCleaned` | Information | Count | Background job result |
| `LoginHistoryCleaned` | Information | Count | Background job result |

### 29.2 Health Checks

| Check | Endpoint | Condition |
|-------|----------|-----------|
| File storage accessible | `/_health` | Can write/read a test file to storage |
| GeoIP database loaded | `/_health` | MaxMind database loaded successfully (or null service configured) |
| Data Protection keys accessible | `/_health` | Can encrypt/decrypt a test string |

### 29.3 OpenTelemetry Metrics

| Metric | Type | Labels | Purpose |
|--------|------|--------|---------|
| `velocity.profile.updates` | Counter | `field_changed` | Track which profile fields are most edited |
| `velocity.avatar.uploads` | Counter | `content_type` | Avatar upload volume |
| `velocity.security.password_changes` | Counter | — | Password change frequency |
| `velocity.security.2fa_enrollments` | Counter | `action` (enable/disable) | 2FA adoption rate |
| `velocity.security.2fa_verifications` | Counter | `result` (success/failure) | 2FA verification success rate |
| `velocity.security.sessions_revoked` | Counter | `reason` | Session revocation patterns |
| `velocity.security.suspicious_logins` | Counter | — | Suspicious login volume |
| `velocity.documents.uploads` | Counter | `document_type` | Document upload volume |
| `velocity.documents.accesses` | Counter | `access_type` (preview/download) | Document access patterns |
| `velocity.preferences.changes` | Counter | `event_type`, `channel` | Preference change patterns |
| `velocity.cleanup.sessions_deleted` | Gauge | — | Last cleanup count |
| `velocity.cleanup.login_history_deleted` | Gauge | — | Last cleanup count |

### 29.4 Alerts (Production)

| Alert | Condition | Severity | Action |
|-------|-----------|----------|--------|
| High failed login rate | > 100 failed logins in 5 minutes (global) | Critical | Potential brute-force attack; review IPs, consider temporary IP block |
| 2FA verification failure spike | > 10 failures per user in 1 hour | High | Potential TOTP breach attempt; consider temporary account lock |
| File storage unavailable | Health check fails 3 consecutive times | Critical | Avatar/document uploads will fail; check storage service |
| Session cleanup stalled | No cleanup in > 48 hours | Medium | Background job may be stuck; check logs |
| Suspicious login surge | > 50 `SuspiciousLogin` events in 1 hour | High | Potential credential stuffing; review and respond |

---

## 30. Implementation Order & Dependencies

### 30.1 Dependency Graph

```
Week 1: Foundation
├── Domain Entities (UserAvatar, UserSession, LoginHistory, TotpSecret, NotificationPreference)
├── Enums (NotificationEventType, LoginFailureReason, SessionRevokedReason, AuthenticationMethod)
├── Value Objects (DeviceInfo)
├── EF Configurations (all 5 + ApplicationUser updates)
├── Migrations (run and verify)
└── Repository Interfaces + Implementations

Week 2: Core Services
├── IUserAgentParser + UAParser wrapper
├── IGeoIpService + MaxMind/Null implementations
├── ITotpService + OTP.NET/QRCoder implementation
├── IImageProcessingService + ImageSharp implementation
├── IFileStorageService (extend if needed for avatar paths)
└── Unit tests for all services

Week 3: Security Commands & Queries
├── ChangePasswordCommand + Handler + Validator + Tests
├── Setup2faCommand + Verify2faSetupCommand + Disable2faCommand + Handlers
├── RegenerateBackupCodesCommand + Handler
├── RevokeSessionCommand + RevokeAllSessionsCommand + Handlers
├── Auth flow modifications (LoginHistory, UserSession, 2FA login)
├── GetSecuritySettingsQuery, GetActiveSessionsQuery, GetLoginHistoryQuery
└── Integration tests for security flows

Week 4: Profile & Document Commands
├── UpdateBorrowerProfileCommand + Handler + Validator
├── UploadAvatarCommand + DeleteAvatarCommand + Handlers
├── GetMyProfileQuery, GetMyAvatarQuery
├── UploadPersonalDocumentCommand + DeletePersonalDocumentCommand
├── GetMyDocumentsQuery, GetDocumentPreviewUrlQuery, GetDocumentDownloadUrlQuery
├── NotificationPreference commands + queries
└── Integration tests for profile and document flows

Week 5: API Layer
├── ProfileController (5 endpoints)
├── SecuritySettingsController (10 endpoints)
├── AuthenticationController extension (verify-2fa endpoint)
├── NotificationPreferencesController (4 endpoints)
├── DocumentVaultController (5 endpoints)
├── Rate limiting configuration
├── Error handling and response formatting
└── API integration tests

Week 6: Frontend
├── Profile page (/profile)
├── Security Settings page (/settings/security)
├── Notification Preferences page (/settings/notifications)
├── Document Vault page (/profile/documents)
├── Shared components (AvatarUpload, PasswordStrength, BackupCodesDisplay)
├── Navigation updates (user menu dropdown)
├── bUnit component tests
└── Manual E2E testing

Week 7: Polish & Background Jobs
├── ExpiredSessionCleanupJob
├── LoginHistoryCleanupJob
├── DocumentExpiryNotificationJob
├── Performance testing
├── Security review
├── Documentation updates
└── Final testing pass
```

### 30.2 Critical Path

```
Entities → Configurations → Migrations → Repositories → Services → 
  → Command Handlers → API Controllers → Frontend Screens
```

**Blockers:**
1. `ITotpService` blocks ALL 2FA commands
2. `IFileStorageService` blocks avatar upload and document vault
3. `UserSession` entity blocks auth flow modifications
4. Auth flow modifications block login history and session tracking
5. Profile page blocks UI testing

### 30.3 Parallel Work Streams

These can be developed concurrently:

| Stream A | Stream B | Stream C |
|----------|----------|----------|
| Security (2FA, password, sessions) | Profile (edit, avatar) | Notification preferences |
| ↓ | ↓ | ↓ |
| Security Settings screen | Profile screen | Notification Preferences screen |

Document Vault can start after Profile stream completes (shares file storage infrastructure).

---

## 31. Corner Cases & Known Risks

### 31.1 Corner Cases Table

| # | Scenario | Risk | Mitigation |
|---|---------|------|------------|
| 1 | User changes password while another session is active | Stale session continues until token expires | Session revocation on password change; SecurityStamp rotation invalidates JWTs |
| 2 | 2FA setup initiated but never completed | Orphaned inactive TotpSecret in DB | 10-minute setup window; next setup attempt deletes orphaned record |
| 3 | Authenticator app time drift | Valid codes rejected | ±1 step window (90 seconds). Suggest "Sync time" in error message |
| 4 | All backup codes used | Cannot authenticate if phone lost | Warn at ≤ 2 codes remaining. Regenerate requires active TOTP code. Recovery: admin-assisted 2FA reset |
| 5 | Concurrent profile updates from two devices | Lost update problem | RowVersion optimistic concurrency → 409 Conflict → user reloads |
| 6 | Avatar upload network interruption mid-upload | Partial file in storage | Multipart upload is atomic at API level. Partial storage writes cleaned up by storage service (Azure: not committed; Local: temp file deleted) |
| 7 | GeoIP service unavailable | Location shows as null | Graceful degradation: `Location = null`. UI shows "Unknown" |
| 8 | User-Agent header missing | Device info shows as "Unknown" | All fields default to "Unknown". UI still renders |
| 9 | MaxMind database expired (> 30 days old) | Increasingly inaccurate locations | Log warning. Recommend monthly update schedule in CI/CD |
| 10 | Session cap (10) reached by legitimate use | Oldest session silently revoked | UI shows notification: "A previous session was ended because you've reached the maximum." |
| 11 | Decompression bomb attack via avatar | OOM on image processing | Memory limit (50 MB) on image processing library. Max dimension check (4096×4096) |
| 12 | SQL injection via User-Agent | DB corruption | User-Agent stored as parameterised query (EF Core). No string interpolation |
| 13 | XSS via file name | Script execution | File names HTML-encoded in UI. Stored file names are UUIDs |
| 14 | TOTP secret key ring rotation | Old secrets can't be decrypted | Data Protection key ring retains old keys for decryption. Keys never deleted, only retired |
| 15 | User deletes account (future feature) | Orphaned files in storage | Account deletion handler must clean up: avatars, sessions, login history, TOTP, preferences |
| 16 | Rate limit bypass via parallel requests | Brute-force 2FA | Per-user rate limiting (not per-IP). Use ASP.NET Core RateLimiter with user-id key |
| 17 | Browser localStorage cleared | Refresh token lost | Normal: user re-authenticates. No data loss. Session remains in DB until expired |
| 18 | Clock skew between server instances | TOTP verification inconsistency | NTP sync required on all servers. ±1 step window handles minor skew |
| 19 | Notification preference for future channel (Push) | Channel not yet implemented | Preference stored. Notification pipeline skips channels without `INotificationSender` implementation |
| 20 | Document with same DocumentType uploaded twice | Which version is displayed? | Latest upload replaces previous (soft-delete old). UI always shows most recent |

### 31.2 Known Risks

| Risk | Probability | Impact | Mitigation |
|------|------------|--------|-----------|
| ImageSharp/SkiaSharp licensing for commercial use | Medium | Legal | Verify license before deployment; ImageSharp Apache 2.0 for non-commercial, commercial license available |
| MaxMind GeoLite2 accuracy for India | Medium | Low (cosmetic) | City-level only; acceptable for session display. Not used for security decisions |
| TOTP library compatibility with all authenticator apps | Low | Medium | OTP.NET is RFC 6238 compliant; tested with Google Authenticator, Authy, Microsoft Authenticator |
| Data Protection key ring loss in production | Low | Critical | Azure Key Vault protects keys; backup strategy in place |
| Push notification delivery infrastructure not ready | Certain | Low | Only preferences stored in Phase 6; delivery deferred. UI clearly communicates "coming soon" |
| EPPlus license for document PDF processing | Low | Low | Phase 6 uses PDF for display only (signed URLs); no server-side PDF processing needed |

---

## 32. Recommendations

| # | Recommendation | Priority | Rationale |
|---|---------------|----------|-----------|
| 1 | Implement `UserSession` + `LoginHistory` tracking first | **MUST** | Foundation for all security features; enables session revocation and suspicious login detection |
| 2 | Use ASP.NET Core Data Protection for TOTP encryption | **MUST** | Industry-standard key management; supports key rotation, Azure Key Vault integration |
| 3 | Use `OTP.NET` for TOTP (not custom implementation) | **MUST** | RFC 6238 compliant; battle-tested; handles window calculation and replay prevention |
| 4 | Implement magic bytes file validation | **MUST** | Content-Type header is easily spoofed; magic bytes prevent disguised malicious files |
| 5 | Set 2FA setup timeout to 10 minutes | **MUST** | Prevents indefinitely pending TOTP secrets in database |
| 6 | Store refresh token hash (not raw) in sessions | **MUST** | Defense in depth: if DB is compromised, raw tokens are not exposed |
| 7 | Rate-limit 2FA verification endpoints (5/min) | **MUST** | Prevents brute-force TOTP guessing (10^6 / 5 per min = 3.8 days for exhaustion) |
| 8 | Use UAParser NuGet for User-Agent parsing | **SHOULD** | Maintained regex database; handles new browsers. Custom regex is fragile |
| 9 | Use MaxMind GeoLite2 local DB for Geo-IP | **SHOULD** | Zero-latency lookups; no external API dependency; free with registration |
| 10 | Implement decompression bomb protection | **SHOULD** | Set max decoded dimensions (4096×4096) and memory limit (50 MB) |
| 11 | Add IP masking in API responses, keep raw in DB | **SHOULD** | Privacy-first UI display; raw IP available for security investigation |
| 12 | Lazy-initialise notification preferences | **SHOULD** | Avoids 30+ DB rows per user at registration; creates only when user visits settings |
| 13 | Add "Download backup codes as text file" option | **SHOULD** | Better UX; users more likely to save codes safely than copy-paste |
| 14 | Show password strength indicator in real-time | **SHOULD** | Mirrors server-side validation; reduces form submission failures |
| 15 | Add profile completeness score on dashboard | **SHOULD** | Encourages users to complete profile, upload avatar, verify KYC |
| 16 | Implement signed URLs for all file access | **SHOULD** | Time-limited access prevents URL sharing; auditable via expiry timestamps |
| 17 | Add "suspicious login" email with one-click session revocation | **SHOULD** | Proactive security; user can protect account without logging in |
| 18 | Consider password history (last 3) in future | NICE-TO-HAVE | Prevents password reuse; deferred to avoid complexity in Phase 6 |
| 19 | Add fingerprint-based device recognition | NICE-TO-HAVE | More reliable than User-Agent parsing; requires client-side JS library |
| 20 | Add biometric auth (WebAuthn/FIDO2) | NICE-TO-HAVE | Hardware-based 2FA; superior to TOTP. Significant implementation effort |
| 21 | Add email change workflow with verification | NICE-TO-HAVE | Not included in Phase 6; requires email verification on new address |
| 22 | Add phone number verification via OTP | NICE-TO-HAVE | Verifies phone ownership; requires SMS gateway integration |
| 23 | Add dark mode toggle in settings | NICE-TO-HAVE | MudBlazor supports themes; user preference stored client-side |
| 24 | Implement WebSocket for real-time session updates | NICE-TO-HAVE | Auto-refresh session list when another device revokes. SignalR already in tech stack |
| 25 | Add document OCR for auto-fill | NICE-TO-HAVE | Extract name/DOB from PAN/Aadhaar images; Azure Cognitive Services or Tesseract |

---

## 33. Glossary

| Term | Definition |
|------|-----------|
| **2FA** | Two-Factor Authentication — requires a second verification factor (TOTP) in addition to password |
| **AuditLogEntity** | Base class for append-only audit records (no soft delete, no updates). Used by `LoginHistory` |
| **Backup Codes** | 10 single-use alphanumeric codes generated during 2FA setup as recovery mechanism |
| **BaseEntity** | Standard entity base with Id, audit fields, soft delete, RowVersion |
| **bcrypt** | Adaptive hash function used for backup code storage (work factor 12) |
| **Data Protection API** | ASP.NET Core's built-in encryption API with key management |
| **Decompression Bomb** | Malicious file that is small on disk but very large when decoded (e.g., tiny PNG that decodes to gigapixel image) |
| **DeviceInfo** | Value object containing parsed User-Agent components (device, browser, OS) |
| **GeoIP** | IP address to geographic location mapping (city/country level) |
| **HMAC-SHA256** | Hash-based Message Authentication Code — used for signed URLs and webhook verification |
| **IDataProtector** | ASP.NET Core interface for symmetric encryption with purpose-specific keys |
| **JWT** | JSON Web Token — used for stateless authentication |
| **Lazy Initialisation** | Design pattern where objects are created on first use (notification preferences) |
| **Magic Bytes** | First few bytes of a file that identify its format (e.g., `FF D8 FF` = JPEG) |
| **MaxMind GeoLite2** | Free geolocation database mapping IP addresses to cities/countries |
| **OTP.NET** | .NET library for TOTP/HOTP generation and verification (RFC 6238, RFC 4226) |
| **QRCoder** | .NET library for generating QR code images |
| **Refresh Token** | Long-lived token used to obtain new access tokens without re-authentication |
| **ResourceOwner** | Authorization policy ensuring the requesting user owns the resource |
| **RowVersion** | SQL Server optimistic concurrency control (byte array, auto-incremented on update) |
| **SecurityStamp** | Random value on `ApplicationUser` that changes on security events; used to invalidate tokens |
| **Signed URL** | URL with cryptographic signature and expiry for time-limited file access |
| **TOTP** | Time-based One-Time Password (RFC 6238) — 6-digit code rotating every 30 seconds |
| **UAParser** | NuGet library for parsing User-Agent strings into structured device/browser/OS data |
| **User-Agent** | HTTP header identifying the client's browser, OS, and device type |
| **Upsert** | Create or update pattern — used for avatar (replace existing) and preferences (create or toggle) |

---

## 34. New NuGet Packages

| Package | Version | Purpose | License | Advisory Check Required |
|---------|---------|---------|---------|------------------------|
| `Otp.NET` | Latest stable | TOTP generation & verification | MIT | ✅ Yes |
| `QRCoder` | Latest stable | QR code image generation | MIT | ✅ Yes |
| `UAParser` | Latest stable | User-Agent string parsing | Apache 2.0 | ✅ Yes |
| `MaxMind.GeoIP2` | Latest stable | GeoIP lookups (optional) | Apache 2.0 | ✅ Yes |
| `SixLabors.ImageSharp` | Latest stable | Image processing (resize, validate) | Verify license for the selected ImageSharp version (Six Labors licensing terms apply; check current terms before commercial deployment) | ✅ Yes |

> **Note:** Check each package against GitHub Advisory Database before adding. Use central package management (`Directory.Packages.props`) for version control.

---

**End of Phase 6 Detailed Plan**

**Last Updated:** 2026-04-15  
**Maintained by:** Velocity Credit Development Team
