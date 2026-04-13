# Colab Notebook: Phase 4.4a — Spending Anomaly Detection

> **Google Colab Notebook Outline**  
> **Last Updated:** 13 April 2026  
> **Output:** `anomaly_detection_v1.onnx`  
> **Dataset:** [IEEE-CIS Fraud Detection](https://www.kaggle.com/competitions/ieee-fraud-detection/data) (Kaggle competition by IEEE & Vesta)  
> **Benchmark:** [Fraud Dataset Benchmark (FDB)](https://arxiv.org/abs/2208.14417) — raw-feature AUC-ROC: 0.921–0.923 (RF/CatBoost/LightGBM)

---

## Cell 0: GPU Setup (Optional)

```python
# ============================================================================
# GPU Configuration (Optional)
# ============================================================================
# Isolation Forest and XGBoost are CPU-based, but GPU can accelerate XGBoost
# if the dataset is very large or if you later add a PyTorch autoencoder.
# Go to Runtime → Change runtime type → select GPU if desired.

import subprocess
try:
    gpu_info = subprocess.check_output(['nvidia-smi'], text=True)
    print(gpu_info)
    USE_GPU = True
    print("✅ GPU detected — available for XGBoost GPU mode or future autoencoder")
except Exception:
    USE_GPU = False
    print("ℹ️ No GPU detected — CPU is fine for Isolation Forest + XGBoost")
```

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.4a — Spending Anomaly Detection (IEEE-CIS Fraud Detection)
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: anomaly_detection_v1.onnx
# Models: Isolation Forest (unsupervised) + XGBoost (supervised) ensemble
# Explainability: SHAP (TreeExplainer)
# Dataset: IEEE-CIS Fraud Detection (Kaggle competition by IEEE & Vesta)
#          — ~590K real transactions, ~3.5% fraud rate, rich features
#          — Benchmark: 0.92+ AUC-ROC (Fraud Dataset Benchmark, arXiv 2208.14417)
# ============================================================================

!pip install -q scikit-learn xgboost
!pip install -q skl2onnx onnxmltools onnxruntime
!pip install -q shap
!pip install -q matplotlib seaborn

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.ensemble import IsolationForest
from sklearn.model_selection import train_test_split, StratifiedKFold
from sklearn.metrics import (
    precision_score, recall_score, f1_score, roc_auc_score,
    classification_report, confusion_matrix, precision_recall_curve,
    average_precision_score
)
from sklearn.preprocessing import LabelEncoder
import xgboost as xgb
import shap
from skl2onnx import to_onnx
import onnxruntime as ort
import warnings
warnings.filterwarnings('ignore')

print("Environment ready ✅")
```

---

## Cell 2: Dataset Download & Load

```python
# ============================================================================
# Download IEEE-CIS Fraud Detection Dataset from Kaggle
# ============================================================================
# Competition: ieee-fraud-detection (by IEEE Computational Intelligence Society & Vesta)
# Records: ~590,540 transactions in training set (~3.5% fraud rate)
# Tables: train_transaction.csv (394 cols) + train_identity.csv (41 cols)
# Benchmark: FDB paper (arXiv 2208.14417) reports 0.921–0.923 AUC-ROC with
#            tree-based models on raw features
# ============================================================================

# ── Option A: Kaggle CLI (requires kaggle.json) ──
from google.colab import files
print("Upload your kaggle.json (Kaggle API token):")
files.upload()
!mkdir -p ~/.kaggle && mv kaggle.json ~/.kaggle/ && chmod 600 ~/.kaggle/kaggle.json

!kaggle competitions download -c ieee-fraud-detection -q
!unzip -q ieee-fraud-detection.zip -d ieee_cis_data

# ── Option B: Manual upload (alternative) ──
# If you already have the CSV files, upload them:
# from google.colab import files
# files.upload()  # Upload train_transaction.csv and train_identity.csv

# ── Load transaction + identity tables ──
data_dir = 'ieee_cis_data'
txn_file = os.path.join(data_dir, 'train_transaction.csv')
id_file = os.path.join(data_dir, 'train_identity.csv')

# Load only needed columns to save memory (~590K rows)
txn_cols = [
    'TransactionID', 'isFraud', 'TransactionDT', 'TransactionAmt',
    'ProductCD', 'card4', 'card6', 'P_emaildomain',
    'C1', 'C13', 'D1', 'D15', 'M4'
]
id_cols = ['TransactionID', 'DeviceType', 'DeviceInfo']

df_txn = pd.read_csv(txn_file, usecols=txn_cols, low_memory=False)
print(f"Transactions loaded: {df_txn.shape}")

df_id = pd.read_csv(id_file, usecols=id_cols, low_memory=False)
print(f"Identity records loaded: {df_id.shape}")

# Merge on TransactionID (left join — not all transactions have identity data)
df = df_txn.merge(df_id, on='TransactionID', how='left')
print(f"Merged dataset: {df.shape}")
print(f"Fraud rate: {df['isFraud'].mean():.2%} ({df['isFraud'].sum():,} / {len(df):,})")
print(f"\nFirst 3 rows:")
df.head(3)
```

---

## Cell 3: Dataset Exploration

```python
# ============================================================================
# Explore the IEEE-CIS Fraud Detection Dataset
# ============================================================================

print("=" * 60)
print("DATASET OVERVIEW")
print("=" * 60)
print(f"Records: {len(df):,}")
print(f"Fraud rate: {df['isFraud'].mean():.2%} ({df['isFraud'].sum():,} fraudulent)")

print(f"\n── Column Types ──")
print(df.dtypes)

print(f"\n── Missing Values ──")
missing = df.isnull().sum()
missing_pct = (missing / len(df) * 100).round(1)
missing_df = pd.DataFrame({'count': missing, 'pct': missing_pct})
print(missing_df[missing_df['count'] > 0].sort_values('pct', ascending=False))

print(f"\n── Transaction Amount Stats ($) ──")
print(df['TransactionAmt'].describe())

print(f"\n── Product Code Distribution ──")
print(df['ProductCD'].value_counts())

print(f"\n── Card Brand (card4) ──")
print(df['card4'].value_counts())

print(f"\n── Card Type (card6) ──")
print(df['card6'].value_counts())

print(f"\n── Device Type ──")
print(df['DeviceType'].value_counts(dropna=False))

# ── Visualizations ──
fig, axes = plt.subplots(2, 2, figsize=(16, 10))

# 1. Log amount distribution
axes[0,0].hist(np.log1p(df['TransactionAmt'].dropna()), bins=50,
               edgecolor='black', color='steelblue')
axes[0,0].set_title('Log Transaction Amount Distribution')
axes[0,0].set_xlabel('log($Amount)')

# 2. Product code distribution
df['ProductCD'].value_counts().plot(kind='bar', ax=axes[0,1], color='teal')
axes[0,1].set_title('Product Code Distribution')
axes[0,1].tick_params(axis='x', rotation=0)

# 3. Hour of day distribution
hour = (df['TransactionDT'] % 86400) // 3600
hour.hist(bins=24, ax=axes[1,0], edgecolor='black', color='coral')
axes[1,0].set_title('Transaction Hour Distribution')
axes[1,0].set_xlabel('Hour of Day')

# 4. Card brand distribution
df['card4'].value_counts().plot(kind='barh', ax=axes[1,1], color='mediumpurple')
axes[1,1].set_title('Card Brand Distribution')

plt.tight_layout()
plt.show()

# ── Fraud Analysis ──
fig, axes = plt.subplots(1, 3, figsize=(18, 5))

# Fraud by hour
hour_col = (df['TransactionDT'] % 86400) // 3600
df['_hour'] = hour_col
fraud_by_hour = df.groupby('_hour')['isFraud'].mean()
axes[0].bar(fraud_by_hour.index, fraud_by_hour.values, color='crimson', alpha=0.8)
axes[0].set_title('Fraud Rate by Hour of Day')
axes[0].set_xlabel('Hour')
axes[0].set_ylabel('Fraud Rate')

# Fraud by amount bucket
df['_amount_bucket'] = pd.cut(df['TransactionAmt'],
    bins=[0, 50, 100, 200, 500, 1000, 5000, float('inf')],
    labels=['<50', '50-100', '100-200', '200-500', '500-1K', '1K-5K', '5K+'])
fraud_by_amount = df.groupby('_amount_bucket', observed=True)['isFraud'].mean()
fraud_by_amount.plot(kind='bar', ax=axes[1], color='darkorange')
axes[1].set_title('Fraud Rate by Amount Bucket')
axes[1].tick_params(axis='x', rotation=45)

# Fraud by product code
fraud_by_product = df.groupby('ProductCD')['isFraud'].mean().sort_values(ascending=False)
fraud_by_product.plot(kind='barh', ax=axes[2], color='darkred')
axes[2].set_title('Fraud Rate by Product Code')

plt.tight_layout()
plt.show()

# Clean up temporary columns
df.drop(columns=['_hour', '_amount_bucket'], inplace=True, errors='ignore')
```

---

## Cell 4: Feature Engineering

```python
# ============================================================================
# Feature Engineering — 15 Interpretable Anomaly Features
# ============================================================================
# IEEE-CIS has 400+ columns, but many are anonymous (V1-V339). We curate
# a set of ~15 interpretable features with meaningful names for SHAP
# explainability and RBI compliance audit trails.
# ============================================================================

# ── Time Features (from TransactionDT — seconds since reference) ──
df['hour'] = ((df['TransactionDT'] % 86400) // 3600).astype(int)
df['day_of_week'] = ((df['TransactionDT'] // 86400) % 7).astype(int)
df['is_night'] = ((df['hour'] >= 22) | (df['hour'] <= 5)).astype(int)

# ── Amount Features ──
amount_series = pd.to_numeric(df['TransactionAmt'], errors='coerce')
amount_q95 = amount_series.quantile(0.95)

df['amount_log'] = np.log1p(amount_series.fillna(0))
df['is_round_amount'] = (amount_series.fillna(0) % 100 == 0).astype(int)
df['is_high_amount'] = (amount_series > amount_q95).fillna(False).astype(int)

# ── Categorical Encoding ──
encoders = {}

# Product code (W, H, C, S, R)
encoders['product'] = LabelEncoder()
df['product_encoded'] = encoders['product'].fit_transform(
    df['ProductCD'].fillna('Unknown').astype(str)
)
print(f"Product codes: {dict(zip(encoders['product'].classes_, range(len(encoders['product'].classes_))))}")

# Card brand (card4: visa, mastercard, discover, american express)
encoders['card_brand'] = LabelEncoder()
df['card_brand_encoded'] = encoders['card_brand'].fit_transform(
    df['card4'].fillna('Unknown').astype(str)
)
print(f"Card brands: {dict(zip(encoders['card_brand'].classes_, range(len(encoders['card_brand'].classes_))))}")

# Card type (card6: credit, debit, charge, debit or credit)
encoders['card_type'] = LabelEncoder()
df['card_type_encoded'] = encoders['card_type'].fit_transform(
    df['card6'].fillna('Unknown').astype(str)
)
print(f"Card types: {dict(zip(encoders['card_type'].classes_, range(len(encoders['card_type'].classes_))))}")

# Email domain (top 10 + other)
if df['P_emaildomain'].notna().any():
    top_domains = df['P_emaildomain'].value_counts().head(10).index.tolist()
    df['email_domain_clean'] = df['P_emaildomain'].apply(
        lambda x: x if x in top_domains else 'other'
    ).fillna('missing')
    encoders['email'] = LabelEncoder()
    df['email_domain_encoded'] = encoders['email'].fit_transform(df['email_domain_clean'])
    df.drop(columns=['email_domain_clean'], inplace=True)
else:
    df['email_domain_encoded'] = 0

# Device type (mobile, desktop — from identity table, many NaN)
encoders['device'] = LabelEncoder()
df['device_type_encoded'] = encoders['device'].fit_transform(
    df['DeviceType'].fillna('Unknown').astype(str)
)
print(f"Device types: {dict(zip(encoders['device'].classes_, range(len(encoders['device'].classes_))))}")

# Match flag M4 (T/F/NaN → encoded)
encoders['match_m4'] = LabelEncoder()
df['match_m4_encoded'] = encoders['match_m4'].fit_transform(
    df['M4'].fillna('missing').astype(str)
)

# ── Behavioral / Counting Features ──
# C1: count of addresses associated with the card
df['addr_count'] = pd.to_numeric(df['C1'], errors='coerce').fillna(-1).astype(np.float32)

# C13: count of card transactions in timeframe
df['card_txn_count'] = pd.to_numeric(df['C13'], errors='coerce').fillna(-1).astype(np.float32)

# D1: days since first transaction on this card
df['days_since_first'] = pd.to_numeric(df['D1'], errors='coerce').fillna(-1).astype(np.float32)

# D15: days since last transaction on this card
df['days_since_last'] = pd.to_numeric(df['D15'], errors='coerce').fillna(-1).astype(np.float32)

# ── Feature Set ──
feature_columns = [
    'amount_log', 'is_high_amount', 'is_round_amount',
    'hour', 'day_of_week', 'is_night',
    'product_encoded', 'card_brand_encoded', 'card_type_encoded',
    'email_domain_encoded', 'device_type_encoded', 'match_m4_encoded',
    'addr_count', 'card_txn_count', 'days_since_first'
]

X = df[feature_columns].values.astype(np.float32)  # numpy array — avoids ONNX feature-name issues

# Ground truth labels
y_true = df['isFraud'].values.astype(int)
has_labels = True
print(f"\n✅ Ground truth labels: {y_true.sum():,} fraud / {len(y_true):,} total ({y_true.mean():.2%})")

# ── Chronological Train/Test Split ──
# IEEE-CIS has a TransactionDT column. Use time-based split to simulate
# real-world deployment: train on past, test on future.
dt = df['TransactionDT'].values
split_point = np.quantile(dt, 0.80)  # 80% earliest transactions for train

train_mask = dt <= split_point
test_mask = dt > split_point

X_train, X_test = X[train_mask], X[test_mask]
y_train, y_test = y_true[train_mask], y_true[test_mask]

print(f"\nFeatures ({len(feature_columns)}): {feature_columns}")
print(f"X shape: {X.shape}")
print(f"Train: {X_train.shape[0]:,} (fraud: {y_train.mean():.2%})  "
      f"Test: {X_test.shape[0]:,} (fraud: {y_test.mean():.2%})")
print(f"Split: chronological (TransactionDT ≤ {split_point:.0f})")
```

---

## Cell 5: Isolation Forest (Unsupervised Baseline)

```python
# ============================================================================
# Isolation Forest Training (Unsupervised Baseline)
# ============================================================================
# IMPORTANT: Fit only on the training partition to prevent data leakage.
# Scores for the test set are generated from the train-fitted model.
# ============================================================================

contamination = float(y_train.mean()) if y_train.mean() > 0 else 0.03
print(f"Contamination rate: {contamination:.4f}")

iso_forest = IsolationForest(
    n_estimators=300,
    contamination=contamination,
    max_samples='auto',
    max_features=1.0,
    random_state=42,
    n_jobs=-1
)

iso_forest.fit(X_train)

# Generate scores from train-fitted model (no leakage)
iso_scores_train = iso_forest.decision_function(X_train)  # for XGBoost features
iso_scores_test = iso_forest.decision_function(X_test)    # for XGBoost features

# Evaluate IF on the test set only
iso_predictions_test = iso_forest.predict(X_test)  # -1 = anomaly, 1 = normal
iso_anomaly_pred_test = (iso_predictions_test == -1).astype(int)

print(f"\n── Isolation Forest Results (Test Set) ──")
print(f"Anomalies detected: {iso_anomaly_pred_test.sum():,} "
      f"({iso_anomaly_pred_test.mean():.1%})")
print(f"Score range: [{iso_scores_test.min():.3f}, {iso_scores_test.max():.3f}]")

iso_precision = precision_score(y_test, iso_anomaly_pred_test)
iso_recall = recall_score(y_test, iso_anomaly_pred_test)
iso_f1 = f1_score(y_test, iso_anomaly_pred_test)
iso_auc = roc_auc_score(y_test, -iso_scores_test)  # negate: lower score = more anomalous
print(f"Precision: {iso_precision:.4f}")
print(f"Recall:    {iso_recall:.4f}")
print(f"F1 Score:  {iso_f1:.4f}")
print(f"ROC-AUC:   {iso_auc:.4f}")

# Also score the full dataset for visualization cells later
iso_scores_full = iso_forest.decision_function(X)
iso_predictions_full = iso_forest.predict(X)
df['iso_anomaly_pred'] = (iso_predictions_full == -1).astype(int)
df['iso_anomaly_score'] = iso_scores_full
```

---

## Cell 6: XGBoost Supervised Model

```python
# ============================================================================
# XGBoost Supervised Fraud Detection (leverages isFraud labels)
# ============================================================================
# IEEE-CIS provides ground-truth fraud labels, so we train a supervised
# XGBoost classifier. Isolation Forest scores (from train-fitted model)
# are added as an extra feature for the ensemble.
#
# NOTE: iso_scores_train / iso_scores_test are generated from the IF model
# fitted on X_train only — no data leakage into the test partition.
# ============================================================================

# Append Isolation Forest score as extra feature (numpy arrays — no named columns)
xgb_feature_columns = feature_columns + ['iso_score']
X_train_xgb = np.column_stack([X_train, iso_scores_train.astype(np.float32)])
X_test_xgb = np.column_stack([X_test, iso_scores_test.astype(np.float32)])

# Handle class imbalance via scale_pos_weight
neg_count = (y_train == 0).sum()
pos_count = (y_train == 1).sum()
scale_weight = neg_count / max(pos_count, 1)
print(f"Class balance — Legit: {neg_count:,}, Fraud: {pos_count:,}, "
      f"scale_pos_weight: {scale_weight:.2f}")

xgb_model = xgb.XGBClassifier(
    n_estimators=300,
    max_depth=6,
    learning_rate=0.05,
    scale_pos_weight=scale_weight,
    eval_metric='logloss',
    use_label_encoder=False,
    random_state=42,
    n_jobs=-1
)

# Cross-validation (IF scores are re-generated per fold to avoid leakage)
skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
cv_scores = []
for fold_train_idx, fold_val_idx in skf.split(X_train, y_train):
    X_fold_train = X_train[fold_train_idx]
    y_fold_train = y_train[fold_train_idx]
    X_fold_val = X_train[fold_val_idx]
    y_fold_val = y_train[fold_val_idx]

    # Fit fresh IF on fold-train, score fold-val
    iso_fold = IsolationForest(
        n_estimators=300, contamination=contamination,
        max_samples='auto', random_state=42, n_jobs=-1
    )
    iso_fold.fit(X_fold_train)
    iso_fold_train_scores = iso_fold.decision_function(X_fold_train).astype(np.float32)
    iso_fold_val_scores = iso_fold.decision_function(X_fold_val).astype(np.float32)

    X_fold_train_xgb = np.column_stack([X_fold_train, iso_fold_train_scores])
    X_fold_val_xgb = np.column_stack([X_fold_val, iso_fold_val_scores])

    fold_model = xgb.XGBClassifier(
        n_estimators=300, max_depth=6, learning_rate=0.05,
        scale_pos_weight=scale_weight, eval_metric='logloss',
        use_label_encoder=False, random_state=42, n_jobs=-1
    )
    fold_model.fit(X_fold_train_xgb, y_fold_train, verbose=False)
    fold_pred = fold_model.predict(X_fold_val_xgb)
    cv_scores.append(f1_score(y_fold_val, fold_pred))

print(f"\nXGBoost 5-fold CV F1 (leak-free): {np.mean(cv_scores):.4f} ± {np.std(cv_scores):.4f}")

# Train final model on full training set
xgb_model.fit(
    X_train_xgb, y_train,
    eval_set=[(X_test_xgb, y_test)],
    verbose=False
)

# Predictions
y_pred_xgb = xgb_model.predict(X_test_xgb)
y_proba_xgb = xgb_model.predict_proba(X_test_xgb)[:, 1]

xgb_precision = precision_score(y_test, y_pred_xgb)
xgb_recall = recall_score(y_test, y_pred_xgb)
xgb_f1 = f1_score(y_test, y_pred_xgb)
xgb_auc = roc_auc_score(y_test, y_proba_xgb)
xgb_pr_auc = average_precision_score(y_test, y_proba_xgb)

print(f"\n── XGBoost Results (Test Set) ──")
print(f"Precision:  {xgb_precision:.4f}")
print(f"Recall:     {xgb_recall:.4f}")
print(f"F1 Score:   {xgb_f1:.4f}")
print(f"ROC-AUC:    {xgb_auc:.4f}")
print(f"PR-AUC:     {xgb_pr_auc:.4f}")
print(f"\nClassification Report:")
print(classification_report(y_test, y_pred_xgb, target_names=['Legitimate', 'Fraud']))

# ── Model Comparison ──
print("\n" + "=" * 60)
print("MODEL COMPARISON")
print("=" * 60)
print(f"{'Metric':<15} {'Isolation Forest':>18} {'XGBoost':>18}")
print("-" * 55)
print(f"{'Precision':<15} {iso_precision:>18.4f} {xgb_precision:>18.4f}")
print(f"{'Recall':<15} {iso_recall:>18.4f} {xgb_recall:>18.4f}")
print(f"{'F1 Score':<15} {iso_f1:>18.4f} {xgb_f1:>18.4f}")
print(f"{'ROC-AUC':<15} {iso_auc:>18.4f} {xgb_auc:>18.4f}")

# Select the better model for ONNX export
if xgb_f1 > iso_f1:
    best_model_name = "XGBoost"
    print(f"\n✅ XGBoost selected as primary model (F1: {xgb_f1:.4f} > {iso_f1:.4f})")
else:
    best_model_name = "Isolation Forest"
    print(f"\n✅ Isolation Forest selected as primary model (F1: {iso_f1:.4f} > {xgb_f1:.4f})")
```

---

## Cell 7: SHAP Explainability

```python
# ============================================================================
# SHAP Explainability — Feature Importance & Per-Transaction Explanations
# ============================================================================
# SHAP (SHapley Additive exPlanations) provides model-agnostic feature
# attribution. Required for RBI compliance and audit trail in production.
# ============================================================================

if xgb_model is not None:
    print("Computing SHAP explanations for XGBoost model...")

    # Use TreeExplainer for fast SHAP on tree-based models
    explainer = shap.TreeExplainer(xgb_model)
    shap_values = explainer.shap_values(X_test_xgb)

    # ── Global Feature Importance (SHAP Summary) ──
    print("\n── Global SHAP Feature Importance ──")
    shap_importance = pd.DataFrame({
        'feature': xgb_feature_columns,
        'mean_abs_shap': np.abs(shap_values).mean(axis=0)
    }).sort_values('mean_abs_shap', ascending=False)
    print(shap_importance.to_string(index=False))

    # SHAP summary plot (beeswarm)
    plt.figure(figsize=(12, 8))
    shap.summary_plot(shap_values, X_test_xgb, feature_names=xgb_feature_columns, show=False)
    plt.title('SHAP Feature Importance — IEEE-CIS Fraud Detection')
    plt.tight_layout()
    plt.show()

    # ── SHAP Bar Plot (mean |SHAP|) ──
    plt.figure(figsize=(10, 6))
    shap.summary_plot(shap_values, X_test_xgb, feature_names=xgb_feature_columns,
                      plot_type="bar", show=False)
    plt.title('Mean |SHAP| Values by Feature')
    plt.tight_layout()
    plt.show()

    # ── Per-Transaction Explanations (top fraudulent examples) ──
    print("\n── Per-Transaction SHAP Explanations (Top 5 Detected Frauds) ──")
    fraud_indices = np.where(y_pred_xgb == 1)[0][:5]
    for idx in fraud_indices:
        print(f"\nTransaction (test index {idx}):")
        print(f"  Predicted: {'Fraud' if y_pred_xgb[idx] == 1 else 'Legit'}, "
              f"Probability: {y_proba_xgb[idx]:.4f}")
        top_factors = sorted(
            zip(xgb_feature_columns, shap_values[idx]),
            key=lambda x: abs(x[1]), reverse=True
        )[:5]
        for feat, sv in top_factors:
            direction = "↑ increases fraud risk" if sv > 0 else "↓ decreases fraud risk"
            print(f"  {feat}: SHAP={sv:+.4f} ({direction})")

    # ── SHAP Waterfall for a single fraud transaction ──
    if len(fraud_indices) > 0:
        plt.figure(figsize=(12, 6))
        shap.waterfall_plot(
            shap.Explanation(
                values=shap_values[fraud_indices[0]],
                base_values=explainer.expected_value,
                data=X_test_xgb[fraud_indices[0]],
                feature_names=xgb_feature_columns
            ),
            show=False
        )
        plt.title('SHAP Waterfall — Sample Fraud Transaction')
        plt.tight_layout()
        plt.show()

else:
    # Fallback: SHAP for Isolation Forest (limited but possible)
    print("Computing SHAP for Isolation Forest (using KernelExplainer on sample)...")
    sample_size = min(500, len(X_train))
    X_sample = X_train[:sample_size]
    bg_idx = np.random.choice(len(X_train), min(100, len(X_train)), replace=False)
    background = X_train[bg_idx]
    explainer = shap.KernelExplainer(iso_forest.decision_function, background)
    shap_values = explainer.shap_values(X_sample)

    plt.figure(figsize=(12, 8))
    shap.summary_plot(shap_values, X_sample, feature_names=feature_columns, show=False)
    plt.title('SHAP Feature Importance — Isolation Forest')
    plt.tight_layout()
    plt.show()
```

---

## Cell 8: Comprehensive Evaluation

```python
# ============================================================================
# Comprehensive Evaluation — Visualizations & Metrics
# ============================================================================

if xgb_model is not None:
    fig, axes = plt.subplots(2, 3, figsize=(20, 12))

    # 1. Confusion Matrix (XGBoost)
    cm = confusion_matrix(y_test, y_pred_xgb)
    sns.heatmap(cm, annot=True, fmt='d', cmap='Reds', ax=axes[0, 0],
                xticklabels=['Legitimate', 'Fraud'],
                yticklabels=['Legitimate', 'Fraud'])
    axes[0, 0].set_title('XGBoost Confusion Matrix')
    axes[0, 0].set_xlabel('Predicted')
    axes[0, 0].set_ylabel('Actual')

    # 2. Precision-Recall Curve
    precision_curve, recall_curve, thresholds = precision_recall_curve(y_test, y_proba_xgb)
    axes[0, 1].plot(recall_curve, precision_curve, color='darkorange', lw=2)
    axes[0, 1].set_title(f'Precision-Recall Curve (PR-AUC: {xgb_pr_auc:.4f})')
    axes[0, 1].set_xlabel('Recall')
    axes[0, 1].set_ylabel('Precision')
    axes[0, 1].set_xlim([0, 1])
    axes[0, 1].set_ylim([0, 1.05])

    # 3. Score Distribution (XGBoost probabilities)
    axes[0, 2].hist(y_proba_xgb[y_test == 0], bins=50, alpha=0.7,
                     label='Legitimate', color='steelblue')
    axes[0, 2].hist(y_proba_xgb[y_test == 1], bins=50, alpha=0.7,
                     label='Fraud', color='crimson')
    axes[0, 2].legend()
    axes[0, 2].set_title('XGBoost Fraud Probability Distribution')
    axes[0, 2].set_xlabel('Fraud Probability')

    # 4. Isolation Forest score distribution (test set)
    axes[1, 0].hist(iso_scores_test[y_test == 0], bins=50, alpha=0.7,
                     label='Legitimate', color='steelblue')
    axes[1, 0].hist(iso_scores_test[y_test == 1], bins=50, alpha=0.7,
                     label='Fraud', color='crimson')
    axes[1, 0].legend()
    axes[1, 0].set_title('Isolation Forest Score Distribution')
    axes[1, 0].set_xlabel('Anomaly Score (lower = more anomalous)')

    # 5. Feature Importance (XGBoost native)
    importance = pd.DataFrame({
        'feature': xgb_feature_columns,
        'importance': xgb_model.feature_importances_
    }).sort_values('importance', ascending=True)
    axes[1, 1].barh(importance['feature'], importance['importance'], color='teal')
    axes[1, 1].set_title('XGBoost Feature Importance (Gain)')
    axes[1, 1].set_xlabel('Importance')

    # 6. Top anomalous transactions
    top_anomalies = df.nsmallest(10, 'iso_anomaly_score')
    display_cols = [c for c in ['TransactionAmt', 'ProductCD', 'card4',
                                 'P_emaildomain', 'hour', 'iso_anomaly_score']
                    if c in df.columns]
    axes[1, 2].barh(range(min(10, len(top_anomalies))),
                     top_anomalies['TransactionAmt'].values[:10], color='darkorange')
    axes[1, 2].set_title('Top 10 Anomalous Transactions by Amount ($)')
    axes[1, 2].set_xlabel('Amount ($)')
    axes[1, 2].set_ylabel('Transaction Rank')

    plt.suptitle('Phase 4.4a — IEEE-CIS Transaction Anomaly Detection Results', fontsize=14, y=1.02)
    plt.tight_layout()
    plt.show()

    # Print top anomalies
    print("\n── Top 10 Detected Anomalies ──")
    print(top_anomalies[display_cols].to_string(index=False))

else:
    # Isolation Forest only evaluation
    fig, axes = plt.subplots(1, 2, figsize=(14, 5))

    axes[0].hist(iso_scores_test[y_test == 0], bins=50, alpha=0.7, label='Normal', color='blue')
    axes[0].hist(iso_scores_test[y_test == 1], bins=50, alpha=0.7, label='Fraud', color='red')
    axes[0].legend()
    axes[0].set_title('Anomaly Score Distribution')
    axes[0].set_xlabel('Decision Function Score')

    top_anomalies = df.nsmallest(10, 'iso_anomaly_score')
    axes[1].barh(range(min(10, len(top_anomalies))),
                 top_anomalies['TransactionAmt'].values[:10])
    axes[1].set_title('Top 10 Anomalous Transactions by Amount ($)')
    axes[1].set_xlabel('Amount ($)')

    plt.tight_layout()
    plt.show()
```

---

## Cell 9: ONNX Export

```python
# ============================================================================
# Export Best Model to ONNX
# ============================================================================

if best_model_name == "XGBoost" and xgb_model is not None:
    # Export XGBoost via onnxmltools.convert.convert_xgboost
    from onnxmltools.convert import convert_xgboost
    from onnxmltools.convert.common.data_types import FloatTensorType

    num_features = len(xgb_feature_columns)
    initial_types = [("input", FloatTensorType([None, num_features]))]
    onnx_model = convert_xgboost(
        xgb_model,
        initial_types=initial_types,
        target_opset=13
    )
    export_features = xgb_feature_columns
    print(f"Exporting XGBoost model ({num_features} features)")

else:
    # Export Isolation Forest
    onnx_model = to_onnx(
        iso_forest,
        X_train[:1].astype(np.float32),
        target_opset=13
    )
    export_features = feature_columns
    print(f"Exporting Isolation Forest model ({len(feature_columns)} features)")

onnx_path = "anomaly_detection_v1.onnx"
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

if best_model_name == "XGBoost" and xgb_model is not None:
    test_batch = X_test_xgb[:10].astype(np.float32)
    onnx_results = session.run(None, {input_name: test_batch})
    onnx_labels = onnx_results[0]
    onnx_proba = np.array([d[1] for d in onnx_results[1]])

    # Verify match with Python predictions
    python_pred = xgb_model.predict(X_test_xgb[:10])
    python_proba = xgb_model.predict_proba(X_test_xgb[:10])[:, 1]
    assert np.array_equal(onnx_labels, python_pred), \
        f"Label mismatch! ONNX: {onnx_labels[:5]}, Python: {python_pred[:5]}"
    np.testing.assert_allclose(onnx_proba, python_proba, atol=1e-4)

    print(f"ONNX labels:  {onnx_labels}")
    print(f"ONNX probas:  {onnx_proba}")
else:
    test_batch = X_test[:10].astype(np.float32)
    onnx_results = session.run(None, {input_name: test_batch})
    print(f"ONNX predictions: {onnx_results[0][:10]}")
    print(f"ONNX scores: {onnx_results[1][:10]}")

print(f"\nModel saved: {onnx_path} ({file_size_kb:.1f} KB)")
print(f"✅ ONNX export validated")
```

---

## Cell 10: Download & Summary

```python
from google.colab import files
files.download('anomaly_detection_v1.onnx')

# ── Final metrics ──
if xgb_model is not None:
    final_precision = xgb_precision
    final_recall = xgb_recall
    final_f1 = xgb_f1
    final_auc = xgb_auc
    final_pr_auc = xgb_pr_auc
else:
    final_precision = iso_precision
    final_recall = iso_recall
    final_f1 = iso_f1
    final_auc = iso_auc
    final_pr_auc = 0.0

print(f"""
{'=' * 60}
MODEL SUMMARY — Phase 4.4a Anomaly Detection
{'=' * 60}
Primary Model:   {best_model_name}
File:            anomaly_detection_v1.onnx
Size:            {file_size_kb:.1f} KB
Features:        {len(export_features)}
  {chr(10).join(f'  [{i}] {f}' for i, f in enumerate(export_features))}

── Performance ──
Precision:       {final_precision:.4f}
Recall:          {final_recall:.4f}
F1 Score:        {final_f1:.4f}
ROC-AUC:         {final_auc:.4f}
PR-AUC:          {final_pr_auc:.4f}

── Configuration ──
Dataset:         IEEE-CIS Fraud Detection (Kaggle competition by IEEE & Vesta)
Benchmark:       FDB paper reports 0.921–0.923 AUC-ROC with tree models
Split:           Chronological (out-of-time, 80/20)
Contamination:   {contamination:.4f} (Isolation Forest)
GPU Used:        {USE_GPU}
Explainability:  SHAP (TreeExplainer for XGBoost / KernelExplainer for IF)
Destination:     src/VelocityCredit.Infrastructure/AI/Models/

── Encoder Mappings (MUST match .NET code) ──""")

for enc_name, enc in encoders.items():
    print(f"  {enc_name}: {dict(zip(enc.classes_, range(len(enc.classes_))))}")

print(f"""
── Production Note ──
IEEE-CIS data is US-based (Vesta transactions). The model architecture,
feature engineering approach, and pipeline are transferable to Indian UPI/NEFT
transaction data. In production, retrain on real Indian transaction data with
the same feature engineering pattern. Map Indian features to the same schema:
  TransactionAmt → UPI amount (INR)
  ProductCD      → Transaction type (P2P, P2M, Bill, etc.)
  card4/card6    → Payment method (UPI, NEFT, IMPS, Card)
  DeviceType     → Mobile/Desktop
  C1/C13         → Behavioral counts from transaction history
  D1/D15         → Recency features

── References ──
Dataset:     https://www.kaggle.com/competitions/ieee-fraud-detection/data
Benchmark:   https://arxiv.org/abs/2208.14417 (Fraud Dataset Benchmark)
{'=' * 60}
""")
```
