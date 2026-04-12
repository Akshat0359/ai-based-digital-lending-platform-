# Colab Notebook: Phase 4.4a — Spending Anomaly Detection

> **Google Colab Notebook Outline**  
> **Last Updated:** 12 April 2026  
> **Output:** `anomaly_detection_v1.onnx`

---

## Cell 1: Environment Setup

```python
# ============================================================================
# Phase 4.4a — Spending Anomaly Detection
# Velocity Credit — India-based Digital Lending Platform
# ============================================================================
# Output: anomaly_detection_v1.onnx
# Model: Isolation Forest (Unsupervised)
# Dataset: Indian Banking Transactions 2019-2024 (Kaggle)
# ============================================================================

!pip install -q scikit-learn
!pip install -q skl2onnx onnxruntime
!pip install -q matplotlib seaborn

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

## Cell 2: Dataset Download

```python
# ============================================================================
# Download Indian Banking Transactions Dataset
# ============================================================================

# Option A: Kaggle API
# !kaggle datasets download -d belbino/indian-banking-transactions-20192024
# !unzip -q indian-banking-transactions-20192024.zip

# Option B: Synthetic data generation (for testing)
np.random.seed(42)
n_records = 100000

# Generate realistic Indian transaction data
df = pd.DataFrame({
    'timestamp': pd.date_range('2019-01-01', periods=n_records, freq='15min'),
    'amount': np.concatenate([
        np.random.lognormal(7, 1.5, n_records - 500),  # Normal transactions (₹100-₹50,000)
        np.random.lognormal(10, 1.0, 500)  # Anomalous (₹20,000-₹5,00,000)
    ]),
    'channel': np.random.choice(
        ['UPI', 'NEFT', 'IMPS', 'RTGS', 'Card', 'Cash'],
        n_records, p=[0.45, 0.20, 0.12, 0.03, 0.15, 0.05]
    ),
    'category': np.random.choice(
        ['grocery', 'food_dining', 'utilities', 'transport', 'entertainment',
         'shopping', 'health', 'education', 'rent', 'emi', 'transfer', 'other'],
        n_records, p=[0.15, 0.12, 0.10, 0.10, 0.08, 0.12, 0.05, 0.03, 0.08, 0.07, 0.05, 0.05]
    ),
    'is_fraud': np.concatenate([np.zeros(n_records - 500), np.ones(500)]).astype(int)
})

np.random.shuffle(df.values)  # Shuffle
df['timestamp'] = pd.date_range('2019-01-01', periods=n_records, freq='15min')

print(f"Dataset: {df.shape}")
print(f"Fraud rate: {df['is_fraud'].mean():.2%}")
print(f"Channel distribution:\n{df['channel'].value_counts()}")
```

---

## Cell 3: Feature Engineering

```python
# ============================================================================
# Feature Engineering — Transaction-Level
# ============================================================================

# Time features
df['hour'] = df['timestamp'].dt.hour
df['day_of_week'] = df['timestamp'].dt.dayofweek
df['is_weekend'] = (df['day_of_week'] >= 5).astype(int)
df['is_night'] = ((df['hour'] >= 22) | (df['hour'] <= 5)).astype(int)

# Amount features (rolling statistics)
df['amount_log'] = np.log1p(df['amount'])
df['amount_zscore'] = (df['amount'] - df['amount'].rolling(100, min_periods=1).mean()) / \
                       df['amount'].rolling(100, min_periods=1).std().fillna(1)
df['amount_zscore'] = df['amount_zscore'].fillna(0).clip(-5, 5)

# Transaction frequency
df['txn_count_day'] = df.groupby(df['timestamp'].dt.date)['amount'].transform('count')

# Category encoding
category_encoder = LabelEncoder()
df['category_encoded'] = category_encoder.fit_transform(df['category'])

# Channel encoding
channel_encoder = LabelEncoder()
df['channel_encoded'] = channel_encoder.fit_transform(df['channel'])

# Feature set
feature_columns = [
    'amount_log', 'amount_zscore', 'hour', 'day_of_week',
    'is_weekend', 'is_night', 'txn_count_day',
    'category_encoded', 'channel_encoded'
]

X = df[feature_columns].astype(np.float32)
y_true = df['is_fraud'].values  # For evaluation only — model is unsupervised

print(f"Features: {feature_columns}")
print(f"X shape: {X.shape}")
```

---

## Cell 4: Model Training

```python
# ============================================================================
# Isolation Forest Training (Unsupervised)
# ============================================================================

# Train on all data (unsupervised — no labels used for training)
model = IsolationForest(
    n_estimators=200,
    contamination=0.03,  # Expected ~3% anomaly rate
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

## Cell 5: Evaluation (Using Fraud Labels as Ground Truth)

```python
# ============================================================================
# Evaluate Against Known Fraud Labels
# ============================================================================

precision = precision_score(y_true, df['anomaly_pred'])
recall = recall_score(y_true, df['anomaly_pred'])
f1 = f1_score(y_true, df['anomaly_pred'])

print(f"Precision: {precision:.4f} (of flagged anomalies, how many are real)")
print(f"Recall:    {recall:.4f} (of real frauds, how many were caught)")
print(f"F1 Score:  {f1:.4f}")

# Anomaly score distribution
fig, axes = plt.subplots(1, 2, figsize=(14, 5))

axes[0].hist(scores[y_true == 0], bins=50, alpha=0.7, label='Normal', color='blue')
axes[0].hist(scores[y_true == 1], bins=50, alpha=0.7, label='Fraud', color='red')
axes[0].set_title('Anomaly Score Distribution')
axes[0].set_xlabel('Decision Function Score (lower = more anomalous)')
axes[0].legend()

# Top anomalies
top_anomalies = df.nlargest(20, 'anomaly_pred').nsmallest(20, 'anomaly_score')
axes[1].barh(range(min(10, len(top_anomalies))),
             top_anomalies['amount'].values[:10])
axes[1].set_title('Top 10 Anomalous Transactions by Amount')
axes[1].set_xlabel('Amount (₹)')

plt.tight_layout()
plt.show()
```

---

## Cell 6: ONNX Export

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

## Cell 7: Download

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
Contamination:  3%
Precision:      {precision:.4f}
Recall:         {recall:.4f}
F1:             {f1:.4f}
Destination:    src/VelocityCredit.Infrastructure/AI/Models/
""")
```
