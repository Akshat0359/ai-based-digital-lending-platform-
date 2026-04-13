# Colab Notebook: Phase 4.4b — Financial Health Classification (v2)

> **Google Colab Notebook Outline**
> **Last Updated:** 13 April 2026
> **Output:** `financial_health_v2.onnx`
> **Dataset:** [Give Me Some Credit](https://www.kaggle.com/c/GiveMeSomeCredit) (Kaggle competition — real credit data)
> **Benchmark:** [Fraud Dataset Benchmark (FDB)](https://arxiv.org/abs/2208.14417) — raw-feature AUC-ROC: 0.855–0.866 (RF/LightGBM/XGBoost)
>
> **v2 Changes from v1:**
> - **Binary-first modeling:** Trains on the real binary outcome (`SeriousDlqin2yrs`) instead of a synthetic 3-class target. This eliminates the circular labeling problem in v1 where the AtRisk class was derived from the same features used for prediction.
> - **Probability calibration:** Adds `CalibratedClassifierCV` (isotonic) so predicted probabilities are well-calibrated and usable as risk scores.
> - **Proper benchmark comparison:** Because the model now predicts the original binary target, ROC-AUC is directly comparable to the FDB benchmark (0.855–0.866).
> - **3-class health derived from model output:** Healthy / AtRisk / Critical categories are derived from calibrated P(delinquent) thresholds — a post-prediction business decision, not a training label. Thresholds are configurable.
> - **Health score from calibrated probability:** `score = (1 − P(delinquent)) × 100`, replacing the arbitrary formula in v1.
> - **Training:** Uses 100% of `cs-training.csv` (150K labeled records) — no 80/20 split.
> - **Testing:** Uses `cs-test.csv` (101K records) as held-out inference set.
> - **Softened compliance language:** SHAP supports RBI explainability expectations (not "required by RBI").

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
# Phase 4.4b — Financial Health Classification (v2)
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: financial_health_v2.onnx
# Model: Random Forest (binary) + isotonic calibration
#        → 3-class Healthy/AtRisk/Critical derived from calibrated P(delinquent)
# Explainability: SHAP (TreeExplainer)
# Dataset: Give Me Some Credit (Kaggle competition)
#          — cs-training.csv: 150K labeled records → FULL training set
#          — cs-test.csv: 101K unlabeled records → held-out inference set
#
# v2 Approach (Route 1 — real ML task):
#   1. Train a BINARY classifier on SeriousDlqin2yrs (real outcome)
#   2. Calibrate probabilities (isotonic regression)
#   3. Evaluate with ROC-AUC, PR-AUC — directly comparable to FDB benchmark
#   4. Derive 3-class health from calibrated P(delinquent) thresholds
#      — thresholds are configurable business rules, NOT training labels
#   5. Health score = (1 − P(delinquent)) × 100
#
# Why v2 differs from v1:
#   v1 created a 3-class target using feature-based rules (e.g. credit_utilization
#   > 0.8 → AtRisk), then trained a model on those same features. The model was
#   partly reconstructing the rules used to create its own labels — circular.
#   v2 eliminates this by predicting a genuinely independent outcome.
#
# Feature note: Past-due features (30-59d, 60-89d, 90d+) are HISTORICAL counts
# while SeriousDlqin2yrs is a FORWARD-LOOKING outcome (next 2 years).
# Using history to predict the future is standard credit-risk practice.
#
# Production Note: Give Me Some Credit is US data. Features map to Indian
# context: MonthlyIncome → borrower income, DebtRatio → DTI ratio,
# revolving utilization → credit card usage, past-due counts → CIBIL DPD.
# In production, retrain on Indian bureau data (CIBIL/Experian) with same schema.
# ============================================================================

!pip install -q scikit-learn
!pip install -q skl2onnx onnxruntime
!pip install -q shap
!pip install -q kaggle matplotlib seaborn

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.ensemble import RandomForestClassifier
from sklearn.calibration import CalibratedClassifierCV, calibration_curve
from sklearn.model_selection import StratifiedKFold, cross_val_score, cross_val_predict
from sklearn.metrics import (
    accuracy_score, classification_report, confusion_matrix,
    f1_score, cohen_kappa_score, make_scorer,
    roc_auc_score, average_precision_score, roc_curve, precision_recall_curve
)
from skl2onnx import to_onnx
import onnxruntime as ort
import shap
import warnings
warnings.filterwarnings('ignore')

print("Environment ready ✅")
print("v2: Binary model → calibrated probabilities → 3-class health derivation")
```

---

## Cell 2: Dataset Download & Load

```python
# ============================================================================
# Download Give Me Some Credit Dataset from Kaggle
# ============================================================================
# Competition: GiveMeSomeCredit (2011 — Kaggle classic, freely available)
# Files: cs-training.csv (150K records WITH labels) → FULL TRAINING SET
#        cs-test.csv (101K records WITHOUT labels) → HELD-OUT TEST SET
#
# Target: SeriousDlqin2yrs — experienced 90+ days past due in next 2 years
#         This is the REAL binary outcome. v2 trains on this directly.
# ============================================================================

# ── Option A: Kaggle CLI (requires kaggle.json) ──
from google.colab import files
print("Upload your kaggle.json (Kaggle API token):")
files.upload()
!mkdir -p ~/.kaggle && mv kaggle.json ~/.kaggle/ && chmod 600 ~/.kaggle/kaggle.json

!kaggle competitions download -c GiveMeSomeCredit -q
!unzip -q GiveMeSomeCredit.zip

# ── Option B: Manual upload (alternative) ──
# from google.colab import files
# files.upload()  # Upload cs-training.csv and cs-test.csv

# ── Load datasets ──
df_train = pd.read_csv('cs-training.csv', index_col=0)
df_test = pd.read_csv('cs-test.csv', index_col=0)

print(f"Training data (cs-training.csv): {df_train.shape}")
print(f"  → Has labels: {'SeriousDlqin2yrs' in df_train.columns}")
print(f"  → Delinquency rate: {df_train['SeriousDlqin2yrs'].mean():.2%}")
print(f"\nTest data (cs-test.csv):         {df_test.shape}")
has_test_labels = ('SeriousDlqin2yrs' in df_test.columns
                   and df_test['SeriousDlqin2yrs'].notna().any())
print(f"  → Has labels: {has_test_labels}")
print(f"\nv2: Training on ALL {len(df_train):,} records, testing on {len(df_test):,} records")
```

---

## Cell 3: Dataset Exploration

```python
# ============================================================================
# Explore the Give Me Some Credit Dataset
# ============================================================================

print("=" * 60)
print("TRAINING SET OVERVIEW (cs-training.csv)")
print("=" * 60)
print(f"Records: {len(df_train):,}")
print(f"Serious delinquency rate: {df_train['SeriousDlqin2yrs'].mean():.2%} "
      f"({df_train['SeriousDlqin2yrs'].sum():,} / {len(df_train):,})")

print(f"\n── Column Types ──")
print(df_train.dtypes)

print(f"\n── Missing Values (Training) ──")
missing = df_train.isnull().sum()
missing_pct = (missing / len(df_train) * 100).round(1)
missing_df = pd.DataFrame({'count': missing, 'pct': missing_pct})
print(missing_df[missing_df['count'] > 0].sort_values('pct', ascending=False))

print(f"\n── Missing Values (Test) ──")
missing_test = df_test.isnull().sum()
missing_test_pct = (missing_test / len(df_test) * 100).round(1)
missing_test_df = pd.DataFrame({'count': missing_test, 'pct': missing_test_pct})
print(missing_test_df[missing_test_df['count'] > 0].sort_values('pct', ascending=False))

print(f"\n── Summary Statistics (Training) ──")
print(df_train.describe().T.to_string())

# ── Visualizations ──
fig, axes = plt.subplots(2, 3, figsize=(18, 10))

# 1. Age distribution (train vs test)
axes[0,0].hist(df_train['age'].dropna(), bins=50, alpha=0.7,
               edgecolor='black', color='steelblue', label='Train')
axes[0,0].hist(df_test['age'].dropna(), bins=50, alpha=0.5,
               edgecolor='black', color='coral', label='Test')
axes[0,0].set_title('Age Distribution (Train vs Test)')
axes[0,0].set_xlabel('Age')
axes[0,0].legend()

# 2. Monthly income (log scale)
income = df_train['MonthlyIncome'].dropna()
income_capped = income[income < income.quantile(0.99)]
axes[0,1].hist(np.log1p(income_capped), bins=50, edgecolor='black', color='teal')
axes[0,1].set_title('Log Monthly Income Distribution (Train)')
axes[0,1].set_xlabel('log($Income)')

# 3. Debt ratio distribution
debt = df_train['DebtRatio'].dropna()
debt_capped = debt[debt < debt.quantile(0.95)]
axes[0,2].hist(debt_capped, bins=50, edgecolor='black', color='coral')
axes[0,2].set_title('Debt-to-Income Ratio Distribution (Train)')
axes[0,2].set_xlabel('DTI Ratio')

# 4. Revolving utilization
util = df_train['RevolvingUtilizationOfUnsecuredLines'].dropna()
util_capped = util[util <= 1.5]
axes[1,0].hist(util_capped, bins=50, edgecolor='black', color='mediumpurple')
axes[1,0].set_title('Credit Utilization Distribution (Train)')
axes[1,0].set_xlabel('Revolving Utilization')

# 5. Past-due counts
past_due_cols = ['NumberOfTime30-59DaysPastDueNotWorse',
                 'NumberOfTime60-89DaysPastDueNotWorse',
                 'NumberOfTimes90DaysLate']
past_due_counts = df_train[past_due_cols].sum()
axes[1,1].bar(range(3), past_due_counts.values, color=['gold', 'orange', 'red'])
axes[1,1].set_title('Total Past-Due Events by Severity (Train)')
axes[1,1].set_xticks(range(3))
axes[1,1].set_xticklabels(['30-59 days', '60-89 days', '90+ days'], rotation=15)

# 6. Delinquency rate by age group
df_train['_age_group'] = pd.cut(df_train['age'], bins=[0, 30, 40, 50, 60, 70, 100],
                           labels=['<30', '30-40', '40-50', '50-60', '60-70', '70+'])
dlq_by_age = df_train.groupby('_age_group', observed=True)['SeriousDlqin2yrs'].mean()
dlq_by_age.plot(kind='bar', ax=axes[1,2], color='darkred')
axes[1,2].set_title('Serious Delinquency Rate by Age (Train)')
axes[1,2].set_ylabel('Delinquency Rate')
axes[1,2].tick_params(axis='x', rotation=0)

plt.tight_layout()
plt.show()
df_train.drop(columns=['_age_group'], inplace=True, errors='ignore')
```

---

## Cell 4: Feature Engineering

```python
# ============================================================================
# Feature Engineering — Binary Target (SeriousDlqin2yrs)
# ============================================================================
# v2 key change: We use the REAL binary outcome as the target.
# NO synthetic 3-class labels are created here.
#
# The 3-class health segmentation (Healthy / AtRisk / Critical) is derived
# AFTER training, from the model's calibrated P(delinquent) output.
# This eliminates the circular labeling problem in v1.
#
# Preprocessing:
#   - Medians computed from training set only (no data leakage)
#   - Same preprocessing applied to train and test
#   - Clipping thresholds are domain-informed constants (not data-derived)
# ============================================================================

# ── Compute fill values from TRAINING set only (prevent leakage) ──
train_income_median = df_train['MonthlyIncome'].median()
print(f"Training MonthlyIncome median: ${train_income_median:,.0f}")

# ── Preprocessing function (applied to both train and test) ──
def preprocess(df, income_median):
    """Apply consistent preprocessing to train or test DataFrame."""
    df = df.copy()

    # Handle missing values (using training-derived median)
    df['MonthlyIncome'] = df['MonthlyIncome'].fillna(income_median)
    df['NumberOfDependents'] = df['NumberOfDependents'].fillna(0)

    # Cap extreme outliers (domain-informed constants, not data-derived)
    df['RevolvingUtilizationOfUnsecuredLines'] = df['RevolvingUtilizationOfUnsecuredLines'].clip(0, 1.5)
    df['DebtRatio'] = df['DebtRatio'].clip(0, 3.0)
    for col in ['NumberOfTime30-59DaysPastDueNotWorse',
                'NumberOfTime60-89DaysPastDueNotWorse',
                'NumberOfTimes90DaysLate']:
        df[col] = df[col].clip(0, 20)

    # Feature engineering with meaningful names for SHAP
    df['credit_utilization'] = df['RevolvingUtilizationOfUnsecuredLines']
    df['debt_to_income'] = df['DebtRatio']
    df['monthly_income_log'] = np.log1p(df['MonthlyIncome'].clip(0))
    df['open_credit_lines'] = df['NumberOfOpenCreditLinesAndLoans']
    df['real_estate_loans'] = df['NumberRealEstateLoansOrLines']
    df['dependents'] = df['NumberOfDependents']
    df['past_due_30_59'] = df['NumberOfTime30-59DaysPastDueNotWorse']
    df['past_due_60_89'] = df['NumberOfTime60-89DaysPastDueNotWorse']
    df['past_due_90_plus'] = df['NumberOfTimes90DaysLate']
    df['total_past_due'] = (df['past_due_30_59'] + df['past_due_60_89'] +
                            df['past_due_90_plus'])
    df['has_past_due'] = (df['total_past_due'] > 0).astype(int)

    return df

# ── Apply preprocessing ──
df_train = preprocess(df_train, train_income_median)
df_test = preprocess(df_test, train_income_median)  # Use TRAINING median

# ── Feature columns ──
feature_columns = [
    'credit_utilization',
    'age',
    'debt_to_income',
    'monthly_income_log',
    'open_credit_lines',
    'real_estate_loans',
    'dependents',
    'past_due_30_59',
    'past_due_60_89',
    'past_due_90_plus',
    'total_past_due',
    'has_past_due',
]

# ── Binary target: SeriousDlqin2yrs (real outcome) ──
X_train = df_train[feature_columns].values.astype(np.float32)
y_train = df_train['SeriousDlqin2yrs'].values  # Binary: 0=no delinquency, 1=serious delinquency

X_test = df_test[feature_columns].values.astype(np.float32)

print(f"\n── v2 Data Split ──")
print(f"Training set (cs-training.csv): {X_train.shape[0]:,} records (100% — no split)")
print(f"Test set (cs-test.csv):         {X_test.shape[0]:,} records (held-out, no labels)")

print(f"\nTarget distribution (training — binary):")
for val, name in [(0, 'No delinquency'), (1, 'Serious delinquency')]:
    count = (y_train == val).sum()
    print(f"  {name}: {count:,} ({count/len(y_train):.1%})")

print(f"\nFeatures ({len(feature_columns)}): {feature_columns}")
print(f"X_train shape: {X_train.shape}")
print(f"X_test shape:  {X_test.shape}")
```

---

## Cell 5: Cross-Validation (Binary Metrics)

```python
# ============================================================================
# 5-Fold Stratified Cross-Validation — Binary Classification
# ============================================================================
# Since we train on ALL of cs-training.csv, CV provides unbiased estimates.
# Using proper binary metrics: ROC-AUC, PR-AUC (Average Precision), recall.
# These are directly comparable to the FDB benchmark (0.855–0.866 AUC-ROC).
# ============================================================================

base_model = RandomForestClassifier(
    n_estimators=300,
    max_depth=12,
    min_samples_split=10,
    min_samples_leaf=5,
    class_weight='balanced',
    random_state=42,
    n_jobs=-1
)

skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)

# ── Cross-validation scores ──
cv_roc_auc = cross_val_score(base_model, X_train, y_train, cv=skf, scoring='roc_auc')
cv_pr_auc = cross_val_score(base_model, X_train, y_train, cv=skf, scoring='average_precision')
cv_f1 = cross_val_score(base_model, X_train, y_train, cv=skf, scoring='f1')
cv_recall = cross_val_score(base_model, X_train, y_train, cv=skf, scoring='recall')

print("── 5-Fold CV Results (binary: SeriousDlqin2yrs) ──")
print(f"ROC-AUC:           {cv_roc_auc.mean():.4f} ± {cv_roc_auc.std():.4f}")
print(f"PR-AUC (Avg Prec): {cv_pr_auc.mean():.4f} ± {cv_pr_auc.std():.4f}")
print(f"F1 (delinquent):   {cv_f1.mean():.4f} ± {cv_f1.std():.4f}")
print(f"Recall (delinq.):  {cv_recall.mean():.4f} ± {cv_recall.std():.4f}")

print(f"\n── FDB Benchmark Comparison ──")
print(f"FDB paper (arXiv 2208.14417) reports AUC-ROC: 0.855–0.866")
print(f"Our CV ROC-AUC: {cv_roc_auc.mean():.4f}")
delta = cv_roc_auc.mean() - 0.855
sign = '+' if delta >= 0 else ''
print(f"Delta vs FDB low: {sign}{delta:.4f}")

# ── Out-of-fold predictions (for detailed evaluation) ──
y_cv_proba = cross_val_predict(base_model, X_train, y_train, cv=skf, method='predict_proba')
y_cv_risk = y_cv_proba[:, 1]  # P(delinquent)
y_cv_pred = (y_cv_risk >= 0.5).astype(int)

print(f"\n── CV Predictions (aggregate, threshold=0.5) ──")
print(classification_report(
    y_train, y_cv_pred,
    target_names=['No Delinquency', 'Serious Delinquency']
))
```

---

## Cell 6: Model Training + Probability Calibration

```python
# ============================================================================
# Train Final Model + Calibrate Probabilities
# ============================================================================
# Random Forest probabilities are often poorly calibrated. We use isotonic
# regression (CalibratedClassifierCV) to produce well-calibrated P(delinquent).
# This is important because the health score and 3-class thresholds rely on
# the probability values being meaningful (e.g. P=0.30 should mean ~30% risk).
#
# CalibratedClassifierCV(cv=5) internally trains 5 models on different folds,
# fits isotonic calibration on the held-out fold, and averages at prediction.
# ============================================================================

# Train base model on full training set (for SHAP, feature importance)
base_model.fit(X_train, y_train)
print(f"✅ Base RF trained on {X_train.shape[0]:,} records")

# Train calibrated model (for production use and ONNX export)
calibrated_model = CalibratedClassifierCV(base_model, method='isotonic', cv=5)
calibrated_model.fit(X_train, y_train)
print(f"✅ Calibrated model trained (isotonic, 5-fold internal CV)")

# ── Feature importance (from base model) ──
importance = pd.DataFrame({
    'feature': feature_columns,
    'importance': base_model.feature_importances_
}).sort_values('importance', ascending=False)

print("\n── Feature Importance (Gini) ──")
print(importance.to_string(index=False))

# ── Show calibration improvement ──
fig, axes = plt.subplots(1, 2, figsize=(14, 5))

# Calibration curve — uncalibrated
prob_true_uncal, prob_pred_uncal = calibration_curve(y_train, y_cv_risk, n_bins=20)
axes[0].plot(prob_pred_uncal, prob_true_uncal, 's-', color='steelblue', label='Uncalibrated RF')
axes[0].plot([0, 1], [0, 1], 'k--', label='Perfect calibration')
axes[0].set_xlabel('Predicted P(delinquent)')
axes[0].set_ylabel('Observed fraction of delinquents')
axes[0].set_title('Calibration Curve — Before Calibration')
axes[0].legend()

# Calibration curve — calibrated (using training set for visual only)
cal_proba_train = calibrated_model.predict_proba(X_train)[:, 1]
prob_true_cal, prob_pred_cal = calibration_curve(y_train, cal_proba_train, n_bins=20)
axes[1].plot(prob_pred_cal, prob_true_cal, 's-', color='teal', label='Calibrated RF (isotonic)')
axes[1].plot([0, 1], [0, 1], 'k--', label='Perfect calibration')
axes[1].set_xlabel('Predicted P(delinquent)')
axes[1].set_ylabel('Observed fraction of delinquents')
axes[1].set_title('Calibration Curve — After Calibration')
axes[1].legend()

plt.tight_layout()
plt.show()
print("Note: Right plot uses training data (optimistic). True calibration quality is in CV.")
```

---

## Cell 7: Binary Model Evaluation

```python
# ============================================================================
# Binary Model Evaluation — ROC, PR Curves, Threshold Analysis
# ============================================================================
# All metrics are from out-of-fold CV predictions (Cell 5), so they are
# unbiased estimates of performance on unseen data.
# ============================================================================

fig, axes = plt.subplots(2, 3, figsize=(20, 12))

# 1. ROC Curve
fpr, tpr, roc_thresholds = roc_curve(y_train, y_cv_risk)
roc_auc = roc_auc_score(y_train, y_cv_risk)
axes[0, 0].plot(fpr, tpr, color='steelblue', lw=2, label=f'RF (AUC={roc_auc:.4f})')
axes[0, 0].fill_between(fpr, tpr, alpha=0.1, color='steelblue')
axes[0, 0].plot([0, 1], [0, 1], 'k--', lw=1, label='Random')
axes[0, 0].axhline(y=0.855, color='red', linestyle=':', alpha=0.7, label='FDB low (0.855)')
axes[0, 0].axhline(y=0.866, color='darkred', linestyle=':', alpha=0.7, label='FDB high (0.866)')
axes[0, 0].set_xlabel('False Positive Rate')
axes[0, 0].set_ylabel('True Positive Rate')
axes[0, 0].set_title(f'ROC Curve (AUC={roc_auc:.4f})')
axes[0, 0].legend(loc='lower right')

# 2. Precision-Recall Curve
precision_arr, recall_arr, pr_thresholds = precision_recall_curve(y_train, y_cv_risk)
pr_auc = average_precision_score(y_train, y_cv_risk)
axes[0, 1].plot(recall_arr, precision_arr, color='teal', lw=2, label=f'RF (AP={pr_auc:.4f})')
axes[0, 1].fill_between(recall_arr, precision_arr, alpha=0.1, color='teal')
baseline = y_train.mean()
axes[0, 1].axhline(y=baseline, color='red', linestyle='--', label=f'Baseline ({baseline:.3f})')
axes[0, 1].set_xlabel('Recall')
axes[0, 1].set_ylabel('Precision')
axes[0, 1].set_title(f'Precision-Recall Curve (AP={pr_auc:.4f})')
axes[0, 1].legend()

# 3. Predicted Probability Distribution
axes[0, 2].hist(y_cv_risk[y_train == 0], bins=100, alpha=0.7, color='green',
                 label='No delinquency', density=True)
axes[0, 2].hist(y_cv_risk[y_train == 1], bins=100, alpha=0.7, color='red',
                 label='Serious delinquency', density=True)
axes[0, 2].set_xlabel('P(delinquent)')
axes[0, 2].set_ylabel('Density')
axes[0, 2].set_title('Risk Probability Distribution by True Class')
axes[0, 2].legend()

# 4. Confusion Matrix (at threshold=0.5)
cm = confusion_matrix(y_train, y_cv_pred)
sns.heatmap(cm, annot=True, fmt='d', cmap='Blues', ax=axes[1, 0],
            xticklabels=['No Delinq.', 'Delinquent'],
            yticklabels=['No Delinq.', 'Delinquent'])
axes[1, 0].set_title('Confusion Matrix (threshold=0.5)')
axes[1, 0].set_xlabel('Predicted')
axes[1, 0].set_ylabel('Actual')

# 5. Feature Importance
importance_sorted = importance.sort_values('importance', ascending=True)
axes[1, 1].barh(importance_sorted['feature'], importance_sorted['importance'], color='teal')
axes[1, 1].set_title('Feature Importance (Gini)')
axes[1, 1].set_xlabel('Importance')

# 6. Threshold Analysis — Precision/Recall/F1 vs Threshold
thresholds_to_eval = np.arange(0.05, 0.95, 0.05)
metrics_by_threshold = []
for t in thresholds_to_eval:
    preds = (y_cv_risk >= t).astype(int)
    if preds.sum() > 0 and (1 - preds).sum() > 0:
        tp = ((preds == 1) & (y_train == 1)).sum()
        prec = tp / preds.sum()
        rec = tp / y_train.sum()
        f1_t = 2 * prec * rec / (prec + rec) if (prec + rec) > 0 else 0
        metrics_by_threshold.append((t, prec, rec, f1_t))

thresh_df = pd.DataFrame(metrics_by_threshold, columns=['threshold', 'precision', 'recall', 'f1'])
axes[1, 2].plot(thresh_df['threshold'], thresh_df['precision'], 'b-', label='Precision')
axes[1, 2].plot(thresh_df['threshold'], thresh_df['recall'], 'r-', label='Recall')
axes[1, 2].plot(thresh_df['threshold'], thresh_df['f1'], 'g--', label='F1')
axes[1, 2].set_xlabel('Classification Threshold')
axes[1, 2].set_ylabel('Score')
axes[1, 2].set_title('Metrics vs. Threshold (Delinquent Class)')
axes[1, 2].legend()

plt.suptitle("Phase 4.4b — Binary Delinquency Model Evaluation (v2)", fontsize=14, y=1.02)
plt.tight_layout()
plt.show()

# Summary
print(f"\n{'=' * 60}")
print("BINARY MODEL EVALUATION SUMMARY (5-Fold CV)")
print(f"{'=' * 60}")
print(f"{'Metric':<30} {'Value':>10}")
print("-" * 45)
print(f"{'ROC-AUC':<30} {roc_auc:>10.4f}")
print(f"{'PR-AUC (Average Precision)':<30} {pr_auc:>10.4f}")
print(f"{'Accuracy (threshold=0.5)':<30} {accuracy_score(y_train, y_cv_pred):>10.4f}")
print(f"{'F1 (delinquent, t=0.5)':<30} {f1_score(y_train, y_cv_pred):>10.4f}")
print(f"{'Recall (delinquent, t=0.5)':<30} {((y_cv_pred == 1) & (y_train == 1)).sum() / y_train.sum():>10.4f}")
print(f"\nFDB Benchmark: ROC-AUC 0.855–0.866 (tree models, raw features)")
```

---

## Cell 8: SHAP Explainability

```python
# ============================================================================
# SHAP Explainability — Binary Model Feature Attribution
# ============================================================================
# SHAP (SHapley Additive exPlanations) shows how each feature contributes to
# the delinquency prediction. This supports RBI explainability expectations
# and provides audit-ready per-borrower explanations.
#
# Note: SHAP is computed on the base Random Forest (not the calibrated wrapper)
# because TreeExplainer requires a tree-based model. Calibration is a monotonic
# transform, so SHAP feature rankings remain valid.
# ============================================================================

print("Computing SHAP explanations for binary RF model...")

explainer = shap.TreeExplainer(base_model)

# Use a sample for SHAP (full 150K would be slow)
shap_sample_size = min(5000, len(X_train))
np.random.seed(42)
shap_indices = np.random.choice(len(X_train), shap_sample_size, replace=False)
X_shap = X_train[shap_indices]
y_shap = y_train[shap_indices]

# For binary classification, shap_values returns [class_0_shap, class_1_shap]
shap_values = explainer.shap_values(X_shap)
# Use class 1 (delinquent) SHAP values
shap_values_delinquent = shap_values[1]

# ── Global Feature Importance (SHAP) ──
mean_abs_shap = np.abs(shap_values_delinquent).mean(axis=0)
shap_importance = pd.DataFrame({
    'feature': feature_columns,
    'mean_abs_shap': mean_abs_shap
}).sort_values('mean_abs_shap', ascending=False)
print("\n── Global SHAP Feature Importance (P(delinquent)) ──")
print(shap_importance.to_string(index=False))

# SHAP summary plot — what drives delinquency predictions
print("\n── SHAP Summary: Features Driving Delinquency Prediction ──")
plt.figure(figsize=(12, 8))
shap.summary_plot(shap_values_delinquent, X_shap, feature_names=feature_columns, show=False)
plt.title('SHAP — Feature Impact on P(Serious Delinquency)')
plt.tight_layout()
plt.show()

# ── SHAP Bar Plot ──
plt.figure(figsize=(10, 6))
shap.summary_plot(shap_values_delinquent, X_shap, feature_names=feature_columns,
                  plot_type="bar", show=False)
plt.title('Mean |SHAP| Values — Delinquency Risk Drivers')
plt.tight_layout()
plt.show()

# ── Per-Borrower Explanations (sample high-risk cases) ──
base_proba_shap = base_model.predict_proba(X_shap)[:, 1]
print("\n── Per-Borrower SHAP Explanations (Top 5 Highest-Risk) ──")
high_risk_indices = np.argsort(base_proba_shap)[-5:][::-1]
for idx in high_risk_indices:
    print(f"\nBorrower (sample index {idx}):")
    print(f"  P(delinquent)={base_proba_shap[idx]:.3f}, Actual={y_shap[idx]}")
    top_factors = sorted(
        zip(feature_columns, shap_values_delinquent[idx]),
        key=lambda x: abs(x[1]), reverse=True
    )[:5]
    for feat, sv in top_factors:
        direction = "↑ increases risk" if sv > 0 else "↓ decreases risk"
        print(f"  {feat}: SHAP={sv:+.4f} ({direction})")

# ── SHAP Waterfall for a single high-risk borrower ──
plt.figure(figsize=(12, 6))
shap.waterfall_plot(
    shap.Explanation(
        values=shap_values_delinquent[high_risk_indices[0]],
        base_values=explainer.expected_value[1],
        data=X_shap[high_risk_indices[0]],
        feature_names=feature_columns
    ),
    show=False
)
plt.title('SHAP Waterfall — Highest-Risk Borrower')
plt.tight_layout()
plt.show()
```

---

## Cell 9: 3-Class Health Derivation from Calibrated Probabilities

```python
# ============================================================================
# Derive 3-Class Health Categories from Calibrated P(delinquent)
# ============================================================================
# The model predicts a binary outcome. We map the calibrated probability
# to three health categories as a POST-PREDICTION business decision.
# This is fundamentally different from v1 where labels were feature-based.
#
# Thresholds are configurable:
#   Healthy  (0): P(delinquent) < THRESHOLD_LOW   — low risk
#   AtRisk   (1): THRESHOLD_LOW ≤ P < THRESHOLD_HIGH — moderate risk
#   Critical (2): P(delinquent) ≥ THRESHOLD_HIGH  — high risk
#
# Default thresholds (tunable per business requirements):
#   THRESHOLD_LOW  = 0.10 (10% risk → start of concern zone)
#   THRESHOLD_HIGH = 0.50 (50% risk → critical zone)
# ============================================================================

THRESHOLD_LOW = 0.10
THRESHOLD_HIGH = 0.50

def derive_health_class(p_delinquent, low=THRESHOLD_LOW, high=THRESHOLD_HIGH):
    """Map calibrated P(delinquent) to 3-class health category."""
    return np.where(
        p_delinquent >= high, 2,        # Critical
        np.where(p_delinquent >= low, 1, 0)  # AtRisk, Healthy
    )

# ── Apply to training data (using calibrated model) ──
train_risk = calibrated_model.predict_proba(X_train)[:, 1]
train_health = derive_health_class(train_risk)

print(f"── 3-Class Health Derivation (from calibrated P(delinquent)) ──")
print(f"Thresholds: Healthy < {THRESHOLD_LOW}, AtRisk [{THRESHOLD_LOW}, {THRESHOLD_HIGH}), Critical ≥ {THRESHOLD_HIGH}")
print(f"\nTraining set health distribution:")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    count = (train_health == i).sum()
    print(f"  {name}: {count:,} ({count/len(train_health):.1%})")

# ── Verify: Critical class aligns with actual delinquents ──
print(f"\n── Cross-tab: Derived Health vs Actual Delinquency ──")
cross_tab = pd.crosstab(
    pd.Series(train_health, name='Derived Health').map({0: 'Healthy', 1: 'AtRisk', 2: 'Critical'}),
    pd.Series(y_train, name='SeriousDlqin2yrs').map({0: 'No Delinq.', 1: 'Delinquent'}),
    margins=True
)
print(cross_tab)

# ── Delinquency rate within each health category ──
print(f"\n── Delinquency Rate per Health Category ──")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    mask = train_health == i
    if mask.sum() > 0:
        rate = y_train[mask].mean()
        print(f"  {name}: {rate:.2%} delinquency rate ({mask.sum():,} borrowers)")

# ── Visualize risk distribution by derived health class ──
fig, axes = plt.subplots(1, 3, figsize=(18, 5))

# 1. Risk probability by health class
for i, (name, color) in enumerate(zip(['Healthy', 'AtRisk', 'Critical'], ['green', 'orange', 'red'])):
    mask = train_health == i
    axes[0].hist(train_risk[mask], bins=50, alpha=0.6, color=color, label=name, density=True)
axes[0].axvline(x=THRESHOLD_LOW, color='orange', linestyle='--', label=f'Low={THRESHOLD_LOW}')
axes[0].axvline(x=THRESHOLD_HIGH, color='red', linestyle='--', label=f'High={THRESHOLD_HIGH}')
axes[0].set_xlabel('Calibrated P(delinquent)')
axes[0].set_ylabel('Density')
axes[0].set_title('Risk Distribution by Derived Health Class')
axes[0].legend()

# 2. Health class distribution
health_counts = [(train_health == i).sum() for i in range(3)]
axes[1].pie(health_counts, labels=['Healthy', 'AtRisk', 'Critical'],
            colors=['green', 'orange', 'red'], autopct='%1.1f%%', startangle=90)
axes[1].set_title('Training Set — Derived Health Categories')

# 3. Threshold sensitivity
thresholds_low = np.arange(0.05, 0.30, 0.01)
thresholds_high = [0.50]  # Fixed high threshold
healthy_pcts = []
atrisk_pcts = []
critical_pcts = []
for tl in thresholds_low:
    h = derive_health_class(train_risk, low=tl, high=THRESHOLD_HIGH)
    healthy_pcts.append((h == 0).mean())
    atrisk_pcts.append((h == 1).mean())
    critical_pcts.append((h == 2).mean())
axes[2].plot(thresholds_low, healthy_pcts, 'g-', label='Healthy %')
axes[2].plot(thresholds_low, atrisk_pcts, color='orange', linestyle='-', label='AtRisk %')
axes[2].plot(thresholds_low, critical_pcts, 'r-', label='Critical %')
axes[2].axvline(x=THRESHOLD_LOW, color='black', linestyle='--', alpha=0.5, label=f'Current low={THRESHOLD_LOW}')
axes[2].set_xlabel(f'Low Threshold (high fixed at {THRESHOLD_HIGH})')
axes[2].set_ylabel('Proportion')
axes[2].set_title('Threshold Sensitivity — Low Threshold')
axes[2].legend()

plt.tight_layout()
plt.show()
```

---

## Cell 10: ONNX Export

```python
# ============================================================================
# Export to ONNX (v2 — calibrated binary model)
# ============================================================================
# We export the calibrated model so that ONNX outputs:
#   - label: 0 or 1 (binary delinquency prediction)
#   - probabilities: [P(no_delinquency), P(delinquent)]
#
# The .NET consumer applies the 3-class health thresholds on P(delinquent):
#   Healthy:  P(delinquent) < THRESHOLD_LOW
#   AtRisk:   THRESHOLD_LOW <= P(delinquent) < THRESHOLD_HIGH
#   Critical: P(delinquent) >= THRESHOLD_HIGH
#
# If skl2onnx cannot convert CalibratedClassifierCV, we fall back to the
# base RF and document the isotonic calibration mapping separately.
# ============================================================================

try:
    onnx_model = to_onnx(
        calibrated_model,
        X_train[:1].astype(np.float32),
        target_opset=13
    )
    exported_model_type = "calibrated"
    print("✅ Exported calibrated model to ONNX")
except Exception as e:
    print(f"⚠️ CalibratedClassifierCV ONNX export failed: {e}")
    print("   Falling back to base RF model (apply calibration in .NET)")
    onnx_model = to_onnx(
        base_model,
        X_train[:1].astype(np.float32),
        target_opset=13
    )
    exported_model_type = "uncalibrated"
    print("✅ Exported base RF model to ONNX (uncalibrated)")

onnx_path = "financial_health_v2.onnx"
with open(onnx_path, "wb") as f:
    f.write(onnx_model.SerializeToString())

file_size_kb = os.path.getsize(onnx_path) / 1024

# ── Validate ONNX output ──
session = ort.InferenceSession(onnx_path)
input_name = session.get_inputs()[0].name
input_shape = session.get_inputs()[0].shape
output_names = [o.name for o in session.get_outputs()]

print(f"\nONNX Model Info:")
print(f"  Input name: {input_name}, shape: {input_shape}")
print(f"  Output names: {output_names}")
print(f"  Exported type: {exported_model_type}")

# Verify predictions match
test_batch = X_train[:10].astype(np.float32)
onnx_results = session.run(None, {input_name: test_batch})

if exported_model_type == "calibrated":
    python_pred = calibrated_model.predict(test_batch)
else:
    python_pred = base_model.predict(test_batch)

assert np.array_equal(onnx_results[0], python_pred), \
    f"Label mismatch! ONNX: {onnx_results[0][:5]}, Python: {python_pred[:5]}"

print(f"\nONNX labels (binary): {onnx_results[0][:10]}")
print(f"ONNX probabilities:   {onnx_results[1][:3]}")

print(f"\nModel saved: {onnx_path} ({file_size_kb:.1f} KB)")
print(f"✅ ONNX validation passed — predictions match")

print(f"\n── .NET Integration Notes ──")
print(f"ONNX output: binary [P(no_delinq), P(delinquent)]")
print(f"Apply thresholds in .NET for 3-class health:")
print(f"  P(delinquent) < {THRESHOLD_LOW}  → Healthy (0)")
print(f"  P(delinquent) < {THRESHOLD_HIGH} → AtRisk (1)")
print(f"  P(delinquent) ≥ {THRESHOLD_HIGH} → Critical (2)")
print(f"Health score = round((1 − P(delinquent)) × 100)")
```

---

## Cell 11: Health Score Mapping

```python
# ============================================================================
# Health Score Mapping (for .NET integration)
# ============================================================================
# v2: Health score is derived directly from calibrated probability.
# score = (1 − P(delinquent)) × 100, clamped to [0, 100]
# This is interpretable: a score of 85 means 15% estimated delinquency risk.
# No arbitrary weighting formula — the score IS the complement probability.
# ============================================================================

def compute_health_score(p_delinquent):
    """
    Convert calibrated P(delinquent) to a 0-100 health score.
    score = (1 − P(delinquent)) × 100
    A score of 90 means 10% estimated risk of serious delinquency.
    Maps to FinancialHealthResult.HealthScore in .NET.
    """
    score = (1.0 - p_delinquent) * 100
    return max(0, min(100, round(score)))

# Get calibrated probabilities for SHAP sample
cal_proba_sample = calibrated_model.predict_proba(X_shap)[:, 1]
health_sample = derive_health_class(cal_proba_sample)

print("── Health Score Examples (Training Sample) ──")
for i in range(min(10, len(X_shap))):
    risk = cal_proba_sample[i]
    score = compute_health_score(risk)
    category = ['Healthy', 'AtRisk', 'Critical'][health_sample[i]]
    actual = 'Delinquent' if y_shap[i] == 1 else 'No Delinq.'
    print(f"  Borrower {i}: Score={score:3d}, P(delinq)={risk:.3f}, "
          f"Category={category:8s}, Actual={actual}")
```

---

## Cell 12: Inference on Test Set (cs-test.csv)

```python
# ============================================================================
# Inference on cs-test.csv — Full Held-Out Test Set
# ============================================================================
# cs-test.csv has 101,503 records WITHOUT labels (competition format).
# This demonstrates production inference: binary model → calibrated risk →
# 3-class health categorisation → health score.
# ============================================================================

# Run inference using ONNX model (production path)
session = ort.InferenceSession(onnx_path)
input_name = session.get_inputs()[0].name

onnx_test = session.run(None, {input_name: X_test})
test_binary_labels = onnx_test[0]
test_proba = onnx_test[1]

# Extract P(delinquent) from ONNX output
test_risk = np.array([p[1] if isinstance(p, (dict, list)) else p
                       for p in test_proba]).astype(float)
# Handle ONNX output format: could be list of dicts or array
if hasattr(test_proba, 'shape') and len(test_proba.shape) == 2:
    test_risk = test_proba[:, 1].astype(float)
elif isinstance(test_proba[0], dict):
    test_risk = np.array([p[1] for p in test_proba], dtype=float)
else:
    test_risk = np.array([list(p)[1] if hasattr(p, '__iter__') else p
                           for p in test_proba], dtype=float)

# Derive 3-class health and scores
test_health = derive_health_class(test_risk)
test_scores = [compute_health_score(r) for r in test_risk]

print(f"Test set (cs-test.csv): {len(X_test):,} borrowers")
print(f"\n── Predicted Health Distribution ──")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    count = (test_health == i).sum()
    print(f"  {name}: {count:,} ({count/len(test_health):.1%})")

fig, axes = plt.subplots(1, 3, figsize=(18, 5))

# 1. Risk probability distribution
axes[0].hist(test_risk, bins=100, edgecolor='black', color='steelblue', density=True)
axes[0].axvline(x=THRESHOLD_LOW, color='orange', linestyle='--', label=f'Low={THRESHOLD_LOW}')
axes[0].axvline(x=THRESHOLD_HIGH, color='red', linestyle='--', label=f'High={THRESHOLD_HIGH}')
axes[0].set_title(f'Risk Distribution — cs-test.csv ({len(X_test):,} borrowers)')
axes[0].set_xlabel('Calibrated P(delinquent)')
axes[0].legend()

# 2. Health score distribution
axes[1].hist(test_scores, bins=50, edgecolor='black', color='steelblue')
axes[1].set_title('Health Score Distribution — cs-test.csv')
axes[1].set_xlabel('Health Score (0-100)')

# 3. Category pie chart
category_counts = [(test_health == i).sum() for i in range(3)]
axes[2].pie(category_counts, labels=['Healthy', 'AtRisk', 'Critical'],
            colors=['green', 'orange', 'red'], autopct='%1.1f%%', startangle=90)
axes[2].set_title('Predicted Health Categories — cs-test.csv')

plt.tight_layout()
plt.show()

# ── Compare train vs test distributions ──
print("\n── Train vs Test Comparison ──")
print(f"{'Category':<12} {'Train':>12} {'Test':>12}")
print("-" * 40)
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    train_count = (train_health == i).sum()
    test_count = (test_health == i).sum()
    print(f"{name:<12} {train_count:>8,} ({train_count/len(train_health):5.1%}) "
          f"{test_count:>8,} ({test_count/len(test_health):5.1%})")

print("\n── Sample Predictions (first 10 test borrowers) ──")
for i in range(10):
    cat = ['Healthy', 'AtRisk', 'Critical'][test_health[i]]
    print(f"  Borrower {i}: Score={test_scores[i]:3d}, P(delinq)={test_risk[i]:.3f}, Category={cat}")
```

---

## Cell 13: Download & Summary

```python
from google.colab import files
files.download('financial_health_v2.onnx')

print(f"""
{'=' * 70}
MODEL SUMMARY — Phase 4.4b Financial Health Classification (v2)
{'=' * 70}
Primary Model:   Random Forest (binary) + isotonic calibration
File:            financial_health_v2.onnx ({exported_model_type})
Size:            {file_size_kb:.1f} KB
Output:          Binary — [P(no_delinq), P(delinquent)]

── v2 Key Design Decisions ──
1. Binary target (SeriousDlqin2yrs) — predicts a real outcome, not
   a synthetic label derived from the same input features (v1 issue).
2. Probability calibration (isotonic) — so P(delinquent) values are
   meaningful and usable as risk scores.
3. 3-class health derived from calibrated output, not from raw features.
   Thresholds are configurable business rules:
     Healthy:  P(delinquent) < {THRESHOLD_LOW}
     AtRisk:   {THRESHOLD_LOW} ≤ P(delinquent) < {THRESHOLD_HIGH}
     Critical: P(delinquent) ≥ {THRESHOLD_HIGH}
4. Health score = (1 − P(delinquent)) × 100 — directly interpretable,
   no arbitrary weighting formula.

── Binary Performance (5-Fold CV on cs-training.csv) ──
ROC-AUC:           {roc_auc:.4f}
PR-AUC (Avg Prec): {pr_auc:.4f}
FDB Benchmark:     0.855–0.866 AUC-ROC (tree models, raw features)

── 3-Class Distribution (training, from calibrated thresholds) ──""")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    count = (train_health == i).sum()
    rate = y_train[train_health == i].mean() if (train_health == i).sum() > 0 else 0
    print(f"  {name}: {count:,} ({count/len(train_health):.1%}), "
          f"delinquency rate: {rate:.2%}")

print(f"""
── Configuration ──
Dataset:         Give Me Some Credit (Kaggle competition — real credit data)
                 cs-training.csv: 150K records (labeled) → FULL training
                 cs-test.csv: 101K records (unlabeled) → held-out inference
GPU Used:        {USE_GPU} (RF is CPU-only; GPU available for LightGBM upgrade)
Explainability:  SHAP (TreeExplainer — binary)
Destination:     src/VelocityCredit.Infrastructure/AI/Models/

Features ({len(feature_columns)}):
  {chr(10).join(f'  [{i}] {f}' for i, f in enumerate(feature_columns))}

── .NET Integration ──
ONNX model outputs: binary [P(no_delinq), P(delinquent)]
Apply in FinancialHealthService:
  1. Get P(delinquent) from ONNX output index [1]
  2. Health score = round((1 − P(delinquent)) × 100)
  3. Category = Healthy if P < {THRESHOLD_LOW}, AtRisk if P < {THRESHOLD_HIGH}, else Critical
  Thresholds are configurable via appsettings.json.

── Production Note ──
Give Me Some Credit is US data. Feature mapping to Indian context:
  MonthlyIncome                → Borrower.MonthlyIncome (₹)
  DebtRatio                    → DTI ratio (EMI burden / income)
  RevolvingUtilization         → Credit card utilization
  Past-due counts              → CIBIL DPD (days past due) indicators
  NumberOfOpenCreditLinesAndLoans → Active credit accounts
  age                          → Borrower.Age
  NumberOfDependents           → Financial dependents
In production, retrain on Indian bureau data (CIBIL/Experian) with same schema.

── References ──
Dataset:     https://www.kaggle.com/c/GiveMeSomeCredit
Benchmark:   https://arxiv.org/abs/2208.14417 (Fraud Dataset Benchmark)
{'=' * 70}
""")
```
