# Colab Notebook: Phase 4.1 — Credit Scoring Model Training

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `credit_scoring_v1.onnx`

---

## Cell 0: GPU Setup (Optional)

```python
# ============================================================================
# GPU Configuration (Optional — enable if you want faster Optuna trials)
# ============================================================================
# Go to Runtime → Change runtime type → select GPU (T4 free tier)
# LightGBM can use GPU for faster training on large datasets.

import subprocess
try:
    gpu_info = subprocess.check_output(['nvidia-smi'], text=True)
    print(gpu_info)
    USE_GPU = True
    print("✅ GPU detected — LightGBM will use device='gpu'")
except Exception:
    USE_GPU = False
    print("ℹ️ No GPU detected — using CPU (still fast for this dataset size)")
```

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.1 — Credit Scoring Model Training
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: credit_scoring_v1.onnx
# Model: LightGBM Binary Classifier
# Dataset: CreditRiskModelling CIBIL (Kaggle) — xlsx format
# ============================================================================

!pip install -q lightgbm xgboost optuna shap
!pip install -q onnxmltools==1.16.0 skl2onnx onnxruntime
!pip install -q kaggle matplotlib seaborn openpyxl

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.model_selection import StratifiedKFold, cross_val_score, train_test_split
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

## Cell 2: Dataset Download & Load

```python
# ============================================================================
# Download CIBIL Credit Risk Dataset from Kaggle
# ============================================================================
# This dataset contains THREE .xlsx files:
#   - case_study1.xlsx  — Primary dataset with CIBIL features + risk labels
#   - case_study2.xlsx  — Supplementary borrower profiles
#   - features_target_description.xlsx — Data dictionary
# ============================================================================

# Option A: Kaggle API (upload kaggle.json to Colab first)
# from google.colab import files
# files.upload()  # Upload your kaggle.json
# !mkdir -p ~/.kaggle && mv kaggle.json ~/.kaggle/ && chmod 600 ~/.kaggle/kaggle.json
# !kaggle datasets download -d heydido/creditriskmodelling-cibil-dataset
# !unzip -q creditriskmodelling-cibil-dataset.zip

# Option B: Upload xlsx files directly from Google Drive
# from google.colab import drive
# drive.mount('/content/drive')
# data_dir = '/content/drive/MyDrive/datasets/'

# ── Load the xlsx files ────────────────────────────────────────────
# IMPORTANT: This dataset is in Excel (.xlsx) format, NOT CSV
data_dir = '.'  # Update path if files are in a subdirectory

# Load primary dataset
df1 = pd.read_excel(os.path.join(data_dir, 'case_study1.xlsx'), engine='openpyxl')
print(f"case_study1.xlsx shape: {df1.shape}")
print(f"Columns: {df1.columns.tolist()}")

# Load supplementary dataset
df2 = pd.read_excel(os.path.join(data_dir, 'case_study2.xlsx'), engine='openpyxl')
print(f"\ncase_study2.xlsx shape: {df2.shape}")
print(f"Columns: {df2.columns.tolist()}")

# Load feature descriptions (data dictionary)
desc = pd.read_excel(os.path.join(data_dir, 'features_target_description.xlsx'), engine='openpyxl')
print(f"\nFeature descriptions ({len(desc)} entries):")
print(desc.to_string(index=False))

# ── Merge datasets if they share a common key ──
# Check for common columns to merge on
common_cols = set(df1.columns) & set(df2.columns)
print(f"\nCommon columns between case_study1 and case_study2: {common_cols}")

# If there's a borrower/customer ID column, merge on it
id_candidates = [c for c in common_cols if 'id' in c.lower() or 'customer' in c.lower() or 'uid' in c.lower()]
if id_candidates:
    merge_key = id_candidates[0]
    df = df1.merge(df2, on=merge_key, how='left', suffixes=('', '_cs2'))
    print(f"Merged on '{merge_key}': {df.shape}")
else:
    # If no ID column, just use case_study1 as primary
    df = df1.copy()
    print(f"Using case_study1 only: {df.shape}")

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
print(f"\nColumn types:\n{df.dtypes}")
print(f"\nMissing values:")
missing = df.isnull().sum()
print(missing[missing > 0] if missing.any() else "No missing values")

# Identify target column
target_col = None
for candidate in ['Approved_Flag', 'approved_flag', 'Target', 'target', 'label']:
    if candidate in df.columns:
        target_col = candidate
        break

if target_col:
    print(f"\nTarget column: '{target_col}'")
    print(f"Target distribution:")
    print(df[target_col].value_counts())
else:
    print("\n⚠️ Target column not auto-detected. Check the columns above and set target_col manually.")

# Identify CIBIL score column
cibil_col = None
for candidate in ['Credit_Score', 'credit_score', 'CIBIL_Score', 'cibil_score']:
    if candidate in df.columns:
        cibil_col = candidate
        break

if cibil_col:
    print(f"\nCIBIL score column: '{cibil_col}'")
    print(f"Range: {df[cibil_col].min()} – {df[cibil_col].max()}")

# Visualizations
fig, axes = plt.subplots(1, 3, figsize=(18, 5))

if cibil_col:
    axes[0].hist(df[cibil_col].dropna(), bins=50, edgecolor='black')
    axes[0].set_title('CIBIL Score Distribution')
    axes[0].set_xlabel('CIBIL Score (300-900)')
    axes[0].axvline(x=650, color='r', linestyle='--', label='Min for Good')
    axes[0].legend()

if target_col:
    df[target_col].value_counts().plot(kind='bar', ax=axes[1],
        color=['green', 'blue', 'orange', 'red'][:df[target_col].nunique()])
    axes[1].set_title(f'Target Distribution ({target_col})')
    axes[1].set_xlabel(target_col)

    # Binary split for class imbalance check
    if df[target_col].dtype == object:
        binary_target = (df[target_col].isin(['P3', 'P4'])).astype(int)
    else:
        binary_target = df[target_col].astype(int)

    pos_count = binary_target.sum()
    neg_count = len(binary_target) - pos_count
    axes[2].pie([pos_count, neg_count],
                labels=['Default/High-Risk', 'Non-Default/Low-Risk'],
                autopct='%1.1f%%', colors=['red', 'green'])
    axes[2].set_title('Binary Classification Split')

plt.tight_layout()
plt.show()
```

---

## Cell 4: Feature Engineering

```python
# ============================================================================
# Feature Engineering — Match VelocityCredit Borrower entity fields
# ============================================================================

# Create binary target: P1-P2 = 0 (non-default), P3-P4 = 1 (default)
if df[target_col].dtype == object:
    df['target'] = (df[target_col].isin(['P3', 'P4'])).astype(int)
else:
    df['target'] = df[target_col].astype(int)

# Auto-detect numeric feature columns (exclude target and ID columns)
id_cols = [c for c in df.columns if 'id' in c.lower() or 'uid' in c.lower()]
exclude_cols = set(id_cols + [target_col, 'target'])
numeric_cols = [c for c in df.select_dtypes(include=[np.number]).columns if c not in exclude_cols]

print(f"Auto-detected {len(numeric_cols)} numeric features:")
for col in numeric_cols:
    print(f"  {col}: range [{df[col].min()}, {df[col].max()}], "
          f"missing={df[col].isnull().sum()}")

# Expected features from this dataset:
# Credit_Score, Total_TL, Tot_Active_TL, Tot_Closed_TL,
# Total_TL_opened_L6M, pct_tl_open_L6M, pct_active_tl,
# CC_TL, PL_TL, Home_TL, Gold_TL, Secured_TL, Unsecured_TL,
# Age_Oldest_TL, Age_Newest_TL, etc.

available_features = numeric_cols.copy()

# Add engineered features
if cibil_col and cibil_col in df.columns:
    df['cibil_normalized'] = df[cibil_col] / 900.0
    available_features.append('cibil_normalized')

# Active ratio (if available)
if 'Tot_Active_TL' in df.columns and 'Total_TL' in df.columns:
    df['active_ratio'] = df['Tot_Active_TL'] / (df['Total_TL'] + 1)
    available_features.append('active_ratio')

# Unsecured ratio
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
        'scale_pos_weight': sum(y == 0) / max(sum(y == 1), 1),
    }

    # Enable GPU if available
    if USE_GPU:
        params['device'] = 'gpu'
        params['gpu_platform_id'] = 0
        params['gpu_device_id'] = 0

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

X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

best_params = study.best_params
best_params['objective'] = 'binary'
best_params['metric'] = 'auc'
best_params['verbosity'] = -1
best_params['scale_pos_weight'] = sum(y_train == 0) / max(sum(y_train == 1), 1)
best_params['random_state'] = 42

if USE_GPU:
    best_params['device'] = 'gpu'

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

# Top features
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
GPU Used:       {USE_GPU}
Input name:     {input_name}
Output names:   {output_names}
Target opset:   13
OnnxRuntime:    1.24.4 (.NET compatible)
Dataset:        CreditRiskModelling CIBIL (xlsx)

Feature order (MUST match .NET code):
{chr(10).join(f'  [{i}] {f}' for i, f in enumerate(available_features))}
{'='*60}
""")
```
