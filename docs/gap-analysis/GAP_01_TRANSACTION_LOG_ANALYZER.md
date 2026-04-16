# GAP 01 — Transaction Log Analyzer Pipeline

> **Priority:** 🔴 Critical — Blocks the entire analytics-to-AI data flow  
> **Requirement:** "Log analyzer to process transaction data"  
> **Current Status:** Individual components exist but the upload handler is stubbed; no end-to-end pipeline operates today. Additionally, the categorization approach needs to change from keyword-based to **GPT-based AI categorization** as the primary (direct) approach.

---

## 1. What Is Already Built

| Component | File | Status | Notes |
|-----------|------|--------|-------|
| CSV Parser | `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs` | ✅ Complete | Auto-detects HDFC / SBI / ICICI; handles 5+ date formats, `₹` / `Rs` / `INR` currency symbols |
| Parser Resolver | `src/VelocityCredit.Application/Analytics/TransactionParserResolver.cs` | ✅ Complete | Resolves the correct `ITransactionParser` by content-type and file extension |
| Categorization Engine | `src/VelocityCredit.Application/Analytics/TransactionCategorizationEngine.cs` | ⚠️ **Demoted to Fallback** | Keyword-based; 16 categories — will serve as offline/fallback only; primary categorization moves to GPT |
| Recurrence Detector | `src/VelocityCredit.Application/Analytics/RecurrenceDetector.cs` | ✅ Complete | Detects Monthly (28-32 d), Bi-Weekly (13-16 d), Weekly (6-8 d) patterns |
| Domain Entity — `TransactionLog` | `src/VelocityCredit.Domain/Entities/Analytics/TransactionLog.cs` | ✅ Complete | Tracks file metadata, parse status lifecycle (`Pending → Parsing → Parsed`) |
| Domain Entity — `TransactionRecord` | `src/VelocityCredit.Domain/Entities/Analytics/TransactionRecord.cs` | ✅ Complete | Per-row record with category, sub-category, recurrence flag, user override |
| Financial Statement Generator | `src/VelocityCredit.Domain/Entities/Analytics/FinancialStatementGenerator.cs` | ✅ Complete | See [GAP_02](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) |
| Upload Command + Validator | `src/VelocityCredit.Application/Analytics/Commands/UploadTransactionLogCommand.cs` | ✅ Complete | Command object and FluentValidation rules exist |
| Repository Layer | `src/VelocityCredit.Infrastructure/Repositories/Analytics/` | ✅ Complete | `TransactionLogRepository`, `TransactionRecordRepository`, `FinancialStatementRepository` |

### Unit Test Coverage for Built Components

- `CsvTransactionParserTests` ✅
- `TransactionCategorizationEngineTests` ✅ (will remain valid as fallback tests)
- `RecurrenceDetectorTests` ✅
- `FinancialStatementGeneratorTests` ✅

---

## 2. The Critical Gap — `UploadTransactionLogCommandHandler`

**File:** `src/VelocityCredit.Application/Analytics/Handlers/UploadTransactionLogCommandHandler.cs`

The handler is currently a **hard-coded stub** that returns failure on every call:

```csharp
// Lines 15-19
public Task<Result<TransactionLogSummaryDto>> Handle(
    UploadTransactionLogCommand request,
    CancellationToken cancellationToken)
    => Task.FromResult(Result<TransactionLogSummaryDto>.Failure(
        "Transaction log parsing is not yet implemented. File upload infrastructure is ready."));
```

### What the Handler Must Do (Implementation Specification)

The handler is the linchpin that connects all the existing components. It must implement these steps:

#### Step 1 — Persist the Raw File
- Save the uploaded `IFormFile` stream to local/blob storage.
- Create a `TransactionLog` entity in `Pending` state.
- Persist via `IUnitOfWork.TransactionLogs.AddAsync(...)`.

#### Step 2 — Resolve Parser and Parse
- Call `TransactionParserResolver.Resolve(contentType, extension)` to obtain the correct `ITransactionParser`.
- Transition `TransactionLog.StartParsing()` (sets status to `Parsing`).
- Call `parser.ParseAsync(fileStream)` → returns `ParseResult` with `RawTransactionRow` list and `ParseError` list.

#### Step 3 — Categorize Using GPT (Direct Approach)
> ⚡ **NEW: GPT-Based AI Categorization** — This replaces the keyword-based engine as the primary categorization method. See [§2A — GPT-Based Transaction Categorization](#2a--gpt-based-transaction-categorization-direct-approach) below for full specification.

1. **Extract unique descriptions with credit/debit flag**: De-duplicate all `RawTransactionRow` descriptions and pair each unique description with a boolean `isCredit` flag derived from the transaction type (credit = `true`, debit = `false`).
2. **Send to OpenAI GPT-5.4 Nano**: Call the GPT-based categorization service (`ITransactionCategorizationAiService`) with the batch of unique descriptions + credit/debit flags, along with the full expanded category taxonomy (see [§2A.2](#2a2--expanded-category-taxonomy)).
3. **Build a lookup dictionary**: GPT returns a categorization for each unique description. Build a `Dictionary<(string Description, bool IsCredit), GptCategorisationResult>` for O(1) lookup.
4. **Apply categories to all transaction rows**: For each `RawTransactionRow`, look up its description + credit/debit flag in the dictionary and map to `TransactionRecord` entities with category, sub-category, confidence, and income/expense flag.
5. **Fallback**: If the GPT API call fails (network error, rate limit, timeout), fall back to the existing `TransactionCategorizationEngine` keyword-based approach. Log a warning so the user knows the categorization used the fallback method.

#### Step 4 — Detect Recurrence Patterns
- Pass the list of `TransactionRecord` entities through `RecurrenceDetector.Detect(records)`.
- For each `RecurrenceMatch`, set `record.IsRecurring = true` and `record.RecurrencePattern`.
- **Enhancement**: GPT-assigned categories provide additional recurrence signals. Categories like `EMI / Loan Repayment`, `Subscription & Memberships`, `Rent / Lease`, `Insurance Premium`, and `SIP / Mutual Fund` are inherently recurring. If a transaction is categorized into one of these categories, it should be treated as a strong candidate for recurrence even if the date-based `RecurrenceDetector` has insufficient intervals to confirm (e.g., fewer than 3 occurrences). See [§2A.3 — How GPT Categories Enhance Recurrence Detection](#2a3--how-gpt-categories-enhance-recurrence-detection).

#### Step 5 — Generate Financial Statement
- Call `FinancialStatementGenerator.Generate(records, userId, borrowerId, transactionLogId)`.
- The generator computes income/expense/savings totals, monthly averages, breakdowns, trends, stability score.
- **Enhancement**: The expanded category taxonomy (30 categories vs. the previous 16) enables richer financial statement breakdowns. See [§2A.4 — How GPT Categories Improve Financial Statements](#2a4--how-gpt-categories-improve-financial-statements).

#### Step 6 — Finalize & Persist
- Update `TransactionLog.CompleteParsing(recordCount, parsedAt, durationMs)` (sets status to `Parsed`).
- Store `ParseErrors` JSON on the log if any partial failures occurred.
- Persist all entities via `IUnitOfWork.SaveChangesAsync()` inside a single DB transaction.
- Return `TransactionLogSummaryDto`.

### Error Handling Considerations
- If parsing fails completely → set `TransactionLog` status to `Failed`, persist the error details.
- If only some rows fail → set status to `PartiallyParsed`, persist valid records + error list.
- If GPT categorization fails → fall back to keyword-based engine, log warning, continue pipeline.
- Use `TransactionBehavior` (MediatR pipeline) to wrap the entire handler in a DB transaction (mark command with `ITransactionalCommand`).

---

## 2A. GPT-Based Transaction Categorization (Direct Approach)

> **This is the primary categorization approach, not a fallback.** The existing keyword-based `TransactionCategorizationEngine` is demoted to an offline fallback used only when the OpenAI API is unavailable.

### 2A.1 — How It Works

The approach leverages OpenAI GPT-5.4 Nano to categorize transaction descriptions with high accuracy and contextual understanding — something keyword matching cannot achieve for ambiguous descriptions (e.g., "GOOGLE *SERVICES" could be a subscription, cloud hosting, or app purchase).

#### Flow Diagram

```
CSV Upload
    │
    ▼
Parse all rows → List<RawTransactionRow>
    │
    ▼
Extract unique (Description, IsCredit) pairs
    │   e.g., [("SALARY - INFOSYS LTD", true),
    │          ("SWIGGY ORDER 12345", false),
    │          ("UPI-PHONEPE-9876543210", false),
    │          ("HDFC LIFE PREMIUM", false),
    │          ("FD INTEREST CREDIT", true)]
    │
    ▼
┌──────────────────────────────────────────────────────────┐
│  OpenAI GPT-5.4 Nano — Categorization Request            │
│                                                          │
│  System Prompt:                                          │
│    "You are a financial transaction categorizer for      │
│     Indian bank statements. Categorize each transaction  │
│     into exactly one category from the provided list.    │
│     Use the isCredit flag to distinguish income vs       │
│     expense transactions."                               │
│                                                          │
│  Input: unique descriptions + isCredit flags             │
│  Context: Full category taxonomy (30 categories)         │
│                                                          │
│  Output: JSON array of categorizations                   │
│    [{ "description": "...",                              │
│       "isCredit": true/false,                            │
│       "category": "...",                                 │
│       "subCategory": "...",                              │
│       "confidence": 0.95,                                │
│       "isLikelyRecurring": true/false }]                 │
└──────────────────────────────────────────────────────────┘
    │
    ▼
Build lookup: Dict<(Description, IsCredit), GptCategorisationResult>
    │
    ▼
Apply to ALL transaction rows (many rows share the same description)
    │
    ▼
Continue pipeline: Recurrence Detection → Financial Statement
```

#### Why Unique Descriptions?

A typical 6-month bank statement has 500–2,000 rows, but only **50–200 unique descriptions**. Sending unique descriptions instead of all rows:
- **Reduces token cost by 80–90%** — GPT processes ~100 descriptions instead of ~1,000 rows
- **Ensures consistency** — identical descriptions always get the same category
- **Speeds up the API call** — smaller payload, faster response
- **Reduces rate limit risk** — single API call instead of batched row-by-row calls

#### Why the Credit/Debit Flag?

The `isCredit` boolean provides essential context that the description alone cannot convey:

| Description | Without Flag | With `isCredit = true` | With `isCredit = false` |
|-------------|-------------|----------------------|------------------------|
| `"HDFC BANK TRANSFER"` | Ambiguous (Transfer?) | **Incoming Transfer / Family Support** | **Outgoing Transfer / Bill Payment** |
| `"GOOGLE PAY"` | Ambiguous (Transfer?) | **Payment Received / Freelance** | **Payment Sent / Shopping** |
| `"INTEREST"` | Ambiguous | **Interest Income (FD/Savings)** | **Interest Charged (Loan/CC)** |
| `"INSURANCE"` | Ambiguous | **Insurance Claim / Maturity** | **Insurance Premium** |
| `"FD"` | Ambiguous | **FD Maturity / Interest** | **FD Investment** |

This flag significantly improves categorization accuracy for descriptions that can represent both income and expense depending on direction.

### 2A.2 — Expanded Category Taxonomy

The category list is expanded from **16 to 30 categories** to enable more granular financial analysis, better recurring transaction identification, and richer financial statement generation.

#### Income Categories (10)

| # | Category | Examples | Recurring? | Financial Statement Impact |
|---|----------|----------|------------|---------------------------|
| 1 | **Salary / Wages** | Salary credit, payroll, CTC, stipend, wages | ✅ Yes (Monthly) | Primary income source; stability score |
| 2 | **Freelance / Consulting** | Freelance, consulting, invoice, professional fee | ⚠️ Variable | Secondary income; irregularity indicator |
| 3 | **Business Income** | Business credit, trade receipt, GST refund, sales revenue | ⚠️ Variable | Business income stream |
| 4 | **Interest Income** | Interest credit, FD interest, savings interest, int.cr | ✅ Yes (Monthly/Quarterly) | Passive income |
| 5 | **Dividend / Investment Returns** | Dividend, mutual fund redemption, stock sale, capital gains | ⚠️ Variable | Investment income |
| 6 | **Rental Income** | Rent received, tenant, lease income, property income | ✅ Yes (Monthly) | Passive income; asset indicator |
| 7 | **Government Benefits** | Subsidy, pension, provident fund, PF withdrawal, PMJDY | ✅ Yes (Monthly) | Government support indicator |
| 8 | **Refund / Reversal** | Refund, reversal, cashback, chargeback | ❌ No | Adjustments; excluded from core income |
| 9 | **Gift / Family Support** | Gift, family transfer, support, remittance received | ❌ No | Non-earned income |
| 10 | **Other Income** | Any credit not matching above categories | ❌ No | Catch-all income |

#### Expense Categories (18)

| # | Category | Examples | Recurring? | Financial Statement Impact |
|---|----------|----------|------------|---------------------------|
| 11 | **EMI / Loan Repayment** | EMI, loan repay, home loan, car loan, personal loan, instalment | ✅ Yes (Monthly) | **Debt obligation**; DTI ratio |
| 12 | **Credit Card Payment** | Credit card, CC payment, card bill, Amex, VISA | ✅ Yes (Monthly) | Revolving debt; spending indicator |
| 13 | **Rent / Lease** | Rent, housing, PG, hostel, landlord, lease | ✅ Yes (Monthly) | **Fixed essential expense** |
| 14 | **Utilities & Bills** | Electricity, water, broadband, gas, mobile recharge, Jio, Airtel, BSNL, WiFi | ✅ Yes (Monthly) | Essential recurring |
| 15 | **Insurance Premium** | Insurance, LIC, premium, health insurance, term plan, motor insurance | ✅ Yes (Monthly/Quarterly/Annual) | Protection spending; financial responsibility indicator |
| 16 | **SIP / Mutual Fund / Investment** | SIP, mutual fund, systematic investment, equity, stock purchase, FD booking, RD | ✅ Yes (Monthly) | **Savings discipline**; wealth building |
| 17 | **Groceries & Essentials** | Swiggy, Zomato, BigBasket, Blinkit, grocer, DMart, More, JioMart | ⚠️ Semi-recurring | Essential variable spending |
| 18 | **Dining & Food Delivery** | Restaurant, café, dine out, food order, eating out | ❌ No | Discretionary spending |
| 19 | **Fuel & Transportation** | Petrol, diesel, fuel, HP, BPCL, IOCL, Ola, Uber, cab, metro, toll | ⚠️ Semi-recurring | Transportation spending |
| 20 | **Education & Learning** | School, college, university, tuition, Coursera, Udemy, coaching, exam fee | ⚠️ Varies | Education investment |
| 21 | **Medical & Healthcare** | Hospital, pharmacy, medical, Apollo, doctor, diagnostic, lab test | ❌ No | Health spending; emergency indicator |
| 22 | **Shopping & Retail** | Amazon, Flipkart, Myntra, shopping, retail, online purchase | ❌ No | Discretionary spending |
| 23 | **Subscription & Memberships** | Netflix, Hotstar, Spotify, Prime, gym, club, magazine, cloud storage | ✅ Yes (Monthly/Annual) | Fixed discretionary; digital lifestyle |
| 24 | **Travel & Holidays** | Flight, hotel, MakeMyTrip, Goibibo, IRCTC, train, tourism | ❌ No | Discretionary; seasonal |
| 25 | **Personal Care & Lifestyle** | Salon, spa, beauty, cosmetics, clothing, tailor | ❌ No | Discretionary personal |
| 26 | **Charity & Donations** | Donation, charity, NGO, temple, religious, zakat, tithe | ❌ No | Philanthropic spending |
| 27 | **Government & Tax** | Income tax, GST, TDS, challan, stamp duty, registration, fine, penalty | ⚠️ Varies | Tax obligations |
| 28 | **ATM / Cash Withdrawal** | ATM, cash withdrawal, cash deposit | ❌ No | Cash usage indicator |

#### Transfer / Uncategorized (2)

| # | Category | Examples | Recurring? | Financial Statement Impact |
|---|----------|----------|------------|---------------------------|
| 29 | **Transfer (Inter-Account)** | NEFT, IMPS, RTGS, UPI transfer between own accounts, self-transfer | ❌ No | **Excluded** from income/expense totals |
| 30 | **Uncategorized** | Unrecognizable descriptions | ❌ No | Flagged for user review |

#### Category Design Principles

1. **Mutually exclusive**: Each transaction maps to exactly one category — no overlaps.
2. **Credit/Debit aware**: The `isCredit` flag resolves ambiguous descriptions (e.g., "INSURANCE" as income vs. expense).
3. **Recurrence-tagged**: Categories marked with ✅ (Recurring) serve as strong signals for the recurrence detector (see [§2A.3](#2a3--how-gpt-categories-enhance-recurrence-detection)).
4. **Financial statement-friendly**: Categories are grouped into income types, essential expenses, discretionary spending, debt obligations, and savings/investments — enabling structured financial statement breakdowns (see [§2A.4](#2a4--how-gpt-categories-improve-financial-statements)).
5. **Indian banking context**: Categories reflect Indian financial patterns — UPI, NEFT, IMPS, SIP, LIC, CIBIL-relevant patterns.

### 2A.3 — How GPT Categories Enhance Recurrence Detection

The current `RecurrenceDetector` uses **date-interval analysis** to identify recurring transactions (Monthly: 28–32 days, Bi-Weekly: 13–16 days, Weekly: 6–8 days). This requires at least **3 occurrences** with consistent intervals.

GPT-based categorization adds a **category-based recurrence signal** that complements date analysis:

#### Inherently Recurring Categories

These categories are recurring by nature. When GPT assigns one of these, the system can:
1. **Lower the threshold** for date-based recurrence detection (accept 2 occurrences instead of 3).
2. **Flag as "likely recurring"** even with a single occurrence (e.g., a single "EMI" debit in a 1-month statement is almost certainly a recurring obligation).

| Category | Expected Frequency | Why It's Inherently Recurring |
|----------|-------------------|-------------------------------|
| Salary / Wages | Monthly | Employment income |
| EMI / Loan Repayment | Monthly | Fixed debt obligation |
| Rent / Lease | Monthly | Housing commitment |
| Insurance Premium | Monthly / Quarterly / Annual | Policy commitment |
| SIP / Mutual Fund / Investment | Monthly | Systematic investment |
| Subscription & Memberships | Monthly / Annual | Digital/physical subscriptions |
| Credit Card Payment | Monthly | Revolving credit |
| Utilities & Bills | Monthly | Essential services |

#### The `isLikelyRecurring` Flag from GPT

The GPT response includes an `isLikelyRecurring` boolean for each unique description. This is **not** a replacement for date-based detection but an **additional signal**:

```
Recurrence Score = DatePatternScore + CategoryRecurrenceSignal + GptRecurrenceHint

Where:
  DatePatternScore  = 1.0 if RecurrenceDetector confirms Monthly/Weekly/Bi-Weekly pattern
                    = 0.5 if only 2 occurrences match a pattern
                    = 0.0 if no date pattern detected

  CategoryRecurrenceSignal = 0.3 if category is in the "inherently recurring" list above
                           = 0.0 otherwise

  GptRecurrenceHint = 0.2 if GPT flags isLikelyRecurring = true
                    = 0.0 otherwise

Transaction is marked IsRecurring = true if Recurrence Score >= 0.5
```

This means:
- A single EMI debit (no date pattern) scores `0.0 + 0.3 + 0.2 = 0.5` → **flagged as recurring** ✅
- Two salary credits 30 days apart (partial date pattern) scores `0.5 + 0.3 + 0.2 = 1.0` → **confirmed recurring** ✅
- A single Amazon purchase (no pattern, not inherently recurring) scores `0.0 + 0.0 + 0.0 = 0.0` → **not recurring** ✅

#### Impact on Financial Statement

Improved recurrence detection directly feeds into:
- **`RecurringExpenseTotal`** — more accurate sum of committed monthly expenses
- **`IncomeStabilityScore`** — better identification of regular vs. irregular income
- **Debt-to-Income ratio** — more accurate EMI detection for AI credit scoring (see [GAP_03](./GAP_03_AI_LOAN_DECISIONS.md))

### 2A.4 — How GPT Categories Improve Financial Statements

The expanded 30-category taxonomy enables significantly richer financial statement breakdowns compared to the previous 16 categories:

#### 1. Essential vs. Discretionary Expense Separation

| Classification | Categories Included | Financial Statement Field |
|---------------|-------------------|--------------------------|
| **Essential Fixed** | Rent/Lease, EMI/Loan, Insurance Premium, Utilities & Bills | `EssentialFixedExpenses` |
| **Essential Variable** | Groceries & Essentials, Medical & Healthcare, Fuel & Transportation | `EssentialVariableExpenses` |
| **Discretionary** | Shopping & Retail, Dining & Food Delivery, Entertainment (Subscriptions), Travel & Holidays, Personal Care | `DiscretionaryExpenses` |
| **Savings & Investment** | SIP/Mutual Fund, FD/RD bookings | `SavingsAndInvestments` |
| **Debt Servicing** | EMI/Loan Repayment, Credit Card Payment | `DebtServiceTotal` |

This separation enables:
- **Essential Expense Ratio** = `(EssentialFixed + EssentialVariable) / TotalIncome` — critical for loan affordability
- **Discretionary Spending Ratio** = `DiscretionaryExpenses / TotalIncome` — indicates room to cut back if needed
- **Savings Discipline Score** = `SavingsAndInvestments / TotalIncome` — positive signal for creditworthiness

#### 2. Income Source Diversification

| Source Type | Categories | Significance |
|------------|------------|-------------|
| **Primary (Earned)** | Salary/Wages, Freelance/Consulting, Business Income | Core earning capacity |
| **Passive** | Interest Income, Dividend/Investment Returns, Rental Income | Financial maturity indicator |
| **Government** | Government Benefits | Dependency indicator |
| **Non-Recurring** | Refund/Reversal, Gift/Family Support | Should not count toward sustainable income |

This enables:
- **Income Diversification Index** — how many distinct income sources exist
- **Sustainable Income** = Primary + Passive income only (excluding refunds, gifts)
- **Income Dependency Risk** — over-reliance on single source

#### 3. Debt Obligation Visibility

With separate categories for EMI/Loan, Credit Card Payment, and Insurance Premium, the system can compute:
- **Total Debt Service** = EMI + CC payments per month
- **Debt-to-Income (DTI)** ratio from actual transaction data (not just borrower-declared EMI)
- **Number of Active Loans** — count of distinct EMI descriptions (feeds into credit scoring features, see [GAP_03 §2.1](./GAP_03_AI_LOAN_DECISIONS.md#21--credit-scoring-features-are-partially-hardcoded))

### 2A.5 — GPT Categorization Service — Technical Specification

#### Interface

```csharp
public interface ITransactionCategorizationAiService
{
    /// <summary>
    /// Categorizes a batch of unique transaction descriptions using OpenAI GPT.
    /// </summary>
    /// <param name="descriptions">
    /// Unique transaction descriptions paired with a credit/debit flag.
    /// isCredit = true for credit transactions, false for debit transactions.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Categorization result for each description, or null if the API call fails
    /// (caller should fall back to keyword-based engine).
    /// </returns>
    Task<IReadOnlyList<GptCategorisationResult>?> CategorizeAsync(
        IReadOnlyList<TransactionDescriptionInput> descriptions,
        CancellationToken cancellationToken);
}

public record TransactionDescriptionInput(string Description, bool IsCredit);

public record GptCategorisationResult(
    string Description,
    bool IsCredit,
    string Category,
    string? SubCategory,
    decimal Confidence,
    bool IsLikelyRecurring);
```

#### Implementation Notes

1. **Prompt Engineering**: The system prompt should include:
   - The full category taxonomy (30 categories) with brief descriptions
   - Instruction to use `isCredit` flag to resolve ambiguous descriptions
   - Instruction to set `isLikelyRecurring` based on category and description context
   - Indian banking context (UPI, NEFT, IMPS terminology)
   - JSON output format specification

2. **Batching Strategy**: Send all unique descriptions in a single API call. GPT-5.4 Nano's 272K+ context window easily handles 200+ descriptions. For statements with 200+ unique descriptions, consider batching into chunks of 100 with parallel API calls.

3. **Response Parsing**: Parse the structured JSON response from GPT. If any individual description fails to parse, fall back to the keyword engine for that specific description only.

4. **Cost Estimate**: ~100 unique descriptions × ~20 tokens per description = ~2,000 input tokens + ~3,000 output tokens ≈ **$0.004 per statement** at GPT-5.4 Nano pricing ($0.20/M input, $1.25/M output). Negligible cost. Note: actual token counts vary based on description length — verbose UPI references or long merchant names may push costs 2–3× higher, still well under $0.02 per statement.

5. **Latency**: Single API call for ~100 descriptions typically returns in 2–4 seconds. This is acceptable within the upload flow since parsing + categorization + statement generation is already a multi-second operation.

6. **Caching**: The `(Description, IsCredit) → Category` mapping can be cached in-memory or in Redis for repeated uploads. This avoids redundant API calls if the same user uploads an updated statement with mostly the same descriptions.

7. **Fallback Chain**:
   ```
   GPT-5.4 Nano API → (on failure) → Keyword-Based Engine → (on failure) → "Uncategorized"
   ```

---

## 3. Additional Gaps

### 3.1 No Excel / PDF Parsers

Only `CsvTransactionParser` exists. The `FileFormat` enum (`src/VelocityCredit.Domain/Enums/FileFormat.cs`) declares:

```csharp
Csv = 0,
Xlsx = 1,
Xls = 2,
Pdf = 3,
```

**Gap:** No `XlsxTransactionParser` or `PdfTransactionParser` implementations exist. Users uploading Excel or PDF bank statements will get an unsupported-format error.

**Recommendation:** CSV covers 90%+ of use cases for MVP. Excel support should be the next priority; PDF parsing (via OCR or tabular extraction) can be deferred.

### 3.2 No File Storage Abstraction

The upload command receives a file stream, but there is no `IFileStorageService` abstraction for persisting the raw file (local disk vs Azure Blob vs S3).

**Recommendation:** Implement a simple `IFileStorageService` with a `LocalFileStorageService` for development and an abstract interface for cloud storage later.

### 3.3 No Background Processing for Large Files

The current design processes the file synchronously within the HTTP request. For large statements (10,000+ transactions), this could time out.

**Recommendation (Future):** Consider a two-phase approach:
1. `POST /upload` → save file + return `TransactionLog` with `Pending` status.
2. Background worker picks up pending logs and processes them asynchronously.
3. Client polls `GET /transaction-logs/{id}` for status.

This is a nice-to-have for v1 since bank statements are typically a few hundred to a few thousand rows.

### 3.4 GPT Categorization Service Not Yet Implemented

**Gap:** The `ITransactionCategorizationAiService` interface and its OpenAI-based implementation do not yet exist. This is the new primary categorization approach (see [§2A](#2a--gpt-based-transaction-categorization-direct-approach)).

**Required Implementation:**
1. Create `ITransactionCategorizationAiService` interface in the Application layer
2. Create `OpenAiTransactionCategorizationService` in the Infrastructure layer (using Semantic Kernel or raw HttpClient to call OpenAI)
3. Register in DI via `AddPhase4AiServices()`
4. Add the expanded 30-category taxonomy as a configuration constant
5. Implement response parsing with fallback to keyword engine for individual failures
6. Add unit tests for the service (mock OpenAI responses)

**Dependencies:** Requires the `AI:Chatbot:ApiKey` configuration (see [GAP_04 §2.1](./GAP_04_AI_CHATBOT_OPENAI.md#21--no-ai-configuration-in-appsettings-files)).

### 3.5 Keyword-Based Engine Needs Role Change

**Current:** `TransactionCategorizationEngine` is the only categorization approach (16 categories).

**New Role:** Demoted to offline fallback. The engine should:
1. Be updated to support the expanded 30-category taxonomy (for fallback consistency)
2. Be clearly documented as the fallback when GPT API is unavailable
3. Retain existing tests as fallback validation
4. Not be removed — it provides resilience when the OpenAI API is down

---

## 4. Test Coverage Gaps

| Test | Status | Priority |
|------|--------|----------|
| `UploadTransactionLogCommandHandler` — happy path (CSV → parse → GPT categorize → statement) | ❌ Missing | 🔴 P0 |
| `UploadTransactionLogCommandHandler` — GPT categorization fallback to keyword engine | ❌ Missing | 🔴 P0 |
| `UploadTransactionLogCommandHandler` — malformed CSV | ❌ Missing | 🔴 P0 |
| `UploadTransactionLogCommandHandler` — partial parse (some rows fail) | ❌ Missing | 🟡 P1 |
| `UploadTransactionLogCommandHandler` — unsupported file type | ❌ Missing | 🟡 P1 |
| `ITransactionCategorizationAiService` — successful GPT categorization | ❌ Missing | 🔴 P0 |
| `ITransactionCategorizationAiService` — GPT returns invalid JSON | ❌ Missing | 🟡 P1 |
| `ITransactionCategorizationAiService` — GPT API timeout/failure triggers fallback | ❌ Missing | 🔴 P0 |
| `ITransactionCategorizationAiService` — unique description deduplication logic | ❌ Missing | 🟡 P1 |
| Category-enhanced recurrence detection (single EMI flagged as recurring) | ❌ Missing | 🟡 P1 |
| Integration test: upload file via API → verify DB state | ❌ Missing | 🟡 P1 |

---

## 5. Impact If Not Completed

- **Financial Statements** cannot be generated from real data (see [GAP_02](./GAP_02_SMART_FINANCIAL_STATEMENTS.md)).
- **AI Anomaly Detection** has no transaction data to analyze (see [GAP_03](./GAP_03_AI_LOAN_DECISIONS.md)).
- **AI Credit Scoring** cannot incorporate transaction-derived features.
- **Orchestration Pipeline** has no starting point (see [GAP_05](./GAP_05_ORCHESTRATION_DESIGN.md)).
- The chatbot cannot answer questions about a user's financial profile.
- **Without GPT categorization**, transaction classification accuracy will be limited — keyword matching cannot handle ambiguous or novel descriptions, leading to many "Other" categorizations and weaker financial statements.

This is the **single most impactful gap** in the codebase.
