# 07 — UI Gaps

> **Status:** 🟢 Mostly P2 — The Blazor UI covers the happy-path loan journey end-to-end, but a handful of screens and polish items listed in the Frontend Screens Map are not built. None of these block the prototype's core demo, but the testing plan must either cover them or explicitly mark them out of scope.

---

## 1. Current State vs. Frontend Screens Map

Comparing [`docs/FRONTEND_SCREENS_MAP.md`](../FRONTEND_SCREENS_MAP.md) (48 planned screens across 9 modules) to the files present under `src/VelocityCredit.Ui/Pages/` and `src/VelocityCredit.AdminUi/Pages/`:

| Area | Status |
|------|--------|
| Auth (Login / Register / Forgot / Reset / Verify) | ✅ Complete |
| Dashboard | ✅ `Dashboard.razor` |
| Borrower onboarding / KYC | ✅ `BorrowerOnboarding.razor` |
| Loan products / EMI calculator / Apply / My loans / Loan detail / Repayment schedule | ✅ All present |
| Analytics (Upload / Viewer / Statement / Income / Expense / Savings) | ✅ All six pages present |
| AI (Credit assessment / Financial insights / Loan recommendations / Chatbot) | ✅ All four present |
| Payments (Pay EMI / History / Receipt / Success / Failed / Auto-debit / Disbursement status) | ✅ UI present, backend handlers are stubs (see [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md)) |
| Admin (Dashboard / Applications / KYC / AI / Disbursements / Reconciliation / Notifications / Users / Roles / Log Analyzer / Financial Statements) | ✅ Pages present, some backing endpoints stubbed (see [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md)) |

### UI items **not built**

| # | Missing UI | Why it matters |
|---|-----------|----------------|
| 1 | `Notifications.razor` at `/notifications` | Listed as module-8 screen 2 in the screens map. No way to view in-app notifications (detailed in [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md)) |
| 2 | Application Tracker timeline (`/my-loans/{loanId}/track` per the map) | Status-timeline tab exists inside `LoanDetail.razor`, but the dedicated full-page tracker is not built |
| 3 | Document preview / download UI | Uploaded docs cannot be visualised — see [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md) |
| 4 | `Profile.razor` / account settings page | The screens map includes account-settings screens (phone/email change, password change, address); currently only password change is via a controller with no dedicated UI |
| 5 | Notifications bell in `MainLayout.razor` | No unread-count indicator in the shell |

---

## 2. Supporting Code Polish

### 2.1 Token refresh — `TokenManager.cs` TODO (P1 polish)

`src/VelocityCredit.ApiClient/Authentication/Services/TokenManager.cs:97`:

```csharp
// TODO: Implement token refresh logic here if refresh token is available
```

Today, when the access token expires during a long manual-test session, the user is forced back to the login page. Implement silent refresh using the stored refresh token before attempting re-login.

### 2.2 Admin reconciliation file download (P2 polish)

`src/VelocityCredit.ApiClient/Services/AdminReconciliationApiClient.cs:107`:

```csharp
// TODO: Implement file download when export endpoint is fully wired
```

Depends on the corresponding admin handler (see [04 — Admin TODO Handlers §2.5](04_ADMIN_TODO_HANDLERS.md)).

### 2.3 `AuthenticationMessageHandler` (P2 polish)

A TODO exists for automatic retry of a request after a successful silent token refresh. Wire it once §2.1 lands.

---

## 3. What Remains to Implement

### 3.1 `/notifications` page (P2)

- New `Notifications.razor` in `VelocityCredit.Ui/Pages/` with MudList or MudTable rows.
- Calls `INotificationsApiClient.GetMineAsync(page, pageSize)`.
- Mark-as-read button → `PUT /notifications/{id}/read`.
- Filter chips: Unread / All / By type.

### 3.2 Application tracker (`/my-loans/{id}/track`) (P2)

- Full-page MudTimeline showing each status transition + actor + timestamp + notes.
- Read from `GetLoanStatusTimelineQuery` (already planned in the roadmap).
- Link from `LoanDetail.razor` → "View full tracker".

### 3.3 Document viewer component (P1 — needed to exercise KYC flow visually)

- See [03 — File Parsers & Document Download §2.4](03_FILE_PARSERS_AND_DOCUMENTS.md) for the detailed design.

### 3.4 Notification bell + unread count (P2)

- `MudBadge` wrapping a `MudIconButton` in `MainLayout.razor`.
- Polls `GET /notifications/unread-count` every 60s (or uses SignalR once added).

### 3.5 Profile / account-settings page (P2)

- New `AccountSettings.razor`:
  - Change password (existing API).
  - Change email (requires email verification of the new address — blocked on [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md)).
  - Update phone (verify via OTP — out of scope for prototype).

---

## 4. Workaround for manual testing **today**

- **Notifications:** view in the DB or via Aspire logs rather than in-app.
- **Application tracker:** use the "Status History" tab inside `LoanDetail.razor`.
- **Document preview:** take the word of the upload success response; no preview available.
- **Token refresh:** on expiry, log back in — each token lasts ~1 hour by default, long enough for a single test session.

---

## 5. Exit criteria (sign-off for this document)

- [ ] Either: (a) `/notifications`, application tracker, document preview pages shipped, **or** (b) each unbuilt screen is listed as "out of prototype scope" in `docs/testing/README.md`.
- [ ] `TokenManager.cs:97` TODO resolved **or** session-length expectations documented in testing doc 1.
- [ ] No page in the nav menu 404s against a missing route.

---

**Previous:** [06 — AI Configuration Readiness](06_AI_AND_CONFIGURATION.md) · **Next:** [08 — Manual Test Readiness Checklist](08_MANUAL_TEST_READINESS_CHECKLIST.md)
