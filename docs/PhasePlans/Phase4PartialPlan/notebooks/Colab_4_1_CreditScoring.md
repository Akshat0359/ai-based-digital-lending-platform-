# Colab Notebook: Phase 4.1 — Credit Scoring Model Training

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `credit_scoring_v1.onnx`

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.1 — Credit Scoring Model Training
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: credit_scoring_v1.onnx
# Model: LightGBM Binary Classifier
# Dataset: CreditRiskModelling CIBIL (Kaggle) + Home Credit supplement
# ============================================================================

!pip install -q lightgbm xgboost optuna shap
!pip install -q onnxmltools==1.16.0 skl2onnx onnxruntime
!pip install -q kaggle matplotlib seaborn

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.model_selection import StratifiedKFold, cross_val_score
from sklearn.metrics import (
    roc_auc_score, classification_report, confusion_matrix,
    precision_recall_curve, roc_curve
)
import lightgbm as lgb
import optuna
import shap
import warnings
warnings.filterwarnings('ignore')

print("Environment ready ✅")
```

---

## Cell 2: Dataset Download

```python
# ============================================================================
# Download CIBIL Credit Risk Dataset from Kaggle
# ============================================================================

# Option A: Kaggle API (upload kaggle.json first)
# !kaggle datasets download -d heydido/creditriskmodelling-cibil-dataset
# !unzip -q creditriskmodelling-cibil-dataset.zip

# Option B: Direct upload from Google Drive
# from google.colab import drive
# drive.mount('/content/drive')
# df = pd.read_csv('/content/drive/MyDrive/datasets/cibil_credit_risk.csv')

# Option C: Use sample data for testing
# Replace with actual path after download
df = pd.read_csv('cibil_credit_risk.csv')
print(f"Dataset shape: {df.shape}")
print(f"Columns: {df.columns.tolist()}")
df.head()
```

---

## Cell 3: Exploratory Data Analysis

```python
# ============================================================================
# EDA — Understand the Indian credit data
# ============================================================================

print("=" * 60)
print("DATASET OVERVIEW")
print("=" * 60)
print(f"Records: {len(df):,}")
print(f"Features: {df.shape[1]}")
print(f"\nTarget distribution (Approved_Flag):")
print(df['Approved_Flag'].value_counts())
print(f"\nMissing values:")
print(df.isnull().sum()[df.isnull().sum() > 0])

# CIBIL score distribution
fig, axes = plt.subplots(1, 3, figsize=(18, 5))

axes[0].hist(df['Credit_Score'].dropna(), bins=50, edgecolor='black')
axes[0].set_title('CIBIL Score Distribution')
axes[0].set_xlabel('CIBIL Score (300-900)')
axes[0].axvline(x=650, color='r', linestyle='--', label='Min for Good')
axes[0].legend()

# Risk tier distribution
df['Approved_Flag'].value_counts().plot(kind='bar', ax=axes[1], color=['green', 'blue', 'orange', 'red'])
axes[1].set_title('Risk Tier Distribution (P1=Best → P4=Worst)')
axes[1].set_xlabel('Approved_Flag')

# Class imbalance check
binary_target = (df['Approved_Flag'].isin(['P3', 'P4'])).astype(int)
axes[2].pie([binary_target.sum(), len(binary_target) - binary_target.sum()],
            labels=['Default (P3-P4)', 'Non-Default (P1-P2)'],
            autopct='%1.1f%%', colors=['red', 'green'])
axes[2].set_title('Binary Classification Split')

plt.tight_layout()
plt.show()

print(f"\nDefault rate: {binary_target.mean():.2%}")
```

---

## Cell 4: Feature Engineering

```python
# ============================================================================
# Feature Engineering — Match VelocityCredit Borrower entity fields
# ============================================================================

# Create binary target: P1-P2 = 0 (non-default), P3-P4 = 1 (default)
df['target'] = (df['Approved_Flag'].isin(['P3', 'P4'])).astype(int)

# Feature engineering
feature_columns = [
    'Credit_Score',           # → Borrower.CibilScore
    'Total_TL',               # Total trade lines
    'Tot_Active_TL',          # Active credit accounts
    'Tot_Closed_TL',          # Closed accounts
    'Total_TL_opened_L6M',   # Recent credit activity
    'pct_tl_open_L6M',       # % recent openings
    'pct_active_tl',          # % active accounts
    'CC_TL',                  # Credit card lines
    'PL_TL',                  # Personal loan lines
    'Home_TL',                # Home loan lines
    'Gold_TL',                # Gold loan lines
    'Secured_TL',             # Secured loans
    'Unsecured_TL',           # Unsecured loans
    'Age_Oldest_TL',          # Credit history maturity
    'Age_Newest_TL',          # Most recent account age
]

# Select available columns (dataset may vary)
available_features = [col for col in feature_columns if col in df.columns]
print(f"Using {len(available_features)} features: {available_features}")

# Add engineered features
if 'Credit_Score' in df.columns:
    df['cibil_normalized'] = df['Credit_Score'] / 900.0
    available_features.append('cibil_normalized')

if 'Tot_Active_TL' in df.columns and 'Total_TL' in df.columns:
    df['active_ratio'] = df['Tot_Active_TL'] / (df['Total_TL'] + 1)
    available_features.append('active_ratio')

if 'Unsecured_TL' in df.columns and 'Secured_TL' in df.columns:
    df['unsecured_ratio'] = df['Unsecured_TL'] / (df['Unsecured_TL'] + df['Secured_TL'] + 1)
    available_features.append('unsecured_ratio')

# Prepare X and y
X = df[available_features].fillna(0).astype(np.float32)
y = df['target'].values

print(f"\nX shape: {X.shape}")
print(f"y distribution: 0={sum(y==0):,}, 1={sum(y==1):,}")
print(f"Default rate: {y.mean():.2%}")
```

---

## Cell 5: Hyperparameter Tuning with Optuna

```python
# ============================================================================
# Hyperparameter Tuning — Optuna (50 trials)
# ============================================================================

def objective(trial):
    params = {
        'objective': 'binary',
        'metric': 'auc',
        'verbosity': -1,
        'n_estimators': trial.suggest_int('n_estimators', 100, 800),
        'max_depth': trial.suggest_int('max_depth', 3, 12),
        'learning_rate': trial.suggest_float('learning_rate', 0.01, 0.3, log=True),
        'num_leaves': trial.suggest_int('num_leaves', 20, 150),
        'min_child_samples': trial.suggest_int('min_child_samples', 10, 100),
        'subsample': trial.suggest_float('subsample', 0.6, 1.0),
        'colsample_bytree': trial.suggest_float('colsample_bytree', 0.6, 1.0),
        'reg_alpha': trial.suggest_float('reg_alpha', 1e-8, 10.0, log=True),
        'reg_lambda': trial.suggest_float('reg_lambda', 1e-8, 10.0, log=True),
        'scale_pos_weight': sum(y == 0) / sum(y == 1),
    }

    model = lgb.LGBMClassifier(**params, random_state=42)

    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    scores = cross_val_score(model, X, y, cv=skf, scoring='roc_auc')
    return scores.mean()

study = optuna.create_study(direction='maximize')
study.optimize(objective, n_trials=50, show_progress_bar=True)

print(f"\nBest AUC: {study.best_value:.4f}")
print(f"Best params: {study.best_params}")
```

---

## Cell 6: Final Model Training

```python
# ============================================================================
# Train Final Model with Best Parameters
# ============================================================================
from sklearn.model_selection import train_test_split

X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

best_params = study.best_params
best_params['objective'] = 'binary'
best_params['metric'] = 'auc'
best_params['verbosity'] = -1
best_params['scale_pos_weight'] = sum(y_train == 0) / sum(y_train == 1)
best_params['random_state'] = 42

final_model = lgb.LGBMClassifier(**best_params)
final_model.fit(
    X_train, y_train,
    eval_set=[(X_test, y_test)],
)

# Evaluate
y_proba = final_model.predict_proba(X_test)[:, 1]
y_pred = final_model.predict(X_test)

auc = roc_auc_score(y_test, y_proba)
print(f"\n{'='*60}")
print(f"FINAL MODEL EVALUATION")
print(f"{'='*60}")
print(f"AUC-ROC: {auc:.4f}")
print(f"\nClassification Report:")
print(classification_report(y_test, y_pred, target_names=['Non-Default', 'Default']))
```

---

## Cell 7: SHAP Explainability

```python
# ============================================================================
# SHAP Analysis — Feature Importance (Required for RBI compliance)
# ============================================================================

explainer = shap.TreeExplainer(final_model)
shap_values = explainer.shap_values(X_test)

# Summary plot
fig, ax = plt.subplots(figsize=(10, 8))
shap.summary_plot(shap_values[1], X_test, feature_names=available_features, show=False)
plt.title('SHAP Feature Importance — Credit Scoring Model')
plt.tight_layout()
plt.show()

# Top 5 features
feature_importance = pd.DataFrame({
    'feature': available_features,
    'mean_shap': np.abs(shap_values[1]).mean(axis=0)
}).sort_values('mean_shap', ascending=False)

print("\nTop 10 features by SHAP importance:")
print(feature_importance.head(10).to_string(index=False))
```

---

## Cell 8: ONNX Export & Validation

```python
# ============================================================================
# Export to ONNX Format
# ============================================================================
import onnxmltools
from onnxmltools.convert import convert_lightgbm
from onnxmltools.convert.common.data_types import FloatTensorType
import onnxruntime as ort

num_features = X_train.shape[1]
initial_types = [("input", FloatTensorType([None, num_features]))]

onnx_model = convert_lightgbm(
    final_model,
    initial_types=initial_types,
    target_opset=13  # Required for .NET ONNX Runtime 1.24.4
)

# Save
onnx_path = "credit_scoring_v1.onnx"
with open(onnx_path, "wb") as f:
    f.write(onnx_model.SerializeToString())

file_size_kb = os.path.getsize(onnx_path) / 1024
print(f"Model saved: {onnx_path} ({file_size_kb:.1f} KB)")

# Validate ONNX inference matches Python
session = ort.InferenceSession(onnx_path)
input_name = session.get_inputs()[0].name
output_names = [o.name for o in session.get_outputs()]
print(f"Input: {input_name}, shape: {session.get_inputs()[0].shape}")
print(f"Outputs: {output_names}")

# Test prediction
test_batch = X_test[:10].values.astype(np.float32)
onnx_results = session.run(None, {input_name: test_batch})

print(f"\nONNX Labels: {onnx_results[0]}")
print(f"ONNX Probabilities (first 3):")
for i, prob in enumerate(onnx_results[1][:3]):
    print(f"  Sample {i}: P(default)={prob.get(1, 0):.4f}")

# Compare with Python predictions
python_proba = final_model.predict_proba(test_batch)[:, 1]
onnx_proba = [p.get(1, 0) for p in onnx_results[1]][:10]
max_diff = max(abs(a - b) for a, b in zip(python_proba, onnx_proba))
print(f"\nMax prediction difference (Python vs ONNX): {max_diff:.6f}")
assert max_diff < 1e-4, "ONNX predictions differ significantly from Python!"
print("✅ ONNX validation passed — predictions match Python model")
```

---

## Cell 9: Download Model

```python
# ============================================================================
# Download for .NET Integration
# ============================================================================

# Download from Colab
from google.colab import files
files.download('credit_scoring_v1.onnx')

# Copy to project path:
# src/VelocityCredit.Infrastructure/AI/Models/credit_scoring_v1.onnx

print(f"""
{'='*60}
MODEL SUMMARY
{'='*60}
Model:          LightGBM Binary Classifier
File:           credit_scoring_v1.onnx
Size:           {file_size_kb:.1f} KB
Features:       {num_features}
AUC-ROC:        {auc:.4f}
Input name:     {input_name}
Output names:   {output_names}
Target opset:   13
OnnxRuntime:    1.24.4 (.NET compatible)

Feature order (MUST match .NET code):
{chr(10).join(f'  [{i}] {f}' for i, f in enumerate(available_features))}
{'='*60}
""")
```
