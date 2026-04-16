# GAP 01 — Transaction Log Analyzer Pipeline

> **Priority:** 🔴 Critical — Blocks the entire analytics-to-AI data flow  
> **Requirement:** "Log analyzer to process transaction data"  
> **Current Status:** Individual components exist but the upload handler is stubbed; no end-to-end pipeline operates today.

---

## 1. What Is Already Built

| Component | File | Status | Notes |
|-----------|------|--------|-------|
| CSV Parser | `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs` | ✅ Complete | Auto-detects HDFC / SBI / ICICI; handles 5+ date formats, `₹` / `Rs` / `INR` currency symbols |
| Parser Resolver | `src/VelocityCredit.Application/Analytics/TransactionParserResolver.cs` | ✅ Complete | Resolves the correct `ITransactionParser` by content-type and file extension |
| Categorization Engine | `src/VelocityCredit.Application/Analytics/TransactionCategorizationEngine.cs` | ✅ Complete | Keyword-based; 16 categories (Salary, Freelance, EMI, Rent, Groceries, Utilities, etc.) |
| Recurrence Detector | `src/VelocityCredit.Application/Analytics/RecurrenceDetector.cs` | ✅ Complete | Detects Monthly (28-32 d), Bi-Weekly (13-16 d), Weekly (6-8 d) patterns |
| Domain Entity — `TransactionLog` | `src/VelocityCredit.Domain/Entities/Analytics/TransactionLog.cs` | ✅ Complete | Tracks file metadata, parse status lifecycle (`Pending → Parsing → Parsed`) |
| Domain Entity — `TransactionRecord` | `src/VelocityCredit.Domain/Entities/Analytics/TransactionRecord.cs` | ✅ Complete | Per-row record with category, sub-category, recurrence flag, user override |
| Financial Statement Generator | `src/VelocityCredit.Domain/Entities/Analytics/FinancialStatementGenerator.cs` | ✅ Complete | See [GAP_02](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) |
| Upload Command + Validator | `src/VelocityCredit.Application/Analytics/Commands/UploadTransactionLogCommand.cs` | ✅ Complete | Command object and FluentValidation rules exist |
| Repository Layer | `src/VelocityCredit.Infrastructure/Repositories/Analytics/` | ✅ Complete | `TransactionLogRepository`, `TransactionRecordRepository`, `FinancialStatementRepository` |

### Unit Test Coverage for Built Components

- `CsvTransactionParserTests` ✅
- `TransactionCategorizationEngineTests` ✅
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

#### Step 3 — Categorize Every Transaction Row
- For each `RawTransactionRow`, call `TransactionCategorizationEngine.Categorise(row.Description)`.
- Map to `TransactionRecord` entities with category, sub-category, confidence, and income/expense flag.

#### Step 4 — Detect Recurrence Patterns
- Pass the list of `TransactionRecord` entities through `RecurrenceDetector.Detect(records)`.
- For each `RecurrenceMatch`, set `record.IsRecurring = true` and `record.RecurrencePattern`.

#### Step 5 — Generate Financial Statement
- Call `FinancialStatementGenerator.Generate(records, userId, borrowerId, transactionLogId)`.
- The generator computes income/expense/savings totals, monthly averages, breakdowns, trends, stability score.

#### Step 6 — Finalize & Persist
- Update `TransactionLog.CompleteParsing(recordCount, parsedAt, durationMs)` (sets status to `Parsed`).
- Store `ParseErrors` JSON on the log if any partial failures occurred.
- Persist all entities via `IUnitOfWork.SaveChangesAsync()` inside a single DB transaction.
- Return `TransactionLogSummaryDto`.

### Error Handling Considerations
- If parsing fails completely → set `TransactionLog` status to `Failed`, persist the error details.
- If only some rows fail → set status to `PartiallyParsed`, persist valid records + error list.
- Use `TransactionBehavior` (MediatR pipeline) to wrap the entire handler in a DB transaction (mark command with `ITransactionalCommand`).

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

---

## 4. Test Coverage Gaps

| Test | Status | Priority |
|------|--------|----------|
| `UploadTransactionLogCommandHandler` — happy path (CSV → parse → categorize → statement) | ❌ Missing | 🔴 P0 |
| `UploadTransactionLogCommandHandler` — malformed CSV | ❌ Missing | 🔴 P0 |
| `UploadTransactionLogCommandHandler` — partial parse (some rows fail) | ❌ Missing | 🟡 P1 |
| `UploadTransactionLogCommandHandler` — unsupported file type | ❌ Missing | 🟡 P1 |
| Integration test: upload file via API → verify DB state | ❌ Missing | 🟡 P1 |

---

## 5. Impact If Not Completed

- **Financial Statements** cannot be generated from real data (see [GAP_02](./GAP_02_SMART_FINANCIAL_STATEMENTS.md)).
- **AI Anomaly Detection** has no transaction data to analyze (see [GAP_03](./GAP_03_AI_LOAN_DECISIONS.md)).
- **AI Credit Scoring** cannot incorporate transaction-derived features.
- **Orchestration Pipeline** has no starting point (see [GAP_05](./GAP_05_ORCHESTRATION_DESIGN.md)).
- The chatbot cannot answer questions about a user's financial profile.

This is the **single most impactful gap** in the codebase.
