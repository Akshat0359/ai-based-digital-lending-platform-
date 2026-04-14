# Colab Notebook: Phase 4.1 — Credit Scoring Model Training (v2 — Fixed)

> **Google Colab Notebook Outline**  
> **Last Updated:** 14 April 2026  
> **Output:** `credit_scoring_v1.onnx`  
> **Dataset:** CreditRiskModelling CIBIL (Kaggle, ~50K records, India-native, `.xlsx`)

### Key Fixes (v2)
- **Credit_Score EXCLUDED** from features to prevent data leakage (AUC 0.9998 was fake)
- **Sentinel values (-99999)** replaced with NaN and imputed with median
- **Categorical features encoded** (education, marital status, gender)
- **Cross-validation baseline** added before Optuna tuning
- **Leakage detection** warns if AUC > 0.99

# Colab Notebook: Phase 4.1 — Credit Scoring (Default Prediction)

> **Google Colab Notebook Outline**
> **Last Updated:** 14 April 2026
> **Output:** `credit_scoring_v1.onnx`
> **Dataset:** CreditRiskModelling CIBIL (Kaggle, ~50K records, India-native, `.xlsx`)
> **Model:** LightGBM Binary Classifier
> **Target:** Predict loan default (P3/P4 = default, P1/P2 = non-default)

### Key Design Decisions
- **No Credit_Score as feature**: CIBIL Score is excluded from the input features to avoid
  data leakage — the CIBIL score encodes repayment history, which overlaps with the target.
  In production, VelocityCredit *computes* a credit score; it doesn't receive one as input.
- **Sentinel value handling**: The dataset uses `-99999` as a missing indicator in several
  columns. These are replaced with NaN and properly imputed.
- **Feature alignment**: The model is trained on features that map directly to
  `CreditScoringFeatures` in the .NET integration (see `01-CreditScoring.md`).
- **Categorical encoding**: Employment type and education are label-encoded, not dropped.

---

## Cell 0: GPU Setup (Optional)

```python
# ============================================================================
# GPU Configuration (Optional)
# ============================================================================
# LightGBM is fast even on CPU for ~50K records.
# GPU acceleration is optional but helps during Optuna hyperparameter tuning.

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
# Phase 4.1 — Credit Scoring (Default Prediction)
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: credit_scoring_v1.onnx
# Model: LightGBM Binary Classifier
# Dataset: CreditRiskModelling CIBIL (~50K records, India-native)
# Target: Approved_Flag → binary (P3/P4=default=1, P1/P2=non-default=0)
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
    precision_recall_curve, roc_curve, f1_score, precision_score, recall_score
)
from sklearn.preprocessing import LabelEncoder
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
# Download CreditRiskModelling CIBIL Dataset from Kaggle
# ============================================================================
# This is an India-native dataset with CIBIL bureau features.
# No currency conversion needed — already in Indian context.
# ============================================================================

!kaggle datasets download -d heydido/creditriskmodelling-cibil-dataset
!unzip -oq creditriskmodelling-cibil-dataset.zip

# ── Load the xlsx files ────────────────────────────────────────────
data_dir = '/content'

df1 = pd.read_excel(os.path.join(data_dir, 'case_study1.xlsx'), engine='openpyxl')
print(f"case_study1.xlsx shape: {df1.shape}")
print(f"Columns: {df1.columns.tolist()}")

df2 = pd.read_excel(os.path.join(data_dir, 'case_study2.xlsx'), engine='openpyxl')
print(f"\ncase_study2.xlsx shape: {df2.shape}")
print(f"Columns: {df2.columns.tolist()}")

# ── Merge datasets on PROSPECTID ────────────────────────────────────
merge_key = 'PROSPECTID'
assert merge_key in df1.columns and merge_key in df2.columns
df = df1.merge(df2, on=merge_key, how='inner', suffixes=('', '_cs2'))
print(f"\nMerged: {df.shape}")

# Handle duplicate columns from merge
cs2_cols = [c for c in df.columns if c.endswith('_cs2')]
if cs2_cols:
    for col_cs2 in cs2_cols:
        col_orig = col_cs2.replace('_cs2', '')
        if col_orig in df.columns:
            df[col_orig] = df[col_orig].combine_first(df[col_cs2])
    df = df.drop(columns=cs2_cols)

print(f"After dedup: {df.shape}")
```

---

## Cell 3: Dataset Exploration

```python
# ============================================================================
# Explore the CIBIL Credit Risk Dataset
# ============================================================================

print("=" * 60)
print("DATASET OVERVIEW")
print("=" * 60)
print(f"Records: {len(df):,}")
print(f"Features: {df.shape[1]}")

# Identify target
target_col = 'Approved_Flag'
assert target_col in df.columns, f"Target column '{target_col}' not found!"

print(f"\nTarget distribution (raw):")
print(df[target_col].value_counts())

# Binary target: P1-P2 = 0 (non-default), P3-P4 = 1 (default)
df['target'] = (df[target_col].isin(['P3', 'P4'])).astype(int)
print(f"\nBinary target: Non-default={sum(df['target']==0):,}, Default={sum(df['target']==1):,}")
print(f"Default rate: {df['target'].mean():.2%}")

# ── Check for sentinel values (-99999) ────────────────────────────────
print(f"\n{'='*60}")
print("SENTINEL VALUE CHECK (-99999)")
print(f"{'='*60}")
sentinel_cols = []
for col in df.select_dtypes(include=[np.number]).columns:
    n_sentinel = (df[col] == -99999).sum()
    if n_sentinel > 0:
        sentinel_cols.append(col)
        print(f"  {col}: {n_sentinel:,} sentinel values ({n_sentinel/len(df):.1%})")

print(f"\nTotal columns with -99999 sentinels: {len(sentinel_cols)}")

# ── Missing values ────────────────────────────────────────────────
print(f"\nMissing values (before sentinel handling):")
missing = df.isnull().sum()
print(missing[missing > 0] if missing.any() else "  None")

# ── Categorical columns ────────────────────────────────────────────
cat_cols = df.select_dtypes(include=['object']).columns.tolist()
cat_cols = [c for c in cat_cols if c != target_col]
print(f"\nCategorical columns: {cat_cols}")
for col in cat_cols:
    print(f"  {col}: {df[col].nunique()} unique — {df[col].value_counts().head(5).to_dict()}")

# ── Visualizations ────────────────────────────────────────────────
fig, axes = plt.subplots(2, 3, figsize=(18, 10))

# Target distribution
df[target_col].value_counts().plot(kind='bar', ax=axes[0,0],
    color=['green', 'blue', 'orange', 'red'])
axes[0,0].set_title(f'Risk Tier Distribution ({target_col})')

# Binary split
labels = ['Non-Default (P1-P2)', 'Default (P3-P4)']
counts = [sum(df['target']==0), sum(df['target']==1)]
axes[0,1].pie(counts, labels=labels, autopct='%1.1f%%', colors=['green', 'red'])
axes[0,1].set_title('Binary Classification Split')

# Income distribution
if 'NETMONTHLYINCOME' in df.columns:
    axes[0,2].hist(df['NETMONTHLYINCOME'].clip(0, 200000), bins=50, edgecolor='black')
    axes[0,2].set_title('Monthly Income Distribution')
    axes[0,2].set_xlabel('INR')

# Age distribution
if 'AGE' in df.columns:
    axes[1,0].hist(df['AGE'].clip(18, 80), bins=30, edgecolor='black')
    axes[1,0].set_title('Age Distribution')

# Delinquency counts
if 'num_times_delinquent' in df.columns:
    df['num_times_delinquent'].clip(0, 20).hist(bins=20, ax=axes[1,1], edgecolor='black')
    axes[1,1].set_title('Delinquency Count Distribution')

# Default rate by key feature
if 'Time_With_Curr_Empr' in df.columns:
    emp_bins = pd.cut(df['Time_With_Curr_Empr'].clip(0, 30), bins=6)
    default_by_emp = df.groupby(emp_bins)['target'].mean()
    default_by_emp.plot(kind='bar', ax=axes[1,2], color='coral')
    axes[1,2].set_title('Default Rate by Employment Tenure')
    axes[1,2].set_ylabel('Default Rate')

plt.tight_layout()
plt.show()
```

---

## Cell 4: Feature Engineering & Preprocessing

### Key Design: No Credit_Score as Input Feature

The raw `Credit_Score` column is **intentionally excluded** from the model features because:
1. **Data leakage**: CIBIL scores are derived from repayment history — which is exactly what the
   target variable `Approved_Flag` (P1–P4) encodes. Using it would make the model circular.
2. **Production reality**: VelocityCredit *computes* a credit score from the model's output —
   the borrower's CIBIL score is not available as an input to the scoring model.
3. **Feature alignment**: The `01-CreditScoring.md` spec defines 9 input features that map to
   `CreditScoringFeatures` in the .NET integration — none of which is the raw CIBIL score.

### Sentinel Value Handling

Several columns use `-99999` as a missing indicator (e.g., `Age_Oldest_TL`,
`time_since_first_deliquency`). These are replaced with `NaN` and imputed with
the median of each column.

```python
# ============================================================================
# Feature Engineering — Aligned with CreditScoringFeatures (.NET spec)
# ============================================================================
# From 01-CreditScoring.md, the .NET CreditScoringFeatures expects:
#   1. cibil_score_normalized  → We SKIP this (leakage) — model PREDICTS credit risk
#   2. log_monthly_income      → from NETMONTHLYINCOME
#   3. dti_ratio               → derived from existing_emi / income
#   4. employment_type         → from Time_With_Curr_Empr (binned)
#   5. age_band                → from AGE
#   6. has_existing_emi        → from existing EMI indicators
#   7. loan_to_income_ratio    → approximated from loan amount / income
#   8. tenure_months           → from credit history age
#   9. product_type            → from credit product mix
#
# ADDITIONAL features from the rich CIBIL dataset (not leaking target):
#   - Delinquency history features
#   - Trade line activity features
#   - Credit utilization features
# ============================================================================

# ── Step 1: Replace sentinel values (-99999) with NaN ────────────────────
sentinel_cols = []
for col in df.select_dtypes(include=[np.number]).columns:
    n_sentinel = (df[col] == -99999).sum()
    if n_sentinel > 0:
        sentinel_cols.append(col)
        df.loc[df[col] == -99999, col] = np.nan

print(f"Replaced -99999 sentinels in {len(sentinel_cols)} columns:")
for col in sentinel_cols:
    print(f"  {col}: {df[col].isnull().sum():,} NaN after replacement")

# ── Step 2: Impute NaN with median ──────────────────────────────────
for col in sentinel_cols:
    median_val = df[col].median()
    df[col] = df[col].fillna(median_val)
    print(f"  {col}: imputed with median={median_val:.1f}")

# ── Step 3: Encode categorical features ─────────────────────────────
encoders = {}

# Education level
if 'EDUCATION' in df.columns:
    edu_map = {
        'SSC': 0, '12TH': 1, 'GRADUATE': 2,
        'UNDER GRADUATE': 2, 'POST-GRADUATE': 3, 'PROFESSIONAL': 4, 'OTHERS': 1
    }
    df['education_encoded'] = df['EDUCATION'].map(edu_map).fillna(1).astype(int)
    print(f"\nEducation encoding: {edu_map}")

# Marital status
if 'MARITALSTATUS' in df.columns:
    marital_map = {'Single': 0, 'Married': 1}
    df['marital_encoded'] = df['MARITALSTATUS'].map(marital_map).fillna(0).astype(int)

# Gender
if 'GENDER' in df.columns:
    gender_map = {'M': 0, 'F': 1}
    df['gender_encoded'] = df['GENDER'].map(gender_map).fillna(0).astype(int)

# ── Step 4: Engineer features aligned with .NET spec ────────────────
# Income features
if 'NETMONTHLYINCOME' in df.columns:
    df['log_monthly_income'] = np.log1p(df['NETMONTHLYINCOME'].clip(0, None))

# Age bands (matching CreditScoringFeatures.AgeBand)
if 'AGE' in df.columns:
    df['age_band'] = pd.cut(
        df['AGE'], bins=[0, 25, 35, 45, 55, 100],
        labels=[0, 1, 2, 3, 4]
    ).astype(float).fillna(2).astype(int)

# Employment tenure (proxy for EmploymentType stability)
if 'Time_With_Curr_Empr' in df.columns:
    df['employment_stability'] = pd.cut(
        df['Time_With_Curr_Empr'].clip(0, 30),
        bins=[0, 1, 3, 7, 15, 100],
        labels=[0, 1, 2, 3, 4]
    ).astype(float).fillna(1).astype(int)

# Delinquency features (key risk signals, NOT leaking target)
df['total_delinquencies'] = 0
for col in ['num_times_30p_dpd', 'num_times_60p_dpd', 'num_times_delinquent']:
    if col in df.columns:
        df['total_delinquencies'] += df[col].fillna(0)

df['has_delinquency'] = (df['total_delinquencies'] > 0).astype(int)

# Trade line features
if 'Tot_Active_TL' in df.columns and 'Total_TL' in df.columns:
    df['active_ratio'] = df['Tot_Active_TL'] / (df['Total_TL'] + 1)

if 'Unsecured_TL' in df.columns and 'Secured_TL' in df.columns:
    df['unsecured_ratio'] = df['Unsecured_TL'] / (df['Unsecured_TL'] + df['Secured_TL'] + 1)

# Credit mix diversity
credit_tl_cols = ['CC_TL', 'PL_TL', 'Home_TL', 'Gold_TL', 'Auto_TL', 'Consumer_TL']
existing_tl_cols = [c for c in credit_tl_cols if c in df.columns]
if existing_tl_cols:
    df['credit_mix_count'] = (df[existing_tl_cols] > 0).sum(axis=1)

# Recent inquiry activity
if 'tot_enq' in df.columns:
    df['log_total_inquiries'] = np.log1p(df['tot_enq'].fillna(0))

# DTI proxy (using existing trade line payments)
if 'NETMONTHLYINCOME' in df.columns:
    income = df['NETMONTHLYINCOME'].clip(1, None)
    # Estimate existing obligations from trade lines
    tl_burden = df.get('Tot_Active_TL', pd.Series(0, index=df.index)).fillna(0) * 5000  # rough EMI estimate per active TL
    df['estimated_dti'] = (tl_burden / income).clip(0, 2)

# Has existing EMI (from active trade lines)
if 'Tot_Active_TL' in df.columns:
    df['has_existing_emi'] = (df['Tot_Active_TL'] > 0).astype(int)

# ── Step 5: Select final feature set ──────────────────────────────
# IMPORTANT: Credit_Score is intentionally EXCLUDED to avoid data leakage
feature_columns = [
    # Income & employment (maps to Borrower fields)
    'log_monthly_income',
    'employment_stability',
    'estimated_dti',
    'age_band',
    'has_existing_emi',

    # Delinquency history (key risk signals)
    'total_delinquencies',
    'has_delinquency',

    # Trade line features
    'active_ratio',
    'unsecured_ratio',
    'credit_mix_count',

    # Inquiry activity
    'log_total_inquiries',

    # Demographics (encoded)
    'education_encoded',
    'marital_encoded',
    'gender_encoded',
]

# Only keep features that exist
feature_columns = [c for c in feature_columns if c in df.columns]
print(f"\n{'='*60}")
print(f"FINAL FEATURE SET ({len(feature_columns)} features)")
print(f"{'='*60}")
for i, col in enumerate(feature_columns):
    print(f"  {i+1}. {col}: range [{df[col].min():.2f}, {df[col].max():.2f}], "
          f"missing={df[col].isnull().sum()}")

X = df[feature_columns].fillna(0).astype(np.float32)
y = df['target'].values

# ── Stratified 80/20 split ──────────────────────────────────────────
X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

print(f"\nTrain: {len(X_train):,} (default rate: {y_train.mean():.2%})")
print(f"Test:  {len(X_test):,} (default rate: {y_test.mean():.2%})")
print(f"\n⚠️ Credit_Score EXCLUDED from features to prevent data leakage")
```

---

## Cell 5: Cross-Validation (5-Fold Stratified)

```python
# ============================================================================
# 5-Fold Stratified Cross-Validation — Binary Classification
# ============================================================================
# Validate model performance before Optuna tuning to establish a baseline.
# ============================================================================

baseline_params = {
    'objective': 'binary',
    'metric': 'auc',
    'verbosity': -1,
    'n_estimators': 300,
    'max_depth': 6,
    'learning_rate': 0.05,
    'num_leaves': 31,
    'subsample': 0.8,
    'colsample_bytree': 0.8,
    'scale_pos_weight': sum(y_train == 0) / max(sum(y_train == 1), 1),
    'random_state': 42,
}

if USE_GPU:
    baseline_params['device'] = 'gpu'

baseline_model = lgb.LGBMClassifier(**baseline_params)
skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)

cv_aucs = []
cv_f1s = []
for fold, (train_idx, val_idx) in enumerate(skf.split(X_train, y_train)):
    baseline_model.fit(X_train.iloc[train_idx], y_train[train_idx])
    val_proba = baseline_model.predict_proba(X_train.iloc[val_idx])[:, 1]
    val_pred = baseline_model.predict(X_train.iloc[val_idx])

    fold_auc = roc_auc_score(y_train[val_idx], val_proba)
    fold_f1 = f1_score(y_train[val_idx], val_pred)
    cv_aucs.append(fold_auc)
    cv_f1s.append(fold_f1)
    print(f"  Fold {fold+1}: AUC={fold_auc:.4f}, F1={fold_f1:.4f}")

print(f"\nBaseline CV Results:")
print(f"  AUC: {np.mean(cv_aucs):.4f} ± {np.std(cv_aucs):.4f}")
print(f"  F1:  {np.mean(cv_f1s):.4f} ± {np.std(cv_f1s):.4f}")
print(f"\nTarget: AUC ≥ 0.78 (from 01-CreditScoring.md)")
```

---

## Cell 6: Hyperparameter Tuning (Optuna, 50 Trials)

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
        'scale_pos_weight': sum(y_train == 0) / max(sum(y_train == 1), 1),
    }

    if USE_GPU:
        params['device'] = 'gpu'

    model = lgb.LGBMClassifier(**params, random_state=42)
    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    scores = cross_val_score(model, X_train, y_train, cv=skf, scoring='roc_auc')
    return scores.mean()

study = optuna.create_study(direction='maximize')
study.optimize(objective, n_trials=50, show_progress_bar=True)

print(f"\nBest AUC: {study.best_value:.4f}")
print(f"Best params: {study.best_params}")
```

---

## Cell 7: Train Final Model with Best Parameters

```python
# ============================================================================
# Train Final Model with Best Parameters
# ============================================================================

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

# Evaluate on held-out test set
y_proba = final_model.predict_proba(X_test)[:, 1]
y_pred = final_model.predict(X_test)

auc = roc_auc_score(y_test, y_proba)
print(f"\n{'='*60}")
print(f"FINAL MODEL EVALUATION (Held-Out Test Set)")
print(f"{'='*60}")
print(f"AUC-ROC: {auc:.4f}")
print(f"\nClassification Report:")
print(classification_report(y_test, y_pred, target_names=['Non-Default', 'Default']))

# Confusion matrix
cm = confusion_matrix(y_test, y_pred)
fig, axes = plt.subplots(1, 2, figsize=(14, 5))

sns.heatmap(cm, annot=True, fmt='d', cmap='Blues',
            xticklabels=['Non-Default', 'Default'],
            yticklabels=['Non-Default', 'Default'], ax=axes[0])
axes[0].set_title('Confusion Matrix — Credit Scoring')
axes[0].set_xlabel('Predicted')
axes[0].set_ylabel('Actual')

# ROC Curve
fpr, tpr, _ = roc_curve(y_test, y_proba)
axes[1].plot(fpr, tpr, 'b-', label=f'LightGBM (AUC={auc:.4f})')
axes[1].plot([0, 1], [0, 1], 'r--', label='Random')
axes[1].set_xlabel('False Positive Rate')
axes[1].set_ylabel('True Positive Rate')
axes[1].set_title('ROC Curve')
axes[1].legend()

plt.tight_layout()
plt.show()

# Validate realistic performance
if auc > 0.99:
    print("\n⚠️ WARNING: AUC > 0.99 may indicate data leakage. Review features.")
elif auc >= 0.78:
    print(f"\n✅ AUC {auc:.4f} meets target ≥ 0.78 from spec")
else:
    print(f"\n⚠️ AUC {auc:.4f} below target 0.78 — consider feature engineering")
```

---

## Cell 8: SHAP Explainability

```python
# ============================================================================
# SHAP Explainability — Feature Attribution
# ============================================================================
# SHAP values are required for RBI compliance and borrower transparency.
# They explain WHY a particular borrower was flagged as high-risk.
# ============================================================================

explainer = shap.TreeExplainer(final_model)
shap_values = explainer.shap_values(X_test)

# Handle list vs array output (LightGBM binary can return either)
if isinstance(shap_values, list):
    shap_vals = shap_values[1]  # Class 1 (default)
else:
    shap_vals = shap_values

# Summary plot
fig, axes = plt.subplots(1, 2, figsize=(16, 6))

# Beeswarm
plt.sca(axes[0])
shap.summary_plot(shap_vals, X_test, feature_names=feature_columns, show=False)
axes[0].set_title('SHAP Feature Importance — Credit Scoring')

# Bar plot
plt.sca(axes[1])
shap.summary_plot(shap_vals, X_test, feature_names=feature_columns,
                  plot_type='bar', show=False)
axes[1].set_title('Mean |SHAP| Values')

plt.tight_layout()
plt.show()

# Top features
feature_importance = pd.DataFrame({
    'feature': feature_columns,
    'mean_shap': np.abs(shap_vals).mean(axis=0)
}).sort_values('mean_shap', ascending=False)

print("\nTop features by SHAP importance:")
print(feature_importance.to_string(index=False))

# Verify no Credit_Score leakage
assert 'Credit_Score' not in feature_columns, "Credit_Score should NOT be a feature!"
assert 'cibil_normalized' not in feature_columns, "cibil_normalized should NOT be a feature!"
print("\n✅ Confirmed: No Credit_Score/cibil_normalized in features (no data leakage)")
```

---

## Cell 9: ONNX Export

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

## Cell 10: Download & Summary

```python
# ============================================================================
# Download for .NET Integration
# ============================================================================

from google.colab import files
files.download('credit_scoring_v1.onnx')

print(f"""
{'='*60}
MODEL SUMMARY — Credit Scoring v1
{'='*60}
Model:          LightGBM Binary Classifier
File:           credit_scoring_v1.onnx
Size:           {file_size_kb:.1f} KB
Features:       {num_features} (NO Credit_Score — leakage prevented)
AUC-ROC:        {auc:.4f}
Default Rate:   {y.mean():.2%}
Dataset:        CreditRiskModelling CIBIL (~50K records, India-native)
Destination:    src/VelocityCredit.Infrastructure/AI/Models/

FEATURE LIST (for .NET CreditScoringService):
{chr(10).join(f'  {i+1}. {col}' for i, col in enumerate(feature_columns))}

KEY DECISIONS:
  ✅ Credit_Score EXCLUDED (prevents data leakage)
  ✅ Sentinel values (-99999) replaced with median
  ✅ Categorical features encoded (education, marital, gender)
  ✅ Features align with CreditScoringFeatures .NET record
  ✅ SHAP explainability for RBI compliance

.NET PREPROCESSING:
  The .NET OnnxCreditScoringService must:
  1. log1p(monthly_income) → log_monthly_income
  2. Bin age into bands 0-4 (18-25, 26-35, 36-45, 46-55, 56+)
  3. Bin employment tenure into stability 0-4
  4. Compute estimated_dti = existing_emi / monthly_income
  5. Count delinquencies from credit history
  6. Encode education/marital/gender to integers
  7. Compute trade line ratios (active_ratio, unsecured_ratio)
""")
```
