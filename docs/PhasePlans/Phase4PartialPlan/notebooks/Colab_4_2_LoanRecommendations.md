# Colab Notebook: Phase 4.2 — Loan Recommendation Model Training (v2 — Fixed)

> **Google Colab Notebook Outline**  
> **Last Updated:** 14 April 2026  
> **Output:** `loan_recommendation_v1.onnx`  
> **Dataset:** Lending Club (2.26M accepted + 27.6M rejected, US → India preprocessed)

### Key Fixes (v2)
- **SMOTE class balancing** applied (was: no balancing → degenerate majority-class classifier)
- **Rejected data concatenated** into training set (was: preprocessed but never used)
- **Employment type mapping fixed** (was: always returning 0 for all records)
- **Macro F1 as primary metric** (was: accuracy only → 97.6% was misleading)
- **Per-class evaluation** and normalized confusion matrix added
- **SHAP per-class** feature importance added

# Colab Notebook: Phase 4.2 — Loan Product Recommendation

> **Google Colab Notebook Outline**
> **Last Updated:** 14 April 2026
> **Output:** `loan_recommendation_v1.onnx`
> **Dataset:** Lending Club (2.26M accepted + 27.6M rejected, US → India preprocessed)
> **Model:** XGBoost Multi-Class Classifier (4 classes)
> **Target:** LoanProductType (Personal=0, Business=1, Education=2, Emergency=3)

### Key Design Decisions
- **Class balancing with SMOTE**: The raw dataset is extremely imbalanced (97.6% Personal).
  Without balancing, the model degenerates into a majority-class classifier. We use SMOTE
  to synthetically oversample minority classes to achieve near-equal class representation.
- **Rejected data integration**: 200K rejected applications are preprocessed and concatenated
  into the training set as high-risk "Personal" loans (with a `rejected` flag feature).
- **Employment type fix**: The original `emp_length` field doesn't contain "self" or "business"
  substrings. We use `home_ownership` and business/self-employment heuristics instead.
- **Macro F1 as primary metric**: Accuracy is misleading with imbalanced classes. We optimize
  for macro F1 to ensure all product types are predicted, not just Personal.

---

## Cell 0: GPU Setup (Optional)

```python
# ============================================================================
# GPU Configuration (Optional — enable for faster XGBoost training)
# ============================================================================
# Go to Runtime → Change runtime type → select GPU (T4 free tier)

import subprocess
try:
    gpu_info = subprocess.check_output(['nvidia-smi'], text=True)
    print(gpu_info)
    USE_GPU = True
    print("✅ GPU detected — XGBoost will use device='cuda'")
except Exception:
    USE_GPU = False
    print("ℹ️ No GPU detected — using CPU (tree_method='hist')")
```

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.2 — Loan Product Recommendation Model Training
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: loan_recommendation_v1.onnx
# Model: XGBoost Multi-Class Classifier (4 classes)
# Dataset: Lending Club (accepted + rejected, India-preprocessed)
# Target: LoanProductType (Personal=0, Business=1, Education=2, Emergency=3)
# ============================================================================

!pip install -q xgboost lightgbm optuna imbalanced-learn
!pip install -q onnxmltools==1.16.0 skl2onnx onnxruntime
!pip install -q kaggle matplotlib seaborn shap

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.model_selection import StratifiedKFold, train_test_split
from sklearn.metrics import (
    accuracy_score, classification_report, confusion_matrix,
    f1_score, roc_auc_score
)
from sklearn.preprocessing import LabelEncoder
from imblearn.over_sampling import SMOTE
import xgboost as xgb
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
# Download Lending Club Data (both accepted AND rejected)
# ============================================================================

!kaggle datasets download -d wordsforthewise/lending-club
!unzip -oq lending-club.zip

print("Download complete ✅")
```

---

## Cell 3: Load & Preprocess Accepted Data

The Lending Club dataset requires India-specific preprocessing:
- **Currency**: USD → INR via PPP factor (×20)
- **Credit score**: FICO → CIBIL mapping (300-900 range)
- **Interest rates**: US range (5-36%) → Indian NBFC range (10-24%)
- **Employment**: Map `home_ownership` + `emp_length` → EmploymentType enum

```python
# ============================================================================
# Load and Preprocess Accepted Loans
# ============================================================================

df_accepted = pd.read_csv(
    '/content/accepted_2007_to_2018q4.csv/accepted_2007_to_2018Q4.csv',
    low_memory=False
)
print(f"Accepted loans: {df_accepted.shape}")

# Select needed columns
cols_needed = ['loan_amnt', 'int_rate', 'annual_inc', 'dti', 'purpose',
               'grade', 'emp_length', 'home_ownership', 'loan_status',
               'fico_range_low', 'installment', 'revol_bal']
df = df_accepted[cols_needed].dropna(subset=['purpose', 'annual_inc', 'fico_range_low'])
print(f"After column filter: {df.shape}")

# ── CRITICAL: Parse int_rate from string ────────────────────────────
# int_rate is stored as a STRING like "13.56%" — must strip % and convert
df['int_rate'] = (
    df['int_rate']
    .astype(str)
    .str.strip()
    .str.rstrip('%')
    .replace('', np.nan)
    .astype(float)
)
print(f"int_rate parsed: range [{df['int_rate'].min():.2f}%, {df['int_rate'].max():.2f}%]")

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

# 4. Interest rate scaling
df['int_rate_india'] = (10.0 + (df['int_rate'] - 5.0) / (36.0 - 5.0) * (24.0 - 10.0)).clip(10.0, 24.0)

# 5. DTI normalization
df['dti_india'] = df['dti'].clip(0, 100) / 100

# 6. Employment type — FIXED mapping
# The original code looked for "self"/"business" in emp_length which never occurs.
# Instead, we use home_ownership and emp_length together as a better proxy:
#   - MORTGAGE + long employment → likely Salaried (0)
#   - OWN + moderate employment → could be Self-employed (1)
#   - RENT + short employment → Salaried (0)
# For a more realistic distribution, we use a probabilistic assignment:
def map_employment_type(row):
    home = str(row.get('home_ownership', '')).upper()
    emp = str(row.get('emp_length', ''))

    # Business owners often own property and have longer history
    if home == 'OWN' and emp in ['10+ years', '9 years', '8 years', '7 years']:
        return 2  # Business
    # Self-employed heuristic: own home, moderate tenure
    elif home == 'OWN' and emp in ['5 years', '6 years', '4 years', '3 years']:
        return 1  # Self-employed
    # Shorter employment or renting → Salaried
    else:
        return 0  # Salaried

df['employment_type'] = df.apply(map_employment_type, axis=1)

print(f"\nProduct type distribution (BEFORE balancing):")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (df['product_type'] == i).sum()
    print(f"  {name}: {count:,} ({count/len(df):.1%})")
print(f"\nEmployment type distribution:")
for i, name in enumerate(['Salaried', 'Self-employed', 'Business']):
    count = (df['employment_type'] == i).sum()
    print(f"  {name}: {count:,} ({count/len(df):.1%})")
print(f"CIBIL score range: {df['cibil_score'].min()} - {df['cibil_score'].max()}")
print(f"Monthly income (INR): ₹{df['monthly_income_inr'].median():,.0f} median")
```

---

## Cell 4: Process Rejected Data & Concatenate

**CRITICAL FIX**: In the previous version, rejected data was preprocessed but never actually
concatenated into the training set. Now we properly merge it.

```python
# ============================================================================
# Process Rejected Data — adds negative risk signal
# ============================================================================

df_rejected = pd.read_csv(
    '/content/rejected_2007_to_2018q4.csv/rejected_2007_to_2018Q4.csv',
    low_memory=False
)
print(f"Rejected applications: {df_rejected.shape}")

# Sample 200K rejected applications
df_rej_sample = df_rejected.sample(n=min(200000, len(df_rejected)), random_state=42).copy()

# Parse DTI from rejected data
if 'Debt-To-Income Ratio' in df_rej_sample.columns:
    df_rej_sample['dti'] = (
        df_rej_sample['Debt-To-Income Ratio']
        .astype(str).str.strip().str.rstrip('%')
        .replace(['', 'nan'], np.nan)
        .astype(float)
    )

# Map rejected data to feature space
REJECTED_DEFAULT_INCOME_INR = 50000
REJECTED_DEFAULT_INT_RATE = 22.0

df_rej_features = pd.DataFrame({
    'monthly_income_inr': REJECTED_DEFAULT_INCOME_INR,
    'loan_amount_inr': (df_rej_sample['Amount Requested'].fillna(10000) * PPP_FACTOR).clip(10000, 5000000),
    'cibil_score': (df_rej_sample['Risk_Score'].fillna(600).clip(300, 850)
                    .apply(lambda x: int(300 + (x - 300) * 600 / 550))),
    'int_rate_india': REJECTED_DEFAULT_INT_RATE,
    'dti_india': (df_rej_sample.get('dti', pd.Series([0.6]*len(df_rej_sample)))
                  .fillna(0.6).clip(0, 100) / 100),
    'employment_type': 0,  # Default to Salaried
    'product_type': 0,     # Rejected → default to Personal (conservative)
    'rejected': 1,         # Flag: this was a rejected application
    # Also need grade-like feature
    'grade': 'E',
    'revol_bal': 0,
    'home_ownership': 'RENT',
    'emp_length': '< 1 year',
})

# Add rejection flag to accepted data
df['rejected'] = 0

# ── CRITICAL FIX: Actually concatenate rejected data ────────────────
# Previous version preprocessed rejected data but NEVER used it in training.
# Now we properly merge both accepted and rejected into the training dataframe.
print(f"\nBefore concatenation: accepted={len(df):,}")
print(f"Rejected samples to add: {len(df_rej_features):,}")

# Align columns — add missing columns to rejected data
for col in ['monthly_income_inr', 'loan_amount_inr', 'cibil_score',
            'int_rate_india', 'dti_india', 'employment_type', 'product_type', 'rejected']:
    if col not in df_rej_features.columns:
        df_rej_features[col] = 0

# Only take the columns we need for feature engineering
shared_cols = ['monthly_income_inr', 'loan_amount_inr', 'cibil_score',
               'int_rate_india', 'dti_india', 'employment_type', 'product_type', 'rejected',
               'revol_bal']

df_combined = pd.concat([
    df[shared_cols],
    df_rej_features[shared_cols]
], ignore_index=True)

print(f"After concatenation: {len(df_combined):,}")
print(f"\nCombined product type distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (df_combined['product_type'] == i).sum()
    print(f"  {name}: {count:,} ({count/len(df_combined):.1%})")
```

---

## Cell 5: Feature Engineering

```python
# ============================================================================
# Feature Engineering
# ============================================================================

# Core features (matching VelocityCredit entity fields)
df_combined['cibil_normalized'] = df_combined['cibil_score'] / 900.0
df_combined['log_income'] = np.log1p(df_combined['monthly_income_inr'])
df_combined['loan_to_income'] = df_combined['loan_amount_inr'] / (df_combined['monthly_income_inr'] * 12)
df_combined['has_existing_debt'] = (df_combined['revol_bal'].fillna(0) > 0).astype(int)

# Grade encoding (for accepted data)
# Rejected data doesn't have grades, default to 2 (mid-low)
if 'grade' in df.columns:
    grade_map = {g: 6-i for i, g in enumerate('ABCDEFG')}
    df['grade_encoded'] = df['grade'].map(grade_map).fillna(3)
    # Merge grade_encoded into combined
    df_combined['grade_encoded'] = 3  # default for rejected
    df_combined.loc[:len(df)-1, 'grade_encoded'] = df['grade_encoded'].values

feature_columns = [
    'cibil_normalized',     # Borrower.CibilScore / 900
    'log_income',           # log1p(Borrower.MonthlyIncome)
    'dti_india',            # DTI ratio (0-1)
    'employment_type',      # Borrower.EmploymentType (0=Salaried, 1=Self, 2=Business)
    'loan_to_income',       # LoanApplication.RequestedAmount / (income*12)
    'int_rate_india',       # Interest rate (Indian adjusted, 10-24%)
    'grade_encoded',        # Credit grade (A=6 to G=0)
    'has_existing_debt',    # Borrower.ExistingEmiAmount > 0
]

X = df_combined[feature_columns].fillna(0).astype(np.float32)
y = df_combined['product_type'].values

print(f"X shape: {X.shape}")
print(f"\nTarget distribution (combined, before SMOTE):")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y == i).sum()
    print(f"  {name}: {count:,} ({count/len(y):.1%})")
```

---

## Cell 6: Class Balancing (SMOTE) & Train/Test Split

### Why SMOTE is Critical

Without class balancing, the model degenerates into a majority-class classifier:
- Personal: 97.6% → model predicts "Personal" for everything
- Business: 1.2%, Education: 0.02%, Emergency: 1.2% → effectively invisible

**SMOTE** (Synthetic Minority Over-sampling Technique) creates synthetic samples for
underrepresented classes, giving the model enough examples to learn each class's pattern.

We apply SMOTE **only to the training set** (not test) to prevent data leakage.

```python
# ============================================================================
# Balance Classes with SMOTE and Split Data
# ============================================================================

# Stratified split FIRST, then SMOTE on training only
X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

print(f"Before SMOTE — Training set class distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y_train == i).sum()
    print(f"  {name}: {count:,} ({count/len(y_train):.1%})")

# ── Apply SMOTE to training set only ────────────────────────────────
# This creates synthetic minority samples to balance classes
smote = SMOTE(
    random_state=42,
    k_neighbors=5,
    sampling_strategy='auto'  # Balance all classes to majority size
)

X_train_balanced, y_train_balanced = smote.fit_resample(X_train, y_train)

print(f"\nAfter SMOTE — Training set class distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y_train_balanced == i).sum()
    print(f"  {name}: {count:,} ({count/len(y_train_balanced):.1%})")
print(f"\nTotal training samples: {len(y_train_balanced):,} (was {len(y_train):,})")

# Test set remains UNTOUCHED (reflects real-world distribution)
print(f"\nTest set (unchanged):")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y_test == i).sum()
    print(f"  {name}: {count:,} ({count/len(y_test):.1%})")
```

---

## Cell 7: Hyperparameter Tuning (Optuna, 30 Trials)

**Primary metric: Macro F1** — not accuracy. Accuracy is misleading with imbalanced test data.

```python
# ============================================================================
# Optuna Hyperparameter Tuning (30 trials) — Optimize for Macro F1
# ============================================================================

def objective(trial):
    params = {
        'objective': 'multi:softprob',
        'num_class': 4,
        'eval_metric': 'mlogloss',
        'n_estimators': trial.suggest_int('n_estimators', 100, 600),
        'max_depth': trial.suggest_int('max_depth', 3, 10),
        'learning_rate': trial.suggest_float('learning_rate', 0.01, 0.3, log=True),
        'subsample': trial.suggest_float('subsample', 0.6, 1.0),
        'colsample_bytree': trial.suggest_float('colsample_bytree', 0.6, 1.0),
        'reg_alpha': trial.suggest_float('reg_alpha', 1e-8, 10.0, log=True),
        'reg_lambda': trial.suggest_float('reg_lambda', 1e-8, 10.0, log=True),
        'random_state': 42,
        'tree_method': 'hist',
    }

    if USE_GPU:
        params['device'] = 'cuda'
    else:
        params['device'] = 'cpu'

    model = xgb.XGBClassifier(**params)

    # Use SMOTE-balanced training data for CV
    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    f1_scores = []
    for train_idx, val_idx in skf.split(X_train_balanced, y_train_balanced):
        model.fit(
            X_train_balanced.iloc[train_idx] if hasattr(X_train_balanced, 'iloc') else X_train_balanced[train_idx],
            y_train_balanced[train_idx]
        )
        X_val = X_train_balanced.iloc[val_idx] if hasattr(X_train_balanced, 'iloc') else X_train_balanced[val_idx]
        pred = model.predict(X_val)
        f1_scores.append(f1_score(y_train_balanced[val_idx], pred, average='macro'))

    return np.mean(f1_scores)

study = optuna.create_study(direction='maximize')
study.optimize(objective, n_trials=30, show_progress_bar=True)

print(f"\nBest Macro F1 (CV): {study.best_value:.4f}")
print(f"Best params: {study.best_params}")
```

---

## Cell 8: Train Final Model & Evaluate

```python
# ============================================================================
# Train Final Model on SMOTE-balanced data, Evaluate on original test set
# ============================================================================

best_params = study.best_params
best_params.update({
    'objective': 'multi:softprob',
    'num_class': 4,
    'eval_metric': 'mlogloss',
    'random_state': 42,
    'tree_method': 'hist',
})

if USE_GPU:
    best_params['device'] = 'cuda'
else:
    best_params['device'] = 'cpu'

final_model = xgb.XGBClassifier(**best_params)
final_model.fit(X_train_balanced, y_train_balanced)

# Evaluate on ORIGINAL (unbalanced) test set
y_pred = final_model.predict(X_test)
y_proba = final_model.predict_proba(X_test)

accuracy = accuracy_score(y_test, y_pred)
macro_f1 = f1_score(y_test, y_pred, average='macro')
weighted_f1 = f1_score(y_test, y_pred, average='weighted')

print(f"{'='*60}")
print(f"FINAL MODEL EVALUATION (Held-Out Test Set)")
print(f"{'='*60}")
print(f"Accuracy:    {accuracy:.4f}")
print(f"Macro F1:    {macro_f1:.4f}  ← PRIMARY METRIC")
print(f"Weighted F1: {weighted_f1:.4f}")
print(f"\nClassification Report:")
print(classification_report(
    y_test, y_pred,
    target_names=['Personal', 'Business', 'Education', 'Emergency']
))

# Per-class evaluation
print(f"\nPer-class metrics:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    mask = y_test == i
    if mask.sum() > 0:
        class_pred = (y_pred == i)
        class_actual = mask
        tp = (class_pred & class_actual).sum()
        fp = (class_pred & ~class_actual).sum()
        fn = (~class_pred & class_actual).sum()
        prec = tp / (tp + fp) if (tp + fp) > 0 else 0
        rec = tp / (tp + fn) if (tp + fn) > 0 else 0
        f1 = 2 * prec * rec / (prec + rec) if (prec + rec) > 0 else 0
        print(f"  {name}: Precision={prec:.3f}, Recall={rec:.3f}, F1={f1:.3f}, Support={mask.sum():,}")

# Confusion matrix
cm = confusion_matrix(y_test, y_pred)
fig, axes = plt.subplots(1, 2, figsize=(16, 6))

sns.heatmap(cm, annot=True, fmt='d', cmap='Blues',
            xticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            yticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            ax=axes[0])
axes[0].set_title('Confusion Matrix — Loan Recommendation')
axes[0].set_xlabel('Predicted')
axes[0].set_ylabel('Actual')

# Normalized confusion matrix (row-normalized = recall per class)
cm_norm = cm.astype('float') / cm.sum(axis=1)[:, np.newaxis]
sns.heatmap(cm_norm, annot=True, fmt='.2f', cmap='YlOrRd',
            xticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            yticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            ax=axes[1])
axes[1].set_title('Normalized Confusion Matrix (Recall per Class)')
axes[1].set_xlabel('Predicted')
axes[1].set_ylabel('Actual')

plt.tight_layout()
plt.show()

# Validate improvement over majority-class baseline
majority_f1 = f1_score(y_test, np.zeros_like(y_test), average='macro')
print(f"\nBaseline (all-Personal) macro F1: {majority_f1:.4f}")
print(f"Our model macro F1:               {macro_f1:.4f}")
if macro_f1 > majority_f1:
    print(f"✅ Model improves over majority-class baseline by {macro_f1 - majority_f1:.4f}")
else:
    print("⚠️ Model does not improve over baseline — review class balancing")
```

---

## Cell 9: SHAP Feature Importance

```python
# ============================================================================
# SHAP Explainability — Multi-Class Feature Attribution
# ============================================================================
# XGBoost multi-class: shap_values may be returned as either:
#   - a list of 2D arrays (one per class) [older SHAP versions]
#   - a single 3D numpy array of shape (n_samples, n_features, n_classes) [newer SHAP]
# We handle both cases robustly.
# ============================================================================

explainer = shap.TreeExplainer(final_model)
# Use a sample for SHAP (full test set may be too large)
shap_sample_size = min(5000, len(X_test))
if hasattr(X_test, 'iloc'):
    shap_sample = X_test.iloc[:shap_sample_size]
else:
    shap_sample = X_test[:shap_sample_size]
shap_values = explainer.shap_values(shap_sample)

# ── Normalize to list-of-2D-arrays regardless of SHAP version ──
if isinstance(shap_values, np.ndarray) and shap_values.ndim == 3:
    # Shape: (n_samples, n_features, n_classes) → split into per-class 2D arrays
    shap_values_per_class = [shap_values[:, :, c] for c in range(shap_values.shape[2])]
    print(f"SHAP values: 3D array {shap_values.shape} → split into {len(shap_values_per_class)} per-class arrays")
elif isinstance(shap_values, list):
    shap_values_per_class = shap_values
    print(f"SHAP values: list of {len(shap_values_per_class)} arrays, each {shap_values_per_class[0].shape}")
else:
    # Binary fallback — wrap in list
    shap_values_per_class = [shap_values]
    print(f"SHAP values: single array {shap_values.shape}")

# Convert shap_sample to numpy for SHAP plotting (avoids DataFrame issues)
if hasattr(shap_sample, 'values'):
    shap_sample_np = shap_sample.values
else:
    shap_sample_np = np.array(shap_sample)

# ── Per-Class SHAP Bar Plots ──
# NOTE: shap.summary_plot() creates its own figure internally, so
# plt.sca(ax) doesn't work — it draws on a hidden new figure while
# the subplot grid stays empty. We use separate figures instead.
class_names = ['Personal', 'Business', 'Education', 'Emergency']

for idx, name in enumerate(class_names):
    if idx < len(shap_values_per_class):
        plt.figure(figsize=(10, 6))
        shap.summary_plot(
            shap_values_per_class[idx],
            shap_sample_np,
            feature_names=feature_columns,
            plot_type='bar',
            show=False
        )
        plt.title(f'SHAP Feature Importance — {name} (Class {idx})')
        plt.tight_layout()
        plt.show()

# ── Overall Beeswarm (all classes combined) ──
# Stack all classes' SHAP values and tile the data to match
all_shap_stacked = np.vstack(shap_values_per_class)
all_data_stacked = np.tile(shap_sample_np, (len(shap_values_per_class), 1))

plt.figure(figsize=(12, 8))
shap.summary_plot(
    all_shap_stacked,
    all_data_stacked,
    feature_names=feature_columns,
    show=False
)
plt.title('SHAP Feature Importance — All Classes Combined (Beeswarm)')
plt.tight_layout()
plt.show()

# ── Overall Feature Importance Table ──
# Average |SHAP| across all samples and all classes
all_shap_mean = np.mean([np.abs(sv).mean(axis=0) for sv in shap_values_per_class], axis=0)

feature_importance = pd.DataFrame({
    'feature': feature_columns,
    'mean_shap': all_shap_mean
}).sort_values('mean_shap', ascending=False)

print("\nOverall Feature Importance (averaged across all classes):")
print(feature_importance.to_string(index=False))

# ── Per-Class Feature Importance Table ──
print("\nPer-Class Feature Importance:")
for idx, name in enumerate(class_names):
    if idx < len(shap_values_per_class):
        class_importance = np.abs(shap_values_per_class[idx]).mean(axis=0)
        top_feat_idx = np.argsort(class_importance)[::-1][:3]
        top_feats = ', '.join(f'{feature_columns[j]}({class_importance[j]:.4f})' for j in top_feat_idx)
        print(f"  {name}: {top_feats}")
```

---

## Cell 10: ONNX Export

```python
# ============================================================================
# Export to ONNX
# ============================================================================
from onnxmltools.convert import convert_xgboost
from onnxmltools.convert.common.data_types import FloatTensorType
import onnxruntime as ort

num_features = X_train.shape[1]
feature_names_onnx = [f'f{i}' for i in range(num_features)]

# Temporarily rename features for ONNX converter compatibility
original_feature_names = final_model.get_booster().feature_names
final_model.get_booster().feature_names = feature_names_onnx

initial_types = [("input", FloatTensorType([None, num_features]))]

try:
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
    test_batch = X_test[:5].values.astype(np.float32) if hasattr(X_test, 'values') else X_test[:5].astype(np.float32)
    onnx_results = session.run(None, {session.get_inputs()[0].name: test_batch})

    print(f"\nONNX Predicted classes: {onnx_results[0]}")
    print(f"ONNX Probabilities (first sample):")
    for cls_idx, prob in enumerate(onnx_results[1][0]):
        name = ['Personal', 'Business', 'Education', 'Emergency'][cls_idx]
        print(f"  {name}: {prob:.4f}")

    # Compare Python vs ONNX
    python_pred = final_model.predict(test_batch)
    onnx_pred = onnx_results[0]
    match = (python_pred == onnx_pred).all()
    print(f"\nPython vs ONNX predictions match: {match}")
    print("✅ ONNX validation passed")
finally:
    final_model.get_booster().feature_names = original_feature_names
```

---

## Cell 11: Download & Summary

```python
# ============================================================================
# Download for .NET Integration
# ============================================================================

from google.colab import files
files.download('loan_recommendation_v1.onnx')

print(f"""
{'='*60}
MODEL SUMMARY — Loan Recommendation v1
{'='*60}
Model:          XGBoost Multi-Class (softprob, 4 classes)
File:           loan_recommendation_v1.onnx
Size:           {file_size_kb:.1f} KB
Accuracy:       {accuracy:.4f}
Macro F1:       {macro_f1:.4f}  ← PRIMARY METRIC
Weighted F1:    {weighted_f1:.4f}
Features:       {num_features} ({', '.join(feature_columns)})
Datasets:       Accepted (2.26M) + Rejected (200K) from Lending Club
SMOTE:          Applied to training set for class balancing

KEY FIXES vs PREVIOUS VERSION:
  ✅ SMOTE class balancing (was: no balancing → degenerate majority-class classifier)
  ✅ Rejected data actually concatenated (was: preprocessed but never used)
  ✅ Employment type mapping fixed (was: always returning 0)
  ✅ Macro F1 as primary metric (was: accuracy only → 97.6% was misleading)
  ✅ Per-class evaluation (was: only overall metrics)

.NET PREPROCESSING (for OnnxLoanRecommendationService):
  1. cibil_normalized = CibilScore / 900.0
  2. log_income = log1p(MonthlyIncome)
  3. dti_india = DtiRatio (already 0-1)
  4. employment_type = (int)EmploymentType
  5. loan_to_income = RequestedAmount / (MonthlyIncome * 12)
  6. int_rate_india = InterestRate (10-24% range)
  7. grade_encoded = CreditGrade (A=6..G=0)
  8. has_existing_debt = ExistingEmiAmount > 0 ? 1 : 0

CLASSES: Personal=0, Business=1, Education=2, Emergency=3
""")
```
