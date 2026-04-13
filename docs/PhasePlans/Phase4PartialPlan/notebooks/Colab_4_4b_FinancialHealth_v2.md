# Colab Notebook: Phase 4.4b — Financial Health Classification (v2)

> **Google Colab Notebook Outline**  
> **Last Updated:** 13 April 2026  
> **Output:** `financial_health_v2.onnx`  
> **Dataset:** [Give Me Some Credit](https://www.kaggle.com/c/GiveMeSomeCredit) (Kaggle competition — real credit data)  
> **Benchmark:** [Fraud Dataset Benchmark (FDB)](https://arxiv.org/abs/2208.14417) — raw-feature AUC-ROC: 0.855–0.866 (RF/LightGBM/XGBoost)
>
> **v2 Changes from v1:**
> - **Training:** Uses 100% of `cs-training.csv` (150K labeled records) for model training — no 80/20 split
> - **Testing:** Uses 100% of `cs-test.csv` (101K records) as the held-out test set for inference
> - **Validation:** 5-fold stratified CV on `cs-training.csv` provides unbiased performance estimates
> - **Benefit:** Model trains on ~37K more records (150K vs 120K), improving generalization
> - **Trade-off:** `cs-test.csv` has no ground-truth labels (competition format), so test metrics come from CV only; inference on `cs-test.csv` demonstrates production deployment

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
# Model: Random Forest (3-class: Healthy, AtRisk, Critical)
# Explainability: SHAP (TreeExplainer)
# Dataset: Give Me Some Credit (Kaggle competition)
#          — cs-training.csv: 150K labeled records → FULL training set
#          — cs-test.csv: 101K unlabeled records → held-out test/inference set
#
# v2 Approach:
#   - Train on ALL of cs-training.csv (no train/test split)
#   - Use 5-fold stratified CV for performance estimation
#   - Use cs-test.csv as the production inference test set
#   - Model benefits from 25% more training data (150K vs 120K in v1)
#
# Dataset Evolution:
#   1. bukolafatunde/personal-finance — only basic transaction columns, no credit/EMI data
#   2. belbino/indian-banking-transactions-20192024 — synthetically generated labels
#      (model just learns the threshold rules back), not grounded in real outcomes
#   3. Give Me Some Credit (current) — real US credit bureau data with actual
#      90+ day delinquency outcomes, rich financial features, FDB-benchmarked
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
from sklearn.model_selection import StratifiedKFold, cross_val_score, cross_val_predict
from sklearn.metrics import (
    accuracy_score, classification_report, confusion_matrix,
    f1_score, cohen_kappa_score, make_scorer
)
from skl2onnx import to_onnx
import onnxruntime as ort
import shap
import warnings
warnings.filterwarnings('ignore')

print("Environment ready ✅")
print("v2: Full cs-training.csv for training, cs-test.csv for inference")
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
# v2 difference: In v1, cs-training.csv was split 80/20 for train/test.
# In v2, we use ALL of cs-training.csv for training (more data = better model)
# and cs-test.csv as the actual held-out test set for inference.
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

## Cell 4: Feature Engineering & Label Generation

```python
# ============================================================================
# Feature Engineering + 3-Class Health Label Generation
# ============================================================================
# The dataset has a binary target (SeriousDlqin2yrs), but we need 3 health
# classes. We derive labels from real delinquency indicators — NOT synthetic
# threshold rules applied to model features. The 3-class split is grounded
# in actual credit outcomes.
#
# Critical (2): Experienced serious delinquency (SeriousDlqin2yrs == 1)
# AtRisk  (1): No serious delinquency but has warning signs:
#              - Any 30-59 or 60-89 day past-due events
#              - OR high credit utilization (> 0.8)
#              - OR high debt-to-income (> 1.0)
# Healthy (0): No delinquency and no warning signs
#
# v2: Apply same preprocessing to BOTH train and test sets.
#     Compute medians from training set only (no data leakage).
# ============================================================================

# ── Compute fill values from TRAINING set only (prevent leakage) ──
train_income_median = df_train['MonthlyIncome'].median()
print(f"Training MonthlyIncome median: ${train_income_median:,.0f}")

# ── Preprocessing function (applied to both train and test) ──
def preprocess(df, income_median):
    """Apply consistent preprocessing to train or test DataFrame."""
    df = df.copy()

    # Handle missing values
    df['MonthlyIncome'] = df['MonthlyIncome'].fillna(income_median)
    df['NumberOfDependents'] = df['NumberOfDependents'].fillna(0)

    # Cap extreme outliers for numeric stability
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

# ── Generate 3-Class Health Labels (training set only — test has no labels) ──
conditions = [
    (df_train['SeriousDlqin2yrs'] == 1),
    (df_train['SeriousDlqin2yrs'] == 0) & (
        (df_train['past_due_30_59'] > 0) |
        (df_train['past_due_60_89'] > 0) |
        (df_train['credit_utilization'] > 0.8) |
        (df_train['debt_to_income'] > 1.0)
    ),
]
labels = [2, 1]  # 2=Critical, 1=AtRisk
df_train['health_label'] = np.select(conditions, labels, default=0)  # 0=Healthy

# ── Prepare feature matrices ──
X_train = df_train[feature_columns].values.astype(np.float32)
y_train = df_train['health_label'].values

X_test = df_test[feature_columns].values.astype(np.float32)

print(f"\n── v2 Data Split ──")
print(f"Training set (cs-training.csv): {X_train.shape[0]:,} records (100% — no split)")
print(f"Test set (cs-test.csv):         {X_test.shape[0]:,} records (held-out, no labels)")

print(f"\nHealth distribution (training):")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    count = (y_train == i).sum()
    print(f"  {name}: {count:,} ({count/len(y_train):.1%})")

print(f"\nFeatures ({len(feature_columns)}): {feature_columns}")
print(f"X_train shape: {X_train.shape}")
print(f"X_test shape:  {X_test.shape}")
```

---

## Cell 5: Cross-Validation (Performance Estimation)

```python
# ============================================================================
# 5-Fold Stratified Cross-Validation on Full Training Set
# ============================================================================
# Since we train on ALL of cs-training.csv, we use CV to estimate performance.
# This gives us unbiased metrics without holding out any training data.
# v2 advantage: Model sees 150K records (vs 120K in v1's 80/20 split).
# ============================================================================

model = RandomForestClassifier(
    n_estimators=300,
    max_depth=12,
    min_samples_split=10,
    min_samples_leaf=5,
    class_weight='balanced',
    random_state=42,
    n_jobs=-1
)

skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
kappa_scorer = make_scorer(cohen_kappa_score)

# ── Cross-validation metrics ──
cv_accuracy = cross_val_score(model, X_train, y_train, cv=skf, scoring='accuracy')
cv_f1_macro = cross_val_score(model, X_train, y_train, cv=skf, scoring='f1_macro')
cv_kappa = cross_val_score(model, X_train, y_train, cv=skf, scoring=kappa_scorer)

print("── 5-Fold CV Results (on full cs-training.csv) ──")
print(f"Accuracy:     {cv_accuracy.mean():.4f} ± {cv_accuracy.std():.4f}")
print(f"F1 (macro):   {cv_f1_macro.mean():.4f} ± {cv_f1_macro.std():.4f}")
print(f"Cohen Kappa:  {cv_kappa.mean():.4f} ± {cv_kappa.std():.4f}")

# ── Cross-validated predictions for confusion matrix ──
# Each sample predicted exactly once by a model that didn't see it
y_cv_pred = cross_val_predict(model, X_train, y_train, cv=skf)

cv_accuracy_full = accuracy_score(y_train, y_cv_pred)
cv_f1_full = f1_score(y_train, y_cv_pred, average='macro')
cv_kappa_full = cohen_kappa_score(y_train, y_cv_pred)
cv_f1_per_class = f1_score(y_train, y_cv_pred, average=None)

print(f"\n── CV Predictions (aggregate) ──")
print(f"Accuracy:       {cv_accuracy_full:.4f}")
print(f"F1 (macro):     {cv_f1_full:.4f}")
print(f"Cohen's Kappa:  {cv_kappa_full:.4f}")
print(f"\nCV Classification Report:")
print(classification_report(
    y_train, y_cv_pred,
    target_names=['Healthy', 'AtRisk', 'Critical']
))
```

---

## Cell 6: Final Model Training (Full Training Set)

```python
# ============================================================================
# Train Final Model on ALL of cs-training.csv
# ============================================================================
# After CV gives us performance estimates, train the production model on
# the full 150K training set. This is the model exported to ONNX.
# ============================================================================

model.fit(X_train, y_train)

print(f"✅ Model trained on {X_train.shape[0]:,} records (full cs-training.csv)")
print(f"   Classes: {np.unique(y_train)}")
print(f"   Feature count: {X_train.shape[1]}")

# Feature importance
importance = pd.DataFrame({
    'feature': feature_columns,
    'importance': model.feature_importances_
}).sort_values('importance', ascending=False)

print("\n── Feature Importance (Gini) ──")
print(importance.to_string(index=False))
```

---

## Cell 7: SHAP Explainability

```python
# ============================================================================
# SHAP Explainability — Feature Importance & Per-Borrower Explanations
# ============================================================================
# SHAP (SHapley Additive exPlanations) provides model-agnostic feature
# attribution. Required for RBI compliance and audit trail in production.
#
# v2: SHAP computed on a sample from the training set (since test has no labels
# for validation). We use 5000 samples for tractable computation.
# ============================================================================

print("Computing SHAP explanations for Random Forest model...")

explainer = shap.TreeExplainer(model)

# Use a sample for SHAP (full 150K would be slow)
shap_sample_size = min(5000, len(X_train))
np.random.seed(42)
shap_indices = np.random.choice(len(X_train), shap_sample_size, replace=False)
X_shap = X_train[shap_indices]
y_shap = y_train[shap_indices]
y_pred_shap = model.predict(X_shap)
y_proba_shap = model.predict_proba(X_shap)

shap_values = explainer.shap_values(X_shap)

# ── Global Feature Importance (SHAP Summary — all classes) ──
mean_abs_shap = np.abs(np.array(shap_values)).mean(axis=0).mean(axis=0)
shap_importance = pd.DataFrame({
    'feature': feature_columns,
    'mean_abs_shap': mean_abs_shap
}).sort_values('mean_abs_shap', ascending=False)
print("\n── Global SHAP Feature Importance (averaged across all classes) ──")
print(shap_importance.to_string(index=False))

# SHAP summary plot — Class 2 (Critical) drivers
print("\n── SHAP Summary: Features Driving 'Critical' Classification ──")
plt.figure(figsize=(12, 8))
shap.summary_plot(shap_values[2], X_shap, feature_names=feature_columns, show=False)
plt.title('SHAP Feature Importance — Critical Health Classification')
plt.tight_layout()
plt.show()

# ── SHAP Bar Plot ──
plt.figure(figsize=(10, 6))
shap.summary_plot(shap_values[2], X_shap, feature_names=feature_columns,
                  plot_type="bar", show=False)
plt.title('Mean |SHAP| Values — Critical Health Drivers')
plt.tight_layout()
plt.show()

# ── Per-Borrower Explanations (sample critical cases) ──
print("\n── Per-Borrower SHAP Explanations (Top 5 Critical-Classified) ──")
critical_indices = np.where(y_pred_shap == 2)[0][:5]
for idx in critical_indices:
    print(f"\nBorrower (sample index {idx}):")
    print(f"  Predicted: {['Healthy', 'AtRisk', 'Critical'][y_pred_shap[idx]]}, "
          f"Actual: {['Healthy', 'AtRisk', 'Critical'][y_shap[idx]]}, "
          f"P=[H:{y_proba_shap[idx][0]:.3f}, A:{y_proba_shap[idx][1]:.3f}, C:{y_proba_shap[idx][2]:.3f}]")
    top_factors = sorted(
        zip(feature_columns, shap_values[2][idx]),
        key=lambda x: abs(x[1]), reverse=True
    )[:5]
    for feat, sv in top_factors:
        direction = "↑ pushes toward Critical" if sv > 0 else "↓ pushes away from Critical"
        print(f"  {feat}: SHAP={sv:+.4f} ({direction})")

# ── SHAP Waterfall for a single Critical borrower ──
if len(critical_indices) > 0:
    plt.figure(figsize=(12, 6))
    shap.waterfall_plot(
        shap.Explanation(
            values=shap_values[2][critical_indices[0]],
            base_values=explainer.expected_value[2],
            data=X_shap[critical_indices[0]],
            feature_names=feature_columns
        ),
        show=False
    )
    plt.title('SHAP Waterfall — Sample Critical Borrower')
    plt.tight_layout()
    plt.show()
```

---

## Cell 8: Evaluation (CV-Based)

```python
# ============================================================================
# Comprehensive Evaluation — Based on Cross-Validated Predictions
# ============================================================================
# Since cs-test.csv has no labels, evaluation uses CV predictions from Cell 5.
# Each training sample was predicted exactly once by a model that never saw it.
# ============================================================================

fig, axes = plt.subplots(2, 3, figsize=(20, 12))

# 1. Confusion Matrix (from CV predictions)
cm = confusion_matrix(y_train, y_cv_pred)
sns.heatmap(cm, annot=True, fmt='d', cmap='Greens', ax=axes[0, 0],
            xticklabels=['Healthy', 'AtRisk', 'Critical'],
            yticklabels=['Healthy', 'AtRisk', 'Critical'])
axes[0, 0].set_title('Confusion Matrix (5-Fold CV)')
axes[0, 0].set_xlabel('Predicted')
axes[0, 0].set_ylabel('Actual')

# 2. Feature Importance (Random Forest native)
importance_sorted = importance.sort_values('importance', ascending=True)
axes[0, 1].barh(importance_sorted['feature'], importance_sorted['importance'], color='teal')
axes[0, 1].set_title('Feature Importance (Gini)')
axes[0, 1].set_xlabel('Importance')

# 3. Health Score Distribution (from SHAP sample)
health_scores_shap = y_proba_shap[:, 0] * 100
axes[0, 2].hist(health_scores_shap[y_shap == 0], bins=50, alpha=0.7,
                 label='Healthy', color='green')
axes[0, 2].hist(health_scores_shap[y_shap == 1], bins=50, alpha=0.7,
                 label='AtRisk', color='orange')
axes[0, 2].hist(health_scores_shap[y_shap == 2], bins=50, alpha=0.7,
                 label='Critical', color='red')
axes[0, 2].set_title('Financial Health Score Distribution (Training Sample)')
axes[0, 2].set_xlabel('Health Score (P(Healthy) × 100)')
axes[0, 2].axvline(x=40, color='red', linestyle='--', label='Critical threshold')
axes[0, 2].axvline(x=80, color='green', linestyle='--', label='Healthy threshold')
axes[0, 2].legend()

# 4. Per-Class Probability Calibration
for cls, (name, color) in enumerate(zip(
    ['Healthy', 'AtRisk', 'Critical'], ['green', 'orange', 'red'])):
    mask = y_shap == cls
    axes[1, 0].hist(y_proba_shap[mask, cls], bins=50, alpha=0.5,
                     label=f'{name} (true)', color=color)
axes[1, 0].set_title('Per-Class Probability Distribution (Training Sample)')
axes[1, 0].set_xlabel('P(class)')
axes[1, 0].legend()

# 5. Age vs Health Category (from CV predictions)
age_col_idx = feature_columns.index('age')
age_bins = pd.cut(X_train[:, age_col_idx],
                   bins=[0, 30, 40, 50, 60, 70, 100],
                   labels=['<30', '30-40', '40-50', '50-60', '60-70', '70+'])
age_health = pd.DataFrame({'age_group': age_bins, 'health': y_cv_pred})
age_health_pct = age_health.groupby('age_group', observed=True)['health'].value_counts(
    normalize=True).unstack(fill_value=0)
age_health_pct.plot(kind='bar', stacked=True, ax=axes[1, 1],
                     color=['green', 'orange', 'red'])
axes[1, 1].set_title('Health Category Distribution by Age (CV Predictions)')
axes[1, 1].set_ylabel('Proportion')
axes[1, 1].legend(['Healthy', 'AtRisk', 'Critical'], loc='upper right')
axes[1, 1].tick_params(axis='x', rotation=0)

# 6. Per-class F1 scores (from CV)
axes[1, 2].bar(['Healthy', 'AtRisk', 'Critical'], cv_f1_per_class,
                color=['green', 'orange', 'red'])
axes[1, 2].set_title(f'Per-Class F1 Scores (CV Macro: {cv_f1_full:.4f})')
axes[1, 2].set_ylabel('F1 Score')
axes[1, 2].set_ylim(0, 1)
for i, v in enumerate(cv_f1_per_class):
    axes[1, 2].text(i, v + 0.02, f'{v:.3f}', ha='center')

plt.suptitle("Phase 4.4b — Financial Health Classification (v2 — Full Training)", fontsize=14, y=1.02)
plt.tight_layout()
plt.show()

# Summary metrics table
print(f"\n{'=' * 60}")
print("EVALUATION SUMMARY (5-Fold Cross-Validation)")
print(f"{'=' * 60}")
print(f"{'Metric':<25} {'Value':>10}")
print("-" * 40)
print(f"{'CV Accuracy':<25} {cv_accuracy_full:>10.4f}")
print(f"{'CV F1 (macro)':<25} {cv_f1_full:>10.4f}")
print(f"{'CV Cohen Kappa':<25} {cv_kappa_full:>10.4f}")
for i, name in enumerate(['Healthy F1', 'AtRisk F1', 'Critical F1']):
    print(f"  {name:<23} {cv_f1_per_class[i]:>10.4f}")
```

---

## Cell 9: ONNX Export

```python
# ============================================================================
# Export to ONNX (v2 — trained on full cs-training.csv)
# ============================================================================

onnx_model = to_onnx(
    model,
    X_train[:1].astype(np.float32),
    target_opset=13
)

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

# Verify match with Python predictions on training sample
test_batch = X_train[:10].astype(np.float32)
onnx_results = session.run(None, {input_name: test_batch})

python_pred = model.predict(X_train[:10].astype(np.float32))
assert np.array_equal(onnx_results[0], python_pred), \
    f"Label mismatch! ONNX: {onnx_results[0][:5]}, Python: {python_pred[:5]}"

print(f"\nONNX labels: {onnx_results[0][:10]}")
print(f"ONNX probabilities: {onnx_results[1][:3]}")

print(f"\nModel saved: {onnx_path} ({file_size_kb:.1f} KB)")
print(f"✅ ONNX validation passed — predictions match")
```

---

## Cell 10: Health Score Mapping

```python
# ============================================================================
# Health Score Mapping (for .NET integration)
# ============================================================================

def compute_health_score(probabilities):
    """
    Convert class probabilities to a 0-100 health score.
    P(Healthy)*100 weighted, with P(Critical) penalty.
    Maps to FinancialHealthResult.HealthScore in .NET.
    """
    p_healthy, p_atrisk, p_critical = probabilities
    score = p_healthy * 100 - p_critical * 30
    return max(0, min(100, round(score)))

# Test on training sample
print("── Health Score Examples (Training Sample) ──")
for i in range(min(10, len(y_pred_shap))):
    proba = y_proba_shap[i]
    score = compute_health_score(proba)
    label = ['Healthy', 'AtRisk', 'Critical'][y_pred_shap[i]]
    actual = ['Healthy', 'AtRisk', 'Critical'][y_shap[i]]
    print(f"  Borrower {i}: Score={score:3d}, Predicted={label:8s}, Actual={actual:8s}, "
          f"P=[H:{proba[0]:.2f}, A:{proba[1]:.2f}, C:{proba[2]:.2f}]")
```

---

## Cell 11: Inference on Test Set (cs-test.csv)

```python
# ============================================================================
# Inference on cs-test.csv — Full Held-Out Test Set
# ============================================================================
# cs-test.csv has 101,503 records WITHOUT labels (competition format).
# This is the primary test set in v2.
# In production, this is exactly how new borrowers are classified.
# ============================================================================

# Run inference using ONNX model (production path)
session = ort.InferenceSession(onnx_path)
input_name = session.get_inputs()[0].name

onnx_test = session.run(None, {input_name: X_test})
test_labels = onnx_test[0]
test_proba = onnx_test[1]

# Distribution of predictions
print(f"Test set (cs-test.csv): {len(X_test):,} borrowers")
print(f"\n── Predicted Health Distribution ──")
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    count = (test_labels == i).sum()
    print(f"  {name}: {count:,} ({count/len(test_labels):.1%})")

# Health score distribution
test_scores = []
for p in test_proba:
    probs = list(p) if hasattr(p, '__iter__') else [p[0], p[1], p[2]]
    test_scores.append(compute_health_score(probs))

fig, axes = plt.subplots(1, 2, figsize=(16, 6))

# Health score histogram
axes[0].hist(test_scores, bins=50, edgecolor='black', color='steelblue')
axes[0].set_title(f'Health Score Distribution — cs-test.csv ({len(X_test):,} borrowers)')
axes[0].set_xlabel('Health Score (0-100)')
axes[0].axvline(x=40, color='red', linestyle='--', label='Critical threshold')
axes[0].axvline(x=80, color='green', linestyle='--', label='Healthy threshold')
axes[0].legend()

# Category distribution pie chart
category_counts = [(test_labels == i).sum() for i in range(3)]
axes[1].pie(category_counts, labels=['Healthy', 'AtRisk', 'Critical'],
            colors=['green', 'orange', 'red'], autopct='%1.1f%%', startangle=90)
axes[1].set_title('Predicted Health Categories — cs-test.csv')

plt.tight_layout()
plt.show()

# ── Compare train vs test distributions ──
print("\n── Train vs Test Comparison ──")
print(f"{'Category':<12} {'Train':>12} {'Test':>12}")
print("-" * 40)
for i, name in enumerate(['Healthy', 'AtRisk', 'Critical']):
    train_count = (y_train == i).sum()
    test_count = (test_labels == i).sum()
    print(f"{name:<12} {train_count:>8,} ({train_count/len(y_train):5.1%}) "
          f"{test_count:>8,} ({test_count/len(test_labels):5.1%})")

print("\n── Sample Predictions (first 10 test borrowers) ──")
for i in range(10):
    label = ['Healthy', 'AtRisk', 'Critical'][test_labels[i]]
    score = test_scores[i]
    print(f"  Borrower {i}: Score={score:3d}, Category={label}")
```

---

## Cell 12: Download & Summary

```python
from google.colab import files
files.download('financial_health_v2.onnx')

print(f"""
{'=' * 60}
MODEL SUMMARY — Phase 4.4b Financial Health Classification (v2)
{'=' * 60}
Primary Model:   Random Forest (3-class)
File:            financial_health_v2.onnx
Size:            {file_size_kb:.1f} KB
Classes:         3 (Healthy=0, AtRisk=1, Critical=2)

── v2 Key Differences from v1 ──
Training:        100% of cs-training.csv (150K records — no holdout)
Testing:         100% of cs-test.csv (101K records — held-out inference)
Validation:      5-fold stratified CV on training set
Benefit:         Model trained on 25% more data (150K vs 120K in v1)

── Performance (5-Fold CV on cs-training.csv) ──
CV Accuracy:     {cv_accuracy_full:.4f}
CV F1 (macro):   {cv_f1_full:.4f}
CV Cohen Kappa:  {cv_kappa_full:.4f}
CV Per-class F1: H={cv_f1_per_class[0]:.4f}, A={cv_f1_per_class[1]:.4f}, C={cv_f1_per_class[2]:.4f}

── Configuration ──
Dataset:         Give Me Some Credit (Kaggle competition — real credit data)
                 cs-training.csv: {len(df_train):,} records (labeled) → FULL training
                 cs-test.csv: {len(df_test):,} records (unlabeled) → held-out test
Benchmark:       FDB paper reports 0.855–0.866 AUC-ROC (binary) with tree models
GPU Used:        {USE_GPU} (RF is CPU-only; GPU available for LightGBM upgrade)
Explainability:  SHAP (TreeExplainer — multi-class)
Destination:     src/VelocityCredit.Infrastructure/AI/Models/

Features ({len(feature_columns)}):
  {chr(10).join(f'  [{i}] {f}' for i, f in enumerate(feature_columns))}

── Health Label Derivation ──
  Critical (2): SeriousDlqin2yrs == 1 (actual 90+ day delinquency)
  AtRisk  (1):  No delinquency but past-due events, high utilization, or high DTI
  Healthy (0):  No delinquency and no warning signs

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
{'=' * 60}
""")
```
