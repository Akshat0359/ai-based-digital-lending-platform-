# Colab Notebook: Phase 4.4a — Spending Anomaly Detection

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `anomaly_detection_v1.onnx`

---

## Cell 0: GPU Setup (Optional)

```python
# ============================================================================
# GPU Configuration (Optional)
# ============================================================================
# Isolation Forest is CPU-based (sklearn), but GPU can help if you later
# switch to a PyTorch autoencoder for anomaly detection.
# Go to Runtime → Change runtime type → select GPU if desired.

import subprocess
try:
    gpu_info = subprocess.check_output(['nvidia-smi'], text=True)
    print(gpu_info)
    USE_GPU = True
    print("✅ GPU detected — available for PyTorch-based models if needed")
except Exception:
    USE_GPU = False
    print("ℹ️ No GPU detected — Isolation Forest uses CPU (perfectly fine)")
```

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.4a — Spending Anomaly Detection
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: anomaly_detection_v1.onnx
# Model: Isolation Forest (Unsupervised)
# Dataset: belbino/indian-banking-transactions-20192024 (Kaggle)
#          — India-native, 550K transactions, UPI/NEFT/IMPS/RTGS channels
# ============================================================================

!pip install -q scikit-learn
!pip install -q skl2onnx onnxruntime
!pip install -q kaggle matplotlib seaborn

import os
import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
import seaborn as sns
from sklearn.ensemble import IsolationForest
from sklearn.metrics import precision_score, recall_score, f1_score
from sklearn.preprocessing import LabelEncoder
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
# Download Indian Banking Transactions 2019–2024 from Kaggle
# ============================================================================
# Dataset: belbino/indian-banking-transactions-20192024
# Records: ~550,000 real Indian banking transactions
# Columns (20): transaction_id, customer_id, transaction_date,
#   transaction_time, account_type, transaction_type, transaction_amount,
#   transaction_direction, account_balance, merchant_category, state,
#   credit_score, has_loan, loan_type, emi_amount, transaction_status,
#   channel, kyc_status, is_fraud, transaction_hour
# ============================================================================

# Option A: Kaggle API
# from google.colab import files
# files.upload()  # Upload kaggle.json
# !mkdir -p ~/.kaggle && mv kaggle.json ~/.kaggle/ && chmod 600 ~/.kaggle/kaggle.json
# !kaggle datasets download -d belbino/indian-banking-transactions-20192024
# !unzip -q indian-banking-transactions-20192024.zip

# Option B: Upload from Google Drive
# from google.colab import drive
# drive.mount('/content/drive')

# ── Load the dataset ───────────────────────────────────────────────
# Find the CSV file (name may vary slightly after unzip)
import glob
csv_files = glob.glob('*.csv')
if csv_files:
    data_file = csv_files[0]
    print(f"Found CSV: {data_file}")
else:
    data_file = 'indian_banking_transactions.csv'  # Default name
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
# Explore the Indian Banking Transactions Dataset
# ============================================================================

print("=" * 60)
print("DATASET OVERVIEW")
print("=" * 60)
print(f"Records: {len(df):,}")
print(f"Date range: {df['transaction_date'].min()} to {df['transaction_date'].max()}")
print(f"Unique customers: {df['customer_id'].nunique():,}")

print(f"\n── Column Types ──")
print(df.dtypes)

print(f"\n── Missing Values ──")
missing = df.isnull().sum()
print(missing[missing > 0] if missing.any() else "No missing values")

print(f"\n── Transaction Type Distribution ──")
print(df['transaction_type'].value_counts())

print(f"\n── Channel Distribution ──")
if 'channel' in df.columns:
    print(df['channel'].value_counts())

print(f"\n── Merchant Category Distribution ──")
print(df['merchant_category'].value_counts())

print(f"\n── Fraud Rate ──")
if 'is_fraud' in df.columns:
    fraud_rate = df['is_fraud'].mean()
    print(f"Fraud transactions: {df['is_fraud'].sum():,} ({fraud_rate:.2%})")
else:
    print("No is_fraud column found — will use fully unsupervised approach")

print(f"\n── Transaction Amount Stats (₹) ──")
print(df['transaction_amount'].describe())

# Visualizations
fig, axes = plt.subplots(2, 2, figsize=(16, 10))

# Amount distribution
axes[0,0].hist(np.log1p(df['transaction_amount']), bins=50, edgecolor='black')
axes[0,0].set_title('Log Transaction Amount Distribution')
axes[0,0].set_xlabel('log(₹ Amount)')

# Transaction type
df['transaction_type'].value_counts().head(10).plot(kind='bar', ax=axes[0,1])
axes[0,1].set_title('Transaction Type Distribution')

# Hour distribution
if 'transaction_hour' in df.columns:
    df['transaction_hour'].hist(bins=24, ax=axes[1,0], edgecolor='black')
    axes[1,0].set_title('Transaction Hour Distribution')
    axes[1,0].set_xlabel('Hour of Day')

# State distribution
if 'state' in df.columns:
    df['state'].value_counts().head(10).plot(kind='barh', ax=axes[1,1])
    axes[1,1].set_title('Top 10 States by Transaction Count')

plt.tight_layout()
plt.show()
```

---

## Cell 4: Feature Engineering

```python
# ============================================================================
# Feature Engineering — Transaction-Level Anomaly Features
# ============================================================================

# Parse date/time if not already parsed
if 'transaction_date' in df.columns:
    df['transaction_date'] = pd.to_datetime(df['transaction_date'], errors='coerce')

# ── Time Features ──
if 'transaction_hour' in df.columns:
    df['hour'] = df['transaction_hour']
else:
    df['hour'] = df['transaction_date'].dt.hour if hasattr(df['transaction_date'].dt, 'hour') else 12

df['day_of_week'] = df['transaction_date'].dt.dayofweek
df['is_weekend'] = (df['day_of_week'] >= 5).astype(int)
df['is_night'] = ((df['hour'] >= 22) | (df['hour'] <= 5)).astype(int)

# ── Amount Features ──
df['amount_log'] = np.log1p(df['transaction_amount'])

# Rolling statistics per customer (sort by customer + date first)
df = df.sort_values(['customer_id', 'transaction_date']).reset_index(drop=True)
df['amount_zscore'] = df.groupby('customer_id')['transaction_amount'].transform(
    lambda x: (x - x.rolling(100, min_periods=1).mean()) /
              x.rolling(100, min_periods=1).std().fillna(1)
).fillna(0).clip(-5, 5)

# ── Transaction Frequency ──
df['txn_count_day'] = df.groupby(
    [df['customer_id'], df['transaction_date'].dt.date]
)['transaction_amount'].transform('count')

# ── Category Encoding ──
category_encoder = LabelEncoder()
df['category_encoded'] = category_encoder.fit_transform(
    df['merchant_category'].fillna('other').astype(str)
)
print(f"Merchant categories: {dict(zip(category_encoder.classes_, range(len(category_encoder.classes_))))}")

# ── Channel/Transaction Type Encoding ──
# Use transaction_type which includes UPI, NEFT, IMPS, RTGS, etc.
type_encoder = LabelEncoder()
df['channel_encoded'] = type_encoder.fit_transform(
    df['transaction_type'].fillna('other').astype(str)
)
print(f"Transaction types: {dict(zip(type_encoder.classes_, range(len(type_encoder.classes_))))}")

# ── Feature Set ──
feature_columns = [
    'amount_log', 'amount_zscore', 'hour', 'day_of_week',
    'is_weekend', 'is_night', 'txn_count_day',
    'category_encoded', 'channel_encoded'
]

X = df[feature_columns].astype(np.float32)

# Ground truth labels (for evaluation only — model is unsupervised)
if 'is_fraud' in df.columns:
    y_true = df['is_fraud'].values
    has_labels = True
    print(f"\n✅ Ground truth labels available (is_fraud): {y_true.sum():,} fraudulent transactions")
else:
    y_true = np.zeros(len(df))
    has_labels = False
    print("\nℹ️ No ground truth labels — evaluation will be qualitative only")

print(f"\nFeatures: {feature_columns}")
print(f"X shape: {X.shape}")
```

---

## Cell 5: Model Training

```python
# ============================================================================
# Isolation Forest Training (Unsupervised)
# ============================================================================

# Contamination rate: based on actual fraud rate if available
contamination = float(y_true.mean()) if has_labels and y_true.mean() > 0 else 0.03
print(f"Contamination rate: {contamination:.4f}")

model = IsolationForest(
    n_estimators=200,
    contamination=contamination,
    max_samples='auto',
    max_features=1.0,
    random_state=42,
    n_jobs=-1
)

model.fit(X)

# Predictions
predictions = model.predict(X)  # -1 = anomaly, 1 = normal
scores = model.decision_function(X)  # lower = more anomalous

df['anomaly_pred'] = (predictions == -1).astype(int)
df['anomaly_score'] = scores

print(f"Anomalies detected: {sum(predictions == -1):,} ({sum(predictions == -1)/len(X):.1%})")
print(f"Score range: [{scores.min():.3f}, {scores.max():.3f}]")
```

---

## Cell 6: Evaluation

```python
# ============================================================================
# Evaluate Against Known Fraud Labels (if available)
# ============================================================================

if has_labels:
    precision = precision_score(y_true, df['anomaly_pred'])
    recall = recall_score(y_true, df['anomaly_pred'])
    f1 = f1_score(y_true, df['anomaly_pred'])

    print(f"Precision: {precision:.4f} (of flagged anomalies, how many are real)")
    print(f"Recall:    {recall:.4f} (of real frauds, how many were caught)")
    print(f"F1 Score:  {f1:.4f}")
else:
    precision = recall = f1 = 0.0
    print("No ground truth labels — skipping quantitative evaluation")

# Anomaly score distribution
fig, axes = plt.subplots(1, 2, figsize=(14, 5))

if has_labels:
    axes[0].hist(scores[y_true == 0], bins=50, alpha=0.7, label='Normal', color='blue')
    axes[0].hist(scores[y_true == 1], bins=50, alpha=0.7, label='Fraud', color='red')
    axes[0].legend()
else:
    axes[0].hist(scores, bins=50, edgecolor='black', color='steelblue')

axes[0].set_title('Anomaly Score Distribution')
axes[0].set_xlabel('Decision Function Score (lower = more anomalous)')

# Top anomalous transactions
top_anomalies = df.nsmallest(20, 'anomaly_score')
axes[1].barh(range(min(10, len(top_anomalies))),
             top_anomalies['transaction_amount'].values[:10])
axes[1].set_title('Top 10 Anomalous Transactions by Amount')
axes[1].set_xlabel('Amount (₹)')

plt.tight_layout()
plt.show()

# Show sample anomalies
print("\n── Top 10 Detected Anomalies ──")
anomaly_cols = ['transaction_date', 'transaction_amount', 'transaction_type',
                'merchant_category', 'state', 'anomaly_score']
available_cols = [c for c in anomaly_cols if c in df.columns]
print(top_anomalies[available_cols].head(10).to_string(index=False))
```

---

## Cell 7: ONNX Export

```python
# ============================================================================
# Export to ONNX
# ============================================================================

onnx_model = to_onnx(
    model,
    X[:1].values.astype(np.float32),
    target_opset=13
)

onnx_path = "anomaly_detection_v1.onnx"
with open(onnx_path, "wb") as f:
    f.write(onnx_model.SerializeToString())

file_size_kb = os.path.getsize(onnx_path) / 1024

# Validate
session = ort.InferenceSession(onnx_path)
test_batch = X[:10].values.astype(np.float32)
onnx_results = session.run(None, {session.get_inputs()[0].name: test_batch})

print(f"Model saved: {onnx_path} ({file_size_kb:.1f} KB)")
print(f"ONNX predictions: {onnx_results[0][:10]}")  # labels
print(f"ONNX scores: {onnx_results[1][:10]}")       # decision scores
print(f"✅ ONNX export validated")
```

---

## Cell 8: Download

```python
from google.colab import files
files.download('anomaly_detection_v1.onnx')

print(f"""
MODEL SUMMARY
─────────────
Model:          Isolation Forest (Unsupervised)
File:           anomaly_detection_v1.onnx
Size:           {file_size_kb:.1f} KB
Features:       {len(feature_columns)} ({', '.join(feature_columns)})
Contamination:  {contamination:.4f}
Precision:      {precision:.4f}
Recall:         {recall:.4f}
F1:             {f1:.4f}
GPU Used:       {USE_GPU} (Isolation Forest is CPU-only; GPU reserved for future autoencoder)
Dataset:        belbino/indian-banking-transactions-20192024 (Kaggle)
Destination:    src/VelocityCredit.Infrastructure/AI/Models/

Encoder mappings (MUST match .NET code):
  Merchant categories: {dict(zip(category_encoder.classes_, range(len(category_encoder.classes_))))}
  Transaction types: {dict(zip(type_encoder.classes_, range(len(type_encoder.classes_))))}
""")
```
