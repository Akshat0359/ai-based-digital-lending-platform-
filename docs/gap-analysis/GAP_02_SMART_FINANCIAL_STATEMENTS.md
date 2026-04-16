# GAP 02 — Smart Financial Statement Generation

> **Priority:** 🔴 Critical — Generator logic is complete, but the pipeline that feeds it is broken  
> **Requirement:** "Generate smart financial statements (income, expenses, savings)"  
> **Current Status:** `FinancialStatementGenerator` is fully implemented and tested. The gap is the broken upstream pipeline (see [GAP_01](./GAP_01_TRANSACTION_LOG_ANALYZER.md)) and missing downstream connections to AI services.

---

## 1. What Is Already Built

### 1.1 Financial Statement Generator — ✅ Fully Implemented

**File:** `src/VelocityCredit.Domain/Entities/Analytics/FinancialStatementGenerator.cs` (206 lines)

| Feature | Method | Details |
|---------|--------|---------|
| Create new statement | `Generate(transactions, userId, borrowerId, transactionLogId)` | Factory method that creates a complete `FinancialStatement` from a list of `TransactionRecord` entities |
| Recalculate existing statement | `Regenerate(statement, transactions)` | Re-derives all fields when user overrides categories |
| Period Detection | internal | `PeriodStart` / `PeriodEnd` from min/max transaction dates |
| Income / Expense Totals | internal | Sums credit vs debit amounts; excludes `"Transfer"` category |
| Net Savings & Savings Rate | internal | `NetSavings = TotalIncome - TotalExpenses`; `SavingsRate = (NetSavings / TotalIncome) × 100` |
| Monthly Averages | internal | `AverageMonthlyIncome`, `AverageMonthlyExpenses` based on distinct months |
| Category Breakdowns | internal | `IncomeBreakdown` (JSON dict), `ExpenseBreakdown` (JSON dict) grouped by category |
| Monthly Trends | internal | JSON array of `{ month, income, expense }` entries |
| Top 5 Expense Categories | internal | `TopExpenseCategories` (JSON) — top 5 by total amount |
| Recurring Expense Total | internal | Sum of amounts where `IsRecurring == true` |
| Income Stability Score | internal | Coefficient of variation (`stddev / mean`) inverted to 0-100 scale; requires ≥ 3 months of data |

### 1.2 Query Handlers — ✅ All Working

| Handler | File | Endpoint |
|---------|------|----------|
| `GetFinancialStatementQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetFinancialStatementQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/statement` |
| `GetIncomeAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetIncomeAnalysisQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/income` |
| `GetExpenseAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetExpenseAnalysisQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/expenses` |
| `GetSavingsAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetSavingsAnalysisQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/savings` |

### 1.3 DTOs — ✅ Complete

**File:** `src/VelocityCredit.Contracts/Analytics/AnalyticsContracts.cs`

- `FinancialStatementDto` — Full statement with all fields
- `IncomeAnalysisDto` — Income breakdown, stability score, monthly trend
- `ExpenseAnalysisDto` — Expense breakdown, top categories, recurring total
- `SavingsAnalysisDto` — Net savings, rate, savings rate category (Excellent/Good/Fair/Low/Negative)

### 1.4 Category Override — ✅ Working

**File:** `src/VelocityCredit.Application/Analytics/Handlers/OverrideCategoryCommandHandler.cs`

Users can override auto-categorized transactions (e.g., re-classify a "Transfer" as "Salary Income"). The override is stored on `TransactionRecord.UserCategoryOverride`.

**Gap:** After a category override, `FinancialStatementGenerator.Regenerate()` is **not automatically called**. The financial statement becomes stale until someone triggers regeneration.

---

# GAP 02 — Smart Financial Statement Generation

> **Priority:** 🔴 Critical — Generator logic is complete, but the pipeline that feeds it is broken  
> **Requirement:** "Generate smart financial statements (income, expenses, savings)"  
> **Current Status:** `FinancialStatementGenerator` is fully implemented and tested. The gap is the broken upstream pipeline (see [GAP_01](./GAP_01_TRANSACTION_LOG_ANALYZER.md)) and missing downstream connections to AI services. Additionally, the generator should be enhanced to leverage the new **GPT-based expanded 30-category taxonomy** (see [GAP_01 §2A](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a--gpt-based-transaction-categorization-direct-approach)) for richer breakdowns and more accurate financial health indicators.

---

## 1. What Is Already Built

### 1.1 Financial Statement Generator — ✅ Fully Implemented

**File:** `src/VelocityCredit.Domain/Entities/Analytics/FinancialStatementGenerator.cs` (206 lines)

| Feature | Method | Details |
|---------|--------|---------|
| Create new statement | `Generate(transactions, userId, borrowerId, transactionLogId)` | Factory method that creates a complete `FinancialStatement` from a list of `TransactionRecord` entities |
| Recalculate existing statement | `Regenerate(statement, transactions)` | Re-derives all fields when user overrides categories |
| Period Detection | internal | `PeriodStart` / `PeriodEnd` from min/max transaction dates |
| Income / Expense Totals | internal | Sums credit vs debit amounts; excludes `"Transfer"` category |
| Net Savings & Savings Rate | internal | `NetSavings = TotalIncome - TotalExpenses`; `SavingsRate = (NetSavings / TotalIncome) × 100` |
| Monthly Averages | internal | `AverageMonthlyIncome`, `AverageMonthlyExpenses` based on distinct months |
| Category Breakdowns | internal | `IncomeBreakdown` (JSON dict), `ExpenseBreakdown` (JSON dict) grouped by category |
| Monthly Trends | internal | JSON array of `{ month, income, expense }` entries |
| Top 5 Expense Categories | internal | `TopExpenseCategories` (JSON) — top 5 by total amount |
| Recurring Expense Total | internal | Sum of amounts where `IsRecurring == true` |
| Income Stability Score | internal | Coefficient of variation (`stddev / mean`) inverted to 0-100 scale; requires ≥ 3 months of data |

### 1.2 Query Handlers — ✅ All Working

| Handler | File | Endpoint |
|---------|------|----------|
| `GetFinancialStatementQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetFinancialStatementQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/statement` |
| `GetIncomeAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetIncomeAnalysisQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/income` |
| `GetExpenseAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetExpenseAnalysisQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/expenses` |
| `GetSavingsAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetSavingsAnalysisQueryHandler.cs` | `GET /api/v1/analytics/logs/{logId}/savings` |

### 1.3 DTOs — ✅ Complete

**File:** `src/VelocityCredit.Contracts/Analytics/AnalyticsContracts.cs`

- `FinancialStatementDto` — Full statement with all fields
- `IncomeAnalysisDto` — Income breakdown, stability score, monthly trend
- `ExpenseAnalysisDto` — Expense breakdown, top categories, recurring total
- `SavingsAnalysisDto` — Net savings, rate, savings rate category (Excellent/Good/Fair/Low/Negative)

### 1.4 Category Override — ✅ Working

**File:** `src/VelocityCredit.Application/Analytics/Handlers/OverrideCategoryCommandHandler.cs`

Users can override auto-categorized transactions (e.g., re-classify a "Transfer" as "Salary Income"). The override is stored on `TransactionRecord.UserCategoryOverride`.

**Gap:** After a category override, `FinancialStatementGenerator.Regenerate()` is **not automatically called**. The financial statement becomes stale until someone triggers regeneration.

---

## 2. Gaps to Close

### 2.1 🔴 Pipeline Not Wired — Statement Never Created from Uploads

**Root Cause:** `UploadTransactionLogCommandHandler` is stubbed (see [GAP_01](./GAP_01_TRANSACTION_LOG_ANALYZER.md)).

**Impact:** `FinancialStatementGenerator.Generate()` is **never invoked** in the current running system. Financial statements can only exist if manually seeded in the database.

**Resolution:** Implement the upload handler. The generator is ready to be called once the handler provides `List<TransactionRecord>` input. With the new GPT-based categorization approach (see [GAP_01 §2A](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a--gpt-based-transaction-categorization-direct-approach)), the transaction records will carry the expanded 30-category taxonomy, enabling significantly richer financial statements.

### 2.2 🟡 Auto-Regeneration After Category Override

**Current Behavior:** `OverrideCategoryCommandHandler` updates the record's category but does **not** trigger statement regeneration.

**Expected Behavior:** When a user overrides a category:
1. Update `TransactionRecord.UserCategoryOverride` ✅ (already done)
2. Load all `TransactionRecords` for the parent `TransactionLog`
3. Call `FinancialStatementGenerator.Regenerate(statement, updatedRecords)`
4. Persist the updated `FinancialStatement`

**Implementation Approach:** Add regeneration logic to `OverrideCategoryCommandHandler`, or create a separate `RegenerateFinancialStatementCommand` that can be called after overrides.

### 2.3 🔴 Financial Statement Enhancement — Leveraging GPT-Based Expanded Categories

> **NEW** — This gap is created by the adoption of GPT-based categorization with 30 categories (see [GAP_01 §2A.2](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a2--expanded-category-taxonomy)).

The current `FinancialStatementGenerator` produces basic income/expense/savings breakdowns grouped by category. With the expanded 30-category taxonomy, the generator should be enhanced to produce **structured financial health indicators** that are critical for loan decisions and AI model features.

#### 2.3.1 New Fields for `FinancialStatement` Entity

The following fields should be added to `FinancialStatement` to leverage the expanded categories:

| Field | Type | Derivation | Purpose |
|-------|------|-----------|---------|
| `EssentialFixedExpenses` | `decimal` | Sum of: Rent/Lease + EMI/Loan + Insurance Premium + Utilities & Bills | Fixed monthly commitments |
| `EssentialVariableExpenses` | `decimal` | Sum of: Groceries & Essentials + Medical & Healthcare + Fuel & Transportation | Necessary but variable spending |
| `DiscretionaryExpenses` | `decimal` | Sum of: Shopping + Dining + Subscriptions + Travel + Personal Care + Entertainment | Cuttable spending |
| `SavingsAndInvestments` | `decimal` | Sum of: SIP/Mutual Fund/Investment (debit side) | Active savings discipline |
| `DebtServiceTotal` | `decimal` | Sum of: EMI/Loan Repayment + Credit Card Payment | Total debt obligations |
| `EssentialExpenseRatio` | `decimal` | `(EssentialFixed + EssentialVariable) / TotalIncome × 100` | Affordability indicator |
| `DiscretionaryExpenseRatio` | `decimal` | `DiscretionaryExpenses / TotalIncome × 100` | Room-to-cut indicator |
| `DebtToIncomeRatio` | `decimal` | `DebtServiceTotal / TotalIncome × 100` | DTI from actual transactions |
| `SavingsDisciplineScore` | `decimal?` | `SavingsAndInvestments / TotalIncome × 100` | Active savings indicator |
| `IncomeSourceBreakdown` | `string` (JSON) | Grouped income by source type: Primary (Salary/Freelance/Business), Passive (Interest/Dividend/Rental), Government, Non-Recurring (Refund/Gift) | Income diversification view |
| `IncomeDiversificationIndex` | `int` | Count of distinct non-zero income categories | How diversified is income |
| `SustainableIncome` | `decimal` | Primary + Passive income only (excluding Refund/Reversal, Gift/Family Support) | Conservative income for DTI |
| `EstimatedMonthlyDebtService` | `decimal` | `DebtServiceTotal / months` | Monthly debt obligation estimate |

#### 2.3.2 How These Fields Feed AI Models

| Financial Statement Field | AI Model Consumer | Feature Used |
|--------------------------|-------------------|-------------|
| `DebtToIncomeRatio` | Credit Scoring (ONNX) | `DtiRatio` — currently calculated from borrower-declared EMI; should use transaction-derived value |
| `IncomeStabilityScore` | Credit Scoring (ONNX) | Income consistency indicator |
| `SavingsDisciplineScore` | Financial Health (ONNX) | Savings behavior feature |
| `EssentialExpenseRatio` | Financial Health (ONNX) | Spending pattern feature |
| `EstimatedMonthlyDebtService` | Credit Scoring (ONNX) | Replaces hardcoded `HasExistingEmi` with actual EMI count and amount (see [GAP_03 §2.1](./GAP_03_AI_LOAN_DECISIONS.md#21--credit-scoring-features-are-partially-hardcoded)) |
| `IncomeDiversificationIndex` | Financial Health (ONNX) | Income stability feature |
| `RecurringExpenseTotal` | Credit Scoring / Loan Recommendation | Monthly commitment estimation |

#### 2.3.3 Income Source Classification for Financial Statements

With GPT categorization providing 10 granular income categories, the generator can now classify income sources for richer analysis:

```
Income Source Type Mapping:
├── Primary (Earned) Income
│   ├── Salary / Wages
│   ├── Freelance / Consulting
│   └── Business Income
│
├── Passive Income
│   ├── Interest Income
│   ├── Dividend / Investment Returns
│   └── Rental Income
│
├── Government Income
│   └── Government Benefits
│
└── Non-Recurring (Excluded from Sustainable Income)
    ├── Refund / Reversal
    ├── Gift / Family Support
    └── Other Income
```

**Sustainable Income** = Sum of Primary + Passive income only. This is the income figure that should be used for DTI calculations and loan affordability assessments, as refunds, gifts, and one-time income are not dependable.

#### 2.3.4 Expense Classification for Financial Statements

The 18 expense categories map into structured expense tiers:

```
Expense Classification:
├── Essential Fixed (predictable monthly commitments)
│   ├── Rent / Lease
│   ├── EMI / Loan Repayment
│   ├── Insurance Premium
│   └── Utilities & Bills
│
├── Essential Variable (necessary but amount varies)
│   ├── Groceries & Essentials
│   ├── Medical & Healthcare
│   └── Fuel & Transportation
│
├── Discretionary (cuttable if needed)
│   ├── Shopping & Retail
│   ├── Dining & Food Delivery
│   ├── Subscription & Memberships
│   ├── Travel & Holidays
│   ├── Personal Care & Lifestyle
│   ├── Charity & Donations
│   └── Education & Learning (context-dependent)
│
├── Debt Servicing (subset of Essential Fixed, tracked separately)
│   ├── EMI / Loan Repayment
│   └── Credit Card Payment
│
├── Savings & Investment (positive outflows)
│   └── SIP / Mutual Fund / Investment
│
├── Tax & Government
│   └── Government & Tax
│
└── Cash & Transfers (excluded from expense totals)
    ├── ATM / Cash Withdrawal
    └── Transfer (Inter-Account)
```

### 2.4 🟡 Risk Factors and Improvement Suggestions Not Generated

In `GetCreditScoreQueryHandler` (line 87-88), risk factors and improvement suggestions are hard-coded as empty arrays:

```csharp
RiskFactors = "[]",
ImprovementSuggestions = "[]",
```

**Expected:** The system should derive risk factors from the financial statement:
- High expense-to-income ratio → "Consider reducing discretionary spending"
- Low income stability score → "Irregular income may affect approval"
- High recurring debt obligations → "Existing EMI commitments are high"
- No savings / negative savings rate → "Build an emergency fund before taking on new debt"
- High discretionary expense ratio (new, from expanded categories) → "Discretionary spending of X% is above typical thresholds"
- Low income diversification (new) → "Income is concentrated in a single source"
- Low savings discipline score (new) → "Consider systematic investment plans (SIP) to build wealth"

**Implementation Approach:** Create a `RiskFactorAnalyzer` service that takes `FinancialStatement` + `Borrower` and returns structured risk factors and suggestions. The expanded category taxonomy makes these risk factors significantly more accurate and actionable.

### 2.5 🟡 Financial Statement Not Connected to AI Services

The `FinancialHealthAssessment` entity has a `FinancialStatementId` FK, but the `GetFinancialHealthQueryHandler` does **not** load or reference the borrower's financial statement when building features.

**Expected Flow:**
1. User uploads transaction log → Statement generated (with GPT-based expanded categories)
2. User requests financial health assessment
3. Handler loads the most recent `FinancialStatement` for the borrower
4. Financial statement metrics (savings rate, DTI, income stability, **essential expense ratio, debt service total, savings discipline score**) feed into the ONNX model features

**Current:** Features come from `Borrower` entity alone, ignoring the richer transaction-derived data.

### 2.6 🟢 Multi-Statement Comparison (Future Enhancement)

No mechanism to compare financial statements across periods (e.g., January statement vs February statement). This would enable:
- Month-over-month spending trend
- Income growth trajectory
- Seasonal pattern detection

**Recommendation:** Defer to a later phase; single-statement analysis covers the immediate requirement.

---

## 3. Test Coverage Gaps

| Test | Status | Priority |
|------|--------|----------|
| Generator unit tests (income, expense, savings, trends, stability) | ✅ Complete | — |
| Generator with expanded 30-category taxonomy (essential/discretionary breakdowns) | ❌ Missing | 🔴 P0 |
| Auto-regeneration after category override | ❌ Missing | 🟡 P1 |
| Statement creation triggered from upload pipeline (with GPT categories) | ❌ Missing | 🔴 P0 (blocked by GAP_01) |
| Financial statement → AI feature integration (new fields) | ❌ Missing | 🟡 P1 |
| Income source classification (Primary/Passive/Government/Non-Recurring) | ❌ Missing | 🟡 P1 |
| Expense tier classification (Essential Fixed/Variable/Discretionary) | ❌ Missing | 🟡 P1 |

---

## 4. Summary of Work Required

| Task | Effort | Priority | Blocked By |
|------|--------|----------|------------|
| Implement upload handler with GPT categorization (calls generator) | Medium | 🔴 P0 | GAP_01 |
| Add new financial statement fields for expanded categories (entity + migration) | Medium | 🔴 P0 | — |
| Update `FinancialStatementGenerator` to compute new structured breakdowns | Medium | 🔴 P0 | — |
| Update DTOs (`FinancialStatementDto`, `IncomeAnalysisDto`, `ExpenseAnalysisDto`) with new fields | Small | 🔴 P0 | — |
| Auto-regenerate statement on category override | Small | 🟡 P1 | — |
| Create `RiskFactorAnalyzer` for smart suggestions (leveraging expanded categories) | Medium | 🟡 P1 | — |
| Wire financial statement into AI feature extraction (new fields) | Small | 🟡 P1 | — |
