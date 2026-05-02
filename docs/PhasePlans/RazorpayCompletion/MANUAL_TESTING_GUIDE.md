# Razorpay Completion — Manual Testing Guide

> Companion to `01-OVERVIEW_AND_DOMAIN.md` … `04-CROSS_CUTTING_CONCERNS.md`.
> Use this guide for end-to-end manual verification before sign-off. Automated
> coverage lives in `tests/VelocityCredit.UnitTests` and
> `tests/VelocityCredit.IntegrationTests`; this document covers the bits that
> require a live Razorpay sandbox.

---

## 0. Prerequisites

| Tool | Why | Notes |
|---|---|---|
| .NET SDK 10.0.201 | Build/run | `global.json` pins the version |
| SQL Server (LocalDB or container) | Persistence | Connection in `appsettings.Development.json` |
| Razorpay sandbox account | Test-mode keys, signed webhooks | https://dashboard.razorpay.com (free signup) |
| `ngrok` (or any HTTPS tunnel) | Razorpay must reach your dev host for webhooks | https://ngrok.com/download |
| `curl` / Insomnia / Postman | Direct API hits | Optional |

### 0.1 Get Razorpay Test credentials

1. Sign up at <https://dashboard.razorpay.com/signup> with a real email.
2. After verification, ensure the top-right toggle is **Test Mode**
   (Live Mode requires KYC and is **not** needed for this guide).
3. Open **Account & Settings → API Keys → Generate Test Key**.
4. You will see exactly once a `Key Id` (`rzp_test_xxxxxxxxxxxxxx`) and a
   `Key Secret` (32-char hex). Copy both immediately.
5. Open **Account & Settings → Webhooks → Add New Webhook**:
   - URL: `https://<your-ngrok-subdomain>.ngrok.io/api/v1/webhooks/razorpay`
   - Secret: any strong random string (you will paste the same value into
     `Razorpay:WebhookSecret`).
   - Active Events (minimum): `payment.captured`, `payment.failed`,
     `refund.processed`, `subscription.charged`, `subscription.completed`,
     `subscription.cancelled`, `subscription.paused`, `subscription.resumed`,
     `payment.dispute.created`, `payment.dispute.won`, `payment.dispute.lost`,
     `mandate.confirmed`, `mandate.cancelled`, `settlement.processed`.
6. Save. Razorpay shows the webhook id; keep the secret safe.

### 0.2 Configure secrets

Use `dotnet user-secrets` (does **not** commit to git). From the repo root:

```bash
dotnet user-secrets --project src/VelocityCredit.Api set Razorpay:Mode "Sandbox"
dotnet user-secrets --project src/VelocityCredit.Api set Razorpay:KeyId "rzp_test_xxxxxxxxxxxxxx"
dotnet user-secrets --project src/VelocityCredit.Api set Razorpay:KeySecret "<32 char hex>"
dotnet user-secrets --project src/VelocityCredit.Api set Razorpay:WebhookSecret "<the secret you set in dashboard>"

dotnet user-secrets --project src/VelocityCredit.AdminApi set Razorpay:Mode "Sandbox"
dotnet user-secrets --project src/VelocityCredit.AdminApi set Razorpay:KeyId "rzp_test_xxxxxxxxxxxxxx"
dotnet user-secrets --project src/VelocityCredit.AdminApi set Razorpay:KeySecret "<32 char hex>"
dotnet user-secrets --project src/VelocityCredit.AdminApi set Razorpay:WebhookSecret "<the secret you set in dashboard>"
```

> **Never** put real keys into `appsettings.json` or commit them. The repo's
> `appsettings.json` deliberately ships `Razorpay:KeyId = ""` so options
> validation fails loudly on first run if you forget.

### 0.3 Database & migrations

```bash
dotnet ef database update \
  --project src/VelocityCredit.Infrastructure \
  --startup-project src/VelocityCredit.Api
```

The Phase 04 migration `AdjustDisputeResolutionLength` widens
`Disputes.Resolution` to 512 chars.

### 0.4 Run

```bash
# Terminal 1 — borrower API + webhooks
dotnet run --project src/VelocityCredit.Api

# Terminal 2 — admin API
dotnet run --project src/VelocityCredit.AdminApi

# Terminal 3 — webhooks reverse tunnel
ngrok http 5001    # or whichever port the Api uses
```

Update the Razorpay webhook URL to the new ngrok URL each time you restart
the tunnel (free ngrok hostnames change between runs).

---

## 1. §27.1 — Logging redaction

| Step | Expected |
|---|---|
| Send a malformed JSON to `POST /api/v1/webhooks/razorpay` (e.g. `'{"foo":` ) | At log level `Debug` you see `"Razorpay webhook body rejected as malformed: …"` with `card`, `vpa`, `bank_account`, `KeySecret`, `WebhookSecret` keys replaced by `***REDACTED***` |
| Inject a webhook with a `card.number` field | Dispatcher must redact card numbers in any preview log |
| Set log level to `Information` | The redaction call disappears (the call site is wrapped in `_logger.IsEnabled(LogLevel.Debug)` so production never pays the cost) |

Unit-test fence: `RazorpayLogRedactorTests`.

---

## 2. §27.2 — Webhook body cap (413)

```bash
# 65 KB body (default cap is 64 KB)
head -c 66560 /dev/urandom | base64 \
  | curl -i -X POST -H 'Content-Type: application/json' \
    --data-binary @- \
    https://<ngrok>/api/v1/webhooks/razorpay
```

Expected: `HTTP/1.1 413 Payload Too Large` returned **before** HMAC
verification (the bounded reader trips first). No record persisted.

---

## 3. §27.3 — Dispute resolution length

In **Admin Portal → Disputes → Resolve**, paste a 600-char resolution note.
Expected: 512 chars retained, save succeeds (was 500 before Phase 04).

---

## 4. §27.4 — Refund 4-eyes / dual-approval

Default threshold: ₹50,000 (configurable via
`Razorpay:RefundDualApprovalThresholdRupees`). Setting it to **0 disables**
the requirement (handler short-circuits).

| Refund amount | `SecondaryApproverId` | Outcome |
|---|---|---|
| ₹49,999 | omitted | ✅ proceeds |
| ₹50,000 | omitted | ❌ `Refunds of ₹50,000.00 require a second approver…` |
| ₹50,000 | == initiator's user id | ❌ `SecondaryApproverId must be a different admin from the initiator (4-eyes rule).` |
| ₹50,000 | another admin's id | ✅ proceeds, audit log records both ids |
| Threshold = 0 | (any) | ✅ proceeds without requiring approver |

Endpoint: `POST /api/v1/admin/payments/{paymentId}/refund`.

---

## 5. §27.6 — Admin rate limiting

While the AdminApi is running:

```bash
for i in $(seq 1 200); do
  curl -s -o /dev/null -w "%{http_code}\n" \
    -H "Authorization: Bearer <token>" \
    https://<ngrok-admin>/api/v1/admin/payments
done | sort | uniq -c
```

Expected: a burst of `200`s capped at the configured `PermitLimit`; the rest
return `429 Too Many Requests`. Try the same with **no** `Authorization`
header — anonymous calls must also receive `429` (the limiter runs *before*
authorization, otherwise the abuse-bounding intent is defeated).

---

## 6. §28 — Reconciliation (payments + disputes lanes)

1. In Admin Portal trigger **Reconciliation → Run for last 7 days**.
2. The report should contain *two* lanes:
   - **Payments lane** — same as before.
   - **Disputes lane** — rows with `RazorpaySettlementId` prefixed
     `chargeback:adj_xxx` or `dispute:disp_xxx`. Open/Lost disputes without a
     matching chargeback adjustment surface as `MissingInRazorpay`.
3. Until the real Razorpay Adjustments API is wired,
   `IRazorpayChargebackSource` is a stub (returns 0). The lane therefore
   reports each Open/Lost dispute as `MissingInRazorpay` — that is the
   correct behaviour for a stub-driven engine.

---

## 7. §30.2 — Distributed tracing

Run with the OTel exporter pointed at a local Jaeger:

```bash
export OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
docker run -d -p 16686:16686 -p 4317:4317 jaegertracing/all-in-one:latest
```

Trigger a payment flow. In Jaeger you should see, for one webhook delivery:

- `webhook.dispatch` (root)
  - `webhook.persist`
  - `webhook.handle.payment.captured`
- A **single** Razorpay HttpClient client span (from
  `AddHttpClientInstrumentation`), enriched with `razorpay.endpoint`,
  `razorpay.method`, `razorpay.api.span`, and `razorpay.status` tags. Earlier
  code created a duplicate `Client` span; the dedup is a Phase 04 fix.

---

## 8. §30.4 — Health checks

```bash
curl https://<ngrok>/health/razorpay
```

Expected JSON: `{"status":"Healthy", "checks":[{"name":"razorpay", ...}], ...}`.

| Scenario | Expected |
|---|---|
| Valid Sandbox `rzp_test_*` key | `Healthy` |
| Mode = Live but key starts with `rzp_test_` | `Degraded` (key prefix mismatch — never makes a real call) |
| `Razorpay:KeyId = ""` | options validator fails before app starts |
| Razorpay returns `5xx` to ping | `Unhealthy` |
| Repeated probes within `HealthCheckCacheSeconds` (default 30) | only **one** outbound call (cache hit) |
| Rotate `KeyId`/`Mode`/`BaseUrl` via secrets reload | next probe **always** re-hits Razorpay (fingerprint invalidates the cache) |

Unit-test fence: `RazorpayHealthCheckTests` including
`*_Should_Invalidate_Cache_When_Options_Fingerprint_Changes`.

---

## 9. UI smoke checklist

| Page | Verify |
|---|---|
| Borrower Portal → Pay EMI | Razorpay Checkout opens, success returns to `/payments/{id}` with status `Captured` |
| Borrower Portal → Foreclose | Receipt shows `vc-foreclosure-…` |
| Admin Portal → Refunds | Dual-approval modal renders when amount ≥ threshold |
| Admin Portal → Disputes | 512-char resolution accepted |
| Admin Portal → Reconciliation | Disputes lane visible; chargeback rows separated |
| Admin Portal → Health | `/health/razorpay` panel green; `/health/ready` green |

---

## 10. Cleanup

- Set `Razorpay:Mode = "Mock"` in user-secrets to disable outbound calls
  while running cross-feature regression tests.
- Delete the test webhook from the Razorpay dashboard once finished.
- Rotate the `WebhookSecret` for any teammate handover.

> Found a gap not covered above? Update this document in the same PR — Phase
> 04 §31.4 explicitly requires the manual testing guide to evolve alongside
> the code.
