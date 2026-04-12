# Phase 4.1 — Credit Scoring (Default Prediction)

> **Last Updated:** 12 April 2026  
> **Objective:** Predict loan default probability for borrowers applying through Velocity Credit  
> **Model:** LightGBM binary classifier → ONNX → .NET 10 ONNX Runtime

---

## 1. Dataset Recommendations

### Primary Dataset: CreditRiskModelling — CIBIL Dataset (Kaggle)

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/datasets/heydido/creditriskmodelling-cibil-dataset](https://www.kaggle.com/datasets/heydido/creditriskmodelling-cibil-dataset) |
| **Records** | ~50,000 |
| **Origin** | India-native (CIBIL bureau data) |
| **Target** | `Approved_Flag` — P1 (best) to P4 (worst risk tier) |
| **License** | CC0: Public Domain |
| **Format** | `.xlsx` (Excel) — requires `openpyxl` to read in Python |

**Dataset Files (after download and unzip):**
- `case_study1.xlsx` — Primary dataset with CIBIL credit features and risk labels
- `case_study2.xlsx` — Supplementary dataset (additional borrower profiles)
- `features_target_description.xlsx` — Data dictionary with feature descriptions and target variable explanation

> **Important:** This dataset is in **Excel (.xlsx) format**, not CSV. Use `pd.read_excel('case_study1.xlsx', engine='openpyxl')` to load it. Install `openpyxl` via `pip install openpyxl`.

**Key Features:**
- `Credit_Score` — CIBIL score (300–900) → maps directly to `Borrower.CibilScore`
- `Total_TL`, `Tot_Active_TL`, `Tot_Closed_TL` — credit trade line history
- `CC_TL`, `PL_TL`, `Home_TL`, `Gold_TL` — product-specific credit lines
- `Age_Oldest_TL`, `Age_Newest_TL` — credit history maturity
- `Approved_Flag` — risk classification (P1=low risk → P4=high risk)

**Why This Dataset:**
- Already in India context — no currency conversion needed
- CIBIL score range (300–900) matches `Borrower.CibilScore` exactly
- Risk tier (P1–P4) maps naturally to binary classification (P1-P2 = non-default, P3-P4 = default)

### Supplementary Dataset: Loan Approval Dataset (Jayapriya)

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/datasets/jayapriyadatascience/loan-dataset](https://www.kaggle.com/datasets/jayapriyadatascience/loan-dataset) |
| **Records** | ~30,000 |
| **Origin** | India-context |
| **Target** | `loan_status` (Approved/Rejected) |

**Key Features:**
- `cibil_score`, `income_annum`, `loan_amount`, `loan_term`
- `no_of_dependents`, `education`, `self_employed`
- `residential_assets_value`, `commercial_assets_value`, `luxury_assets_value`

### Supplementary Dataset: Home Credit Default Risk

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/competitions/home-credit-default-risk](https://www.kaggle.com/competitions/home-credit-default-risk) |
| **Records** | 307,511 |
| **Target** | `TARGET` (0=repaid, 1=defaulted) |
| **Notes** | Requires full India preprocessing pipeline (see `05-DatasetPreprocessing.md`) |

### Supplementary Dataset: Give Me Some Credit

| Property | Value |
|----------|-------|
| **Source** | [kaggle.com/c/GiveMeSomeCredit](https://www.kaggle.com/c/GiveMeSomeCredit) |
| **Records** | 150,000 |
| **Target** | `SeriousDlqin2yrs` (1=90 days past due within 2 years) |
| **Notes** | US data — needs FICO→CIBIL and currency conversion |

---

## 2. Feature-to-Entity Mapping

| Dataset Feature | Borrower Entity Field | File Reference |
|----------------|----------------------|----------------|
| `Credit_Score` / `cibil_score` | `Borrower.CibilScore` (int?, 300–900) | `Borrower.cs:57` |
| `income_annum` / 12 | `Borrower.MonthlyIncome` (decimal) | `Borrower.cs:52` |
| `self_employed` → enum | `Borrower.EmploymentType` (EmploymentType enum) | `Borrower.cs:49`, `EmploymentType.cs:4-12` |
| `existing_emi` | `Borrower.ExistingEmiAmount` (decimal) | `Borrower.cs:53` |
| Derived from `DateOfBirth` | `Borrower.GetAge()` (int, leap-safe) | `Borrower.cs:121-129` |
| `loan_amount` | `LoanApplication.RequestedAmount` (decimal) | `LoanApplication.cs:20` |
| `loan_term` | `LoanApplication.RequestedTenureMonths` (int) | `LoanApplication.cs:21` |
| DTI = (existing_emi + proposed_emi) / income | `LoanProduct.IsDtiAcceptable(decimal)` | `LoanProduct.cs:101-102` |

---

## 3. Model Architecture

### Recommended: LightGBM Binary Classifier

**Why LightGBM over alternatives:**

| Model | AUC (Home Credit benchmark) | Training Speed | ONNX Support |
|-------|---------------------------|---------------|-------------|
| **LightGBM** | **0.7505** | **Fastest** | ✅ `onnxmltools 1.16.0` |
| XGBoost | 0.7500 | Fast | ✅ `onnxmltools 1.16.0` |
| CatBoost | 0.7509 | Slowest | ✅ `catboost.to_onnx()` |
| Random Forest | ~0.720 | Medium | ✅ `sklearn-onnx` |

- LightGBM trains 8× faster than XGBoost on large datasets
- Leaf-wise tree growth → better AUC on imbalanced credit data
- Handles categorical features natively (EmploymentType, product type)
- Excellent ONNX export support via `onnxmltools 1.16.0`

### Feature Engineering

```python
# Features to engineer for model training:
features = {
    'cibil_score_normalized': borrower.cibil_score / 900.0,
    'log_monthly_income': np.log1p(borrower.monthly_income),
    'dti_ratio': (borrower.existing_emi + proposed_emi) / borrower.monthly_income,
    'employment_type': borrower.employment_type,  # categorical: 0-5
    'age_band': categorize_age(borrower.age),       # 18-25, 26-35, 36-45, 46-55, 56-65
    'cibil_decile': borrower.cibil_score // 100,    # integer bucket
    'has_existing_emi': 1 if borrower.existing_emi > 0 else 0,
    'loan_to_income_ratio': loan_amount / (borrower.monthly_income * 12),
    'tenure_months': loan_tenure,
    'product_type': loan_product_type,  # 0-3 (Personal/Business/Education/Emergency)
}
```

### Hyperparameter Search Space

```python
# Optuna search space for LightGBM
params = {
    'objective': 'binary',
    'metric': 'auc',
    'n_estimators': trial.suggest_int('n_estimators', 100, 1000),
    'max_depth': trial.suggest_int('max_depth', 3, 12),
    'learning_rate': trial.suggest_float('learning_rate', 0.01, 0.3, log=True),
    'num_leaves': trial.suggest_int('num_leaves', 20, 200),
    'min_child_samples': trial.suggest_int('min_child_samples', 10, 100),
    'subsample': trial.suggest_float('subsample', 0.6, 1.0),
    'colsample_bytree': trial.suggest_float('colsample_bytree', 0.6, 1.0),
    'reg_alpha': trial.suggest_float('reg_alpha', 1e-8, 10.0, log=True),
    'reg_lambda': trial.suggest_float('reg_lambda', 1e-8, 10.0, log=True),
    'scale_pos_weight': negative_count / positive_count,  # handle imbalance
}
```

---

## 4. ONNX Export

```python
import onnxmltools
from onnxmltools.convert import convert_lightgbm
from onnxmltools.convert.common.data_types import FloatTensorType

# After training LightGBM model
initial_types = [("input", FloatTensorType([None, num_features]))]
onnx_model = convert_lightgbm(
    lgbm_model,
    initial_types=initial_types,
    target_opset=13  # Required for .NET ONNX Runtime 1.24.4
)

# Validate and save
import onnxruntime as ort
session = ort.InferenceSession(onnx_model.SerializeToString())
print("Input:", session.get_inputs()[0].name, session.get_inputs()[0].shape)
print("Outputs:", [o.name for o in session.get_outputs()])

# Save to file
with open("credit_scoring_v1.onnx", "wb") as f:
    f.write(onnx_model.SerializeToString())
```

**ONNX Gotchas:**
- LightGBM classifier output has two nodes: `label` (predicted class) and `probabilities` (dict of class→probability)
- Use `probabilities[1]` for default probability in .NET
- Must use opset ≥ 13 for `Microsoft.ML.OnnxRuntime 1.24.4`
- `onnxmltools ≥ 1.16.0` required for latest LightGBM versions

---

## 5. Evaluation Metrics

| Metric | Target | Why |
|--------|--------|-----|
| **AUC-ROC** | ≥ 0.78 (CIBIL dataset) | Primary metric for imbalanced credit data |
| **Precision** | ≥ 0.70 | Minimize false positives (don't wrongly reject good borrowers) |
| **Recall** | ≥ 0.65 | Catch actual defaulters |
| **F1-Score** | ≥ 0.67 | Balanced measure |
| **SHAP explainability** | Required | For RBI compliance and borrower transparency |

### Cross-Validation Strategy
- **StratifiedKFold** with k=5 (preserves class balance)
- Report mean ± std for all metrics across folds
- Use **Optuna** with 50–100 trials for hyperparameter optimization

---

## 6. .NET Integration

### Interface (Application Layer)

```csharp
// src/VelocityCredit.Application/Abstractions/AI/ICreditScoringService.cs
public interface ICreditScoringService
{
    /// <summary>
    /// Predicts the probability that a borrower will default on a loan.
    /// Returns value between 0.0 (no risk) and 1.0 (certain default).
    /// </summary>
    Task<CreditScoreResult> PredictDefaultProbabilityAsync(
        CreditScoringFeatures features,
        CancellationToken cancellationToken = default);
}

public record CreditScoringFeatures(
    int CibilScore,              // from Borrower.CibilScore (300-900)
    decimal MonthlyIncome,       // from Borrower.MonthlyIncome
    decimal DtiRatio,            // (ExistingEmiAmount + proposedEmi) / MonthlyIncome
    EmploymentType EmploymentType,// from Borrower.EmploymentType
    int AgeBand,                 // derived from Borrower.GetAge()
    bool HasExistingEmi,         // Borrower.ExistingEmiAmount > 0
    decimal LoanToIncomeRatio,   // RequestedAmount / (MonthlyIncome * 12)
    int TenureMonths,            // from LoanApplication.RequestedTenureMonths
    LoanProductType ProductType  // from LoanProduct.Type
);

public record CreditScoreResult(
    float DefaultProbability,     // 0.0 to 1.0
    string RiskCategory,          // "Low", "Medium", "High", "VeryHigh"
    Dictionary<string, float> FeatureImportance  // SHAP-like explanations
);
```

### Implementation (Infrastructure Layer)

See `07-DotNetIntegration.md` for the full `OnnxCreditScoringService` implementation.

### MediatR Handler

```csharp
// src/VelocityCredit.Application/AI/Queries/GetCreditScore/GetCreditScoreQueryHandler.cs
public class GetCreditScoreQueryHandler
    : IRequestHandler<GetCreditScoreQuery, Result<CreditScoreResult>>
{
    private readonly ICreditScoringService _scoringService;
    private readonly IUnitOfWork _unitOfWork;

    public async Task<Result<CreditScoreResult>> Handle(
        GetCreditScoreQuery request, CancellationToken ct)
    {
        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(request.BorrowerId, ct);
        if (borrower is null)
            return Result<CreditScoreResult>.Failure("Borrower not found.");

        var product = await _unitOfWork.LoanProducts.GetByIdAsync(request.LoanProductId, ct);

        var features = new CreditScoringFeatures(
            CibilScore: borrower.CibilScore ?? 0,
            MonthlyIncome: borrower.MonthlyIncome,
            DtiRatio: borrower.MonthlyIncome > 0
                ? (borrower.ExistingEmiAmount + request.ProposedEmi) / borrower.MonthlyIncome
                : 1.0m,
            EmploymentType: borrower.EmploymentType,
            AgeBand: CategorizeAge(borrower.GetAge()),
            HasExistingEmi: borrower.ExistingEmiAmount > 0,
            LoanToIncomeRatio: borrower.MonthlyIncome > 0
                ? request.LoanAmount / (borrower.MonthlyIncome * 12)
                : 10.0m,
            TenureMonths: request.TenureMonths,
            ProductType: product?.Type ?? LoanProductType.Personal
        );

        var result = await _scoringService.PredictDefaultProbabilityAsync(features, ct);
        return Result<CreditScoreResult>.Success(result);
    }
}
```

---

## 7. Integration with Existing LoanApplication Flow

The existing `LoanApplication.CreditAssessmentId` (line 54 of `LoanApplication.cs`) is the Phase 4 placeholder:

```csharp
// ── Phase 4 Placeholder ───────────────────────────────────────────────────
public Guid? CreditAssessmentId { get; set; }
```

**Flow:**
1. Borrower submits loan application (existing `Submit()` method)
2. **NEW:** Before/during review, invoke `GetCreditScoreQuery`
3. **NEW:** Store result in a new `CreditAssessment` entity
4. **NEW:** Link via `LoanApplication.CreditAssessmentId`
5. Admin reviews application with AI credit score displayed alongside manual review

This is a **non-breaking** addition — the field already exists and is nullable.
