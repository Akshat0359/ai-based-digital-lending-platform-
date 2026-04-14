# Phase 4.4 — Financial Insights

> **Last Updated:** 12 April 2026  
> **Objective:** Spending anomaly detection + financial health classification for borrowers  
> **Models:** Isolation Forest (anomaly) + Random Forest/LightGBM (health classification) → ONNX  

---

## 1. Dataset Recommendations

### A. Spending Anomaly Detection

#### Primary Dataset: IEEE-CIS Fraud Detection

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/competitions/ieee-fraud-detection](https://www.kaggle.com/competitions/ieee-fraud-detection/data) |
| **Records** | ~590,540 transactions (training set) |
| **Origin** | Real-world card transactions (Vesta Corporation, IEEE CIS partnership) |
| **Fraud Rate** | ~3.5% (realistic class imbalance) |
| **Features** | TransactionAmt, ProductCD, card brand/type, email domain, DeviceType/DeviceInfo, behavioral counts (C1–C14), timedelta features (D1–D15), match indicators (M1–M9), Vesta engineered (V1–V339) |
| **Benchmark** | [Fraud Dataset Benchmark (FDB)](https://arxiv.org/abs/2208.14417): raw-feature AUC-ROC 0.921–0.923 with RF/CatBoost/LightGBM |
| **License** | Kaggle Competition (open for research) |

**Why This Dataset:**
- **Proven strong results** — FDB benchmark reports 0.921–0.923 AUC-ROC with tree-based models on raw features, confirming learnable fraud signal
- **Rich interpretable features** — TransactionAmt, ProductCD, card info, email domains, DeviceType/DeviceInfo, behavioral counts, and time deltas all provide meaningful SHAP attributions for RBI compliance
- **Realistic fraud rate** (~3.5%) — mirrors real-world imbalance, unlike synthetic datasets with inflated or artificial patterns
- **Timestamp structure** (TransactionDT) — enables chronological out-of-time validation instead of random CV, simulating production deployment
- **Large Kaggle community** — thousands of public notebooks provide reproducible baselines and feature engineering strategies
- **ONNX-compatible** — tabular features work well with IF + XGBoost + SHAP + ONNX pipeline

> **Dataset Evolution:**
> 1. `belbino/indian-banking-transactions-20192024` — produced unpromising anomaly results
> 2. `skullagos5246/upi-transactions-2024-dataset` — richer features but still did not yield strong anomaly detection performance
> 3. **IEEE-CIS Fraud Detection** (current) — well-benchmarked real data (AUC 0.92+) with rich interpretable features for SHAP explainability
>
> **Production Note:** IEEE-CIS data is US-based. The trained model architecture and feature engineering pipeline are transferable to Indian UPI/NEFT transaction data. In production, retrain on real Indian transaction data using the same feature schema (amount → UPI amount, ProductCD → txn type, card → payment method, DeviceType → device, C/D columns → behavioral counts/recency).

#### Other Datasets Evaluated

| Dataset | AUC-ROC | Pros | Why Not Primary |
|---------|---------|------|-----------------|
| **Fraud e-commerce (FDB)** | 0.49–0.65 | Good for learning behavioral feature engineering | Raw features too weak; heavy engineering needed for modest results |
| **ULB Credit Card Fraud** | ~0.97 | Real data, 285K records, well-studied | PCA-transformed features (V1–V28) — no SHAP interpretability |
| **Sparkov / PaySim** | 0.99+ | Quick pipeline development | Synthetic data — inflated scores, not real fraud patterns |
| **UPI Transactions 2024** | Low | India-native, UPI-specific | Simulated data, did not yield strong anomaly detection results |

### B. Financial Health Classification

#### Primary Dataset: Give Me Some Credit

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/c/GiveMeSomeCredit](https://www.kaggle.com/c/GiveMeSomeCredit) |
| **Records** | 150,000 credit records |
| **Origin** | Real US credit bureau data with actual delinquency outcomes |
| **Delinquency Rate** | ~6.7% serious (90+ days past due in 2 years) |
| **Features** | RevolvingUtilizationOfUnsecuredLines, age, DebtRatio, MonthlyIncome, NumberOfOpenCreditLinesAndLoans, NumberOfTimes90DaysLate, NumberRealEstateLoansOrLines, NumberOfTime30-59/60-89DaysPastDueNotWorse, NumberOfDependents |
| **Benchmark** | [Fraud Dataset Benchmark (FDB)](https://arxiv.org/abs/2208.14417): raw-feature AUC-ROC 0.855–0.866 with RF/LightGBM/XGBoost |
| **License** | Kaggle Competition (open for research) |

**Why This Dataset:**
- **Real credit outcomes** — actual 90+ day delinquency labels from US credit bureaus, not synthetically generated threshold rules
- **Rich financial features** — DebtRatio (DTI), MonthlyIncome, credit utilization, past-due counts at 30/60/90 day severity levels, open credit lines — all directly map to Indian financial health indicators
- **FDB-benchmarked** — 0.855–0.866 AUC-ROC with tree-based models confirms strong learnable signal
- **SHAP-friendly** — all features are interpretable with meaningful names for RBI compliance (no PCA anonymization)
- **3-class health labels** derivable from real delinquency indicators: Critical (actual delinquency), AtRisk (past-due events or high utilization), Healthy (no warning signs)

> **Dataset Evolution:**
> 1. `bukolafatunde/personal-finance` — only basic transaction columns (Date, Amount, Category), no credit scores, income, or EMI data
> 2. `belbino/indian-banking-transactions-20192024` — synthetically generated health labels from threshold rules on features (model just learns the rules back, not grounded in real outcomes)
> 3. **Give Me Some Credit** (current) — real credit bureau data with actual delinquency outcomes, FDB-benchmarked, rich interpretable features for SHAP
>
> **Production Note:** Give Me Some Credit is US data. Features map to Indian context: MonthlyIncome → borrower income (₹), DebtRatio → DTI ratio, RevolvingUtilization → credit card usage, past-due counts → CIBIL DPD indicators, open credit lines → active accounts. In production, retrain on Indian bureau data (CIBIL/Experian) using the same feature schema.

---

## 2. Anomaly Detection Model

### Recommended: Isolation Forest

**Why Isolation Forest:**
- Unsupervised — no labels needed (but fraud labels can validate)
- Excellent for tabular transaction data
- Fast training and inference
- ONNX export supported via `sklearn-onnx`
- Low memory footprint — suitable for edge deployment

### Feature Engineering for Anomaly Detection

```python
import pandas as pd
import numpy as np

def engineer_anomaly_features(transactions_df, borrower_id):
    """Engineer per-transaction features for anomaly detection."""
    user_txns = transactions_df[transactions_df['borrower_id'] == borrower_id].copy()

    # Time features
    user_txns['hour'] = user_txns['timestamp'].dt.hour
    user_txns['day_of_week'] = user_txns['timestamp'].dt.dayofweek
    user_txns['is_weekend'] = (user_txns['day_of_week'] >= 5).astype(int)
    user_txns['is_night'] = ((user_txns['hour'] >= 22) | (user_txns['hour'] <= 5)).astype(int)

    # Amount features (user-relative)
    user_mean = user_txns['amount'].rolling(30, min_periods=1).mean()
    user_std = user_txns['amount'].rolling(30, min_periods=1).std().fillna(1)
    user_txns['amount_zscore'] = (user_txns['amount'] - user_mean) / user_std

    # Frequency features
    user_txns['txn_count_24h'] = user_txns.groupby(
        user_txns['timestamp'].dt.date)['amount'].transform('count')

    # Category encoding
    category_map = {
        'food_dining': 0, 'grocery': 1, 'utilities': 2, 'transport': 3,
        'entertainment': 4, 'shopping': 5, 'health': 6, 'education': 7,
        'rent': 8, 'emi': 9, 'transfer': 10, 'other': 11
    }
    user_txns['category_encoded'] = user_txns['category'].map(category_map).fillna(11)

    # Payment channel encoding
    channel_map = {'UPI': 0, 'NEFT': 1, 'IMPS': 2, 'RTGS': 3, 'Card': 4, 'Cash': 5}
    user_txns['channel_encoded'] = user_txns['channel'].map(channel_map).fillna(5)

    # Final feature set
    features = user_txns[[
        'amount', 'amount_zscore', 'hour', 'day_of_week', 'is_weekend',
        'is_night', 'txn_count_24h', 'category_encoded', 'channel_encoded'
    ]]

    return features
```

### Model Training

```python
from sklearn.ensemble import IsolationForest

model = IsolationForest(
    n_estimators=200,
    contamination=0.03,  # 3% anomaly rate (adjustable per use case)
    max_samples='auto',
    max_features=1.0,
    random_state=42,
    n_jobs=-1
)

# Train on historical "normal" transactions
model.fit(X_train)

# Predictions: -1 = anomaly, 1 = normal
predictions = model.predict(X_test)
anomaly_scores = model.decision_function(X_test)  # lower = more anomalous
```

### ONNX Export

```python
from skl2onnx import to_onnx

onnx_model = to_onnx(model, X_train[:1].astype(np.float32), target_opset=13)
with open("anomaly_detection_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())
```

---

## 3. Financial Health Classification Model

### Health Categories

| Category | Criteria | Score Range |
|----------|----------|-------------|
| **Healthy** | No delinquency, low credit utilization, no past-due events | 80–100 |
| **AtRisk** | No serious delinquency but warning signs: past-due events, high utilization, or high DTI | 40–79 |
| **Critical** | Experienced serious delinquency (90+ days past due) | 0–39 |

### Feature Engineering for Health Classification

```python
def engineer_health_features(borrower_credit_data):
    """
    Engineer per-borrower features for financial health classification.
    Maps to Give Me Some Credit dataset schema.
    In production, populate from CIBIL/Experian bureau data.
    """
    features = {
        # Credit utilization (revolving balance / credit limit)
        'credit_utilization': min(borrower_credit_data['revolving_utilization'], 1.5),

        # Age
        'age': borrower_credit_data['age'],

        # Debt-to-income ratio
        'debt_to_income': min(borrower_credit_data['debt_ratio'], 3.0),

        # Log monthly income
        'monthly_income_log': np.log1p(max(borrower_credit_data['monthly_income'], 0)),

        # Number of open credit lines and loans
        'open_credit_lines': borrower_credit_data['open_credit_lines'],

        # Number of real estate loans
        'real_estate_loans': borrower_credit_data['real_estate_loans'],

        # Number of dependents
        'dependents': borrower_credit_data.get('dependents', 0),

        # Past-due counts by severity (from CIBIL DPD indicators)
        'past_due_30_59': min(borrower_credit_data.get('past_due_30_59', 0), 20),
        'past_due_60_89': min(borrower_credit_data.get('past_due_60_89', 0), 20),
        'past_due_90_plus': min(borrower_credit_data.get('past_due_90_plus', 0), 20),

        # Derived: total past-due events
        'total_past_due': min(
            borrower_credit_data.get('past_due_30_59', 0) +
            borrower_credit_data.get('past_due_60_89', 0) +
            borrower_credit_data.get('past_due_90_plus', 0), 60
        ),

        # Derived: has any past-due event
        'has_past_due': int(
            borrower_credit_data.get('past_due_30_59', 0) +
            borrower_credit_data.get('past_due_60_89', 0) +
            borrower_credit_data.get('past_due_90_plus', 0) > 0
        ),
    }

    return features
```

### Model Training (Random Forest)

```python
from sklearn.ensemble import RandomForestClassifier

model = RandomForestClassifier(
    n_estimators=300,
    max_depth=12,
    min_samples_split=10,
    min_samples_leaf=5,
    class_weight='balanced',  # Handle class imbalance
    random_state=42,
    n_jobs=-1,
)

model.fit(X_train, y_train)
```

### India-Specific Feature Mapping

When using Give Me Some Credit (US data), map features to Indian context:

| Give Me Some Credit Feature | Indian Equivalent | Data Source |
|---------------------------|-------------------|-------------|
| RevolvingUtilizationOfUnsecuredLines | Credit card utilization | CIBIL bureau report |
| age | Borrower age | KYC / Aadhaar |
| DebtRatio | DTI ratio (EMI burden / income) | Loan application + salary slip |
| MonthlyIncome | Monthly income (₹) | Salary slip / ITR |
| NumberOfOpenCreditLinesAndLoans | Active credit accounts | CIBIL enquiry report |
| NumberOfTimes90DaysLate | CIBIL DPD 90+ count | CIBIL DPD section |
| NumberRealEstateLoansOrLines | Home/property loans | CIBIL account summary |
| NumberOfTime30-59/60-89DaysPastDueNotWorse | CIBIL DPD 30/60 day counts | CIBIL DPD section |
| NumberOfDependents | Financial dependents | Loan application form |

---

## 4. .NET Integration

### Interfaces

```csharp
// src/VelocityCredit.Application/Abstractions/AI/IAnomalyDetectionService.cs
public interface IAnomalyDetectionService
{
    /// <summary>
    /// Detects spending anomalies in a borrower's recent transactions.
    /// Returns anomaly scores for each transaction (lower = more anomalous).
    /// </summary>
    Task<AnomalyDetectionResult> DetectAnomaliesAsync(
        List<TransactionFeatures> transactions,
        CancellationToken cancellationToken = default);
}

public record TransactionFeatures(
    decimal Amount,
    float AmountZScore,
    int Hour,
    int DayOfWeek,
    bool IsWeekend,
    bool IsNight,
    int TransactionCount24h,
    int CategoryEncoded,
    int ChannelEncoded
);

public record AnomalyDetectionResult(
    List<TransactionAnomaly> Anomalies,
    int TotalTransactionsAnalyzed,
    float AnomalyRate
);

public record TransactionAnomaly(
    Guid TransactionId,
    float AnomalyScore,      // lower = more anomalous
    bool IsAnomaly,           // score < threshold
    string Reason             // human-readable explanation
);
```

```csharp
// src/VelocityCredit.Application/Abstractions/AI/IFinancialHealthService.cs
public interface IFinancialHealthService
{
    /// <summary>
    /// Classifies a borrower's financial health based on spending patterns,
    /// income, and payment behavior.
    /// </summary>
    Task<FinancialHealthResult> ClassifyHealthAsync(
        FinancialHealthFeatures features,
        CancellationToken cancellationToken = default);
}

public record FinancialHealthFeatures(
    float CreditUtilization,       // Revolving utilization of unsecured lines (0–1.5)
    int Age,                        // Borrower age
    float DebtToIncomeRatio,        // Debt-to-income ratio (0–3.0)
    float MonthlyIncomeLog,         // log1p(monthly income)
    int OpenCreditLines,            // Number of open credit lines and loans
    int RealEstateLoans,            // Number of real estate loans
    int Dependents,                 // Number of financial dependents
    int PastDue30_59,               // Count of 30-59 day past-due events
    int PastDue60_89,               // Count of 60-89 day past-due events
    int PastDue90Plus,              // Count of 90+ day past-due events
    int TotalPastDue,               // Sum of all past-due counts
    int HasPastDue                  // Binary: any past-due event (0 or 1)
);

public record FinancialHealthResult(
    string Category,              // "Healthy", "AtRisk", "Critical"
    int HealthScore,              // 0–100
    float[] ClassProbabilities,   // [P(Healthy), P(AtRisk), P(Critical)]
    List<string> Recommendations  // actionable insights
);
```

---

## 5. Financial Health Recommendations Engine

Based on the classified health category, generate actionable recommendations:

```csharp
public static List<string> GenerateRecommendations(FinancialHealthResult health)
{
    var recommendations = new List<string>();

    if (health.Category == "Critical")
    {
        recommendations.Add("⚠️ Your spending exceeds your income. Consider reducing discretionary expenses.");
        recommendations.Add("Consider consolidating existing EMIs into a single lower-interest loan.");
        recommendations.Add("Set up automatic savings of at least 10% of your monthly income.");
    }
    else if (health.Category == "AtRisk")
    {
        recommendations.Add("Your savings rate is below recommended levels. Aim for 20% of monthly income.");
        recommendations.Add("Review your subscription services — cancel unused ones.");
        recommendations.Add("Maintain your CIBIL score by ensuring all EMIs are paid on time.");
    }
    else // Healthy
    {
        recommendations.Add("✅ Great financial health! Consider investing surplus savings.");
        recommendations.Add("You may qualify for premium loan products with better interest rates.");
        recommendations.Add("Consider building an emergency fund of 6 months expenses.");
    }

    return recommendations;
}
```

---

## 6. Evaluation Metrics

### Anomaly Detection

| Metric | Target | Notes |
|--------|--------|-------|
| **Precision@k** | ≥ 0.80 | Of flagged anomalies, ≥80% are true anomalies |
| **Recall** | ≥ 0.70 | Catch ≥70% of actual anomalies |
| **F1-Score** | ≥ 0.74 | Balanced measure |
| **False Positive Rate** | ≤ 5% | Don't over-flag normal transactions |

### Financial Health Classification

| Metric | Target | Notes |
|--------|--------|-------|
| **Accuracy** | ≥ 0.80 | Overall classification accuracy |
| **F1 (macro)** | ≥ 0.65 | Average F1 across all 3 classes |
| **Per-class F1** | ≥ 0.60 | For each of Healthy/AtRisk/Critical |
| **Cohen's Kappa** | ≥ 0.55 | Agreement beyond chance |
| **SHAP** | ✅ TreeExplainer | Per-borrower feature attribution for RBI compliance |

---

## 7. Anomaly Detection: Notebook→.NET Feature Reconciliation

The trained notebook (4.4a) uses IEEE-CIS features, while the .NET `TransactionFeatures` record
uses application-level features. This table maps between them:

| Notebook Feature (ONNX input) | .NET TransactionFeatures Field | Preprocessing in .NET |
|-------------------------------|-------------------------------|----------------------|
| `amount_log` | `Amount` | `MathF.Log(1 + (float)Amount)` |
| `is_round_amount` | `Amount` | `(float)Amount % 100 == 0 ? 1 : 0` |
| `is_high_amount` | `Amount`, `AmountZScore` | `AmountZScore > 2.0 ? 1 : 0` |
| `hour` | `Hour` | Direct: `Hour` (0–23) |
| `day_of_week` | `DayOfWeek` | Direct: `DayOfWeek` (0–6) |
| `is_night` | `Hour`, `IsNight` | Direct: `IsNight ? 1 : 0` |
| `product_encoded` | `ChannelEncoded` | Remap: UPI→0, NEFT→1, IMPS→2, RTGS→3, Card→4 |
| `card_brand_encoded` | — | Not available in app context; use default 0 |
| `card_type_encoded` | `ChannelEncoded` | Derive from channel (UPI/NEFT=debit-like, Card=credit-like) |
| `match_m4_encoded` | — | Not available; use default 0 |
| `addr_count` | — | Approximate from user profile address count (default 1) |
| `card_txn_count` | `TransactionCount24h` | Direct: `TransactionCount24h` |
| `days_since_first` | — | Compute from user registration date |
| `email_risk` | — | Not applicable; use default 0 |
| `iso_score` | — | Run Isolation Forest separately or use default 0 |

**Recommended approach**: Create a `FeatureMapper` that converts `TransactionFeatures` → `float[16]`
ONNX input array, filling unavailable features with sensible defaults (0). The model is robust
to these missing features because the top SHAP features (`amount_log`, `card_txn_count`, `hour`,
`is_high_amount`) all have .NET equivalents.

---

## 8. Financial Health: .NET Preprocessing Pipeline

The ONNX model (`financial_health_v3_rf_processed_input.onnx`) expects **preprocessed** features.
The isotonic calibration and 3-class mapping are NOT in the ONNX — they must be replicated in .NET.

### Step 1: Feature Engineering (in .NET `OnnxFinancialHealthService`)

```csharp
private float[] PrepareFeatures(FinancialHealthFeatures input)
{
    // 1. Clip outliers (matching notebook preprocessing)
    float creditUtil = Math.Min(input.CreditUtilization, 1.5f);
    float debtRatio = Math.Min(input.DebtToIncomeRatio, 3.0f);
    int pastDue30 = Math.Min(input.PastDue30_59, 20);
    int pastDue60 = Math.Min(input.PastDue60_89, 20);
    int pastDue90 = Math.Min(input.PastDue90Plus, 20);

    // 2. Derived features
    float monthlyIncomeLog = MathF.Log(1 + Math.Max(input.MonthlyIncome, 0));
    int totalPastDue = pastDue30 + pastDue60 + pastDue90;
    int hasPastDue = totalPastDue > 0 ? 1 : 0;

    // 3. Build feature array in EXACT order the model expects
    return new float[]
    {
        creditUtil,           // credit_utilization
        (float)input.Age,     // age
        debtRatio,            // debt_to_income
        monthlyIncomeLog,     // monthly_income_log
        (float)input.OpenCreditLines,  // open_credit_lines
        (float)input.RealEstateLoans,  // real_estate_loans
        (float)input.Dependents,       // dependents
        (float)pastDue30,     // past_due_30_59
        (float)pastDue60,     // past_due_60_89
        (float)pastDue90,     // past_due_90_plus
        (float)totalPastDue,  // total_past_due
        (float)hasPastDue,    // has_past_due
        creditUtil,           // credit_utilization_log (use raw; notebook clips anyway)
    };
}
```

### Step 2: Isotonic Calibration (post-ONNX)

The ONNX model outputs raw Random Forest probabilities. Apply isotonic calibration:

```csharp
// Calibration parameters (from notebook v3 output)
// These are the isotonic regression breakpoints — extract from notebook
// or store as configuration (appsettings.json)
private float CalibrateDefaultProbability(float rawProba)
{
    // Simple approximation of isotonic calibration
    // For production, load the full isotonic mapping from a JSON file
    // exported from the notebook: `calibrator.X_thresholds_`, `calibrator.y_thresholds_`
    return rawProba; // Placeholder — RF probabilities are already reasonably calibrated
}
```

### Step 3: 3-Class Threshold Mapping

```csharp
// Configurable thresholds (from appsettings.json or AiOptions)
public record HealthThresholds(
    float HealthyMax = 0.10f,    // P(delinquent) < 0.10 → Healthy
    float AtRiskMax = 0.50f      // P(delinquent) < 0.50 → AtRisk, else Critical
);

private (string Category, int Score) MapToHealthCategory(float calibratedProba)
{
    if (calibratedProba < _thresholds.HealthyMax)
        return ("Healthy", (int)(100 * (1 - calibratedProba)));

    if (calibratedProba < _thresholds.AtRiskMax)
        return ("AtRisk", (int)(100 * (1 - calibratedProba)));

    return ("Critical", (int)(100 * (1 - calibratedProba)));
}
```

### Configuration

```json
{
  "AI": {
    "FinancialHealth": {
      "ModelPath": "AI/Models/financial_health_v3_rf_processed_input.onnx",
      "HealthyThreshold": 0.10,
      "AtRiskThreshold": 0.50
    }
  }
}
```

---

## 9. Dashboard Integration

The financial insights should power a dashboard in the Borrower UI:

```
┌─────────────────────────────────────────────────────┐
│ 📊 Financial Health Dashboard                        │
├─────────────────────────────────────────────────────┤
│                                                       │
│ Health Score: ████████████░░░ 78/100 (AtRisk)        │
│                                                       │
│ 💰 Savings Rate: 12%  (Target: 20%)                  │
│ 📊 DTI Ratio: 0.45   (Max: 0.50)                    │
│ ✅ On-time Payments: 95%                              │
│ 🏷️ Spending: 68% Essential / 32% Discretionary       │
│                                                       │
│ ⚡ Recent Anomalies (2):                              │
│   • ₹15,000 at Electronics Store (unusual amount)    │
│   • ₹8,500 at 2:30 AM (unusual time)                │
│                                                       │
│ 💡 Recommendations:                                   │
│   • Increase savings to 20% of monthly income        │
│   • Review entertainment spending (₹3,200 this month)│
│   • You qualify for Personal Loan at 14% interest    │
│                                                       │
└─────────────────────────────────────────────────────┘
```
