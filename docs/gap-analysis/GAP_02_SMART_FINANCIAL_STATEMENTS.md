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
| `GetFinancialStatementQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetFinancialStatementQueryHandler.cs` | `GET /api/v1/analytics/transaction-logs/{id}/statement` |
| `GetIncomeAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetIncomeAnalysisQueryHandler.cs` | `GET /api/v1/analytics/transaction-logs/{id}/income` |
| `GetExpenseAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetExpenseAnalysisQueryHandler.cs` | `GET /api/v1/analytics/transaction-logs/{id}/expenses` |
| `GetSavingsAnalysisQueryHandler` | `src/VelocityCredit.Application/Analytics/Handlers/GetSavingsAnalysisQueryHandler.cs` | `GET /api/v1/analytics/transaction-logs/{id}/savings` |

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

**Resolution:** Implement the upload handler. The generator is ready to be called once the handler provides `List<TransactionRecord>` input.

### 2.2 🟡 Auto-Regeneration After Category Override

**Current Behavior:** `OverrideCategoryCommandHandler` updates the record's category but does **not** trigger statement regeneration.

**Expected Behavior:** When a user overrides a category:
1. Update `TransactionRecord.UserCategoryOverride` ✅ (already done)
2. Load all `TransactionRecords` for the parent `TransactionLog`
3. Call `FinancialStatementGenerator.Regenerate(statement, updatedRecords)`
4. Persist the updated `FinancialStatement`

**Implementation Approach:** Add regeneration logic to `OverrideCategoryCommandHandler`, or create a separate `RegenerateFinancialStatementCommand` that can be called after overrides.

### 2.3 🟡 Risk Factors and Improvement Suggestions Not Generated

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

**Implementation Approach:** Create a `RiskFactorAnalyzer` service that takes `FinancialStatement` + `Borrower` and returns structured risk factors and suggestions.

### 2.4 🟡 Financial Statement Not Connected to AI Services

The `FinancialHealthAssessment` entity has a `FinancialStatementId` FK, but the `GetFinancialHealthQueryHandler` does **not** load or reference the borrower's financial statement when building features.

**Expected Flow:**
1. User uploads transaction log → Statement generated
2. User requests financial health assessment
3. Handler loads the most recent `FinancialStatement` for the borrower
4. Financial statement metrics (savings rate, DTI, income stability) feed into the ONNX model features

**Current:** Features come from `Borrower` entity alone, ignoring the richer transaction-derived data.

### 2.5 🟢 Multi-Statement Comparison (Future Enhancement)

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
| Auto-regeneration after category override | ❌ Missing | 🟡 P1 |
| Statement creation triggered from upload pipeline | ❌ Missing | 🔴 P0 (blocked by GAP_01) |
| Financial statement → AI feature integration | ❌ Missing | 🟡 P1 |

---

## 4. Summary of Work Required

| Task | Effort | Priority | Blocked By |
|------|--------|----------|------------|
| Implement upload handler (calls generator) | Medium | 🔴 P0 | GAP_01 |
| Auto-regenerate statement on category override | Small | 🟡 P1 | — |
| Create `RiskFactorAnalyzer` for smart suggestions | Medium | 🟡 P1 | — |
| Wire financial statement into AI feature extraction | Small | 🟡 P1 | — |
