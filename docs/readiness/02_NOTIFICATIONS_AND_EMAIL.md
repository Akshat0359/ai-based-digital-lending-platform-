# 02 — Notifications & Email

> **Status:** 🔴 P0 — Password-reset, email-verification, and in-app notification flows are only discoverable via server logs today.

---

## 1. Current State

| Concern | File | Behaviour |
|---------|------|-----------|
| Default notification sender | `src/VelocityCredit.Infrastructure/DependencyInjection.cs` (line 238) | `services.AddScoped<INotificationSender, LoggingNotificationSender>(); // TODO: SendGrid in prod` |
| Email confirmation on register | `src/VelocityCredit.Infrastructure/Authentication/AuthenticationService.cs` (~line 147) | `// TODO: Send confirmation email with token` — token is returned in the service result and logged, not emailed |
| Password reset link | `src/VelocityCredit.Infrastructure/Authentication/AuthenticationService.cs` (~line 399) | `// TODO: Send email with reset token using email service` — token is logged, not emailed |
| In-app notifications | `NotificationsController`, `AdminNotificationsController` | Domain + persistence exist, but there is no `/notifications` UI page in `VelocityCredit.Ui/Pages/` |

---

## 2. What Remains to Implement

### 2.1 Email delivery abstraction (P0)

- Introduce `IEmailSender` in `VelocityCredit.Application.Abstractions.Notifications` with `SendAsync(EmailMessage message, CancellationToken ct)`.
- Provide two implementations in `Infrastructure`:
  - `SendGridEmailSender` (production) — requires `SendGrid:ApiKey`, `SendGrid:FromAddress`, `SendGrid:FromName`.
  - `FileSystemEmailSender` (development/prototype) — writes each email to `./logs/emails/*.eml` so testers can open the latest one and click the link.
- Select at DI time:
  ```
  appsettings: Email:Provider = "SendGrid" | "FileSystem" | "Logging"
  ```
- Replace both `TODO` lines in `AuthenticationService` with `IEmailSender.SendAsync(...)` calls.
- Keep `LoggingNotificationSender` as the fallback so the app still starts without email config.

### 2.2 Dev-only token-retrieval endpoint (P1 workaround)

Until email is fully wired, add a **development-only** admin endpoint:

- `GET /admin/dev/tokens/latest?email={email}&type=ResetPassword|ConfirmEmail`
- Gated by `ASPNETCORE_ENVIRONMENT = Development` and an `AdminRoleRequirement`.
- Returns the most recent unused token for the given email + type.

This unblocks the manual-testing flow for password reset / email verification without shipping an email provider.

### 2.3 In-app notification surface (P2)

- Create `Notifications.razor` at `/notifications` in `VelocityCredit.Ui/Pages/`:
  - Lists notifications from `GET /notifications`.
  - Filters: Unread / All / By type.
  - Mark-as-read button.
- Surface a bell icon in `MainLayout.razor` showing unread count; already a common MudBlazor pattern (`MudBadge` around `MudIconButton`).

### 2.4 Background job retry (P2)

- `RetryNotificationCommand` TODO at `src/VelocityCredit.AdminApi/Controllers/AdminNotificationsController.cs:111`. Implement the command + handler so admins can retry failed notifications after the provider is wired up.

---

## 3. Configuration required for manual testing

### `appsettings.Development.json`

```json
{
  "Email": {
    "Provider": "FileSystem",    // or "SendGrid" in prod / "Logging" as last resort
    "FileSystemPath": "./logs/emails"
  },
  "SendGrid": {
    "ApiKey": "<SENDGRID_API_KEY>",
    "FromAddress": "no-reply@velocitycredit.com",
    "FromName": "Velocity Credit"
  }
}
```

> **Do not** commit a real `SendGrid:ApiKey`. Use User Secrets or environment variables (`SendGrid__ApiKey`).

---

## 4. Workaround for manual testing **today**

Until email delivery is wired:

- **Password reset token:** trigger `POST /authentication/forgot-password` → open Aspire Dashboard → API logs → search for `Password reset token` → copy the token value → call `POST /authentication/reset-password` with that token.
- **Email verification token:** register a new user → API log line `Email verification token` → call `POST /authentication/confirm-email` with the token.
- Document this verbatim in [`docs/testing/01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md` → Section 7](../testing/01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md).

---

## 5. Exit criteria (sign-off for this document)

- [ ] `IEmailSender` abstraction + at least `FileSystemEmailSender` shipped and registered.
- [ ] `AuthenticationService` uses `IEmailSender` instead of `TODO` comments.
- [ ] Dev-only token retrieval endpoint merged **or** the log-based workaround documented in testing doc 1.
- [ ] A `/notifications` page exists in `VelocityCredit.Ui/Pages/` and is linked from the `MainLayout` bell icon (may be P2 deferred with agreement).
- [ ] `RetryNotificationCommand` handler implemented (may be P2 deferred).

---

**Previous:** [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md) · **Next:** [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md)
