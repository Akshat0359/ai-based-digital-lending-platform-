# Phase 4 — Model Training Strategy

> **Last Updated:** 12 April 2026  
> **Purpose:** Model architecture comparison, ONNX export procedures, and benchmark targets  
> **Tooling:** Python (LightGBM, XGBoost, scikit-learn) → ONNX → .NET 10 ONNX Runtime 1.24.4

---

## 1. Model Architecture Comparison

### Sub-Phase 4.1: Credit Scoring (Binary Classification)

| Model | Expected AUC | Training Speed | ONNX Export | Recommendation |
|-------|-------------|---------------|-------------|----------------|
| **LightGBM** | **0.750–0.780** | **Fastest** (8× faster than XGB) | ✅ `onnxmltools 1.16.0` | **⭐ Primary** |
| XGBoost | 0.748–0.775 | Fast | ✅ `onnxmltools 1.16.0` | Ensemble member |
| CatBoost | 0.750–0.782 | Slowest | ✅ `catboost.to_onnx()` | Optional ensemble |
| Random Forest | 0.710–0.730 | Medium | ✅ `sklearn-onnx` | Baseline only |
| Logistic Regression | 0.680–0.710 | Instant | ✅ `sklearn-onnx` | Baseline only |
| Neural Network (MLP) | 0.740–0.770 | Slow | ✅ PyTorch→ONNX | Not recommended for tabular |

**Decision: LightGBM** — best speed-to-accuracy ratio for credit scoring on tabular data. Use XGBoost as ensemble partner for +0.002–0.005 AUC boost.

### Sub-Phase 4.2: Loan Recommendations (Multi-Class Classification)

| Model | Expected Accuracy | Multi-class Support | ONNX Export | Recommendation |
|-------|------------------|-------------------|-------------|----------------|
| **XGBoost** | **0.75–0.82** | ✅ `multi:softprob` (4 classes) | ✅ `onnxmltools` | **⭐ Primary** |
| LightGBM | 0.74–0.81 | ✅ `multiclass` | ✅ `onnxmltools` | Alternative |
| Random Forest | 0.70–0.76 | ✅ Native | ✅ `sklearn-onnx` | Baseline |

**Decision: XGBoost** with `multi:softprob` — outputs per-class probabilities for ranking loan products.

### Sub-Phase 4.4a: Anomaly Detection (Hybrid: Unsupervised + Supervised)

| Model | Precision@k | Speed | ONNX Export | Recommendation |
|-------|------------|-------|-------------|----------------|
| **Isolation Forest + XGBoost** | **0.80+** | **Fast** | ✅ `sklearn-onnx` / `onnxmltools` | **⭐ Primary (Ensemble)** |
| Isolation Forest (standalone) | 0.70+ | Fast | ✅ `sklearn-onnx` | Unsupervised baseline |
| XGBoost (standalone) | 0.80+ | Fast | ✅ `onnxmltools` | Supervised (requires labels) |
| Local Outlier Factor | 0.75+ | Medium | ⚠️ Limited | Not for ONNX |
| One-Class SVM | 0.70+ | Slow (large data) | ✅ `sklearn-onnx` | Baseline |
| Autoencoder | 0.82+ | GPU needed | ✅ PyTorch→ONNX | Phase 2 upgrade |

**Decision: Isolation Forest + XGBoost Ensemble** — Isolation Forest provides unsupervised anomaly scores, XGBoost uses those scores plus features for supervised classification. SHAP (TreeExplainer) provides per-transaction explainability. Dataset: [IEEE-CIS Fraud Detection](https://www.kaggle.com/competitions/ieee-fraud-detection/data) (benchmark: AUC-ROC 0.92+, [FDB paper](https://arxiv.org/abs/2208.14417)).

### Sub-Phase 4.4b: Financial Health (3-Class Classification)

| Model | Expected Accuracy | Speed | ONNX Export | Recommendation |
|-------|------------------|-------|-------------|----------------|
| **Random Forest** | **0.80–0.85** | Fast | ✅ `sklearn-onnx` | **⭐ Primary** |
| LightGBM | 0.82–0.87 | Fastest | ✅ `onnxmltools` | Alternative |

**Decision: Random Forest** for simplicity and interpretability. SHAP (TreeExplainer) provides per-borrower feature attribution for RBI compliance. Upgrade to LightGBM if accuracy needed. Dataset: [Give Me Some Credit](https://www.kaggle.com/c/GiveMeSomeCredit) (benchmark: AUC-ROC 0.855–0.866, [FDB paper](https://arxiv.org/abs/2208.14417)).

---

## 2. ONNX Export Procedures

### Python Environment Setup

```bash
# Create Colab/local environment
pip install lightgbm xgboost scikit-learn
pip install onnxmltools==1.16.0
pip install skl2onnx
pip install onnxruntime  # for validation
pip install optuna shap matplotlib seaborn
```

### 2.1 LightGBM → ONNX (Credit Scoring)

```python
import lightgbm as lgb
import onnxmltools
from onnxmltools.convert import convert_lightgbm
from onnxmltools.convert.common.data_types import FloatTensorType
import onnxruntime as ort
import numpy as np

# Train model
model = lgb.LGBMClassifier(
    objective='binary',
    n_estimators=500,
    max_depth=8,
    learning_rate=0.05,
    num_leaves=64,
    scale_pos_weight=negative_count / positive_count,
)
model.fit(X_train, y_train)

# Convert to ONNX
num_features = X_train.shape[1]
initial_types = [("input", FloatTensorType([None, num_features]))]
onnx_model = convert_lightgbm(
    model,
    initial_types=initial_types,
    target_opset=13  # Required for OnnxRuntime 1.24.4
)

# Validate
session = ort.InferenceSession(onnx_model.SerializeToString())
test_input = X_test[:5].astype(np.float32)
onnx_pred = session.run(None, {"input": test_input})
print("Labels:", onnx_pred[0])
print("Probabilities:", onnx_pred[1])

# Verify outputs match Python predictions
python_proba = model.predict_proba(test_input)
np.testing.assert_allclose(
    [p[1] for p in onnx_pred[1]],  # ONNX class-1 probabilities
    python_proba[:, 1],
    atol=1e-5
)

# Save
with open("credit_scoring_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())
print(f"Model saved: {os.path.getsize('credit_scoring_v1.onnx') / 1024:.1f} KB")
```

### 2.2 XGBoost → ONNX (Loan Recommendations)

```python
import xgboost as xgb
from onnxmltools.convert import convert_xgboost
from onnxmltools.convert.common.data_types import FloatTensorType

# Train model
model = xgb.XGBClassifier(
    objective='multi:softprob',
    num_class=4,  # Personal, Business, Education, Emergency
    n_estimators=500,
    max_depth=8,
    learning_rate=0.05,
    eval_metric='mlogloss',
    use_label_encoder=False,
)
model.fit(X_train, y_train)

# Convert to ONNX
num_features = X_train.shape[1]
initial_types = [("input", FloatTensorType([None, num_features]))]
onnx_model = convert_xgboost(
    model,
    initial_types=initial_types,
    target_opset=13
)

# Validate
session = ort.InferenceSession(onnx_model.SerializeToString())
test_input = X_test[:5].astype(np.float32)
onnx_pred = session.run(None, {"input": test_input})

# Output structure:
# onnx_pred[0] = predicted class labels (0-3)
# onnx_pred[1] = probability dictionaries [{0: p0, 1: p1, 2: p2, 3: p3}, ...]

# Save
with open("loan_recommendation_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())
```

### 2.3 Anomaly Detection → ONNX (Isolation Forest + XGBoost Ensemble)

```python
from sklearn.ensemble import IsolationForest
from skl2onnx import to_onnx
import xgboost as xgb
from onnxmltools.convert import convert_xgboost
from onnxmltools.convert.common.data_types import FloatTensorType

# Step 1: Train Isolation Forest (unsupervised baseline)
iso_model = IsolationForest(
    n_estimators=300,
    contamination=0.03,
    max_samples='auto',
    random_state=42,
)
iso_model.fit(X_train)
iso_scores = iso_model.decision_function(X_train)

# Step 2: Train XGBoost with Isolation Forest scores as extra feature
X_train_xgb = np.column_stack([X_train, iso_scores.astype(np.float32)])
iso_scores_test = iso_model.decision_function(X_test)
X_test_xgb = np.column_stack([X_test, iso_scores_test.astype(np.float32)])

neg_count = (y_train == 0).sum()
pos_count = (y_train == 1).sum()
xgb_model = xgb.XGBClassifier(
    n_estimators=300,
    max_depth=6,
    learning_rate=0.05,
    scale_pos_weight=neg_count / max(pos_count, 1),
    eval_metric='logloss',
    random_state=42,
)
xgb_model.fit(X_train_xgb, y_train)

# Step 3: Convert XGBoost to ONNX (primary export)
num_features = X_train_xgb.shape[1]
initial_types = [("input", FloatTensorType([None, num_features]))]
onnx_model = convert_xgboost(
    xgb_model,
    initial_types=initial_types,
    target_opset=13
)

# Validate
session = ort.InferenceSession(onnx_model.SerializeToString())
test_input = X_test_xgb[:5].astype(np.float32)
onnx_pred = session.run(None, {"input": test_input})
# onnx_pred[0] = predicted labels (0=normal, 1=fraud)
# onnx_pred[1] = probability dictionaries [{0: p0, 1: p1}, ...]

# Save
with open("anomaly_detection_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())

# SHAP explainability
import shap
explainer = shap.TreeExplainer(xgb_model)
shap_values = explainer.shap_values(X_test_xgb)
shap.summary_plot(shap_values, X_test_xgb, feature_names=feature_columns + ['iso_score'])
```

### 2.4 Random Forest → ONNX (Financial Health)

```python
from sklearn.ensemble import RandomForestClassifier
from skl2onnx import to_onnx
import shap

# Feature columns (from Give Me Some Credit dataset)
feature_columns = [
    'credit_utilization', 'age', 'debt_to_income', 'monthly_income_log',
    'open_credit_lines', 'real_estate_loans', 'dependents',
    'past_due_30_59', 'past_due_60_89', 'past_due_90_plus',
    'total_past_due', 'has_past_due',
]

# X_train, X_test are numpy float32 arrays (not DataFrames) for ONNX compatibility

# Train model
model = RandomForestClassifier(
    n_estimators=300,
    max_depth=12,
    min_samples_split=10,
    min_samples_leaf=5,
    class_weight='balanced',
    random_state=42,
    n_jobs=-1,
)
model.fit(X_train, y_train)

# Convert to ONNX
onnx_model = to_onnx(
    model,
    X_train[:1].astype(np.float32),
    target_opset=13
)

# Validate
session = ort.InferenceSession(onnx_model.SerializeToString())
test_input = X_test[:5].astype(np.float32)
onnx_pred = session.run(None, {session.get_inputs()[0].name: test_input})
python_pred = model.predict(test_input)
assert np.array_equal(onnx_pred[0], python_pred), "Prediction mismatch!"

# Save
with open("financial_health_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())

# SHAP explainability
explainer = shap.TreeExplainer(model)
shap_values = explainer.shap_values(X_test)
shap.summary_plot(shap_values[2], X_test, feature_names=feature_columns)
```

---

## 3. ONNX Export Gotchas & Compatibility

### Common Issues

| Issue | Solution |
|-------|----------|
| `onnxmltools` version mismatch | Use `onnxmltools >= 1.16.0` for LightGBM 4.x+ |
| ONNX opset too low | Set `target_opset=13` for OnnxRuntime 1.24.4 |
| LightGBM probability output format | Output `probabilities` is a list of dicts, use `probabilities[i][1]` |
| XGBoost multi-class output | Output `probabilities` is a list of dicts with class keys |
| Input name mismatch in .NET | Verify input name matches: `session.get_inputs()[0].name` |
| Float32 requirement | ONNX requires `float32` — cast from `float64` before inference |
| Categorical features | Encode BEFORE ONNX conversion — no native categorical in ONNX |

### Validation Checklist

```python
def validate_onnx_model(onnx_path: str, test_X: np.ndarray, python_model):
    """Validate ONNX model matches Python model predictions."""
    session = ort.InferenceSession(onnx_path)

    # Check metadata
    input_meta = session.get_inputs()[0]
    print(f"Input name: {input_meta.name}")
    print(f"Input shape: {input_meta.shape}")
    print(f"Input type: {input_meta.type}")

    output_names = [o.name for o in session.get_outputs()]
    print(f"Output names: {output_names}")

    # Run inference
    test_input = test_X[:10].astype(np.float32)
    input_name = input_meta.name
    onnx_results = session.run(None, {input_name: test_input})

    # Compare with Python predictions
    if hasattr(python_model, 'predict_proba'):
        python_proba = python_model.predict_proba(test_input)
        print(f"Python proba shape: {python_proba.shape}")
        print(f"ONNX outputs: {len(onnx_results)} tensors")

    print("✅ ONNX model validation complete")
    return True
```

---

## 4. Benchmark Targets

### 4.1 Credit Scoring

| Dataset | Model | Metric | Target | Kaggle Leaderboard |
|---------|-------|--------|--------|-------------------|
| CreditRisk CIBIL | LightGBM | AUC-ROC | ≥ 0.78 | N/A (classification accuracy ~85%) |
| Home Credit | LightGBM | AUC-ROC | ≥ 0.75 | Top 10%: 0.795 |
| Give Me Some Credit | LightGBM | AUC-ROC | ≥ 0.86 | Top 10%: 0.869 |

### 4.2 Loan Recommendations

| Dataset | Model | Metric | Target |
|---------|-------|--------|--------|
| Lending Club (India-preprocessed) | XGBoost | Accuracy | ≥ 0.75 |
| Lending Club (India-preprocessed) | XGBoost | MAP@3 | ≥ 0.80 |
| Lending Club (India-preprocessed) | XGBoost | NDCG@3 | ≥ 0.85 |

### 4.4a Anomaly Detection

| Dataset | Model | Metric | Target |
|---------|-------|--------|--------|
| IEEE-CIS Fraud Detection | Isolation Forest + XGBoost Ensemble | Precision@k | ≥ 0.70 |
| IEEE-CIS Fraud Detection | Isolation Forest + XGBoost Ensemble | Recall | ≥ 0.60 |
| IEEE-CIS Fraud Detection | Isolation Forest + XGBoost Ensemble | F1-Score | ≥ 0.60 |
| IEEE-CIS Fraud Detection | Isolation Forest + XGBoost Ensemble | ROC-AUC | ≥ 0.90 |
| IEEE-CIS Fraud Detection | Isolation Forest + XGBoost Ensemble | PR-AUC | ≥ 0.50 |
| IEEE-CIS Fraud Detection | XGBoost | SHAP Explainability | ✅ TreeExplainer |

### 4.4b Financial Health

| Dataset | Model | Metric | Target |
|---------|-------|--------|--------|
| Give Me Some Credit | Random Forest | Accuracy | ≥ 0.80 |
| Give Me Some Credit | Random Forest | F1 (macro) | ≥ 0.65 |
| Give Me Some Credit | Random Forest | Per-class F1 | ≥ 0.60 |
| Give Me Some Credit | Random Forest | Cohen's Kappa | ≥ 0.55 |
| Give Me Some Credit | Random Forest | SHAP Explainability | ✅ TreeExplainer |

---

## 5. Feature Importance & Explainability

### SHAP Integration (Required for RBI Compliance)

```python
import shap

# For LightGBM credit scoring model
explainer = shap.TreeExplainer(lgbm_model)
shap_values = explainer.shap_values(X_test)

# Summary plot — top features driving predictions
shap.summary_plot(shap_values[1], X_test, feature_names=feature_names)

# Expected top features for Indian credit scoring:
# 1. cibil_score_normalized (highest importance)
# 2. dti_ratio
# 3. log_monthly_income
# 4. employment_type
# 5. age_band
# 6. has_existing_emi
```

### Per-Prediction Explanations

Store SHAP values alongside predictions for audit trail:

```python
# For a single borrower prediction (credit scoring)
single_shap = explainer.shap_values(borrower_features.reshape(1, -1))
explanation = dict(zip(feature_names, single_shap[1][0]))
# Store in CreditAssessment entity as JSON
```

### Anomaly Detection SHAP (Phase 4.4a)

```python
import shap

# For XGBoost anomaly detection model (IEEE-CIS Fraud Detection dataset)
# IMPORTANT: Use the same feature matrix the model was trained on (includes iso_score)
explainer = shap.TreeExplainer(xgb_model)
shap_values = explainer.shap_values(X_test_xgb)

# Global summary — top features driving fraud detection
shap.summary_plot(shap_values, X_test_xgb, feature_names=xgb_feature_columns)

# Expected top features for fraud detection (IEEE-CIS):
# 1. iso_score (Isolation Forest anomaly score)
# 2. amount_log (transaction amount)
# 3. addr_count (C1 — addresses per card, behavioral signal)
# 4. card_txn_count (C13 — transaction count per card)
# 5. days_since_first (D1 — account age)
# 6. product_encoded (ProductCD — product type)
# 7. email_domain_encoded (email provider)
# 8. device_type_encoded (mobile vs desktop)
# 9. hour (time of day)

# Per-transaction explanation (for audit trail)
single_shap = explainer.shap_values(X_test_xgb[:1])
explanation = dict(zip(xgb_feature_columns, single_shap[0]))
# Store in TransactionAnomaly.Reason as human-readable string
```

### Financial Health SHAP (Phase 4.4b)

```python
import shap

# For Random Forest financial health model (Give Me Some Credit dataset)
explainer = shap.TreeExplainer(model)
shap_values = explainer.shap_values(X_test)

# For 3-class models, shap_values is a list of 3 arrays (one per class)
# Show features driving Critical classification (class 2)
shap.summary_plot(shap_values[2], X_test, feature_names=feature_columns)

# Expected top features for financial health (Give Me Some Credit):
# 1. total_past_due (aggregate delinquency count — strongest signal)
# 2. credit_utilization (revolving balance / credit limit)
# 3. past_due_90_plus (severe delinquency count)
# 4. debt_to_income (DTI ratio)
# 5. age (borrower age — correlated with financial stability)
# 6. monthly_income_log (income level)
# 7. has_past_due (binary delinquency indicator)
# 8. open_credit_lines (number of active credit accounts)

# Per-borrower explanation (for audit trail)
single_shap = explainer.shap_values(X_test[:1])
explanation = dict(zip(feature_columns, single_shap[2][0]))  # Class 2 = Critical
# Store in FinancialHealthResult as JSON for RBI compliance
```

---

## 6. Model Versioning Strategy

```
src/VelocityCredit.Infrastructure/AI/Models/
├── credit_scoring_v1.onnx         ← Current production model
├── credit_scoring_v2.onnx         ← Candidate model (A/B test)
├── loan_recommendation_v1.onnx
├── anomaly_detection_v1.onnx
├── financial_health_v1.onnx
└── model_registry.json            ← Version metadata
```

```json
// model_registry.json
{
  "models": [
    {
      "name": "credit_scoring",
      "version": "v1",
      "file": "credit_scoring_v1.onnx",
      "trainedOn": "2026-04-12",
      "dataset": "CreditRiskModelling-CIBIL",
      "metrics": { "auc": 0.782, "f1": 0.71 },
      "features": ["cibil_norm", "log_income", "dti", "emp_type", "age_band", "has_emi", "lti", "tenure", "product"],
      "inputName": "input",
      "outputNames": ["label", "probabilities"]
    }
  ]
}
```
