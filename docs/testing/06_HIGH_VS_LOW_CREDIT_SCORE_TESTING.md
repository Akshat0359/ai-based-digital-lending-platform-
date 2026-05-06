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
| **Credit score (`/api/v1/ai/credit-score`)** | `GetCreditScoreQueryHandler` + `credit_scoring_v1.onnx` | Borrower profile (income, age, gender, employment type, existing EMI), the bureau CIBIL score (must be present and non-expired), the loan product + proposed EMI, and historical loans/applications already in the DB. The model output is then **post-hoc blended** with the CIBIL bureau score (see §1.1). |
| **Financial health (`/api/v1/ai/financial-health`)** | `GetFinancialHealthQueryHandler` + `financial_health_v3_rf_processed_input.onnx` | Borrower profile (DTI from `MonthlyIncome`/`ExistingEmiAmount`, age). |
| **Financial statement & savings analysis** | `FinancialStatementGenerator`, `GetSavingsAnalysisQueryHandler` | The uploaded CSV's transactions only. |
| **Anomaly detection** | `OnnxAnomalyDetectionService` + `anomaly_detection_v1.onnx` | Each parsed transaction's amount, channel, time-of-day, etc. |

**Implication:** to make one account look healthy and the other look risky
end-to-end, you need to set the **borrower profile and PAN** consistently
with the CSV you upload. The CSV alone moves the financial-statement /
anomaly numbers but not the CIBIL or credit-score outputs.

### 1.1 The CIBIL post-hoc blend

The training notebook
(`docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_1_Credit_Scoring_Model_Training.ipynb`)
**deliberately excludes** CIBIL from the model's feature vector to prevent
data leakage. Per the trainer:

> ⚠️ Credit_Score EXCLUDED from features to prevent data leakage —
> VelocityCredit *computes* a credit score from the model's output; the
> borrower's CIBIL score is not available as an input to the scoring
> model.

So the customer-facing **Velocity Score** is computed by combining the
LightGBM model output with the CIBIL score externally, in
`GetCreditScoreQueryHandler`:

```
cibil_prior   = clamp((900 − cibil) / 600, 0, 1)
final_p       = (1 − w) × model_p + w × cibil_prior
VelocityScore = (int)((1 − final_p) × 1000)
```

Where `w` is the blend weight, configurable per environment via
`AI:CreditScoring:CibilBlendWeight` in `appsettings.json` (default `0.5`).

| `w` | Behaviour | Use it for |
|---|---|---|
| `0.0` | Model-only — CIBIL ignored | A/B-style debugging when you want to see the raw model number |
| `0.5` | Balanced (default) | Production / regular manual testing |
| `1.0` | CIBIL-only — model output ignored | Verifying the bureau path in isolation |

When manually testing, you can change the weight in `appsettings.json` and
restart the API to see the score move without re-uploading anything else.

> Quick sanity check for the blend at default weight:
> - CIBIL **886** + model_p **0.10** ⇒ blended_p ≈ **0.062** ⇒ VelocityScore ≈ **938** (Low risk)
> - CIBIL **394** + model_p **0.10** ⇒ blended_p ≈ **0.472** ⇒ VelocityScore ≈ **528** (High risk)
> - CIBIL **394** + model_p **0.30** ⇒ blended_p ≈ **0.572** ⇒ VelocityScore ≈ **428** (High risk)

### 1.2 Notebook-aligned feature mapping (Issue #3)

Two .NET-side feature mappings used to disagree with the training pipeline
and have been corrected — knowing they exist makes manual testing easier:

- **`employment_stability` bins** now match `pd.cut([0, 1, 3, 7, 15, 100])`
  in the notebook: `<1→0`, `<=3→1`, `<=7→2`, `<=15→3`, `>15→4`. Previously
  the .NET mapper used `<1, <3, <5, <10, 10+`, which put a typical
  `SelfEmployed` borrower (3-yr proxy) in band **2** when training had
  them in band **1**. See `CreditScoringFeatureMapper.CategorizeEmploymentStability`.
- **`estimated_dti`** is now computed using the notebook formula
  `(ActiveTradeLines × ₹5,000) / MonthlyIncome` (capped at the notebook's
  training ceiling of 2.0), with the borrower's declared
  `(ExistingEmi + ProposedEmi) / Income` taken as a max-cross-check so the
  DTI risk-factor still triggers for borrowers whose self-declared EMI
  exceeds what tradelines alone would predict. The previous formula could
  produce DTI > 1 routinely — values the LightGBM trees never saw at
  train time — and was the single biggest reason low-credit-score
  Account B used to get **954/1000** before this change. See
  `GetCreditScoreQueryHandler.ComputeNotebookAlignedDti`.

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
- **Salaried** ⇒ employment-stability band **1** (3-yr proxy in
  `EstimateEmploymentTenureYears`, mapped via the notebook's
  `pd.cut([0,1,3,7,15,100])` bins — see §1.2), which the LightGBM model
  rewards.
- **Female + age 35** ⇒ `gender_encoded = 1`, `age_band = 2` — the model's
  central distribution.
- **CIBIL 886** ⇒ blend prior ≈ 0.023, so the post-hoc CIBIL blend keeps
  the final default probability low even if the model output drifts (see
  §1.1).

### 3.3 Run the bureau check (usually automatic)

When you click **Submit Profile** on `/onboarding/kyc`, the API auto-fires a
bureau check via the `AutoBureauCheckOnProfileCreated` feature flag (default
**ON** — see `appsettings.json` → `Features:AutoBureauCheckOnProfileCreated`).
For PAN `WTUPW7658F` the mock service returns CIBIL **886** and caches it for
`BureauOptions.CacheValidityDays` (default 30 days). Open `/dashboard` (or
**Profile → CIBIL Score**) and confirm the score is already populated — no
manual step needed.

Fallback paths (only if the auto trigger is disabled or skipped):

- The bank-statement upload step (§3.4) re-tries the same call as a safety
  net via `AutoBureauCheckOnStatement` (also default **ON**).
- You can always run it manually from `/dashboard` or via `POST
  /api/v1/borrower/bureau-check`. Without a CIBIL score on file the
  credit-score endpoint refuses to run.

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

> **Where in the UI?** All three Borrower-side AI assessments live under
> the sidebar **AI Insights** group (icon: 🧠 *Psychology*) on the
> Borrower portal:
>
> | Assessment | Route | Sidebar entry |
> |---|---|---|
> | Credit score | `/ai/credit-score` | **AI Insights → Credit Assessment** |
> | Financial health / insights | `/ai/insights` | **AI Insights → Financial Insights** |
> | Anomaly detection | (none — auto-runs) | View on `/analytics/{logId}/statement` |
>
> The credit-score page is rendered by `CreditAssessment.razor`; submit
> the form to call `POST /api/v1/ai/credit-score` under the hood.

- **Credit score** — open **AI Insights → Credit Assessment**
  (`/ai/credit-score`) and click **Get AI Credit Score**, or call
  `POST /api/v1/ai/credit-score` directly. Pass any active loan product
  and a modest proposed EMI (e.g. ₹15,000 on a ₹500,000 / 36-month
  personal loan). Expected at the default `CibilBlendWeight = 0.5`:
  - `VelocityScore` ≈ 850–950
  - `RiskLevel` ∈ {`Low`, `Medium`} (boundaries: <0.15 ⇒ Low, <0.35 ⇒
    Medium, <0.60 ⇒ High, ≥0.60 ⇒ VeryHigh — see
    `CreditAssessment.DeriveRiskLevel`)
  - `ApprovalProbability` high; few risk factors emitted by
    `RiskFactorDeriver`
  - **Server log line** `Credit score blend: model_p=…, cibil=886,
    weight=0.50, blended_p=…` confirms the blend ran.
- **Financial health** — open **AI Insights → Financial Insights**
  (`/ai/insights`), or call `GET /api/v1/ai/financial-health/{borrowerId}`.
  With DTI ≈ 0.067 and age 35, the v3 model returns a `DelinquencyProbability`
  comfortably under `HealthyMax = 0.10`, mapping to **`Healthy`**.
- **Anomaly detection** — runs automatically as a subscriber after upload;
  inspect on `/analytics/{logId}/statement` (Anomalies tab) or via the
  analytics anomaly endpoint. Expect an empty / short list.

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
  proposed EMI, well above `RiskFactorDeriver`'s 0.40 trigger. The handler
  takes the larger of `(ExistingEmi+ProposedEmi)/Income` and the
  notebook's `(ActiveTradeLines × ₹5,000)/Income` (see §1.2), so the
  declared burden still drives the DTI signal here even with no on-file
  tradelines.
- **`SelfEmployed`** + **age < 25** push two ONNX features to the riskier
  bands (`age_band = 0`, `employment_stability = 1` under the new
  notebook-aligned bins).
- **`Male` + age band 0** lines up with the model's higher default
  prevalence segment.
- **CIBIL 394** ⇒ blend prior ≈ 0.843, so even if the LightGBM model
  drifts toward an optimistic prediction, the post-hoc CIBIL blend
  (§1.1) drags the final default probability up. This is the fix for the
  earlier regression where Account B was scoring 954/1000 despite a poor
  bureau signal.

### 4.3 Run the bureau check (usually automatic)

As with Account A, clicking **Submit Profile** on `/onboarding/kyc`
auto-fires `POST /api/v1/borrower/bureau-check` for you when the
`AutoBureauCheckOnProfileCreated` feature flag is on (default). For PAN
`XMYPP3105O` the mock service returns CIBIL **394** and caches it. The
upload step (§4.4) is also a fallback trigger via
`AutoBureauCheckOnStatement`.

Run it manually only if both feature flags are disabled or the auto trigger
was skipped — without a CIBIL score the credit-score endpoint will return
*"CIBIL score is not available."*.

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

> Same screens as §3.5: open **AI Insights → Credit Assessment**
> (`/ai/credit-score`) and **AI Insights → Financial Insights**
> (`/ai/insights`) on the Borrower portal. Anomaly results appear under
> `/analytics/{logId}/statement`.

- **Credit score** — same screen / same endpoint. With DTI clamped to the
  notebook's trained range, age band 0, and the CIBIL score of 394 already
  on the borrower (blend prior ≈ 0.843 at the default
  `CibilBlendWeight = 0.5`):
  - `VelocityScore` ≈ 200–500 (was ~954 before the Issue #3 fix)
  - `RiskLevel` ∈ {`High`, `VeryHigh`}
  - `RiskFactorDeriver` will emit `HighDti`, `LowIncome`, `YoungAge`, and
    likely `NoCreditHistory`/`InsufficientCollateral` factors.
  - `ApprovalProbability` low.
  - **Server log line** `Credit score blend: model_p=…, cibil=394,
    weight=0.50, blended_p=…` lets you verify the bureau signal landed in
    the blend. Setting `AI:CreditScoring:CibilBlendWeight = 0.0` and
    re-running shows the raw model probability for comparison; restoring
    it to `0.5` brings the blended Velocity Score back down.
- **Financial health** — **AI Insights → Financial Insights**
  (`/ai/insights`). DTI ≈ 0.51 + age 22 push the model output above
  `AtRiskMax = 0.50`, mapping to **`Critical`**.
- **Anomaly detection** — expect several `Medium`/`High` anomaly entries
  visible on `/analytics/{logId}/statement` and on the dashboard.

---

## 5. Side-by-side checklist

Run these checks after both uploads to confirm the two accounts diverge as
expected.

- [ ] `/dashboard` — Account A shows green health badge, Account B shows
      red.
- [ ] **CIBIL score widget** — A: 886. B: 394.
- [ ] **Velocity score widget** — A in Low/Medium risk band, B in High/
      VeryHigh.
- [ ] **CIBIL blend log** — `Credit score blend: …` Information lines are
      present in the API log for both accounts and the `cibil` field
      matches the borrower's bureau score.
- [ ] **Blend toggle** — set `AI:CreditScoring:CibilBlendWeight = 0.0` in
      `appsettings.json`, restart the API, re-run B's credit score. The
      VelocityScore should rise (model-only) and the log line should show
      `weight=0.00`. Restore to `0.5` after testing.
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
