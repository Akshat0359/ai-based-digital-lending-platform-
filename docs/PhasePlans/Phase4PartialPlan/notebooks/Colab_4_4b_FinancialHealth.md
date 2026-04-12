# Colab Notebook: Phase 4.4b — Financial Health Classification

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `financial_health_v1.onnx`

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.4b — Financial Health Classification
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: financial_health_v1.onnx
# Model: Random Forest (3-class: Healthy, AtRisk, Critical)
# Dataset: Personal Finance ML Dataset (Kaggle, India-remapped)
# ============================================================================

!pip install -q scikit-learn lightgbm
!pip install -q skl2onnx onnxruntime
!pip install -q matplotlib seaborn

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

## Cell 2: Dataset Download & India Preprocessing

```python
# ============================================================================
# Dataset: Personal Finance ML Dataset (with India remapping)
# ============================================================================

# !kaggle datasets download -d bukolafatunde/personal-finance
# !unzip -q personal-finance.zip

# For demo: generate synthetic Indian financial health data
np.random.seed(42)
n_borrowers = 10000

# Generate borrower financial profiles
data = {
    'monthly_income': np.random.lognormal(11, 0.6, n_borrowers).clip(15000, 500000),
    'total_monthly_spend': None,  # computed below
    'emi_amount': None,
    'savings_amount': None,
    'cibil_score': np.random.normal(700, 80, n_borrowers).clip(300, 900).astype(int),
    'missed_payments': np.random.poisson(0.5, n_borrowers).clip(0, 12),
    'total_payments': np.random.poisson(24, n_borrowers).clip(1, 60),
}

df = pd.DataFrame(data)

# Generate spending patterns (60-95% of income)
spend_ratio = np.random.uniform(0.4, 1.1, n_borrowers)
df['total_monthly_spend'] = (df['monthly_income'] * spend_ratio).clip(5000, 600000)

# EMI amounts (0-60% of income)
emi_ratio = np.random.uniform(0, 0.6, n_borrowers)
df['emi_amount'] = (df['monthly_income'] * emi_ratio).clip(0, 300000)

# Category-wise spending (Indian context)
df['grocery_spend'] = df['total_monthly_spend'] * np.random.uniform(0.15, 0.30, n_borrowers)
df['utilities_spend'] = df['total_monthly_spend'] * np.random.uniform(0.05, 0.15, n_borrowers)
df['rent_spend'] = df['total_monthly_spend'] * np.random.uniform(0.15, 0.35, n_borrowers)
df['food_dining_spend'] = df['total_monthly_spend'] * np.random.uniform(0.05, 0.15, n_borrowers)
df['entertainment_spend'] = df['total_monthly_spend'] * np.random.uniform(0.02, 0.10, n_borrowers)
df['transport_spend'] = df['total_monthly_spend'] * np.random.uniform(0.03, 0.10, n_borrowers)
df['health_spend'] = df['total_monthly_spend'] * np.random.uniform(0.02, 0.08, n_borrowers)

# UPI transaction ratio (higher = more digital)
df['upi_ratio'] = np.random.beta(5, 3, n_borrowers)  # Skewed toward higher UPI usage

# Monthly transaction count
df['monthly_txn_count'] = np.random.poisson(30, n_borrowers).clip(5, 200)

print(f"Generated {n_borrowers} borrower profiles")
print(f"Income range: ₹{df['monthly_income'].min():,.0f} - ₹{df['monthly_income'].max():,.0f}")
```

---

## Cell 3: Feature Engineering & Label Generation

```python
# ============================================================================
# Feature Engineering + Health Label Generation
# ============================================================================

# Derived features
df['savings_rate'] = ((df['monthly_income'] - df['total_monthly_spend']) / df['monthly_income']).clip(-0.5, 0.8)
df['spend_to_income'] = (df['total_monthly_spend'] / df['monthly_income']).clip(0, 2)
df['emi_to_income'] = (df['emi_amount'] / df['monthly_income']).clip(0, 1)
df['on_time_rate'] = (1 - df['missed_payments'] / df['total_payments']).clip(0, 1)
df['cibil_normalized'] = df['cibil_score'] / 900.0

# Essential spend ratio
df['essential_ratio'] = (
    (df['grocery_spend'] + df['utilities_spend'] + df['rent_spend'] + df['health_spend'])
    / df['total_monthly_spend']
).clip(0, 1)

# Spending entropy (diversity)
categories = ['grocery_spend', 'utilities_spend', 'rent_spend', 'food_dining_spend',
              'entertainment_spend', 'transport_spend', 'health_spend']
cat_fractions = df[categories].div(df['total_monthly_spend'], axis=0).clip(1e-10, 1)
df['spending_entropy'] = -(cat_fractions * np.log2(cat_fractions)).sum(axis=1)

# ── Generate Health Labels ──
# Healthy: savings_rate > 0.15 AND emi_to_income < 0.4 AND on_time_rate > 0.9
# Critical: savings_rate < 0 OR emi_to_income > 0.6 OR on_time_rate < 0.7
# AtRisk: everything else

conditions = [
    (df['savings_rate'] < 0) | (df['emi_to_income'] > 0.6) | (df['on_time_rate'] < 0.7),
    (df['savings_rate'] > 0.15) & (df['emi_to_income'] < 0.4) & (df['on_time_rate'] > 0.9),
]
labels = [2, 0]  # 2=Critical, 0=Healthy
df['health_label'] = np.select(conditions, labels, default=1)  # 1=AtRisk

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

X = df[feature_columns].astype(np.float32)
y = df['health_label'].values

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
Features:    {len(feature_columns)}
  {chr(10).join(f'  [{i}] {f}' for i, f in enumerate(feature_columns))}
Destination: src/VelocityCredit.Infrastructure/AI/Models/
""")
```
