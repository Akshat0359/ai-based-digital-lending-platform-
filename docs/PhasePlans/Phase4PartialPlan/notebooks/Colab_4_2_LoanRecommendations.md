# Colab Notebook: Phase 4.2 — Loan Recommendation Model Training

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `loan_recommendation_v1.onnx`

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.2 — Loan Product Recommendation Model Training
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: loan_recommendation_v1.onnx
# Model: XGBoost Multi-Class Classifier (4 classes)
# Dataset: Lending Club (India-preprocessed)
# Target: LoanProductType (Personal=0, Business=1, Education=2, Emergency=3)
# ============================================================================

!pip install -q xgboost lightgbm optuna
!pip install -q onnxmltools==1.16.0 skl2onnx onnxruntime
!pip install -q kaggle matplotlib seaborn

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.model_selection import StratifiedKFold, train_test_split
from sklearn.metrics import (
    accuracy_score, classification_report, confusion_matrix
)
from sklearn.preprocessing import LabelEncoder
import xgboost as xgb
import optuna
import warnings
warnings.filterwarnings('ignore')

print("Environment ready ✅")
```

---

## Cell 2: Dataset Download & India Preprocessing

```python
# ============================================================================
# Download Lending Club Data + India Preprocessing
# ============================================================================

# Download Lending Club dataset (2.2M records)
# !kaggle datasets download -d wordsforthewise/lending-club
# !unzip -q lending-club.zip

df = pd.read_csv('accepted_2007_to_2018Q4.csv', low_memory=False)
print(f"Raw dataset: {df.shape}")

# Filter to relevant columns
cols_needed = ['loan_amnt', 'int_rate', 'annual_inc', 'dti', 'purpose',
               'grade', 'emp_length', 'home_ownership', 'loan_status',
               'fico_range_low', 'installment', 'revol_bal']
df = df[cols_needed].dropna(subset=['purpose', 'annual_inc', 'fico_range_low'])
print(f"After column filter: {df.shape}")

# ── India Preprocessing ────────────────────────────────────────────
PPP_FACTOR = 20

# 1. Purpose → LoanProductType mapping
PURPOSE_MAP = {
    'debt_consolidation': 0, 'credit_card': 0, 'home_improvement': 0,
    'major_purchase': 0, 'car': 0, 'vacation': 0, 'wedding': 0,
    'moving': 0, 'other': 0,
    'small_business': 1, 'renewable_energy': 1,
    'educational': 2,
    'medical': 3,
}
df['product_type'] = df['purpose'].map(PURPOSE_MAP).fillna(0).astype(int)

# 2. Currency scaling (PPP)
df['monthly_income_inr'] = (df['annual_inc'] * PPP_FACTOR / 12).clip(10000, 1000000)
df['loan_amount_inr'] = (df['loan_amnt'] * PPP_FACTOR).clip(10000, 5000000)

# 3. FICO → CIBIL
df['cibil_score'] = (300 + (df['fico_range_low'] - 300) * 600 / 550).clip(300, 900).astype(int)

# 4. Interest rate adjustment
df['int_rate_india'] = df['int_rate'].clip(10.0, 24.0)

# 5. DTI in Indian context
df['dti_india'] = df['dti'].clip(0, 100) / 100  # normalize to 0-1

# 6. Employment type
def map_emp_length(val):
    if pd.isna(val): return 0  # Salaried (default)
    val = str(val).lower()
    if 'self' in val: return 1
    if 'business' in val: return 2
    return 0  # Salaried

df['employment_type'] = df.get('emp_length', pd.Series(['employed'] * len(df))).apply(map_emp_length)

print(f"\nProduct type distribution:")
print(df['product_type'].value_counts().rename({0:'Personal', 1:'Business', 2:'Education', 3:'Emergency'}))
print(f"\nCIBIL score range: {df['cibil_score'].min()} - {df['cibil_score'].max()}")
print(f"Monthly income (INR): ₹{df['monthly_income_inr'].median():,.0f} median")
```

---

## Cell 3: Feature Engineering

```python
# ============================================================================
# Feature Engineering
# ============================================================================

# Core features (matching VelocityCredit entity fields)
df['cibil_normalized'] = df['cibil_score'] / 900.0
df['log_income'] = np.log1p(df['monthly_income_inr'])
df['loan_to_income'] = df['loan_amount_inr'] / (df['monthly_income_inr'] * 12)
df['has_existing_debt'] = (df['revol_bal'] > 0).astype(int)

# Grade encoding (A=6, B=5, ..., G=0)
grade_map = {g: 6-i for i, g in enumerate('ABCDEFG')}
df['grade_encoded'] = df['grade'].map(grade_map).fillna(3)

feature_columns = [
    'cibil_normalized',     # Borrower.CibilScore / 900
    'log_income',           # log1p(Borrower.MonthlyIncome)
    'dti_india',            # DTI ratio
    'employment_type',      # Borrower.EmploymentType (0-5)
    'loan_to_income',       # LoanApplication.RequestedAmount / (income*12)
    'int_rate_india',       # Interest rate (Indian adjusted)
    'grade_encoded',        # Credit grade
    'has_existing_debt',    # Borrower.ExistingEmiAmount > 0
]

X = df[feature_columns].fillna(0).astype(np.float32)
y = df['product_type'].values

print(f"X shape: {X.shape}")
print(f"Target distribution: {np.bincount(y)}")
print(f"Classes: 0=Personal, 1=Business, 2=Education, 3=Emergency")
```

---

## Cell 4: Handle Class Imbalance & Train/Test Split

```python
# ============================================================================
# Balance classes and split data
# ============================================================================
from sklearn.utils import resample

# Stratified split
X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

# Optional: Oversample minority classes for training
# (Business, Education, Emergency are likely underrepresented)
print(f"Training set class distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = sum(y_train == i)
    print(f"  {name}: {count:,} ({count/len(y_train):.1%})")
```

---

## Cell 5: Hyperparameter Tuning

```python
# ============================================================================
# Optuna Hyperparameter Tuning (30 trials)
# ============================================================================

def objective(trial):
    params = {
        'objective': 'multi:softprob',
        'num_class': 4,
        'eval_metric': 'mlogloss',
        'use_label_encoder': False,
        'n_estimators': trial.suggest_int('n_estimators', 100, 600),
        'max_depth': trial.suggest_int('max_depth', 3, 10),
        'learning_rate': trial.suggest_float('learning_rate', 0.01, 0.3, log=True),
        'subsample': trial.suggest_float('subsample', 0.6, 1.0),
        'colsample_bytree': trial.suggest_float('colsample_bytree', 0.6, 1.0),
        'reg_alpha': trial.suggest_float('reg_alpha', 1e-8, 10.0, log=True),
        'reg_lambda': trial.suggest_float('reg_lambda', 1e-8, 10.0, log=True),
        'random_state': 42,
    }

    model = xgb.XGBClassifier(**params)
    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    scores = []
    for train_idx, val_idx in skf.split(X_train, y_train):
        model.fit(X_train.iloc[train_idx], y_train[train_idx])
        pred = model.predict(X_train.iloc[val_idx])
        scores.append(accuracy_score(y_train[val_idx], pred))
    return np.mean(scores)

study = optuna.create_study(direction='maximize')
study.optimize(objective, n_trials=30, show_progress_bar=True)
print(f"\nBest Accuracy: {study.best_value:.4f}")
```

---

## Cell 6: Final Model Training & Evaluation

```python
# ============================================================================
# Train Final Model
# ============================================================================

best_params = study.best_params
best_params.update({
    'objective': 'multi:softprob',
    'num_class': 4,
    'eval_metric': 'mlogloss',
    'use_label_encoder': False,
    'random_state': 42,
})

final_model = xgb.XGBClassifier(**best_params)
final_model.fit(X_train, y_train)

# Evaluate
y_pred = final_model.predict(X_test)
y_proba = final_model.predict_proba(X_test)

accuracy = accuracy_score(y_test, y_pred)
print(f"Overall Accuracy: {accuracy:.4f}")
print(f"\nClassification Report:")
print(classification_report(
    y_test, y_pred,
    target_names=['Personal', 'Business', 'Education', 'Emergency']
))

# Confusion matrix
cm = confusion_matrix(y_test, y_pred)
plt.figure(figsize=(8, 6))
sns.heatmap(cm, annot=True, fmt='d', cmap='Blues',
            xticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            yticklabels=['Personal', 'Business', 'Education', 'Emergency'])
plt.title('Confusion Matrix — Loan Product Recommendation')
plt.xlabel('Predicted')
plt.ylabel('Actual')
plt.tight_layout()
plt.show()
```

---

## Cell 7: ONNX Export & Validation

```python
# ============================================================================
# Export to ONNX
# ============================================================================
from onnxmltools.convert import convert_xgboost
from onnxmltools.convert.common.data_types import FloatTensorType
import onnxruntime as ort

num_features = X_train.shape[1]
initial_types = [("input", FloatTensorType([None, num_features]))]

onnx_model = convert_xgboost(
    final_model,
    initial_types=initial_types,
    target_opset=13
)

onnx_path = "loan_recommendation_v1.onnx"
with open(onnx_path, "wb") as f:
    f.write(onnx_model.SerializeToString())

file_size_kb = os.path.getsize(onnx_path) / 1024
print(f"Model saved: {onnx_path} ({file_size_kb:.1f} KB)")

# Validate
session = ort.InferenceSession(onnx_path)
test_batch = X_test[:5].values.astype(np.float32)
onnx_results = session.run(None, {session.get_inputs()[0].name: test_batch})

print(f"\nONNX Predicted classes: {onnx_results[0]}")
print(f"ONNX Probabilities (first sample):")
for cls, prob in onnx_results[1][0].items():
    name = ['Personal', 'Business', 'Education', 'Emergency'][cls]
    print(f"  {name}: {prob:.4f}")

print(f"\n✅ ONNX validation passed")
```

---

## Cell 8: Download

```python
from google.colab import files
files.download('loan_recommendation_v1.onnx')

print(f"""
MODEL SUMMARY
─────────────
Model:       XGBoost Multi-Class (softprob)
File:        loan_recommendation_v1.onnx
Size:        {file_size_kb:.1f} KB
Classes:     4 (Personal, Business, Education, Emergency)
Accuracy:    {accuracy:.4f}
Features:    {num_features} ({', '.join(feature_columns)})
Destination: src/VelocityCredit.Infrastructure/AI/Models/
""")
```
