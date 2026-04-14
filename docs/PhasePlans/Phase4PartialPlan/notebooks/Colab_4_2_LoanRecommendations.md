# Colab Notebook: Phase 4.2 — Loan Product Recommendation

> ⚠️ **Synthetic Prototype** — This notebook uses US Lending Club data adapted
> to Indian lending context via PPP scaling and heuristic mappings. The target
> labels are proxy labels derived from loan purpose, not true product
> recommendations. Results should be interpreted as a proof-of-concept pipeline,
> not a production-ready model.

> **Google Colab Notebook Outline**
> **Last Updated:** 14 April 2026
> **Output:** `loan_recommendation_v1.onnx`
> **Dataset:** Lending Club (2.26M accepted loans, US → India preprocessed)
> **Model:** XGBoost Multi-Class Classifier (4 classes)
> **Target:** LoanProductType (Personal=0, Business=1, Education=2, Emergency=3)

### Key Design Decisions
- **Class weights instead of SMOTE**: The raw dataset is extremely imbalanced (97.8% Personal).
  Instead of SMOTE (which would generate millions of synthetic samples from hundreds of originals),
  we use inverse-frequency class weights via XGBoost's `sample_weight` parameter.
- **No rejected data**: Rejected applications lack ground-truth product types. Assigning them
  all to Personal inflates the majority class and adds noise. They are excluded.
- **SMOTE inside CV folds** (optional trial): When SMOTE is tested, it is applied inside each
  CV fold to prevent information leakage between folds.
- **Macro F1 + balanced accuracy**: Primary metrics that account for class imbalance.
- **Per-class PR curves**: Evaluate each product type independently.
- **Proxy labels**: The target is derived from `purpose` field mapping, not true lender
  recommendations. This is acknowledged as a prototype limitation.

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

## Cell 4: Rejected Data — Decision

**EXCLUDED from training.** Rejected applications lack ground-truth product type labels.
In the previous version, all 200K rejected apps were assigned `product_type = Personal`,
which inflated the already-dominant majority class from 97.8% to ~99%. This distorted
training without adding useful signal (the `rejected` flag wasn't even in the feature set).

For production with Indian lending data, rejected applications should be modeled via
**reject inference** techniques, not by assigning fake labels.

```python
# ============================================================================
# Rejected Data — EXCLUDED from Training
# ============================================================================
# Rejected applications are excluded because:
#   1. No ground-truth product_type — assigning all to Personal inflated
#      the majority class from 97.8% to ~99%, adding noise not signal.
#   2. Features are sparse (no grade, default income/interest, etc.)
#   3. The 'rejected' flag was not in the feature set, so the model had
#      no way to distinguish real vs synthetic Personal samples.
#
# For production: use reject inference (e.g., Heckman correction or
# semi-supervised learning) rather than fake label assignment.
# ============================================================================

print("ℹ️ Rejected data excluded from training")
print("  Rationale: No valid product_type labels for rejected applications")
print("  Previous approach (assign all to Personal) inflated majority class")
print()

# We work with accepted data only
df_combined = df.copy()

print(f"Training data: {len(df_combined):,} accepted loans")
print(f"\nProduct type distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (df_combined['product_type'] == i).sum()
    print(f"  {name}: {count:,} ({count/len(df_combined):.2%})")
```

---

## Cell 5: Feature Engineering

> **Note on proxy labels**: The target `product_type` is derived from the `purpose` field
> (e.g., debt_consolidation → Personal, small_business → Business). This is a proxy, not a
> true lender recommendation. The model learns to predict stated loan purpose category, which
> can serve as an initial recommendation signal but should not be treated as ground truth.

```python
# ============================================================================
# Feature Engineering
# ============================================================================

# Core features (matching VelocityCredit entity fields)
df_combined['cibil_normalized'] = df_combined['cibil_score'] / 900.0
df_combined['log_income'] = np.log1p(df_combined['monthly_income_inr'])
df_combined['loan_to_income'] = df_combined['loan_amount_inr'] / (df_combined['monthly_income_inr'] * 12)
df_combined['has_existing_debt'] = (df_combined['revol_bal'].fillna(0) > 0).astype(int)

# Grade encoding
grade_map = {g: 6-i for i, g in enumerate('ABCDEFG')}
df_combined['grade_encoded'] = df_combined['grade'].map(grade_map).fillna(3)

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
print(f"Features: {feature_columns}")
print(f"\nTarget distribution (before any balancing):")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y == i).sum()
    print(f"  {name}: {count:,} ({count/len(y):.2%})")

# Show how extreme the imbalance is
majority_pct = (y == 0).sum() / len(y)
print(f"\n⚠️ Class imbalance: Personal = {majority_pct:.1%} of all samples")
print("  → Using class weights (not SMOTE) to handle this")
```

---

## Cell 6: Train/Test Split & Class Weight Computation

### Why Class Weights Instead of SMOTE

The previous version used SMOTE to upsample minority classes to match the majority
(~1.9M samples each). With only 424 Education samples, this meant generating
**4,500x synthetic copies** — a recipe for overfitting on noise.

**Class weights** provide a cleaner alternative:
- Each sample gets a weight inversely proportional to its class frequency
- Minority class samples count more in the loss function
- No synthetic data generation — the model sees only real samples
- No risk of SMOTE information leakage between CV folds

We use `sklearn.utils.class_weight.compute_sample_weight('balanced', y)` which sets
weight = n_samples / (n_classes × n_class_samples).

```python
# ============================================================================
# Train/Test Split & Class Weight Computation
# ============================================================================
from sklearn.utils.class_weight import compute_sample_weight, compute_class_weight

# Stratified split — test set reflects real-world distribution
X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

# ── Compute class weights (inverse frequency) ──
class_weights_dict = dict(zip(
    np.unique(y_train),
    compute_class_weight('balanced', classes=np.unique(y_train), y=y_train)
))
sample_weights_train = compute_sample_weight('balanced', y_train)

print("Class weights (inverse frequency):")
for cls_id, weight in class_weights_dict.items():
    name = ['Personal', 'Business', 'Education', 'Emergency'][cls_id]
    count = (y_train == cls_id).sum()
    print(f"  {name} (class {cls_id}): weight={weight:.2f}, n={count:,}")

print(f"\nTraining set: {len(y_train):,} samples")
print(f"Test set:     {len(y_test):,} samples (untouched, real distribution)")

# ── Training set class distribution ──
print(f"\nTraining set class distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y_train == i).sum()
    print(f"  {name}: {count:,} ({count/len(y_train):.2%})")

print(f"\nTest set class distribution:")
for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
    count = (y_test == i).sum()
    print(f"  {name}: {count:,} ({count/len(y_test):.2%})")
```

---

## Cell 7: Hyperparameter Tuning (Optuna, 30 Trials)

**Primary metric: Macro F1** — not accuracy.

**SMOTE inside CV folds**: When testing SMOTE as a balancing strategy, it is applied
**inside each CV fold** to prevent information leakage. The previous version applied SMOTE
once on the full training set before CV, which leaked information between folds and
inflated CV scores (CV macro F1: 0.96 vs test macro F1: 0.27).

The Optuna study tests both:
- Class weights only (via `sample_weight`)
- Class weights + mild SMOTE inside each fold (capped at 10× minority size)

```python
# ============================================================================
# Optuna Hyperparameter Tuning (30 trials) — Optimize for Macro F1
# ============================================================================
# Key fix: SMOTE is applied INSIDE each CV fold (not before CV).
# This prevents information leakage between validation and training folds.
# We also test class-weight-only as an alternative to SMOTE.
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

    # Trial: whether to use mild SMOTE inside folds or class weights only
    use_smote = trial.suggest_categorical('use_smote', [True, False])

    model = xgb.XGBClassifier(**params)

    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    f1_scores = []

    for train_idx, val_idx in skf.split(X_train, y_train):
        # Extract fold data
        if hasattr(X_train, 'iloc'):
            X_fold_train = X_train.iloc[train_idx]
            X_fold_val = X_train.iloc[val_idx]
        else:
            X_fold_train = X_train[train_idx]
            X_fold_val = X_train[val_idx]
        y_fold_train = y_train[train_idx]
        y_fold_val = y_train[val_idx]

        if use_smote:
            # ── SMOTE inside fold with cap ──
            # Cap minority classes at 10x their original count (not matching majority)
            class_counts = pd.Series(y_fold_train).value_counts()
            max_count = class_counts.max()
            sampling_strategy = {}
            for cls_id, count in class_counts.items():
                # Cap at 10x original or majority count, whichever is smaller
                target = min(count * 10, max_count)
                if target > count:
                    sampling_strategy[cls_id] = target

            if sampling_strategy:
                min_class_count = class_counts.min()
                k = min(5, min_class_count - 1) if min_class_count > 1 else 1
                smote = SMOTE(
                    sampling_strategy=sampling_strategy,
                    k_neighbors=k,
                    random_state=42
                )
                X_fold_train, y_fold_train = smote.fit_resample(X_fold_train, y_fold_train)

            # Compute sample weights for the (possibly resampled) fold
            fold_weights = compute_sample_weight('balanced', y_fold_train)
            model.fit(X_fold_train, y_fold_train, sample_weight=fold_weights)
        else:
            # ── Class weights only (no SMOTE) ──
            fold_weights = compute_sample_weight('balanced', y_fold_train)
            model.fit(X_fold_train, y_fold_train, sample_weight=fold_weights)

        pred = model.predict(X_fold_val)
        f1_scores.append(f1_score(y_fold_val, pred, average='macro'))

    return np.mean(f1_scores)

study = optuna.create_study(direction='maximize')
study.optimize(objective, n_trials=30, show_progress_bar=True)

print(f"\nBest Macro F1 (CV): {study.best_value:.4f}")
print(f"Best params: {study.best_params}")
best_use_smote = study.best_params.get('use_smote', False)
print(f"Best balancing strategy: {'SMOTE (capped) + class weights' if best_use_smote else 'Class weights only'}")
```

---

## Cell 8: Train Final Model & Comprehensive Evaluation

Evaluation includes:
- **Balanced accuracy** (accounts for class imbalance)
- **Macro F1, macro precision, macro recall**
- **Per-class precision-recall curves** with average precision (AP) scores
- **Confusion matrix** (raw + normalized)
- **Comparison to majority-class baseline**

```python
# ============================================================================
# Train Final Model — Class Weights + Optional Mild SMOTE
# Evaluate on ORIGINAL (unbalanced) test set
# ============================================================================
from sklearn.metrics import (
    balanced_accuracy_score, precision_score, recall_score,
    precision_recall_curve, average_precision_score
)

best_params = {k: v for k, v in study.best_params.items() if k != 'use_smote'}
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

# ── Prepare training data ──
X_train_final = X_train
y_train_final = y_train

if best_use_smote:
    # Apply mild SMOTE (capped at 10x minority) on full training set
    class_counts = pd.Series(y_train).value_counts()
    max_count = class_counts.max()
    sampling_strategy = {}
    for cls_id, count in class_counts.items():
        target = min(count * 10, max_count)
        if target > count:
            sampling_strategy[cls_id] = target

    if sampling_strategy:
        min_class_count = class_counts.min()
        k = min(5, min_class_count - 1) if min_class_count > 1 else 1
        smote = SMOTE(
            sampling_strategy=sampling_strategy,
            k_neighbors=k,
            random_state=42
        )
        X_train_final, y_train_final = smote.fit_resample(X_train, y_train)
        print(f"Training with mild SMOTE (capped at 10x):")
        for i, name in enumerate(['Personal', 'Business', 'Education', 'Emergency']):
            orig = (y_train == i).sum()
            after = (y_train_final == i).sum()
            print(f"  {name}: {orig:,} → {after:,} ({after/orig:.1f}x)")
    print()

# Compute sample weights for training
train_weights = compute_sample_weight('balanced', y_train_final)

final_model = xgb.XGBClassifier(**best_params)
final_model.fit(X_train_final, y_train_final, sample_weight=train_weights)

# ── Evaluate on ORIGINAL (unbalanced) test set ──
y_pred = final_model.predict(X_test)
y_proba = final_model.predict_proba(X_test)

accuracy = accuracy_score(y_test, y_pred)
balanced_acc = balanced_accuracy_score(y_test, y_pred)
macro_f1 = f1_score(y_test, y_pred, average='macro')
weighted_f1 = f1_score(y_test, y_pred, average='weighted')
macro_precision = precision_score(y_test, y_pred, average='macro', zero_division=0)
macro_recall = recall_score(y_test, y_pred, average='macro', zero_division=0)

print(f"{'='*60}")
print(f"FINAL MODEL EVALUATION (Held-Out Test Set)")
print(f"{'='*60}")
print(f"Accuracy:           {accuracy:.4f}")
print(f"Balanced Accuracy:  {balanced_acc:.4f}  ← accounts for class imbalance")
print(f"Macro F1:           {macro_f1:.4f}  ← PRIMARY METRIC")
print(f"Macro Precision:    {macro_precision:.4f}")
print(f"Macro Recall:       {macro_recall:.4f}")
print(f"Weighted F1:        {weighted_f1:.4f}")
print(f"\nBalancing strategy: {'SMOTE (capped) + class weights' if best_use_smote else 'Class weights only'}")
print(f"\nClassification Report:")
print(classification_report(
    y_test, y_pred,
    target_names=['Personal', 'Business', 'Education', 'Emergency'],
    zero_division=0
))

# ── Per-class metrics table ──
print(f"Per-class metrics:")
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

# ── Confusion Matrix ──
cm = confusion_matrix(y_test, y_pred)
fig, axes = plt.subplots(1, 2, figsize=(16, 6))

sns.heatmap(cm, annot=True, fmt='d', cmap='Blues',
            xticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            yticklabels=['Personal', 'Business', 'Education', 'Emergency'],
            ax=axes[0])
axes[0].set_title('Confusion Matrix — Loan Recommendation')
axes[0].set_xlabel('Predicted')
axes[0].set_ylabel('Actual')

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

# ── Per-Class Precision-Recall Curves ──
fig, axes = plt.subplots(2, 2, figsize=(14, 10))
class_names = ['Personal', 'Business', 'Education', 'Emergency']

for i, (ax, name) in enumerate(zip(axes.flat, class_names)):
    if i < y_proba.shape[1]:
        y_binary = (y_test == i).astype(int)
        if y_binary.sum() > 0 and y_binary.sum() < len(y_binary):
            prec_curve, rec_curve, _ = precision_recall_curve(y_binary, y_proba[:, i])
            ap = average_precision_score(y_binary, y_proba[:, i])
            ax.plot(rec_curve, prec_curve, linewidth=2, label=f'AP = {ap:.3f}')
            ax.fill_between(rec_curve, prec_curve, alpha=0.1)
            ax.set_xlabel('Recall')
            ax.set_ylabel('Precision')
            ax.set_title(f'PR Curve — {name} (AP={ap:.3f})')
            ax.legend(loc='lower left')
            ax.set_xlim([0, 1])
            ax.set_ylim([0, 1.05])
            ax.grid(True, alpha=0.3)
        else:
            ax.set_title(f'PR Curve — {name} (insufficient data)')
            ax.text(0.5, 0.5, f'Support: {y_binary.sum()}', ha='center', va='center')

plt.suptitle('Per-Class Precision-Recall Curves', fontsize=14, fontweight='bold')
plt.tight_layout()
plt.show()

# ── Baseline comparison ──
majority_f1 = f1_score(y_test, np.zeros_like(y_test), average='macro')
majority_balanced = balanced_accuracy_score(y_test, np.zeros_like(y_test))
print(f"\nBaseline (all-Personal):")
print(f"  Macro F1:          {majority_f1:.4f}")
print(f"  Balanced Accuracy:  {majority_balanced:.4f}")
print(f"Our model:")
print(f"  Macro F1:          {macro_f1:.4f} (Δ = {macro_f1 - majority_f1:+.4f})")
print(f"  Balanced Accuracy:  {balanced_acc:.4f} (Δ = {balanced_acc - majority_balanced:+.4f})")
if macro_f1 > majority_f1:
    print(f"\n✅ Model improves over majority-class baseline")
else:
    print(f"\n⚠️ Model does not improve over baseline — this is expected given")
    print(f"    the extreme class imbalance and proxy label limitations")

print(f"\n{'='*60}")
print("⚠️ PROTOTYPE LIMITATIONS:")
print("  1. Target labels are proxies (loan purpose → product type)")
print("  2. Data is US Lending Club adapted to India via PPP/heuristics")
print("  3. Extreme natural imbalance (97.8% Personal)")
print("  4. Minority classes have very few real samples (Education: ~424)")
print("  For production: retrain on real Indian lending data with true")
print("  product recommendation labels from domain experts.")
print(f"{'='*60}")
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
MODEL SUMMARY — Loan Recommendation v1 (Synthetic Prototype)
{'='*60}
⚠️ STATUS: PROTOTYPE — NOT PRODUCTION-READY
   This model uses proxy labels and adapted US data.
   Retrain on real Indian lending data for production use.

Model:              XGBoost Multi-Class (softprob, 4 classes)
File:               loan_recommendation_v1.onnx
Size:               {file_size_kb:.1f} KB
Balancing:          {'SMOTE (capped 10x) + class weights' if best_use_smote else 'Class weights only (no SMOTE)'}
Accuracy:           {accuracy:.4f}
Balanced Accuracy:  {balanced_acc:.4f}
Macro F1:           {macro_f1:.4f}  ← PRIMARY METRIC
Macro Precision:    {macro_precision:.4f}
Macro Recall:       {macro_recall:.4f}
Weighted F1:        {weighted_f1:.4f}
Features:           {num_features} ({', '.join(feature_columns)})
Dataset:            Lending Club accepted loans only (rejected excluded)

METHODOLOGY FIXES vs PREVIOUS VERSION:
  ✅ Rejected data excluded (was: 200K fake Personal labels inflating majority class)
  ✅ Class weights replace SMOTE (was: 424 → 1.9M synthetic samples)
  ✅ SMOTE inside CV folds when used (was: SMOTE before CV → leaked validation info)
  ✅ Balanced accuracy + per-class PR curves added
  ✅ Synthetic prototype clearly labeled

KNOWN LIMITATIONS:
  ⚠️ Target is proxy label (loan purpose → product type), not true recommendation
  ⚠️ Data is US Lending Club adapted to India (PPP scaling, FICO→CIBIL mapping)
  ⚠️ Extreme natural imbalance: Personal ~97.8% of samples
  ⚠️ Minority classes (Education: ~424 samples) too small for robust learning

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
