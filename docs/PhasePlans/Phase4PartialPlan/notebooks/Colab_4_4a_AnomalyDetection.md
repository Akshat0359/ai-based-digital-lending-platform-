# Colab Notebook: Phase 4.4a — Spending Anomaly Detection

> **Google Colab Notebook Outline**  
> **Last Updated:** 13 April 2026  
> **Output:** `anomaly_detection_v1.onnx`  
> **Dataset:** [skullagos5246/upi-transactions-2024-dataset](https://www.kaggle.com/datasets/skullagos5246/upi-transactions-2024-dataset/data)  
> **Reference Notebooks:**
> - [shiva1290/UPI-FRAUD-DETECTION](https://github.com/shiva1290/UPI-FRAUD-DETECTION) — Hybrid ML + SHAP explainability pipeline for UPI fraud
> - [Vyom-Sharma/upi-EDA](https://github.com/Vyom-Sharma/upi-EDA) — Comprehensive EDA on the same dataset
> - [Gurram-Bhaskar/overnight_hackathon_gurram_bhaskar](https://github.com/Gurram-Bhaskar/overnight_hackathon_gurram_bhaskar) — Isolation Forest anomaly detection on UPI 2024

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
# Phase 4.4a — Spending Anomaly Detection (UPI Transactions 2024)
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: anomaly_detection_v1.onnx
# Models: Isolation Forest (unsupervised) + XGBoost (supervised) ensemble
# Explainability: SHAP (TreeExplainer)
# Dataset: skullagos5246/upi-transactions-2024-dataset (Kaggle)
#          — India-native, ~60K+ UPI transactions with fraud labels,
#            sender/receiver details, merchant categories, device/network info
# ============================================================================

!pip install -q scikit-learn xgboost
!pip install -q skl2onnx onnxmltools onnxruntime
!pip install -q shap
!pip install -q kagglehub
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
# Download UPI Transactions 2024 Dataset from Kaggle
# ============================================================================
# Dataset: skullagos5246/upi-transactions-2024-dataset
# Records: ~60,000+ simulated UPI transactions (India-native)
# Key columns: timestamp, amount (INR), transaction_type, merchant_category,
#   sender_bank, receiver_bank, sender_age_group, receiver_age_group,
#   sender_state, receiver_state, device_type, network_type, hour_of_day,
#   day_of_week, is_weekend, fraud_flag, status
#
# Reference: https://github.com/shiva1290/UPI-FRAUD-DETECTION (uses same dataset)
# Reference: https://github.com/Vyom-Sharma/upi-EDA (EDA on same dataset)
# ============================================================================

# Option A: KaggleHub (recommended for Colab)
import kagglehub
dataset_path = kagglehub.dataset_download("skullagos5246/upi-transactions-2024-dataset")
print(f"Dataset downloaded to: {dataset_path}")

# Option B: Kaggle CLI (alternative)
# from google.colab import files
# files.upload()  # Upload kaggle.json
# !mkdir -p ~/.kaggle && mv kaggle.json ~/.kaggle/ && chmod 600 ~/.kaggle/kaggle.json
# !kaggle datasets download -d skullagos5246/upi-transactions-2024-dataset
# !unzip -q upi-transactions-2024-dataset.zip

# ── Load the dataset ───────────────────────────────────────────────
import glob
csv_files = glob.glob(os.path.join(dataset_path, '*.csv'))
if not csv_files:
    csv_files = glob.glob('*.csv')

if csv_files:
    data_file = csv_files[0]
    print(f"Found CSV: {data_file}")
else:
    data_file = 'upi_transactions_2024.csv'
    print(f"Using default filename: {data_file}")

df = pd.read_csv(data_file, low_memory=False)
print(f"Dataset shape: {df.shape}")
print(f"Columns: {df.columns.tolist()}")
print(f"\nFirst 3 rows:")
df.head(3)
```

---

## Cell 3: Dataset Exploration

```python
# ============================================================================
# Explore the UPI Transactions 2024 Dataset
# ============================================================================

print("=" * 60)
print("DATASET OVERVIEW")
print("=" * 60)
print(f"Records: {len(df):,}")

# Adapt column names dynamically (dataset may use varying naming conventions)
timestamp_col = next((c for c in df.columns if c.lower() in ['timestamp', 'transaction_date', 'date']), None)
amount_col = next((c for c in df.columns if 'amount' in c.lower()), None)
fraud_col = next((c for c in df.columns if c.lower() in ['fraud_flag', 'is_fraud', 'fraud']), None)
hour_col = next((c for c in df.columns if c.lower() in ['hour_of_day', 'hour', 'transaction_hour']), None)
dow_col = next((c for c in df.columns if c.lower() in ['day_of_week', 'dayofweek']), None)
weekend_col = next((c for c in df.columns if 'weekend' in c.lower()), None)
txn_type_col = next((c for c in df.columns if c.lower() in ['transaction_type', 'txn_type', 'type']), None)
merchant_col = next((c for c in df.columns if 'merchant' in c.lower() and 'category' in c.lower()), None)
sender_state_col = next((c for c in df.columns if 'sender' in c.lower() and 'state' in c.lower()), None)
receiver_state_col = next((c for c in df.columns if 'receiver' in c.lower() and 'state' in c.lower()), None)
sender_age_col = next((c for c in df.columns if 'sender' in c.lower() and 'age' in c.lower()), None)
receiver_age_col = next((c for c in df.columns if 'receiver' in c.lower() and 'age' in c.lower()), None)
device_col = next((c for c in df.columns if 'device' in c.lower()), None)
network_col = next((c for c in df.columns if 'network' in c.lower()), None)
status_col = next((c for c in df.columns if c.lower() == 'status'), None)
sender_bank_col = next((c for c in df.columns if 'sender' in c.lower() and 'bank' in c.lower()), None)
receiver_bank_col = next((c for c in df.columns if 'receiver' in c.lower() and 'bank' in c.lower()), None)

print(f"\nColumn mapping (auto-detected):")
col_map = {
    'timestamp': timestamp_col, 'amount': amount_col, 'fraud': fraud_col,
    'hour': hour_col, 'day_of_week': dow_col, 'weekend': weekend_col,
    'txn_type': txn_type_col, 'merchant_category': merchant_col,
    'sender_state': sender_state_col, 'device': device_col, 'network': network_col,
    'status': status_col
}
for key, val in col_map.items():
    print(f"  {key}: {val}")

print(f"\n── Column Types ──")
print(df.dtypes)

print(f"\n── Missing Values ──")
missing = df.isnull().sum()
print(missing[missing > 0] if missing.any() else "No missing values")

if txn_type_col:
    print(f"\n── Transaction Type Distribution ──")
    print(df[txn_type_col].value_counts())

if merchant_col:
    print(f"\n── Merchant Category Distribution ──")
    print(df[merchant_col].value_counts())

if fraud_col:
    print(f"\n── Fraud Rate ──")
    fraud_rate = df[fraud_col].mean()
    print(f"Fraud transactions: {df[fraud_col].sum():,} ({fraud_rate:.2%})")

if amount_col:
    print(f"\n── Transaction Amount Stats (₹) ──")
    print(df[amount_col].describe())

if status_col:
    print(f"\n── Transaction Status Distribution ──")
    print(df[status_col].value_counts())

# ── Visualizations ──
fig, axes = plt.subplots(2, 2, figsize=(16, 10))

if amount_col:
    axes[0,0].hist(np.log1p(df[amount_col].dropna()), bins=50, edgecolor='black', color='steelblue')
    axes[0,0].set_title('Log Transaction Amount Distribution')
    axes[0,0].set_xlabel('log(₹ Amount)')

if txn_type_col:
    df[txn_type_col].value_counts().head(10).plot(kind='bar', ax=axes[0,1], color='teal')
    axes[0,1].set_title('Transaction Type Distribution')
    axes[0,1].tick_params(axis='x', rotation=45)

if hour_col:
    df[hour_col].hist(bins=24, ax=axes[1,0], edgecolor='black', color='coral')
    axes[1,0].set_title('Transaction Hour Distribution')
    axes[1,0].set_xlabel('Hour of Day')

if sender_state_col:
    df[sender_state_col].value_counts().head(10).plot(kind='barh', ax=axes[1,1], color='mediumpurple')
    axes[1,1].set_title('Top 10 Sender States')

plt.tight_layout()
plt.show()

# ── Fraud Analysis ──
if fraud_col and hour_col:
    fig, axes = plt.subplots(1, 3, figsize=(18, 5))

    # Fraud by hour
    fraud_by_hour = df.groupby(hour_col)[fraud_col].mean()
    axes[0].bar(fraud_by_hour.index, fraud_by_hour.values, color='crimson', alpha=0.8)
    axes[0].set_title('Fraud Rate by Hour of Day')
    axes[0].set_xlabel('Hour')
    axes[0].set_ylabel('Fraud Rate')

    # Fraud by amount bucket
    if amount_col:
        df['_amount_bucket'] = pd.cut(df[amount_col], bins=[0, 500, 2000, 5000, 10000, 50000, float('inf')],
                                       labels=['<500', '500-2K', '2K-5K', '5K-10K', '10K-50K', '50K+'])
        fraud_by_amount = df.groupby('_amount_bucket', observed=True)[fraud_col].mean()
        fraud_by_amount.plot(kind='bar', ax=axes[1], color='darkorange')
        axes[1].set_title('Fraud Rate by Amount Bucket')
        axes[1].tick_params(axis='x', rotation=45)

    # Fraud by transaction type
    if txn_type_col:
        fraud_by_type = df.groupby(txn_type_col)[fraud_col].mean().sort_values(ascending=False)
        fraud_by_type.head(10).plot(kind='barh', ax=axes[2], color='darkred')
        axes[2].set_title('Fraud Rate by Transaction Type')

    plt.tight_layout()
    plt.show()

    # Clean up temporary column
    df.drop(columns=['_amount_bucket'], inplace=True, errors='ignore')
```

---

## Cell 4: Feature Engineering

```python
# ============================================================================
# Feature Engineering — Transaction-Level Anomaly Features
# ============================================================================

# ── Parse timestamp ──
if timestamp_col:
    df[timestamp_col] = pd.to_datetime(df[timestamp_col], errors='coerce')

# ── Validate required columns ──
if not amount_col:
    raise ValueError(
        "No amount column was detected in the dataset. "
        "Expected a numeric transaction amount column for anomaly features."
    )

amount_series = pd.to_numeric(df[amount_col], errors='coerce')

# ── Time Features ──
if hour_col:
    df['hour'] = df[hour_col]
elif timestamp_col:
    df['hour'] = df[timestamp_col].dt.hour
else:
    df['hour'] = 12  # fallback

if dow_col:
    # Map string day names to integers if needed
    day_map = {'Monday': 0, 'Tuesday': 1, 'Wednesday': 2, 'Thursday': 3,
               'Friday': 4, 'Saturday': 5, 'Sunday': 6}
    if df[dow_col].dtype == 'object':
        df['day_of_week'] = df[dow_col].map(day_map).fillna(0).astype(int)
    else:
        df['day_of_week'] = df[dow_col]
elif timestamp_col:
    df['day_of_week'] = df[timestamp_col].dt.dayofweek
else:
    df['day_of_week'] = 0

if weekend_col:
    df['is_weekend'] = df[weekend_col].astype(int)
else:
    df['is_weekend'] = (df['day_of_week'] >= 5).astype(int)

df['is_night'] = ((df['hour'] >= 22) | (df['hour'] <= 5)).astype(int)

# ── Amount Features ──
amount_q95 = amount_series.quantile(0.95)
df['amount_log'] = np.log1p(amount_series.fillna(0))
df['is_round_amount'] = (amount_series.fillna(0) % 100 == 0).astype(int)
df['is_high_amount'] = (amount_series > amount_q95).fillna(False).astype(int)

# ── Categorical Encoding ──
encoders = {}

# Merchant category
if merchant_col:
    encoders['merchant'] = LabelEncoder()
    df['merchant_encoded'] = encoders['merchant'].fit_transform(
        df[merchant_col].fillna('other').astype(str)
    )
    print(f"Merchant categories ({len(encoders['merchant'].classes_)}): "
          f"{dict(zip(encoders['merchant'].classes_, range(len(encoders['merchant'].classes_))))}")
else:
    df['merchant_encoded'] = 0

# Transaction type
if txn_type_col:
    encoders['txn_type'] = LabelEncoder()
    df['txn_type_encoded'] = encoders['txn_type'].fit_transform(
        df[txn_type_col].fillna('other').astype(str)
    )
    print(f"Transaction types ({len(encoders['txn_type'].classes_)}): "
          f"{dict(zip(encoders['txn_type'].classes_, range(len(encoders['txn_type'].classes_))))}")
else:
    df['txn_type_encoded'] = 0

# Sender age group
if sender_age_col:
    encoders['sender_age'] = LabelEncoder()
    df['sender_age_encoded'] = encoders['sender_age'].fit_transform(
        df[sender_age_col].fillna('Unknown').astype(str)
    )
else:
    df['sender_age_encoded'] = 0

# Device type
if device_col:
    encoders['device'] = LabelEncoder()
    df['device_encoded'] = encoders['device'].fit_transform(
        df[device_col].fillna('Unknown').astype(str)
    )
else:
    df['device_encoded'] = 0

# Network type
if network_col:
    encoders['network'] = LabelEncoder()
    df['network_encoded'] = encoders['network'].fit_transform(
        df[network_col].fillna('Unknown').astype(str)
    )
else:
    df['network_encoded'] = 0

# Transaction status
if status_col:
    encoders['status'] = LabelEncoder()
    df['status_encoded'] = encoders['status'].fit_transform(
        df[status_col].fillna('Unknown').astype(str)
    )
else:
    df['status_encoded'] = 0

# ── Feature Set ──
feature_columns = [
    'amount_log', 'is_round_amount', 'is_high_amount',
    'hour', 'day_of_week', 'is_weekend', 'is_night',
    'merchant_encoded', 'txn_type_encoded',
    'sender_age_encoded', 'device_encoded', 'network_encoded',
    'status_encoded'
]

X = df[feature_columns].values.astype(np.float32)  # numpy array — avoids ONNX feature-name issues

# Ground truth labels (for evaluation — the dataset has fraud_flag)
if fraud_col:
    y_true = df[fraud_col].values.astype(int)
    has_labels = True
    print(f"\n✅ Ground truth labels available ({fraud_col}): "
          f"{y_true.sum():,} fraud / {len(y_true):,} total ({y_true.mean():.2%})")
else:
    y_true = np.zeros(len(df))
    has_labels = False
    print("\nℹ️ No ground truth labels — evaluation will be qualitative only")

# ── Train/Test Split (shared by Isolation Forest and XGBoost) ──
# Split BEFORE fitting any model to prevent data leakage.
X_train, X_test, y_train, y_test = train_test_split(
    X, y_true, test_size=0.2, random_state=42,
    stratify=y_true if has_labels else None
)

print(f"\nFeatures ({len(feature_columns)}): {feature_columns}")
print(f"X shape: {X.shape}")
print(f"Train: {X_train.shape[0]:,}  Test: {X_test.shape[0]:,}")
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

contamination = float(y_train.mean()) if has_labels and y_train.mean() > 0 else 0.03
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

if has_labels:
    iso_precision = precision_score(y_test, iso_anomaly_pred_test)
    iso_recall = recall_score(y_test, iso_anomaly_pred_test)
    iso_f1 = f1_score(y_test, iso_anomaly_pred_test)
    iso_auc = roc_auc_score(y_test, -iso_scores_test)  # negate: lower score = more anomalous
    print(f"Precision: {iso_precision:.4f}")
    print(f"Recall:    {iso_recall:.4f}")
    print(f"F1 Score:  {iso_f1:.4f}")
    print(f"ROC-AUC:   {iso_auc:.4f}")

# Also score the full dataset for the EDA/visualization cells later
iso_scores_full = iso_forest.decision_function(X)
iso_predictions_full = iso_forest.predict(X)
df['iso_anomaly_pred'] = (iso_predictions_full == -1).astype(int)
df['iso_anomaly_score'] = iso_scores_full
```

---

## Cell 6: XGBoost Supervised Model

```python
# ============================================================================
# XGBoost Supervised Fraud Detection (leverages fraud_flag labels)
# ============================================================================
# Since the UPI Transactions 2024 dataset provides fraud labels, we train
# a supervised XGBoost classifier for stronger detection. The Isolation
# Forest scores (from the train-fitted model) are added as an extra feature.
#
# NOTE: iso_scores_train / iso_scores_test were generated from the IF model
# fitted on X_train only — no data leakage into the test partition.
# ============================================================================

if not has_labels:
    print("⚠️ No fraud labels — skipping supervised model. Using Isolation Forest only.")
    xgb_model = None
    best_model_name = "Isolation Forest"
else:
    # Append Isolation Forest score as extra feature (numpy arrays — no named columns)
    xgb_feature_columns = feature_columns + ['iso_score']
    X_train_xgb = np.column_stack([X_train, iso_scores_train.astype(np.float32)])
    X_test_xgb = np.column_stack([X_test, iso_scores_test.astype(np.float32)])

    # Handle class imbalance via scale_pos_weight
    neg_count = (y_train == 0).sum()
    pos_count = (y_train == 1).sum()
    if pos_count == 0:
        print("⚠️ No fraud samples in training set — cannot train supervised model")
        xgb_model = None
        best_model_name = "Isolation Forest"
    else:
        scale_weight = neg_count / pos_count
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
#
# Reference: shiva1290/UPI-FRAUD-DETECTION uses SHAP for global + local
# explanations with alignment scoring against LLM explanations.
# ============================================================================

if xgb_model is not None and has_labels:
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
    plt.title('SHAP Feature Importance — UPI Fraud Detection')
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
    sample_size = min(500, len(X))
    X_sample = X.sample(n=sample_size, random_state=42)
    background = shap.sample(X, min(100, len(X)))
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

if has_labels and xgb_model is not None:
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
    display_cols = [c for c in [amount_col, txn_type_col, merchant_col,
                                 sender_state_col, 'hour', 'iso_anomaly_score']
                    if c is not None and c in df.columns]
    axes[1, 2].barh(range(min(10, len(top_anomalies))),
                     top_anomalies[amount_col].values[:10], color='darkorange')
    axes[1, 2].set_title('Top 10 Anomalous Transactions by Amount (₹)')
    axes[1, 2].set_xlabel('Amount (₹)')
    axes[1, 2].set_ylabel('Transaction Rank')

    plt.suptitle('Phase 4.4a — UPI Transaction Anomaly Detection Results', fontsize=14, y=1.02)
    plt.tight_layout()
    plt.show()

    # Print top anomalies
    print("\n── Top 10 Detected Anomalies ──")
    print(top_anomalies[display_cols].to_string(index=False))

elif has_labels:
    # Isolation Forest only evaluation
    fig, axes = plt.subplots(1, 2, figsize=(14, 5))

    axes[0].hist(iso_scores_test[y_test == 0], bins=50, alpha=0.7, label='Normal', color='blue')
    axes[0].hist(iso_scores_test[y_test == 1], bins=50, alpha=0.7, label='Fraud', color='red')
    axes[0].legend()
    axes[0].set_title('Anomaly Score Distribution')
    axes[0].set_xlabel('Decision Function Score')

    top_anomalies = df.nsmallest(10, 'iso_anomaly_score')
    axes[1].barh(range(min(10, len(top_anomalies))),
                 top_anomalies[amount_col].values[:10])
    axes[1].set_title('Top 10 Anomalous Transactions by Amount (₹)')
    axes[1].set_xlabel('Amount (₹)')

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
if has_labels and xgb_model is not None:
    final_precision = xgb_precision
    final_recall = xgb_recall
    final_f1 = xgb_f1
    final_auc = xgb_auc
    final_pr_auc = xgb_pr_auc
elif has_labels:
    final_precision = iso_precision
    final_recall = iso_recall
    final_f1 = iso_f1
    final_auc = iso_auc
    final_pr_auc = 0.0
else:
    final_precision = final_recall = final_f1 = final_auc = final_pr_auc = 0.0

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
Dataset:         skullagos5246/upi-transactions-2024-dataset (Kaggle)
Contamination:   {contamination:.4f} (Isolation Forest)
GPU Used:        {USE_GPU}
Explainability:  SHAP (TreeExplainer for XGBoost / KernelExplainer for IF)
Destination:     src/VelocityCredit.Infrastructure/AI/Models/

── Encoder Mappings (MUST match .NET code) ──""")

for enc_name, enc in encoders.items():
    print(f"  {enc_name}: {dict(zip(enc.classes_, range(len(enc.classes_))))}")

print(f"""
── References ──
Dataset:   https://www.kaggle.com/datasets/skullagos5246/upi-transactions-2024-dataset
Notebook:  https://github.com/shiva1290/UPI-FRAUD-DETECTION
EDA:       https://github.com/Vyom-Sharma/upi-EDA
{'=' * 60}
""")
```
