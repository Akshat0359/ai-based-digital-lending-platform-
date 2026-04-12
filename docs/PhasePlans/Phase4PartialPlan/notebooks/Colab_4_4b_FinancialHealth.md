# Colab Notebook: Phase 4.4b — Financial Health Classification

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `financial_health_v1.onnx`

---

## Cell 0: GPU Setup (Optional)

```python
# ============================================================================
# GPU Configuration (Optional)
# ============================================================================
# Random Forest is CPU-based. GPU helps if you switch to LightGBM later.
# Go to Runtime → Change runtime type → select GPU if desired.

import subprocess
try:
    gpu_info = subprocess.check_output(['nvidia-smi'], text=True)
    print(gpu_info)
    USE_GPU = True
    print("✅ GPU detected — available for LightGBM upgrade if needed")
except Exception:
    USE_GPU = False
    print("ℹ️ No GPU detected — Random Forest uses CPU (fine for this dataset)")
```

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.4b — Financial Health Classification
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: financial_health_v1.onnx
# Model: Random Forest (3-class: Healthy, AtRisk, Critical)
# Dataset: belbino/indian-banking-transactions-20192024 (Kaggle)
#          — Aggregated per customer to derive financial health features
#
# NOTE: bukolafatunde/personal-finance was originally considered but it only
# contains basic transaction columns (Date, Amount, Account, Category,
# Transaction Type) without credit scores, income, EMI, or loan data.
# The belbino dataset has all required fields: credit_score, has_loan,
# emi_amount, account_balance, merchant_category — ideal for deriving
# per-borrower financial health metrics.
# ============================================================================

!pip install -q scikit-learn lightgbm
!pip install -q skl2onnx onnxruntime
!pip install -q kaggle matplotlib seaborn

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.ensemble import RandomForestClassifier
from sklearn.model_selection import StratifiedKFold, train_test_split, cross_val_score
from sklearn.metrics import accuracy_score, classification_report, confusion_matrix
from skl2onnx import to_onnx
import onnxruntime as ort
import warnings
warnings.filterwarnings('ignore')

print("Environment ready ✅")
```

---

## Cell 2: Dataset Download & Customer Aggregation

```python
# ============================================================================
# Load Indian Banking Transactions & Aggregate Per Customer
# ============================================================================
# We use the same belbino/indian-banking-transactions-20192024 dataset
# as Phase 4.4a, but aggregate per customer_id to build per-borrower
# financial health profiles.
#
# Key columns used:
#   - customer_id       → Group by
#   - transaction_amount → Spending patterns
#   - merchant_category  → Spending diversity (entropy)
#   - credit_score       → CIBIL equivalent
#   - has_loan           → Existing debt indicator
#   - emi_amount         → EMI burden
#   - account_balance    → Savings proxy
#   - transaction_type   → UPI adoption ratio
#   - is_fraud           → Payment risk indicator
#   - transaction_hour   → Transaction regularity
# ============================================================================

# !kaggle datasets download -d belbino/indian-banking-transactions-20192024
# !unzip -q indian-banking-transactions-20192024.zip

import glob
csv_files = glob.glob('*.csv')
data_file = csv_files[0] if csv_files else 'indian_banking_transactions.csv'

txns = pd.read_csv(data_file, low_memory=False)
print(f"Raw transactions: {txns.shape}")
print(f"Unique customers: {txns['customer_id'].nunique():,}")
print(f"Columns: {txns.columns.tolist()}")

# ── Aggregate per customer ─────────────────────────────────────────
customers = txns.groupby('customer_id').agg(
    # Spending metrics
    total_spend=('transaction_amount', 'sum'),
    avg_txn_amount=('transaction_amount', 'mean'),
    max_txn_amount=('transaction_amount', 'max'),
    txn_count=('transaction_amount', 'count'),

    # Account balance (last known balance as proxy for savings)
    last_balance=('account_balance', 'last'),
    avg_balance=('account_balance', 'mean'),

    # Credit score (take the mode/most common value per customer)
    credit_score=('credit_score', lambda x: x.mode().iloc[0] if len(x.mode()) > 0 else 650),

    # Loan info
    has_loan=('has_loan', 'max'),  # 1 if any transaction shows has_loan=1
    avg_emi=('emi_amount', 'mean'),

    # Fraud/risk
    fraud_count=('is_fraud', 'sum'),
).reset_index()

print(f"\nAggregated customer profiles: {len(customers):,}")

# ── Spending diversity per customer ────────────────────────────────
# Calculate spending entropy (how diverse are their spending categories)
def spending_entropy(group):
    """Shannon entropy of spending across merchant categories."""
    category_spend = group.groupby('merchant_category')['transaction_amount'].sum()
    total = category_spend.sum()
    if total == 0:
        return 0.0
    fractions = category_spend / total
    fractions = fractions[fractions > 0]
    return float(-(fractions * np.log2(fractions)).sum())

entropy_df = txns.groupby('customer_id').apply(spending_entropy).reset_index()
entropy_df.columns = ['customer_id', 'spending_entropy']
customers = customers.merge(entropy_df, on='customer_id', how='left')

# ── Essential spend ratio per customer ─────────────────────────────
essential_categories = ['Food & Dining', 'Grocery', 'Utilities', 'Health',
                        'Rent', 'EMI', 'Bills']  # Adjust based on actual categories

def essential_ratio(group):
    """Ratio of essential spending to total spending."""
    total = group['transaction_amount'].sum()
    if total == 0:
        return 0.5
    essential = group[group['merchant_category'].isin(essential_categories)]['transaction_amount'].sum()
    return float(essential / total)

essential_df = txns.groupby('customer_id').apply(essential_ratio).reset_index()
essential_df.columns = ['customer_id', 'essential_ratio']
customers = customers.merge(essential_df, on='customer_id', how='left')

# ── UPI adoption ratio per customer ───────────────────────────────
def upi_ratio(group):
    """Ratio of UPI transactions to total transactions."""
    total = len(group)
    if total == 0:
        return 0.0
    upi_count = len(group[group['transaction_type'].str.contains('UPI', case=False, na=False)])
    return float(upi_count / total)

upi_df = txns.groupby('customer_id').apply(upi_ratio).reset_index()
upi_df.columns = ['customer_id', 'upi_ratio']
customers = customers.merge(upi_df, on='customer_id', how='left')

print(f"\nFinal customer profiles shape: {customers.shape}")
print(f"Sample:")
customers.head()
```

---

## Cell 3: Feature Engineering & Label Generation

```python
# ============================================================================
# Feature Engineering + Health Label Generation
# ============================================================================

# Derived features
# Estimate monthly income from average balance + spending (heuristic)
# The 0.3 factor assumes average savings account balance represents ~30%
# of monthly income (typical Indian middle-class savings rate of 20-35%).
# This is a rough proxy — in production, actual income comes from Borrower.MonthlyIncome.
customers['est_monthly_income'] = (customers['avg_balance'] * 0.3 + customers['total_spend'] / 12).clip(15000, 500000)

# Savings rate proxy: (avg_balance - avg_monthly_spend) / est_income
customers['monthly_spend'] = customers['total_spend'] / 12
customers['savings_rate'] = (
    (customers['est_monthly_income'] - customers['monthly_spend']) /
    customers['est_monthly_income']
).clip(-0.5, 0.8)

# Spend to income ratio
customers['spend_to_income'] = (
    customers['monthly_spend'] / customers['est_monthly_income']
).clip(0, 2)

# EMI to income ratio
customers['emi_to_income'] = (
    customers['avg_emi'].fillna(0) / customers['est_monthly_income']
).clip(0, 1)

# On-time payment rate (inverse of fraud rate as proxy)
customers['on_time_rate'] = (
    1 - customers['fraud_count'] / customers['txn_count']
).clip(0, 1)

# CIBIL normalized
customers['cibil_normalized'] = customers['credit_score'] / 900.0

# Monthly transaction count (average)
customers['monthly_txn_count'] = customers['txn_count'] / 12

# ── Generate Health Labels ──
# Healthy: savings_rate > 0.15 AND emi_to_income < 0.4 AND on_time_rate > 0.9 AND cibil > 0.75
# Critical: savings_rate < 0 OR emi_to_income > 0.6 OR on_time_rate < 0.7 OR cibil < 0.5
# AtRisk: everything else

conditions = [
    (customers['savings_rate'] < 0) | (customers['emi_to_income'] > 0.6) |
    (customers['on_time_rate'] < 0.7) | (customers['cibil_normalized'] < 0.55),

    (customers['savings_rate'] > 0.15) & (customers['emi_to_income'] < 0.4) &
    (customers['on_time_rate'] > 0.9) & (customers['cibil_normalized'] > 0.75),
]
labels = [2, 0]  # 2=Critical, 0=Healthy
customers['health_label'] = np.select(conditions, labels, default=1)  # 1=AtRisk

# Feature columns for model
feature_columns = [
    'savings_rate',
    'spend_to_income',
    'emi_to_income',
    'spending_entropy',
    'essential_ratio',
    'on_time_rate',
    'upi_ratio',
    'monthly_txn_count',
    'cibil_normalized',
]

X = customers[feature_columns].fillna(0).astype(np.float32)
y = customers['health_label'].values

print(f"\nHealth distribution:")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    count = sum(y == i)
    print(f"  {name}: {count:,} ({count/len(y):.1%})")

print(f"\nFeatures ({len(feature_columns)}): {feature_columns}")
```

---

## Cell 4: Model Training

```python
# ============================================================================
# Random Forest Training (3-class)
# ============================================================================

X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

model = RandomForestClassifier(
    n_estimators=300,
    max_depth=10,
    min_samples_split=10,
    min_samples_leaf=5,
    class_weight='balanced',
    random_state=42,
    n_jobs=-1
)

# Cross-validation
skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
cv_scores = cross_val_score(model, X_train, y_train, cv=skf, scoring='accuracy')
print(f"CV Accuracy: {cv_scores.mean():.4f} ± {cv_scores.std():.4f}")

# Final training
model.fit(X_train, y_train)
y_pred = model.predict(X_test)
y_proba = model.predict_proba(X_test)

accuracy = accuracy_score(y_test, y_pred)
print(f"\nTest Accuracy: {accuracy:.4f}")
print(f"\nClassification Report:")
print(classification_report(
    y_test, y_pred,
    target_names=['Healthy', 'AtRisk', 'Critical']
))

# Feature importance
importance = pd.DataFrame({
    'feature': feature_columns,
    'importance': model.feature_importances_
}).sort_values('importance', ascending=False)

print("\nFeature Importance:")
print(importance.to_string(index=False))
```

---

## Cell 5: Visualization

```python
# ============================================================================
# Visualizations
# ============================================================================

fig, axes = plt.subplots(1, 3, figsize=(18, 5))

# Confusion matrix
cm = confusion_matrix(y_test, y_pred)
sns.heatmap(cm, annot=True, fmt='d', cmap='Greens', ax=axes[0],
            xticklabels=['Healthy', 'AtRisk', 'Critical'],
            yticklabels=['Healthy', 'AtRisk', 'Critical'])
axes[0].set_title('Confusion Matrix')
axes[0].set_xlabel('Predicted')
axes[0].set_ylabel('Actual')

# Feature importance
axes[1].barh(importance['feature'], importance['importance'], color='teal')
axes[1].set_title('Feature Importance')
axes[1].set_xlabel('Importance')

# Health score distribution
health_scores = y_proba[:, 0] * 100  # P(Healthy) as score
axes[2].hist(health_scores, bins=50, edgecolor='black', color='skyblue')
axes[2].set_title('Financial Health Score Distribution')
axes[2].set_xlabel('Health Score (0-100)')
axes[2].axvline(x=40, color='red', linestyle='--', label='Critical threshold')
axes[2].axvline(x=80, color='green', linestyle='--', label='Healthy threshold')
axes[2].legend()

plt.tight_layout()
plt.show()
```

---

## Cell 6: ONNX Export

```python
# ============================================================================
# Export to ONNX
# ============================================================================

onnx_model = to_onnx(
    model,
    X_train[:1].values.astype(np.float32),
    target_opset=13
)

onnx_path = "financial_health_v1.onnx"
with open(onnx_path, "wb") as f:
    f.write(onnx_model.SerializeToString())

file_size_kb = os.path.getsize(onnx_path) / 1024

# Validate
session = ort.InferenceSession(onnx_path)
test_batch = X_test[:5].values.astype(np.float32)
onnx_results = session.run(None, {session.get_inputs()[0].name: test_batch})

print(f"Model saved: {onnx_path} ({file_size_kb:.1f} KB)")
print(f"ONNX labels: {onnx_results[0][:5]}")
print(f"ONNX probabilities: {onnx_results[1][:3]}")

# Verify match
python_pred = model.predict(X_test[:5].values.astype(np.float32))
assert np.array_equal(onnx_results[0], python_pred), "Prediction mismatch!"
print(f"✅ ONNX validation passed")
```

---

## Cell 7: Health Score Mapping

```python
# ============================================================================
# Health Score Mapping (for .NET integration)
# ============================================================================

def compute_health_score(probabilities):
    """
    Convert class probabilities to a 0-100 health score.
    P(Healthy)*100 weighted, with P(Critical) penalty.
    """
    p_healthy, p_atrisk, p_critical = probabilities
    score = p_healthy * 100 - p_critical * 30
    return max(0, min(100, round(score)))

# Test
for i in range(5):
    proba = y_proba[i]
    score = compute_health_score(proba)
    label = ['Healthy', 'AtRisk', 'Critical'][y_pred[i]]
    print(f"Borrower {i}: Score={score}, Category={label}, "
          f"P=[H:{proba[0]:.2f}, A:{proba[1]:.2f}, C:{proba[2]:.2f}]")
```

---

## Cell 8: Download

```python
from google.colab import files
files.download('financial_health_v1.onnx')

print(f"""
MODEL SUMMARY
─────────────
Model:       Random Forest (3-class)
File:        financial_health_v1.onnx
Size:        {file_size_kb:.1f} KB
Classes:     3 (Healthy=0, AtRisk=1, Critical=2)
Accuracy:    {accuracy:.4f}
GPU Used:    {USE_GPU} (RF is CPU-only; GPU available for LightGBM upgrade)
Dataset:     belbino/indian-banking-transactions-20192024 (aggregated per customer)
Features:    {len(feature_columns)}
  {chr(10).join(f'  [{i}] {f}' for i, f in enumerate(feature_columns))}
Destination: src/VelocityCredit.Infrastructure/AI/Models/

NOTE: This model uses customer-level aggregated features derived from the
      Indian Banking Transactions dataset. The same dataset powers Phase 4.4a
      (anomaly detection) at the transaction level.
""")
```
