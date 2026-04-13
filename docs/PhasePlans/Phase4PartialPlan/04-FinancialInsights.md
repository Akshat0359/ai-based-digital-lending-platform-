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

#### Primary Dataset: Indian Banking Transactions 2019–2024 (Same as Anomaly Detection)

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/datasets/belbino/indian-banking-transactions-20192024](https://www.kaggle.com/datasets/belbino/indian-banking-transactions-20192024) |
| **Records** | ~550,000 transactions → aggregated per customer |
| **Features** | `transaction_amount`, `merchant_category`, `credit_score`, `has_loan`, `emi_amount`, `account_balance`, `state`, `channel` |
| **Notes** | Aggregate per `customer_id` to derive spending patterns, savings rate, EMI burden, and payment behaviour for health classification. Already India-native — no currency or CIBIL conversion needed. |

> **Note:** The `bukolafatunde/personal-finance` dataset was originally considered but it contains only basic transaction-level columns (Date, Amount, Account, Category, Transaction Type) without credit scores, income, or EMI data needed for meaningful financial health classification. The belbino dataset provides all required fields natively.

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
| **Healthy** | Low DTI, consistent savings, no missed payments | 80–100 |
| **AtRisk** | Moderate DTI, declining savings, occasional missed payments | 40–79 |
| **Critical** | High DTI, no savings, frequent missed payments, rising debt | 0–39 |

### Feature Engineering for Health Classification

```python
def engineer_health_features(borrower, transactions_df, loans_df):
    """Aggregate per-borrower features for financial health classification."""

    # Monthly spending by category
    monthly_spend = transactions_df.groupby('category')['amount'].sum()
    total_spend = monthly_spend.sum()

    features = {
        # Income vs Spending
        'savings_rate': (borrower.monthly_income - total_spend) / borrower.monthly_income,
        'spend_to_income_ratio': total_spend / borrower.monthly_income,

        # EMI burden
        'emi_to_income_ratio': borrower.existing_emi / borrower.monthly_income,

        # Spending diversity (entropy — higher = more diverse/healthy)
        'spending_entropy': -sum(
            (monthly_spend / total_spend) * np.log2(monthly_spend / total_spend + 1e-10)
        ),

        # Essential vs discretionary spending ratio
        'essential_spend_ratio': (
            monthly_spend.get('grocery', 0) + monthly_spend.get('utilities', 0) +
            monthly_spend.get('rent', 0) + monthly_spend.get('health', 0)
        ) / total_spend,

        # Payment behavior
        'missed_payment_count': len(loans_df[loans_df['status'] == 'missed']),
        'on_time_payment_rate': (
            len(loans_df[loans_df['status'] == 'paid_on_time']) /
            max(len(loans_df), 1)
        ),

        # Digital payment adoption
        'upi_transaction_ratio': (
            len(transactions_df[transactions_df['channel'] == 'UPI']) /
            max(len(transactions_df), 1)
        ),

        # Transaction regularity
        'avg_monthly_txn_count': len(transactions_df) / 12,

        # Credit score (if available)
        'cibil_normalized': (borrower.cibil_score or 500) / 900.0,
    }

    return features
```

### Model Training (LightGBM or Random Forest)

```python
import lightgbm as lgb

model = lgb.LGBMClassifier(
    objective='multiclass',
    num_class=3,  # Healthy, AtRisk, Critical
    n_estimators=300,
    max_depth=6,
    learning_rate=0.05,
    class_weight='balanced',  # Handle class imbalance
)

model.fit(X_train, y_train)
```

### India-Specific Expense Category Mapping

When using non-Indian datasets, remap merchant categories:

| US/Generic Category | Indian Equivalent | Examples |
|-------------------|------------------|----------|
| Grocery/Supermarket | Grocery/Kirana | BigBasket, DMart, Zepto, JioMart |
| Restaurant/Fast Food | Food & Dining | Swiggy, Zomato, local restaurants |
| Ride Share | Transport | Ola, Rapido, Metro card, Uber India |
| E-commerce | Shopping | Flipkart, Amazon.in, Meesho, Myntra |
| Streaming | Entertainment | Netflix, Hotstar, SonyLIV, Zee5 |
| Utilities | Bills & Utilities | BESCOM, MSEDCL, Tata Power, Jio, Airtel |
| Rent/Mortgage | Rent | NEFT/UPI rent transfers |
| Health Insurance | Health | Practo, PharmEasy, 1mg, Apollo 247 |
| Education | Education | Unacademy, BYJU'S, Coursera fees |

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
    float SavingsRate,
    float SpendToIncomeRatio,
    float EmiToIncomeRatio,
    float SpendingEntropy,
    float EssentialSpendRatio,
    int MissedPaymentCount,
    float OnTimePaymentRate,
    float UpiTransactionRatio,
    float AvgMonthlyTxnCount,
    float CibilNormalized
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
| **Per-class F1** | ≥ 0.70 | For each of Healthy/AtRisk/Critical |
| **Cohen's Kappa** | ≥ 0.65 | Agreement beyond chance |

---

## 7. Dashboard Integration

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
