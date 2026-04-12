# Phase 4.2 — Loan Product Recommendations

> **Last Updated:** 12 April 2026  
> **Objective:** Recommend the best loan product(s) for a borrower based on their profile  
> **Model:** XGBoost multi-class classifier → ONNX → .NET 10 ONNX Runtime

---

## 1. Dataset Recommendations

### Primary Dataset: Lending Club Loan Data

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/datasets/wordsforthewise/lending-club](https://www.kaggle.com/datasets/wordsforthewise/lending-club) |
| **Records** | 2.26 million |
| **Origin** | US (requires India preprocessing — see `05-DatasetPreprocessing.md`) |
| **Key Features** | `purpose`, `loan_amnt`, `int_rate`, `annual_inc`, `dti`, `grade`, `emp_length` |

**Why This Dataset:**
- Massive scale (2.2M records) for robust multi-class training
- Has `purpose` field that maps to our `LoanProductType` enum
- Rich borrower financial features (income, DTI, employment length)
- Loan outcome data (paid/defaulted) for outcome-aware recommendations

### Supplementary: CreditRiskModelling CIBIL Dataset

Same dataset from Phase 4.1 — use the credit profile features for multi-label recommendation (which product types suit this borrower profile based on their CIBIL history).

---

## 2. Purpose-to-LoanProductType Mapping

The Lending Club `purpose` field must be mapped to the `LoanProductType` enum:

```
LoanProductType enum (LoanProductType.cs):
    Personal  = 0
    Business  = 1
    Education = 2
    Emergency = 3
```

| Lending Club `purpose` | VelocityCredit `LoanProductType` |
|----------------------|--------------------------------|
| `debt_consolidation` | `Personal (0)` |
| `credit_card` | `Personal (0)` |
| `home_improvement` | `Personal (0)` |
| `major_purchase` | `Personal (0)` |
| `car` | `Personal (0)` |
| `vacation` | `Personal (0)` |
| `wedding` | `Personal (0)` |
| `moving` | `Personal (0)` |
| `small_business` | `Business (1)` |
| `renewable_energy` | `Business (1)` |
| `educational` | `Education (2)` |
| `medical` | `Emergency (3)` |
| `other` | `Personal (0)` (default) |

---

## 3. India Preprocessing Required

All Lending Club data requires transformation (detailed in `05-DatasetPreprocessing.md`):

| Field | US Value | India Transformation |
|-------|---------|---------------------|
| `loan_amnt` | USD | × 20 (PPP) → clamp to product type range |
| `annual_inc` | USD | × 20 / 12 → Indian MonthlyIncome (₹) |
| `int_rate` | 5–36% | clamp to 10–24% (Indian NBFC range) |
| `grade` (A–G) | FICO proxy | Map to CIBIL bands (300–900) |
| `dti` | US context | Recalculate with scaled EMI/income |
| `emp_length` | US format | Map to EmploymentType enum |

### Product Amount Ranges (from `LoanProduct.cs` design)

| LoanProductType | MinAmount (₹) | MaxAmount (₹) |
|----------------|--------------|--------------|
| Personal | 50,000 | 25,00,000 |
| Business | 1,00,000 | 50,00,000 |
| Education | 1,00,000 | 20,00,000 |
| Emergency | 10,000 | 5,00,000 |

---

## 4. Model Architecture

### Recommended: XGBoost Multi-Class Classifier

```python
import xgboost as xgb

model = xgb.XGBClassifier(
    objective='multi:softprob',  # outputs probability per class
    num_class=4,                  # Personal, Business, Education, Emergency
    n_estimators=500,
    max_depth=8,
    learning_rate=0.05,
    subsample=0.8,
    colsample_bytree=0.8,
    eval_metric='mlogloss',
    use_label_encoder=False
)
```

**Why XGBoost for recommendations (not LightGBM):**
- Multi-class `softprob` output gives per-product probabilities → rank products
- Stable, well-tested multi-class support
- Can act as a "learned eligibility scorer" complementing the rule-based `LoanProduct.IsEligible()`

### Alternative: Content-Based Filtering

For a simpler approach, compute cosine similarity between borrower features and product eligibility vectors:

```python
import numpy as np

def compute_product_scores(borrower_features, product_eligibility_vectors):
    """
    borrower_features: [cibil_norm, income_norm, dti, age_norm, emp_type]
    product_eligibility_vectors: matrix of ideal feature ranges per product
    """
    scores = np.dot(product_eligibility_vectors, borrower_features)
    return scores / np.linalg.norm(scores)  # normalize to probabilities
```

### Feature Engineering

```python
features = {
    'cibil_score_normalized': cibil / 900.0,
    'log_monthly_income': np.log1p(monthly_income),
    'dti_ratio': dti,
    'employment_type_encoded': one_hot(employment_type, 6),  # 6 enum values
    'age_normalized': age / 65.0,
    'loan_amount_requested': np.log1p(loan_amount),
    'tenure_requested': tenure_months / 60.0,
    'has_existing_emi': int(existing_emi > 0),
    'income_tier': categorize_income(monthly_income),  # Low/Mid/High/VeryHigh
}
```

---

## 5. ONNX Export

```python
from onnxmltools.convert import convert_xgboost
from onnxmltools.convert.common.data_types import FloatTensorType

initial_types = [("input", FloatTensorType([None, num_features]))]
onnx_model = convert_xgboost(
    xgb_model,
    initial_types=initial_types,
    target_opset=13
)

# Save
with open("loan_recommendation_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())
```

**ONNX Output Structure:**
- `label` → predicted class (0–3, maps to LoanProductType enum)
- `probabilities` → per-class probabilities [P(Personal), P(Business), P(Education), P(Emergency)]
- Use probabilities to rank products, not just the top prediction

---

## 6. Evaluation Metrics

| Metric | Target | Description |
|--------|--------|-------------|
| **Accuracy** | ≥ 0.75 | Overall classification accuracy |
| **MAP@3** | ≥ 0.80 | Mean Average Precision at top-3 recommendations |
| **NDCG@3** | ≥ 0.85 | Normalized Discounted Cumulative Gain |
| **Per-class F1** | ≥ 0.65 | F1-score for each product type |

---

## 7. .NET Integration

### Interface

```csharp
// src/VelocityCredit.Application/Abstractions/AI/ILoanRecommendationService.cs
public interface ILoanRecommendationService
{
    /// <summary>
    /// Returns ranked loan product recommendations for a borrower.
    /// Each recommendation includes probability score and eligibility reasons.
    /// </summary>
    Task<List<LoanRecommendation>> GetRecommendationsAsync(
        BorrowerProfile profile,
        CancellationToken cancellationToken = default);
}

public record BorrowerProfile(
    int CibilScore,
    decimal MonthlyIncome,
    decimal DtiRatio,
    EmploymentType EmploymentType,
    int Age,
    decimal RequestedAmount,
    int RequestedTenure,
    bool HasExistingEmi
);

public record LoanRecommendation(
    LoanProductType ProductType,
    float ConfidenceScore,           // 0.0 to 1.0
    bool IsEligible,                 // from LoanProduct.IsEligible()
    List<string> EligibilityReasons  // from LoanProduct.IsEligible()
);
```

### Integration with Existing Product Eligibility

The recommendation service should **complement** (not replace) the existing `LoanProduct.IsEligible()` method:

```csharp
// In handler:
var aiRecommendations = await _recommendationService.GetRecommendationsAsync(profile, ct);
var activeProducts = await _unitOfWork.LoanProducts.GetActiveAsync(ct);

var enrichedRecommendations = aiRecommendations.Select(rec =>
{
    var product = activeProducts.FirstOrDefault(p => p.Type == rec.ProductType);
    if (product is null)
        return rec with { IsEligible = false };

    var (isEligible, reasons) = product.IsEligible(borrower);
    return rec with { IsEligible = isEligible, EligibilityReasons = reasons };
}).OrderByDescending(r => r.IsEligible)
  .ThenByDescending(r => r.ConfidenceScore)
  .ToList();
```

This ensures AI recommendations are filtered through existing business rules.
