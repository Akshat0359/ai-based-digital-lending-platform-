# Phase 4: AI Features — Overview & ML Model Specifications

> **Purpose:** This document expands Phase 4 of the PROJECT_ROADMAP into an exhaustive, implementation-ready specification. It covers every ML model, dataset, training pipeline, ONNX export, and India-specific preprocessing needed for the AI Features module — providing enough detail for a developer to implement the entire AI module without ambiguity.
>
> **Audience:** Developers, ML engineers, architects, and code reviewers working on Velocity Credit.
>
> **Prerequisite:** Phase 3 (Payments & Financial Analysis) must be complete. This document assumes the domain entities (`Loan`, `Emi`, `Borrower`, `LoanApplication`, `Payment`, `TransactionLog`, `FinancialStatement`), CQRS patterns, Razorpay integration, and bank statement parsing from Phases 2–3 are in place.

---

## Document Index

| # | File | Contents |
|---|------|----------|
| 1 | **01-OVERVIEW_AND_ML_MODELS.md** (this file) | Executive Summary, Sub-Phase Breakdown, ML Model Specifications, Datasets, Training Pipelines, ONNX Export, India-Specific Preprocessing, Benchmark Targets |
| 2 | [02-DOMAIN_AND_APPLICATION.md](02-DOMAIN_AND_APPLICATION.md) | Domain Entities, Enums, Value Objects, Domain Rules, CQRS Handlers, Validators, DTOs, Service Interfaces |
| 3 | [03-INFRASTRUCTURE_AND_INTEGRATION.md](03-INFRASTRUCTURE_AND_INTEGRATION.md) | ONNX Runtime Integration, Semantic Kernel Chatbot, DI Registration, Configuration, Feature Mappers, Model Registry |
| 4 | [04-API_AND_FRONTEND.md](04-API_AND_FRONTEND.md) | API Endpoints, Controllers, Admin API, 5 Frontend Screens, UX Flows |
| 5 | [05-CROSS_CUTTING_CONCERNS.md](05-CROSS_CUTTING_CONCERNS.md) | Security, Testing Strategy, Performance, Observability, Corner Cases, Recommendations, Implementation Order, Glossary |

---

## Table of Contents (This File)

1. [Executive Summary](#1-executive-summary)
2. [Sub-Phase Breakdown](#2-sub-phase-breakdown)
3. [Sub-Phase 4.1 — Credit Scoring Model](#3-sub-phase-41--credit-scoring-model)
4. [Sub-Phase 4.2 — Loan Recommendation Model](#4-sub-phase-42--loan-recommendation-model)
5. [Sub-Phase 4.3 — AI Chatbot (Semantic Kernel)](#5-sub-phase-43--ai-chatbot)
6. [Sub-Phase 4.4a — Spending Anomaly Detection Model](#6-sub-phase-44a--spending-anomaly-detection-model)
7. [Sub-Phase 4.4b — Financial Health Classification Model](#7-sub-phase-44b--financial-health-classification-model)
8. [India-Specific Dataset Preprocessing](#8-india-specific-dataset-preprocessing)
9. [ONNX Export Procedures & Gotchas](#9-onnx-export-procedures--gotchas)
10. [Benchmark Targets Summary](#10-benchmark-targets-summary)

---

## 1. Executive Summary

Phase 4 adds **AI-powered intelligence** to Velocity Credit, transforming it from a rule-based lending platform into one that uses machine learning for credit assessment, product recommendations, spending anomaly detection, financial health classification, and conversational assistance. All ML models are trained in Python (Google Colab notebooks), exported to ONNX format, and served in-process via .NET ONNX Runtime — no external ML service dependencies.

### What Phase 4 Delivers

| Capability | Description |
|---|---|
| **AI Credit Scoring** | LightGBM binary classifier predicting loan default probability from borrower profile + financial data → VelocityCredit Score (0–1000) with risk level and SHAP explanations |
| **Loan Product Recommendations** | XGBoost multi-class classifier recommending optimal loan products (Personal/Business/Education/Emergency) based on borrower financial profile |
| **AI Chatbot** | Semantic Kernel + GPT-5.4-nano conversational assistant with function-calling plugins for loan inquiries, eligibility checks, EMI calculations, and FAQ |
| **Spending Anomaly Detection** | Isolation Forest + XGBoost ensemble detecting anomalous transactions in borrower spending patterns, with per-transaction SHAP explanations for RBI compliance |
| **Financial Health Classification** | Random Forest binary classifier with isotonic calibration → 3-class health (Healthy/AtRisk/Critical) derived from calibrated default probability, with SHAP-based recommendations |
| **5 New UI Screens** | Credit Assessment, Loan Recommendations, Chatbot Widget, Chatbot Full Page, Financial Insights Dashboard |
| **Admin AI Dashboard** | Model performance metrics, accuracy monitoring, and retraining status for loan officers |

### What Phase 4 Does NOT Include

- Razorpay payment processing (Phase 3 — prerequisite)
- Bank statement parsing and financial statement generation (Phase 3 — prerequisite)
- Admin panel enhancement beyond AI dashboard (Phase 5)
- User profile management and 2FA (Phase 6)
- Real-time model retraining pipeline (future — post-Phase 6)
- Vector database for RAG (future — in-memory FAQ for prototype)

### Key Architectural Decisions

| Decision | Rationale |
|---|---|
| **ONNX Runtime (in-process)** over Azure ML or external API | Zero network latency (<10ms inference), no cloud dependency, data stays in-process (GDPR/privacy compliant), free (open source) |
| **Singleton InferenceSession** | ONNX `InferenceSession` is expensive to create but thread-safe for concurrent `Run()` calls — register as Singleton in DI |
| **SHAP explainability** for all models | RBI mandates transparency in AI-assisted lending decisions; SHAP provides per-prediction feature attribution |
| **Semantic Kernel** over raw OpenAI SDK | Function-calling orchestration, plugin architecture, MediatR integration — reuses existing CQRS handlers as chatbot tools |
| **GPT-5.4-nano** (production) + Ollama (dev) | Best cost-to-quality ratio (~$290/month at 100K conversations); local Ollama for zero-cost development |
| **Binary-first modeling** (4.4b) | Train on real binary outcome (delinquency), then derive 3-class health from calibrated probability — avoids circular labeling |
| **Chronological train/test split** (4.4a) | Simulates production deployment (train on past, test on future) — more realistic than random splits |

---

## 2. Sub-Phase Breakdown

```
Phase 4: AI Features
├── 4.1  Credit Scoring         → credit_scoring_v1.onnx
│        (LightGBM binary classifier, CreditRiskModelling CIBIL dataset)
├── 4.2  Loan Recommendations   → loan_recommendation_v1.onnx
│        (XGBoost multi-class, Lending Club dataset → India-preprocessed)
├── 4.3  AI Chatbot             → No ONNX (Semantic Kernel + OpenAI API)
│        (Function calling plugins, in-memory FAQ RAG)
├── 4.4a Anomaly Detection      → anomaly_detection_v1.onnx
│        (Isolation Forest + XGBoost ensemble, IEEE-CIS Fraud Detection dataset)
└── 4.4b Financial Health       → financial_health_v3_rf_processed_input.onnx
         (Random Forest + isotonic calibration, Give Me Some Credit dataset)
```

### Dependency Graph

```
Phase 3 (prerequisite)
    │
    ├── Borrower entity (income, employment, CIBIL score)
    ├── LoanProduct entity (product types, rates, tenure)
    ├── Loan + EMI entities (repayment data)
    ├── TransactionLog + TransactionRecord (parsed bank statements)
    └── FinancialStatement (aggregated financial profile)
         │
         ▼
Phase 4.1 (Credit Scoring) ←── depends on: Borrower, FinancialStatement, LoanProduct
Phase 4.2 (Loan Recommendations) ←── depends on: Borrower, LoanProduct, 4.1 (credit score as feature)
Phase 4.3 (AI Chatbot) ←── depends on: All MediatR queries from Phases 2–3 + 4.1/4.2
Phase 4.4a (Anomaly Detection) ←── depends on: TransactionRecord (from Phase 3 Log Analyzer)
Phase 4.4b (Financial Health) ←── depends on: Borrower, FinancialStatement, 4.4a (anomaly flags)
```

---

## 3. Sub-Phase 4.1 — Credit Scoring Model

### 3.1 Objective

Predict the probability that a borrower will default on a loan, producing a VelocityCredit Score (0–1000), risk category (Low/Medium/High/VeryHigh), top risk factors, improvement suggestions, and approval probability.

### 3.2 Dataset: CreditRiskModelling CIBIL

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/datasets/heydido/creditriskmodelling-cibil-dataset](https://www.kaggle.com/datasets/heydido/creditriskmodelling-cibil-dataset) |
| **Records** | ~51,336 credit records (two `.xlsx` files merged on `PROSPECTID`) |
| **Origin** | India-native CIBIL bureau data — no currency/score conversion needed |
| **Target** | `Approved_Flag`: P1/P2 = non-default (0), P3/P4 = default (1) |
| **Default Rate** | 25.97% (13,334 default / 51,336 total) |
| **Key Features** | `NETMONTHLYINCOME`, `AGE`, `Time_With_Curr_Empr`, `num_times_30p_dpd`, `num_times_60p_dpd`, `num_times_delinquent`, `Tot_Active_TL`, `Unsecured_TL`, `Secured_TL`, `CC_TL`, `PL_TL`, `EDUCATION`, `MARITALSTATUS`, `GENDER`, trade line features |
| **License** | Kaggle (open for research) |

**Why This Dataset:**
- **India-native** — CIBIL features, INR income, Indian employment patterns — no PPP conversion artifacts
- **Real bureau data** with actual credit risk tiers (P1–P4)
- **50K records** — sufficient for gradient-boosted models without overfitting
- **SHAP-friendly** — all features have meaningful Indian-context names for RBI compliance

### 3.3 Critical Design Decisions

#### Credit_Score Exclusion (Leakage Prevention)

The raw `Credit_Score` column is **intentionally excluded** from model features:

1. **Data leakage**: CIBIL scores are derived from repayment history — which is exactly what the target variable (`Approved_Flag` P1–P4) encodes. Including it yields AUC ~0.9998 (fake).
2. **Production reality**: VelocityCredit *computes* a credit score from the model's output — the borrower's CIBIL score is not available as an input to the scoring model.
3. **Feature alignment**: The 14 input features map directly to `CreditScoringFeatures` in the .NET integration.

#### Sentinel Value Handling

Several columns use `-99999` as a missing indicator (e.g., `Age_Oldest_TL`, `time_since_first_deliquency`). These must be:
1. Replaced with `NaN`
2. Imputed with the **training set median** (not global median — to prevent leakage in CV folds)

### 3.4 Feature Engineering (14 Features)

| # | Feature Name | Source Column(s) | Preprocessing | .NET Mapping |
|---|---|---|---|---|
| 1 | `log_monthly_income` | `NETMONTHLYINCOME` | `log1p(clip(0, ∞))` | `Math.Log1p(Borrower.MonthlyIncome)` |
| 2 | `employment_stability` | `Time_With_Curr_Empr` | Bin: [0,1)→0, [1,3)→1, [3,7)→2, [7,15)→3, [15,∞)→4 | `CategorizeEmploymentStability(years)` |
| 3 | `estimated_dti` | `Tot_Active_TL`, `NETMONTHLYINCOME` | `(active_TL × 5000_estimated_EMI) / income`, clip [0, 2] | `Borrower.DtiRatio` |
| 4 | `age_band` | `AGE` | Bin: [18,25]→0, [26,35]→1, [36,45]→2, [46,55]→3, [56,65]→4 | `CategorizeAge(Borrower.GetAge())` |
| 5 | `has_existing_emi` | `Tot_Active_TL` | Binary: `active_TL > 0 ? 1 : 0` | `Borrower.ExistingEmiAmount > 0 ? 1f : 0f` |
| 6 | `total_delinquencies` | `num_times_30p_dpd` + `num_times_60p_dpd` + `num_times_delinquent` | Sum, fillna(0) | Computed from payment history |
| 7 | `has_delinquency` | Derived from #6 | Binary: `total_delinquencies > 0 ? 1 : 0` | `HasDelinquency ? 1f : 0f` |
| 8 | `active_ratio` | `Tot_Active_TL` / `Total_TL` | Ratio, +1 to denominator | Computed from bureau data |
| 9 | `unsecured_ratio` | `Unsecured_TL` / (`Unsecured_TL` + `Secured_TL`) | Ratio, +1 to denominator | Computed from bureau data |
| 10 | `credit_mix_count` | `CC_TL`, `PL_TL`, `Home_TL`, `Gold_TL`, `Auto_TL`, `Consumer_TL` | Count of non-zero TL types | Count from bureau data |
| 11 | `log_total_inquiries` | `tot_enq` | `log1p(fillna(0))` | `Math.Log1p(enquiries)` |
| 12 | `education_encoded` | `EDUCATION` | Map: SSC→0, 12TH→1, GRADUATE→2, POST-GRADUATE→3, PROFESSIONAL→4, OTHERS→1 | `Borrower.EducationLevel` (enum) |
| 13 | `marital_encoded` | `MARITALSTATUS` | Map: Single→0, Married→1 | `Borrower.MaritalStatus` (enum) |
| 14 | `gender_encoded` | `GENDER` | Map: M→0, F→1 | `Borrower.Gender` (enum) |

### 3.5 Model: LightGBM Binary Classifier

**Why LightGBM:**
- 8× faster than XGBoost on this dataset size
- Best speed-to-accuracy ratio for tabular credit scoring data
- ONNX export supported via `onnxmltools 1.16.0`
- SHAP `TreeExplainer` provides fast, exact feature attribution

**Training Pipeline:**

1. **80/20 stratified train/test split** (no data leakage)
2. **5-fold stratified cross-validation** for baseline metrics
3. **Optuna hyperparameter tuning** (50 trials) — parameters:
   - `n_estimators`: 100–800
   - `max_depth`: 3–12
   - `learning_rate`: 0.01–0.3 (log scale)
   - `num_leaves`: 20–150
   - `min_child_samples`: 10–100
   - `subsample`: 0.6–1.0
   - `colsample_bytree`: 0.6–1.0
   - `reg_alpha`: 1e-8–10.0 (log scale)
   - `reg_lambda`: 1e-8–10.0 (log scale)
   - `scale_pos_weight`: auto (neg_count / pos_count)
4. **Leakage guard**: If AUC > 0.99, warn and investigate
5. **Final model trained on full training set** with best Optuna hyperparameters
6. **ONNX export** via `onnxmltools.convert.convert_lightgbm()`, `target_opset=13`
7. **SHAP analysis** for feature importance and per-prediction explanations

### 3.6 Output → CreditAssessment Entity

The ONNX model outputs:
- `label`: Predicted class (0 = non-default, 1 = default) as `tensor(int64)`
- `probabilities`: `seq(map(int64, tensor(float)))` — extract `probabilities[0][1]` for P(default)

.NET post-processing:
```
P(default) → VelocityCredit Score = (1 - P(default)) × 1000 (range 0–1000)
P(default) → Risk Category:
    < 0.15 → Low
    < 0.35 → Medium
    < 0.60 → High
    ≥ 0.60 → VeryHigh
```

---

## 4. Sub-Phase 4.2 — Loan Recommendation Model

### 4.1 Objective

Recommend the optimal loan product type (Personal/Business/Education/Emergency) based on a borrower's financial profile, returning per-product probability scores and eligibility reasoning.

### 4.2 Dataset: Lending Club (India-Preprocessed)

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/datasets/wordsforthewise/lending-club](https://www.kaggle.com/datasets/wordsforthewise/lending-club) |
| **Records** | ~2.26M accepted loans (used for training) |
| **Origin** | US Lending Club data → India-preprocessed via PPP scaling |
| **Target** | `LoanProductType`: Personal=0, Business=1, Education=2, Emergency=3 (derived from `purpose` field) |
| **License** | Kaggle (open for research) |

> ⚠️ **Synthetic Prototype Warning:** The target labels are proxy labels derived from loan purpose, not true product recommendations. Results should be interpreted as a proof-of-concept pipeline. In production, retrain on actual Indian lending data with real product recommendation outcomes.

### 4.3 Critical Design Decisions

#### Proxy Labels from Purpose Field

```
Purpose Mapping:
  debt_consolidation, credit_card, home_improvement, major_purchase,
  car, vacation, wedding, moving, other                    → Personal (0)
  small_business, renewable_energy                         → Business (1)
  educational                                              → Education (2)
  medical                                                  → Emergency (3)
```

#### Class Weights Instead of SMOTE

The raw dataset is extremely imbalanced (~97.6% Personal). The notebook uses Optuna to search the hyperparameter space, including whether to apply SMOTE or rely on class weights alone:

- **Best approach (from Optuna)**: SMOTE (capped at 10× minority class size) + class weights
- **SMOTE inside CV folds** — prevents information leakage between training and validation
- **Inverse-frequency class weights**: `sklearn.utils.class_weight.compute_sample_weight('balanced', y)` — each sample's weight = `n_samples / (n_classes × n_class_samples)`

> **Note:** Despite the balancing strategies, the extreme class imbalance (Education: 0.02% = 424 samples) means minority classes remain difficult to learn. The pipeline is sound; better data is the path to better results.

#### Rejected Data Exclusion

Rejected applications are **excluded** because they lack ground-truth product type labels. Assigning all to Personal inflates the already-dominant majority class and adds noise.

### 4.4 India-Specific Preprocessing

Applied to Lending Club data before model training:

| Transformation | Formula | Example |
|---|---|---|
| Currency (PPP) | `USD × 20` | $50K → ₹10,00,000 |
| FICO → CIBIL | `300 + (FICO - 300) × 600 / 550` | FICO 700 → CIBIL 736 |
| Interest rates | `10 + (US_rate - 5) / 31 × 14` | US 15% → India 14.5% |
| Income | `annual_inc × 20 / 12` (clip ₹10K–₹10L) | $60K → ₹1,00,000/month |
| Loan amount | `loan_amnt × 20` (clip per product range) | $25K → ₹5,00,000 |
| Employment type | Home ownership + emp_length heuristic → `EmploymentType` enum | OWN + 10yr → Business(2) |

### 4.5 Feature Engineering (8 Features)

| # | Feature | Source | Preprocessing | .NET Mapping |
|---|---|---|---|---|
| 1 | `cibil_normalized` | `fico_range_low` | FICO→CIBIL / 900 | `Borrower.CibilScore / 900f` |
| 2 | `log_income` | `annual_inc` | PPP scale → `log1p(monthly_INR)` | `Math.Log1p(Borrower.MonthlyIncome)` |
| 3 | `dti_india` | `dti` | Clip [0, 100] / 100 | `Borrower.DtiRatio` |
| 4 | `employment_type` | Derived | 0=Salaried, 1=Self, 2=Business | `(float)Borrower.EmploymentType` |
| 5 | `loan_to_income` | `loan_amnt` / (`annual_inc` × 12) | PPP-adjusted | `LoanAmount / (MonthlyIncome × 12)` |
| 6 | `int_rate_india` | `int_rate` | Scaled to 10–24% range | `LoanProduct.InterestRate` |
| 7 | `grade_encoded` | `grade` | A=6, B=5, ..., G=0 | Derived from CIBIL score band |
| 8 | `has_existing_debt` | `revol_bal` | Binary: `revol_bal > 0 ? 1 : 0` | `Borrower.ExistingEmiAmount > 0 ? 1 : 0` |

### 4.6 Model: XGBoost Multi-Class Classifier

**Why XGBoost:**
- `multi:softprob` outputs per-class probabilities for ranking loan products
- Class weight support via `sample_weight` parameter
- ONNX export via `onnxmltools`

**Training Pipeline:**

1. **Stratified 80/20 train/test split**
2. **Compute inverse-frequency class weights**
3. **5-fold stratified CV** with class-weighted sample weights
4. **Optuna hyperparameter tuning** (30 trials)
5. **Final model with best hyperparameters** trained on full training set
6. **ONNX export** via `onnxmltools.convert.convert_xgboost()`, `target_opset=13`
7. **SHAP analysis** for per-class feature importance

### 4.7 Output → LoanRecommendation DTO

The ONNX model outputs:
- `label`: Predicted class (0–3) as `tensor(int64)`
- `probabilities`: 2D tensor `float[N, 4]` where columns are `[P(Personal), P(Business), P(Education), P(Emergency)]`

.NET post-processing:
- Sort products by probability descending
- Return top-3 recommendations with probability scores
- Add eligibility check (DTI, income, CIBIL thresholds) to filter ineligible products
- Generate reasoning text from SHAP values

---

## 5. Sub-Phase 4.3 — AI Chatbot

### 5.1 Objective

Provide a conversational assistant accessible from every page (floating widget) and as a full-page interface, capable of answering loan inquiries, checking eligibility, calculating EMIs, and answering FAQs.

### 5.2 Stack

- **Orchestration:** Microsoft Semantic Kernel 1.74.0
- **LLM Provider:** OpenAI GPT-5.4-nano (production), Ollama with `llama3.1:8b` or `phi-4` (development)
- **Fallback:** Groq Llama 4 Scout (staging/demo — free tier 1,000 req/day)
- **RAG:** In-memory keyword matching (prototype) → embeddings (Phase 2 of chatbot) → vector DB (Phase 3 of chatbot)

### 5.3 LLM Provider Cost Analysis

| Provider/Model | Input (per 1M tokens) | Output (per 1M tokens) | Context Window | Function Calling |
|---|---|---|---|---|
| **OpenAI GPT-5.4-nano** ⭐ | **$0.20** | **$1.25** | **272K–400K** | ✅ Full |
| OpenAI GPT-5.4-mini | $2.50 | $10.00 | 1M | ✅ Full |
| Groq Llama 4 Scout | $0.11 | $0.34 | 128K | ✅ Limited |
| Ollama (local) | $0 (infra) | $0 (infra) | Model-dep | ✅ |

**Cost estimate at 100K conversations/month** (~2K tokens each = 200M tokens): ~$40 input + $250 output = **~$290/month**

### 5.4 Function Calling Plugins

The chatbot does NOT duplicate business logic. Each plugin is a **thin adapter** over existing MediatR queries:

| Plugin | Functions | MediatR Queries Used |
|---|---|---|
| **LoanProductPlugin** | `GetLoanProducts()`, `GetLoanProductDetails(code)` | `GetLoanProductsQuery`, `GetLoanProductByCodeQuery` |
| **EligibilityPlugin** | `CheckEligibility(borrowerId, productCode, amount, tenure)` | `CheckProductEligibilityQuery` |
| **FaqPlugin** | `SearchFaq(question)` | In-memory dictionary (no MediatR) |
| **EmiCalculatorPlugin** | `CalculateEmi(principal, rate, tenure)` | Pure math (no MediatR) |

### 5.5 System Prompt

```
You are VeloBot, the AI assistant for Velocity Credit — an Indian digital lending platform.

Rules:
- Always format currency in INR (₹) with Indian numbering (lakhs, crores)
- Be empathetic but professional — these are financial decisions
- Never make up interest rates or eligibility criteria — use the tools provided
- If you don't know something, direct the user to support@velocitycredit.com
- Never ask for Aadhaar numbers — they are never stored in plaintext (security policy)
- Keep responses concise (under 200 words unless explaining a calculation)
- Use simple English — many borrowers may not be native English speakers
```

### 5.6 RAG Enhancement Path

| Phase | Approach | Dependencies | Latency | Cost |
|---|---|---|---|---|
| **Phase 1 (MVP)** | In-memory `Dictionary<string, string>` + keyword overlap scoring | None | <1ms | $0 |
| **Phase 2** | In-memory embeddings (`text-embedding-3-small`) + cosine similarity | OpenAI API | <1ms | <$0.01 (one-time) |
| **Phase 3 (Future)** | Vector database (Qdrant/Pinecone) + metadata filtering | External service | ~5ms | ~$50/month |

---

## 6. Sub-Phase 4.4a — Spending Anomaly Detection Model

### 6.1 Objective

Detect anomalous transactions in a borrower's spending patterns, flagging potential fraud, unusual amounts, or atypical timing — with per-transaction SHAP explanations for audit compliance.

### 6.2 Dataset: IEEE-CIS Fraud Detection

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/competitions/ieee-fraud-detection](https://www.kaggle.com/competitions/ieee-fraud-detection/data) |
| **Records** | ~183,286 transactions after merge (training: 146,629, test: 36,657) |
| **Origin** | Real-world card transactions (Vesta Corporation + IEEE CIS partnership) |
| **Fraud Rate** | 2.89% (5,289 fraud / 183,286 total) |
| **Tables** | `train_transaction.csv` (394 cols) + `train_identity.csv` (41 cols), merged on `TransactionID` |
| **Benchmark** | [FDB paper (arXiv 2208.14417)](https://arxiv.org/abs/2208.14417): raw-feature AUC-ROC 0.921–0.923 with RF/CatBoost/LightGBM |
| **License** | Kaggle Competition (open for research) |

**Why This Dataset:**
- **Proven strong results** — benchmark AUC 0.92+ with tree-based models
- **Rich interpretable features** — amount, product code, card info, time deltas, behavioral counts
- **Realistic fraud rate** (~3.5%) — mirrors real-world imbalance
- **Timestamp structure** (`TransactionDT`) — enables chronological out-of-time validation
- **ONNX-compatible** — tabular features work well with IF + XGBoost + SHAP + ONNX pipeline

> **Dataset Evolution:**
> 1. `belbino/indian-banking-transactions-20192024` — produced unpromising anomaly results
> 2. `skullagos5246/upi-transactions-2024-dataset` — richer features but still poor anomaly detection
> 3. **IEEE-CIS Fraud Detection** (current) — well-benchmarked real data with rich interpretable features
>
> **Production Note:** IEEE-CIS data is US-based. The trained model architecture and feature engineering pipeline are transferable to Indian UPI/NEFT transaction data. In production, retrain on real Indian transaction data using the same feature schema.

### 6.3 Feature Engineering (15 Features + iso_score)

| # | Feature | Source | Preprocessing |
|---|---|---|---|
| 1 | `amount_log` | `TransactionAmt` | `log1p(amount)` |
| 2 | `is_high_amount` | `TransactionAmt` | `amount > Q95 ? 1 : 0` |
| 3 | `is_round_amount` | `TransactionAmt` | `amount % 100 == 0 ? 1 : 0` |
| 4 | `hour` | `TransactionDT` | `(DT % 86400) // 3600` (0–23) |
| 5 | `day_of_week` | `TransactionDT` | `(DT // 86400) % 7` (0–6) |
| 6 | `is_night` | `hour` | `hour >= 22 OR hour <= 5 ? 1 : 0` |
| 7 | `product_encoded` | `ProductCD` | LabelEncoder (W, H, C, S, R) |
| 8 | `card_brand_encoded` | `card4` | LabelEncoder (visa, mastercard, discover, amex) |
| 9 | `card_type_encoded` | `card6` | LabelEncoder (credit, debit, charge) |
| 10 | `email_domain_encoded` | `P_emaildomain` | Top 10 domains + other → LabelEncoder |
| 11 | `device_type_encoded` | `DeviceType` | LabelEncoder (mobile, desktop, Unknown) |
| 12 | `match_m4_encoded` | `M4` | LabelEncoder (T, F, missing) |
| 13 | `addr_count` | `C1` | Numeric (addresses per card) |
| 14 | `card_txn_count` | `C13` | Numeric (transaction count per card) |
| 15 | `days_since_first` | `D1` | Numeric (days since first transaction) |
| 16 | `iso_score` | Isolation Forest | `decision_function()` output (XGBoost only) |

### 6.4 Model: Isolation Forest + XGBoost Ensemble

**Architecture:**
1. **Isolation Forest** (unsupervised baseline) — fit on training set only, generates anomaly scores
2. **XGBoost** (supervised) — uses 15 features + Isolation Forest score as 16th feature
3. **ONNX export** — XGBoost model exported (includes iso_score as input feature)

**Why this ensemble:**
- IF provides unsupervised anomaly signal even without fraud labels
- XGBoost leverages IF score + rich features for supervised classification
- In production, if fraud labels are unavailable, fall back to IF-only mode

**Training Pipeline:**

1. **Chronological train/test split** (80% earliest / 20% latest by `TransactionDT`) — simulates real deployment
2. **Isolation Forest** fit on training set: `contamination = training_fraud_rate`, `n_estimators=300`
3. **IF scores** computed for train and test partitions (no leakage — test scores from train-fitted IF)
4. **XGBoost CV** with per-fold IF refitting: for each CV fold, fit fresh IF on fold-train, score fold-val — prevents IF leakage
5. **Final XGBoost** with `scale_pos_weight = neg/pos`, `n_estimators=300`, `max_depth=6`
6. **SHAP TreeExplainer** for per-transaction explanations
7. **ONNX export** via `onnxmltools.convert.convert_xgboost()`, `target_opset=13`

### 6.5 Notebook → .NET Feature Reconciliation

The trained ONNX model uses IEEE-CIS features, but the .NET `TransactionFeatures` record uses application-level features. This mapping bridges them:

| ONNX Input Feature | .NET Source | Preprocessing in .NET |
|---|---|---|
| `amount_log` | `TransactionFeatures.Amount` | `MathF.Log(1 + (float)Amount)` |
| `is_round_amount` | `Amount` | `(float)Amount % 100 == 0 ? 1 : 0` |
| `is_high_amount` | `Amount`, `AmountZScore` | `AmountZScore > 2.0 ? 1 : 0` |
| `hour` | `Hour` | Direct (0–23) |
| `day_of_week` | `DayOfWeek` | Direct (0–6) |
| `is_night` | `IsNight` | Direct: `IsNight ? 1 : 0` |
| `product_encoded` | `ChannelEncoded` | Remap: UPI→0, NEFT→1, IMPS→2, RTGS→3, Card→4 |
| `card_brand_encoded` | — | Not available in app context; default 0 |
| `card_type_encoded` | `ChannelEncoded` | Derive: UPI/NEFT = debit-like, Card = credit-like |
| `match_m4_encoded` | — | Not available; default 0 |
| `addr_count` | — | Approximate from user profile (default 1) |
| `card_txn_count` | `TransactionCount24h` | Direct |
| `days_since_first` | — | Compute from user registration date |
| `email_risk` | — | Not applicable; default 0 |
| `iso_score` | — | Run Isolation Forest separately or default 0 |

**Recommendation:** Create a `FeatureMapper` that converts `TransactionFeatures` → `float[16]` ONNX input array. The model is robust to missing features because the top SHAP features (`amount_log`, `card_txn_count`, `hour`, `is_high_amount`) all have .NET equivalents.

---

## 7. Sub-Phase 4.4b — Financial Health Classification Model

### 7.1 Objective

Classify a borrower's financial health as Healthy/AtRisk/Critical based on credit bureau data, producing a health score (0–100), class probabilities, and actionable recommendations.

### 7.2 Dataset: Give Me Some Credit

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/c/GiveMeSomeCredit](https://www.kaggle.com/c/GiveMeSomeCredit) |
| **Records** | 150,000 labeled records (`cs-training.csv`) → 80/20 train/test split |
| **Origin** | Real US credit bureau data with actual delinquency outcomes |
| **Target** | `SeriousDlqin2yrs` — experienced 90+ days past due in next 2 years (binary) |
| **Delinquency Rate** | ~6.7% |
| **Benchmark** | [FDB paper](https://arxiv.org/abs/2208.14417): raw-feature AUC-ROC 0.855–0.866 with RF/LightGBM/XGBoost |
| **License** | Kaggle Competition (open for research) |

> **Dataset Evolution (lessons learned):**
> 1. `bukolafatunde/personal-finance` — only basic columns (Date, Amount, Category), no credit scores or EMI data
> 2. `belbino/indian-banking-transactions-20192024` — synthetically generated health labels from threshold rules (model just learns rules back — circular)
> 3. **Give Me Some Credit** (current) — real credit bureau data with actual delinquency outcomes, FDB-benchmarked
>
> **Production Note:** US data. Features map to Indian context: MonthlyIncome → borrower income (₹), DebtRatio → DTI ratio, revolving utilization → credit card usage, past-due counts → CIBIL DPD indicators. In production, retrain on Indian bureau data (CIBIL/Experian).

### 7.3 Critical Design Decisions (v3 Improvements)

| Decision | v1/v2 Problem | v3 Fix |
|---|---|---|
| **Binary-first modeling** | v1 created 3-class labels from feature rules, then trained on same features → circular metrics | v3 trains on real binary outcome (`SeriousDlqin2yrs`), derives 3 classes from calibrated P(delinquent) |
| **80/20 labeled hold-out** | v2 used 100% for training, had no labeled test set | v3 splits `cs-training.csv` 80/20 (stratified) for honest held-out evaluation |
| **Pipeline preprocessing** | v2 computed global median before CV (minor leakage) | v3 uses `sklearn.Pipeline` — each CV fold learns its own imputation values |
| **Isotonic calibration evaluation** | v2 evaluated calibration on training data (optimistic) | v3 evaluates calibration on held-out test set |
| **Configurable thresholds** | v1/v2 hard-coded health categories | v3 explicitly documents thresholds as business rules, not model outputs |

### 7.4 Feature Engineering (13 Features)

Preprocessing pipeline (inside `sklearn.Pipeline` to prevent leakage):
1. **SimpleImputer** (median) — learns from training fold only
2. **OutlierClipper** — domain-informed static bounds
3. **FeatureEngineer** — derived features (deterministic, no fit)

| # | Feature | Raw Column | Clip Bounds | .NET Mapping |
|---|---|---|---|---|
| 1 | `credit_utilization` | `RevolvingUtilizationOfUnsecuredLines` | [0, 1.5] | `FinancialHealthFeatures.CreditUtilization` |
| 2 | `age` | `age` | None | `FinancialHealthFeatures.Age` |
| 3 | `debt_to_income` | `DebtRatio` | [0, 3.0] | `FinancialHealthFeatures.DebtToIncomeRatio` |
| 4 | `monthly_income` | `MonthlyIncome` | None (imputed) | `FinancialHealthFeatures.MonthlyIncome` |
| 5 | `open_credit_lines` | `NumberOfOpenCreditLinesAndLoans` | None | `FinancialHealthFeatures.OpenCreditLines` |
| 6 | `real_estate_loans` | `NumberRealEstateLoansOrLines` | None | `FinancialHealthFeatures.RealEstateLoans` |
| 7 | `dependents` | `NumberOfDependents` | None (imputed) | `FinancialHealthFeatures.Dependents` |
| 8 | `past_due_30_59` | `NumberOfTime30-59DaysPastDueNotWorse` | [0, 20] | `FinancialHealthFeatures.PastDue30_59` |
| 9 | `past_due_60_89` | `NumberOfTime60-89DaysPastDueNotWorse` | [0, 20] | `FinancialHealthFeatures.PastDue60_89` |
| 10 | `past_due_90_plus` | `NumberOfTimes90DaysLate` | [0, 20] | `FinancialHealthFeatures.PastDue90Plus` |
| 11 | `monthly_income_log` | Derived: `log1p(monthly_income)` | — | Computed in .NET |
| 12 | `total_past_due` | Derived: sum of #8+#9+#10 | — | Computed in .NET |
| 13 | `has_past_due` | Derived: `total_past_due > 0 ? 1 : 0` | — | Computed in .NET |

> **Feature note:** Past-due features (#8–#10) are HISTORICAL counts while `SeriousDlqin2yrs` is a FORWARD-LOOKING outcome (next 2 years). Using history to predict the future is standard credit-risk practice.

### 7.5 Model: Random Forest + Isotonic Calibration

**Why Random Forest:**
- Simple, interpretable, robust to outliers
- SHAP `TreeExplainer` provides exact feature attribution
- ONNX export supported via `sklearn-onnx`
- RF probabilities improve significantly with isotonic calibration

**Training Pipeline:**

1. **80/20 stratified split** from `cs-training.csv`
2. **Pipeline construction**: `SimpleImputer(median)` → `OutlierClipper` → `FeatureEngineer` → `RandomForestClassifier`
3. **5-fold stratified CV** with pipeline-based preprocessing (leakage-free)
4. **Final model fit** on training set
5. **Isotonic calibration** via `CalibratedClassifierCV(method='isotonic', cv=5)` — wraps pipeline
6. **Held-out test evaluation** — honest, unbiased metrics on 20% labeled data
7. **ONNX export** of the raw RF pipeline (calibration replicated in .NET)
8. **SHAP analysis** for feature importance

### 7.6 3-Class Health Derivation

The ONNX model outputs **binary** P(delinquent). The 3-class mapping is a **post-hoc business rule** applied in .NET:

```
Calibrated P(delinquent) → Health Category:
    < 0.10 → Healthy   (Score: 90–100)
    < 0.50 → AtRisk    (Score: 50–89)
    ≥ 0.50 → Critical  (Score: 0–49)

Health Score = (1 - P(delinquent)) × 100
```

> **Important:** These thresholds are configurable business rules, NOT model-validated cutoffs. In production, tune thresholds based on:
> - Business appetite for false positives vs false negatives
> - Observed default rates in each category
> - Regulatory requirements

### 7.7 India Feature Mapping

| Give Me Some Credit Feature | Indian Equivalent | Data Source |
|---|---|---|
| `RevolvingUtilizationOfUnsecuredLines` | Credit card utilization | CIBIL bureau report |
| `age` | Borrower age | KYC / Aadhaar |
| `DebtRatio` | DTI ratio (EMI burden / income) | Loan application + salary slip |
| `MonthlyIncome` | Monthly income (₹) | Salary slip / ITR |
| `NumberOfOpenCreditLinesAndLoans` | Active credit accounts | CIBIL enquiry report |
| `NumberOfTimes90DaysLate` | CIBIL DPD 90+ count | CIBIL DPD section |
| `NumberRealEstateLoansOrLines` | Home/property loans | CIBIL account summary |
| `NumberOfTime30-59/60-89DaysPastDueNotWorse` | CIBIL DPD 30/60 day counts | CIBIL DPD section |
| `NumberOfDependents` | Financial dependents | Loan application form |

---

## 8. India-Specific Dataset Preprocessing

### 8.1 When Preprocessing is Needed

| Dataset | India-Native? | Preprocessing Required |
|---|---|---|
| CreditRiskModelling CIBIL (4.1) | ✅ Yes | Minimal (sentinel cleanup, encoding) |
| Lending Club (4.2) | ❌ US | Full (PPP, FICO→CIBIL, rate scaling, employment mapping) |
| IEEE-CIS Fraud Detection (4.4a) | ❌ US | Feature schema is transferable (retrain in production) |
| Give Me Some Credit (4.4b) | ❌ US | Feature schema maps to Indian context (retrain in production) |

### 8.2 PPP-Adjusted Currency Scaling

Use **Purchasing Power Parity (PPP)** factor (×20), NOT raw exchange rate (~₹83):

```
USD → INR (PPP): amount × 20
```

This produces realistic Indian income/loan values:
- $50K/year → ₹10L/year → ₹83,333/month (middle class)
- $25K loan → ₹5,00,000 loan (personal loan range)

### 8.3 FICO → CIBIL Score Conversion

```
CIBIL = 300 + (FICO - 300) × 600 / 550
```

| FICO Range | CIBIL Range | Risk Level |
|---|---|---|
| 300–579 (Poor) | 300–549 (Poor) | High risk |
| 580–669 (Fair) | 550–649 (Below Average) | Medium-high |
| 670–739 (Good) | 650–749 (Good) | Medium |
| 740–799 (Very Good) | 750–849 (Very Good) | Low |
| 800–850 (Exceptional) | 850–900 (Excellent) | Lowest |

### 8.4 Employment Type Mapping

From `EmploymentType.cs` enum:
```
Salaried = 0, SelfEmployed = 1, Business = 2, Student = 3, Retired = 4, Unemployed = 5
```

For Lending Club data, use `home_ownership` + `emp_length` as proxy:
- OWN + 7–10+ years → Business (2)
- OWN + 3–6 years → SelfEmployed (1)
- All other combinations → Salaried (0)

### 8.5 Datasets Requiring NO Preprocessing

| Dataset | Why |
|---|---|
| CreditRiskModelling CIBIL | India-native: CIBIL scores, INR income, Indian employment patterns |

For this dataset, only minor cleanup:
- Replace `-99999` sentinel values with NaN → impute with median
- Encode categorical features (EDUCATION, MARITALSTATUS, GENDER)
- Validate CIBIL scores in 300–900 range

---

## 9. ONNX Export Procedures & Gotchas

### 9.1 Environment Setup

```bash
pip install lightgbm xgboost scikit-learn
pip install onnxmltools==1.16.0    # Required for LightGBM 4.x+
pip install skl2onnx               # For sklearn models
pip install onnxruntime             # Validation
pip install optuna shap             # Tuning + explainability
```

### 9.2 Export Commands

| Model | Library | Export Function | Notes |
|---|---|---|---|
| LightGBM (4.1) | `onnxmltools` | `convert_lightgbm(model, initial_types, target_opset=13)` | Output: `label` + `probabilities` as `seq(map(int64,tensor(float)))` |
| XGBoost (4.2, 4.4a) | `onnxmltools` | `convert_xgboost(model, initial_types, target_opset=13)` | Output: `label` + `probabilities` as `tensor(float)` 2D array |
| Random Forest (4.4b) | `skl2onnx` | `to_onnx(model, X_sample, target_opset=13)` | Input name: `float_input`. Output: `label` + `probabilities` as `tensor(float)` 2D array |

### 9.3 Common Gotchas

| Issue | Solution |
|---|---|
| `onnxmltools` version mismatch | Use `onnxmltools >= 1.16.0` for LightGBM 4.x+ |
| ONNX opset too low | Set `target_opset=13` for OnnxRuntime 1.24.4 |
| LightGBM probability output format | Output `probabilities` is `seq(map(int64,tensor(float)))`: extract `probabilities[0][1]` for P(default) |
| XGBoost output format varies | Multi-class (4.2): `tensor(float)[N, 4]`. Binary (4.4a): `tensor(float)[N, 2]`. Index columns directly. |
| sklearn RF input name | `skl2onnx` names the input `float_input`, NOT `input` — verify in .NET code |
| Input name mismatch in .NET | Verify with `session.get_inputs()[0].name` — must match in C# code |
| Float32 requirement | Cast from float64 before ONNX inference — ONNX requires float32 |
| Categorical features | Must be encoded BEFORE ONNX conversion — no native categorical in ONNX |
| sklearn Pipeline with calibration | Export the RAW pipeline (without `CalibratedClassifierCV`), replicate calibration in .NET |

### 9.4 Validation Checklist (Run After Every Export)

1. Load ONNX model in `onnxruntime`
2. Verify input name and shape match training data
3. Run inference on 10 test samples
4. Compare ONNX predictions with Python model predictions (tolerance: `atol=1e-5`)
5. Verify output structure (labels + probabilities)
6. Check model file size (should be <50MB for tree models)

---

## 10. Benchmark Targets Summary

### 10.1 Credit Scoring (4.1)

| Metric | Target | Achieved | Notes |
|---|---|---|---|
| **AUC-ROC** | ≥ 0.78 | **0.8196** ✅ | India-native CIBIL dataset (without Credit_Score leakage) |
| **F1 (default class)** | ≥ 0.55 | **0.60** ✅ | Imbalanced dataset — F1 more informative than accuracy |
| **Precision (default)** | ≥ 0.50 | **0.50** ✅ | Minimize false positives (wrongly rejected applicants) |
| **Recall (default)** | ≥ 0.60 | **0.74** ✅ | Catch most actual defaults |

> **Dataset:** CreditRiskModelling CIBIL (~51,336 records). Default rate: 25.97%. Features: 14 (Credit_Score excluded to prevent leakage).

### 10.2 Loan Recommendations (4.2)

| Metric | Target | Achieved | Notes |
|---|---|---|---|
| **Macro F1** | ≥ 0.40 | **0.2839** ❌ | Extremely imbalanced (97.6% Personal) — macro F1 is harsh |
| **Balanced Accuracy** | ≥ 0.50 | **0.3530** ❌ | Better metric for imbalanced multi-class |
| **Accuracy** | — | **0.9244** | High due to majority-class dominance |
| **Weighted F1** | — | **0.9399** | Useful for overall experience quality |
| **Per-class PR curves** | ✅ | ✅ | Evaluate each product type independently |

> **Honest assessment:** With proxy labels from US data and 97.6% class imbalance, this model is a proof-of-concept. Neither macro F1 nor balanced accuracy targets were met — the minority classes (Business: 1.16%, Education: 0.02%, Emergency: 1.22%) have too few meaningful samples. Production accuracy will depend on Indian lending data with real product recommendation outcomes. The model pipeline and architecture are sound; the labels and data are the bottleneck.

### 10.3 Anomaly Detection (4.4a)

| Metric | Target | Achieved | Notes |
|---|---|---|---|
| **ROC-AUC** | ≥ 0.90 | **0.8420** ❌ | Benchmark: 0.921–0.923 (FDB paper, with all 400+ features incl. V-cols) |
| **PR-AUC** | ≥ 0.50 | **0.4541** ❌ | More informative than ROC for 2.89% fraud rate |
| **Precision** | ≥ 0.70 | **0.1733** ❌ | Low precision is typical for interpretable features (15 vs 400+) |
| **Recall** | ≥ 0.60 | **0.6324** ✅ | Catch ≥60% of actual anomalies |
| **F1-Score** | ≥ 0.60 | **0.2720** ❌ | Low due to precision/recall imbalance |
| **SHAP** | ✅ TreeExplainer | ✅ | Per-transaction attribution for RBI compliance |

> **Why targets were not met:** The notebook intentionally uses only 15 interpretable features (+ iso_score) out of 400+ available IEEE-CIS features. The anonymous V1–V339 columns achieve much higher AUC but are not interpretable — violating RBI explainability requirements. The model prioritizes recall (catching fraud) over precision. In production, retrain on Indian UPI/NEFT data with additional interpretable features.

### 10.4 Financial Health (4.4b)

| Metric | Target | Achieved | Notes |
|---|---|---|---|
| **ROC-AUC** | ≥ 0.85 | **0.8645** ✅ | Benchmark: 0.855–0.866 (FDB paper) |
| **PR-AUC** | ≥ 0.40 | **0.3871** ❌ | Binary task on ~6.7% delinquency (marginal miss) |
| **Brier Score** | — | **0.0496** | Well-calibrated probabilities |
| **Precision (delinquent, t=0.21)** | — | **0.3882** | At chosen operating threshold |
| **Recall (delinquent, t=0.21)** | ≥ 0.60 | **0.4928** ❌ | Tunable via operating threshold |
| **F1 (delinquent, t=0.21)** | ≥ 0.35 | **0.4343** ✅ | Minority class detection |
| **Specificity (t=0.21)** | — | **0.9444** | Low false positive rate |
| **SHAP** | ✅ TreeExplainer | ✅ | Per-borrower attribution for RBI compliance |

> **Operating threshold:** 0.21 (not the default 0.50). This was tuned to balance recall and precision. The threshold is configurable in `appsettings.json` and should be tuned on production data.
>
> **Note on FDB benchmark comparison:** FDB paper reports AUC-ROC 0.855–0.866. Exact comparison requires identical preprocessing, missing-value handling, and evaluation protocol. Our comparison is approximate.

---

## Next Document

Continue to [02-DOMAIN_AND_APPLICATION.md](02-DOMAIN_AND_APPLICATION.md) for domain entities, CQRS handlers, validators, DTOs, and service interface specifications.
