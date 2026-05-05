# Testing High vs Low Credit Score Scenarios

This guide walks you through reproducing **two end-to-end test accounts** — one
that yields a *high credit score / healthy* outcome and one that yields a
*low credit score / risky* outcome — using the existing sample CSVs:

- **High-score account** → `samples/transactions/03_positive_sbi_recurring_patterns.csv`
- **Low-score account** → `samples/transactions/11_positive_yearly_low_credit_score.csv`

Use **two separate borrower accounts** (different email + PAN). All inputs
below are deterministic so both accounts can be re-run from a clean DB any
number of times.

> Companion docs:
> - `docs/testing/01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md` — how to
>   register, log in, and obtain a JWT.
> - `docs/testing/02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md` — what
>   the analytics pages display after upload.
> - `docs/testing/03_AI_FEATURES_AND_CHATBOT_TESTING.md` — how to invoke
>   credit score, financial health, and anomaly detection.
> - `samples/transactions/README.md` — the parser-side contract for each CSV.

---

## 1. What actually drives the credit score

Before you start, it helps to know which inputs each AI module reads. The
upload page is **not** the only input — it is one of three.

| Module | Implemented in | Reads from |
|---|---|---|
| **Bureau / CIBIL score** | `MockBureauService` | The borrower's **PAN number only**. Same PAN ⇒ same score forever (deterministic clipped Gaussian, mean 720, σ 80, clamped to [300, 900]). |
| **Credit score (`/api/v1/ai/credit-score`)** | `GetCreditScoreQueryHandler` + `credit_scoring_v1.onnx` | Borrower profile (income, age, gender, employment type, existing EMI), the bureau CIBIL score (must be present and non-expired), the loan product + proposed EMI, and historical loans/applications already in the DB. |
| **Financial health (`/api/v1/ai/financial-health`)** | `GetFinancialHealthQueryHandler` + `financial_health_v3_rf_processed_input.onnx` | Borrower profile (DTI from `MonthlyIncome`/`ExistingEmiAmount`, age). |
| **Financial statement & savings analysis** | `FinancialStatementGenerator`, `GetSavingsAnalysisQueryHandler` | The uploaded CSV's transactions only. |
| **Anomaly detection** | `OnnxAnomalyDetectionService` + `anomaly_detection_v1.onnx` | Each parsed transaction's amount, channel, time-of-day, etc. |

**Implication:** to make one account look healthy and the other look risky
end-to-end, you need to set the **borrower profile and PAN** consistently
with the CSV you upload. The CSV alone moves the financial-statement /
anomaly numbers but not the CIBIL or credit-score outputs.

---

## 2. Two PANs that produce a deterministic CIBIL score

These PANs are valid in the format `^[A-Z]{5}[0-9]{4}[A-Z]$` and have been
verified end-to-end against `MockBureauService.ComputeScore`. They are stable
across restarts and CI runs.

| Use for | PAN | Expected CIBIL score | Bureau bucket |
|---|---|---|---|
| **High-score account** | `WTUPW7658F` | **886** | Excellent |
| **High-score (alternate)** | `DGDTU3442D` | 867 | Excellent |
| **Low-score account** | `XMYPP3105O` | **394** | Poor |
| **Low-score (alternate)** | `XSKHF7615Z` | 457 | Poor |

You can verify these yourself with the formula in
`src/VelocityCredit.Infrastructure/Bureau/MockBureauService.cs` (`DeriveUnit`
+ Box–Muller). To pick your own, just keep generating PANs and call
`MockBureauService.ComputeScore` from a unit test until you land in the
desired band.

> Aadhaar is hashed in the handler and never used for scoring, so any valid
> 12-digit number works; we use repeating digits below for clarity.

---

## 3. Account A — High credit score scenario

### 3.1 Register and log in

1. Open the Borrower UI at `/register`.
2. Sign up with an email you will only use for this account
   (e.g. `velocity.high.score@example.com`).
3. Log in.

### 3.2 Create the borrower profile

Navigate to **Borrower → Onboarding** (or `POST /api/v1/borrower`) and
submit the following values:

| Field | Value |
|---|---|
| First name | `Asha` |
| Last name | `Iyer` |
| Date of birth | `1990-04-12` (~35 yrs → age band 1) |
| Gender | `Female` |
| **PAN** | **`WTUPW7658F`** |
| Aadhaar | `123412341234` |
| Phone | `+919900112233` |
| Email | (your registration email) |
| Address line 1 | `12 MG Road` |
| City | `Bengaluru` |
| State | `Karnataka` |
| PIN | `560001` |
| Employment type | `Salaried` |
| Employer | `Wipro Ltd.` |
| **Monthly income** | **`120000`** (₹1.2 L) |
| **Existing EMI amount** | **`8000`** |

Why these values:
- **High monthly income + low existing EMI** ⇒ low DTI when a loan is
  proposed (well under the `0.4` threshold used by `RiskFactorDeriver`).
- **Salaried** ⇒ employment-stability band 1 (3-yr proxy in
  `EstimateEmploymentTenureYears`), which the LightGBM model rewards.
- **Female + age 35** ⇒ `gender_encoded = 1`, `age_band = 2` — the model's
  central distribution.

### 3.3 Run the bureau check

From `/dashboard` or via `POST /api/v1/borrower/bureau-check`, click **Run
Bureau Check**. The mock service will return a CIBIL score of **886** (cached
for `BureauOptions.CacheValidityDays`, default 30 days). Confirm it shows
under **Profile → CIBIL Score**. Without this step the credit-score
endpoint refuses to run.

### 3.4 Upload the bank statement

1. Go to `/analytics/upload`.
2. Pick `samples/transactions/03_positive_sbi_recurring_patterns.csv`.
3. Optionally select **State Bank of India** as the bank hint.
4. Click **Upload & Analyse**.

Expected outcomes (verifiable on `/analytics/{logId}/statement` and
`/analytics/{logId}/savings`):

| Metric | Expected for file 03 |
|---|---|
| Parse status | `Parsed` |
| Records | 27 (3 months × 9 recurring) |
| Bank detected | `State Bank of India` |
| Total income | ₹180,000 |
| Total expenses | ~₹128,000 |
| Net savings | **positive** (~₹52,000) |
| Savings rate | ~28 % → category **`Good`** (≥ 20 %) |
| Recurring transactions | All 9 monthly fixtures flagged as recurring |
| Anomaly assessments | None flagged as `High` (clean discretionary mix) |

### 3.5 Run the AI assessments

- **Credit score** — `POST /api/v1/ai/credit-score` (or the **AI → Credit
  Score** page). Pass any active loan product and a modest proposed EMI
  (e.g. ₹15,000 on a ₹500,000 / 36-month personal loan). Expected:
  - `VelocityScore` ≈ 800–950
  - `RiskLevel` ∈ {`Low`, `Medium`} (boundaries: <0.15 ⇒ Low, <0.35 ⇒
    Medium, <0.60 ⇒ High, ≥0.60 ⇒ VeryHigh — see
    `CreditAssessment.DeriveRiskLevel`)
  - `ApprovalProbability` high; few risk factors emitted by
    `RiskFactorDeriver`
- **Financial health** — `GET /api/v1/ai/financial-health/{borrowerId}`.
  With DTI ≈ 0.067 and age 35, the v3 model returns a `DelinquencyProbability`
  comfortably under `HealthyMax = 0.10`, mapping to **`Healthy`**.
- **Anomaly detection** — runs automatically as a subscriber after upload;
  inspect via the analytics anomaly endpoint. Expect an empty / short list.

---

## 4. Account B — Low credit score scenario

Use a **different email** and a different PAN — do not reuse Account A's
identity.

### 4.1 Register and log in

Sign up with a new address, e.g. `velocity.low.score@example.com`, and log
in.

### 4.2 Create the borrower profile

| Field | Value |
|---|---|
| First name | `Rahul` |
| Last name | `Verma` |
| Date of birth | `2002-09-21` (~22 yrs → age band 0) |
| Gender | `Male` |
| **PAN** | **`XMYPP3105O`** |
| Aadhaar | `987698769876` |
| Phone | `+919900445566` |
| Email | (your registration email) |
| Address line 1 | `45 Lake View` |
| City | `Hyderabad` |
| State | `Telangana` |
| PIN | `500032` |
| Employment type | `SelfEmployed` |
| Employer | (leave blank) |
| **Monthly income** | **`35000`** (₹35 K) |
| **Existing EMI amount** | **`18000`** |

Why these values:
- **Low income + high existing EMI** ⇒ DTI ≈ `0.51` even before the
  proposed EMI, well above `RiskFactorDeriver`'s 0.40 trigger.
- **`SelfEmployed`** + **age < 25** push two ONNX features to the riskier
  bands (`age_band = 0`, `employment_stability = 1`).
- **`Male` + age band 0** lines up with the model's higher default
  prevalence segment.

### 4.3 Run the bureau check

`POST /api/v1/borrower/bureau-check` will return CIBIL **394** for
`XMYPP3105O`. The credit-score endpoint requires this step before it will
score; without it you will get *"CIBIL score is not available."*.

### 4.4 Upload the bank statement

1. Go to `/analytics/upload`.
2. Pick `samples/transactions/11_positive_yearly_low_credit_score.csv`.
3. Optionally select **HDFC Bank** as the bank hint.
4. Click **Upload & Analyse**.

> File 11 contains 111 rows across the full year 2025 with low/declining
> savings, NACH-return charges, online-gaming spend, and one-off shopping
> spikes. The upload runs more work than file 03 (84 unique descriptions vs
> 9), so allow up to ~30 s. If the snackbar shows
> *"Upload is taking longer than expected and the request timed out"*, wait
> a few seconds and refresh **Recent Uploads** — the row will appear with
> the correct `Parsed` status (the server completes the work even when the
> client has stopped waiting). The new per-step server logs added in this
> repo (`Upload pipeline starting`, `Categorization complete`,
> `Financial statement generated`, `Upload pipeline completed`) tell you
> exactly which stage is running.

Expected outcomes:

| Metric | Expected for file 11 |
|---|---|
| Parse status | `Parsed` |
| Records | 111 |
| Bank detected | `HDFC Bank` |
| Total income | ~₹476,000 |
| Total expenses | ~₹478,500 |
| Net savings | **negative** (~−₹2,500) |
| Savings rate | ~−0.5 % → category **`Negative`** (the bottom bucket) |
| Income stability score | ~75 (12-month coverage with consistent salary) |
| Recurring | EMI / SIP / rent flagged; gaming spend not |
| Anomalies | Several flagged (NACH RETURN CHARGE entries; large one-off shopping debits) |

### 4.5 Run the AI assessments

- **Credit score** — same endpoint. With DTI ≈ 0.51, age band 0, and the
  CIBIL score of 394 already on the borrower:
  - `VelocityScore` ≈ 200–450
  - `RiskLevel` ∈ {`High`, `VeryHigh`}
  - `RiskFactorDeriver` will emit `HighDti`, `LowIncome`, `YoungAge`, and
    likely `NoCreditHistory`/`InsufficientCollateral` factors.
  - `ApprovalProbability` low.
- **Financial health** — DTI ≈ 0.51 + age 22 push the model output above
  `AtRiskMax = 0.50`, mapping to **`Critical`**.
- **Anomaly detection** — expect several `Medium`/`High` anomaly entries
  visible on the dashboard.

---

## 5. Side-by-side checklist

Run these checks after both uploads to confirm the two accounts diverge as
expected.

- [ ] `/dashboard` — Account A shows green health badge, Account B shows
      red.
- [ ] **CIBIL score widget** — A: 886. B: 394.
- [ ] **Velocity score widget** — A in Low/Medium risk band, B in High/
      VeryHigh.
- [ ] `/analytics/{logId}/statement` — A net savings positive; B negative.
- [ ] `/analytics/{logId}/savings` — A category `Good`, B category
      `Negative`.
- [ ] **Loan application flow** — submit the same loan amount/tenure for
      both. A is approved (or pending admin review); B is auto-rejected /
      flagged for review thanks to risk factors.

If any of those does not match, check the server logs first — the new
upload-pipeline diagnostics emit one Information entry per step
(`parse / categorize / recurrence / statement / save / publish`) plus
duration. Failures inside AI subscribers are now logged at **Error** level
(see `UploadTransactionLogCommandHandler`), so feature-mismatch / ONNX /
HTTP exceptions surface in the operator log even though they do not fail
the upload.

---

## 6. Tearing down between runs

Both PANs above re-issue the same CIBIL score every time, so deleting the
borrower row alone is enough; the next bureau check will return the same
value. Transaction logs and assessments cascade with the borrower (soft
delete) — see the data-access notes in `docs/DATABASE_GUIDE.md`.
