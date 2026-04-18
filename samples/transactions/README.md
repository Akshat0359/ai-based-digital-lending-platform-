# Sample Transaction CSVs — Manual Testing

This folder contains hand-crafted CSV files for manually testing the bank-statement upload and parsing pipeline:

- **Parser:** `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs`
- **Upload handler:** `src/VelocityCredit.Application/Analytics/Handlers/UploadTransactionLogCommandHandler.cs`
- **UI entry point:** `/analytics/upload` (page `UploadTransactionLog.razor`)
- **API:** `POST /api/v1/analytics/upload` (see `AnalyticsController`)

The files are organised so you can walk through them in order — start with the happy-path
positive cases, move through negative cases, and finish with edge cases.

## What the parser supports

- **Columns** (detected by header keywords, case-insensitive):
  - Date — any header containing `date`
  - Description — `description`, `narration`, `particulars`, `details`
  - Either a single signed **Amount** column, **or** separate **Debit** (`debit`, `withdrawal`, `dr`) and **Credit** (`credit`, `deposit`, `cr`) columns
  - Optional **Balance** column
- **Date formats:** `dd/MM/yyyy`, `dd-MM-yyyy`, `MM/dd/yyyy`, `yyyy-MM-dd`, `dd MMM yyyy`
- **Currency cleanup:** strips `₹`, `Rs`, `INR`, commas, and spaces before parsing amounts
- **Bank auto-detection** from the header line: `HDFC`, `SBI` / `State Bank`, `ICICI`
- **Parse status** outcomes: `Parsed`, `PartiallyParsed`, `Failed`

---

## Files

| # | File | Scenario | Bank detected | Expected parse status | What to verify |
|---|------|----------|---------------|-----------------------|----------------|
| 01 | `01_positive_hdfc_debit_credit_columns.csv` | HDFC statement with separate `Debit`/`Credit`/`Balance` columns, 15 clean rows mixing income & expense | HDFC Bank | **Parsed** | All 15 rows imported; categories cover Salary, Rent, EMI, Groceries, Dining, SIP, Fuel, Subscription, Utilities, ATM, Interest, Medical, Shopping, Freelance, Insurance |
| 02 | `02_positive_icici_signed_amount.csv` | ICICI statement with a single signed `Amount` column (negative = debit), `yyyy-MM-dd` dates | ICICI Bank | **Parsed** | Sign of Amount is respected (credits vs debits); 18 rows classified correctly |
| 03 | `03_positive_sbi_recurring_patterns.csv` | SBI 3-month statement with the same 9 monthly transactions each month (salary, rent, EMI, SIP, Netflix, mobile bill, insurance, groceries, electricity) | State Bank of India | **Parsed** | Recurrence detector flags monthly transactions as recurring; financial statement aggregates consistent income/expense totals |
| 04 | `04_negative_missing_required_columns.csv` | Header has no `Date`, `Amount`, `Debit`, or `Credit` columns | — | **Failed** | Parser returns a header-level error: *"Could not detect required columns (Date, Amount/Debit/Credit)"*; 0 records persisted |
| 05 | `05_negative_invalid_rows.csv` | Valid header but every row has either an unparseable date or a non-numeric amount | — | **Parsed** with `RecordCount = 0` | Every row is silently skipped (current parser drops unparseable rows without reporting row errors); no transactions or financial statement are produced. This highlights a gap: consider surfacing these as row errors |
| 06 | `06_negative_empty_header_only.csv` | Header line only, no data rows | — | **Parsed** (empty) | No rows, no errors; verify the UI handles an empty statement gracefully (no analytics / no financial statement generated) |
| 07 | `07_mixed_partial_parse.csv` | ~10 valid rows interleaved with 4 malformed rows (bad dates, non-numeric amount, missing date) | — | **Parsed** (malformed rows silently skipped) | Good rows are imported; malformed rows are dropped by the parser without appearing in `ParseErrors`. `RecordCount` equals the number of valid rows only. Useful for verifying the happy-path rows are unaffected by neighbouring bad rows |
| 08 | `08_edge_currency_symbols_and_quoted_fields.csv` | Amounts with `₹`, `Rs`, `INR`, thousands separators, leading/trailing spaces; descriptions quoted and containing commas and escaped quotes | — | **Parsed** | All amounts parsed correctly after currency-symbol stripping; quoted descriptions retain commas and escaped `""` quotes (the parser's CSV quote handling is exercised). Note: the parser's `CleanAmount` strips `₹`, `Rs`, `INR`, commas, and spaces, but does **not** strip a trailing `.` after `Rs` — so the samples use `Rs 425.50` (no dot), not `Rs. 425.50` |
| 09 | `09_edge_various_date_formats.csv` | Single file mixing all 5 supported date formats | — | **Parsed** | Every row is imported; dates are normalised to `DateOnly` regardless of format |
| 10 | `10_edge_large_volume.csv` | ~192 rows covering 6 months (Oct 2025 – Mar 2026), mixing recurring fixtures with ~120 random irregular transactions | — | **Parsed** | Upload & analytics complete in reasonable time; recurrence detection identifies monthly patterns; transaction viewer pagination works; financial statement rollups look realistic |

> Tip: File 10 was generated deterministically with `random.seed(42)` so reruns produce comparable data.

---

## How to use these files

### Via the Web UI
1. Start the app: `dotnet run --project src/VelocityCredit.AppHost`
2. Register / log in
3. Navigate to `/analytics/upload`
4. Pick a CSV from this folder, optionally choose the matching bank, and click **Upload & Analyse**
5. Observe the row in **Previous Uploads** — its `Status` chip should match the "Expected parse status" column above
6. For successful uploads, click **Transactions** and **Statement** to inspect categorisation & rollups

### Via the API (Scalar / curl)

The upload endpoint is `POST /api/v1/analytics/upload` and accepts a `multipart/form-data` body with two form fields:

- `file` *(required)* — the CSV bank statement
- `bankName` *(optional)* — bank hint to improve parsing accuracy

```sh
curl -X POST "https://localhost:51xx/api/v1/analytics/upload" \
  -H "Authorization: Bearer <your-jwt>" \
  -F "file=@samples/transactions/01_positive_hdfc_debit_credit_columns.csv" \
  -F "bankName=HDFC Bank"
```

Or from Scalar (`/scalar/v1`), pick the `Upload` operation under `Analytics`, attach the CSV as `file`, and (optionally) fill in `bankName`.

---

## Suggested manual-test walkthrough

1. **Smoke test** — upload `01` and `02`; confirm rows, categories, and bank detection.
2. **Recurrence & statement rollups** — upload `03`; open the Financial Statement page; confirm monthly salary income, EMI/rent/SIP expenses, and recurrence flags.
3. **Header rejection** — upload `04`; confirm the upload is recorded but marked `Failed` with a header error.
4. **All-invalid rows** — upload `05`; confirm the upload completes as `Parsed` but with `RecordCount = 0` (malformed rows are silently dropped).
5. **Empty statement** — upload `06`; confirm graceful handling (no crashes, empty transactions page).
6. **Partial parse** — upload `07`; confirm the valid rows are imported and malformed rows are silently skipped; `RecordCount` matches the count of good rows.
7. **Cleanup & quoting** — upload `08`; spot-check that `₹ 1,25,000.00` was parsed as `125000.00` and quoted descriptions containing commas are intact.
8. **Date tolerance** — upload `09`; confirm all 10 rows imported despite mixed formats.
9. **Volume** — upload `10`; verify UI pagination, category aggregation, and that the recurrence detector flags the monthly fixtures.

---

## Notes

- These samples contain **no real account numbers or personal data** — values are synthetic and designed only to exercise parsing/categorisation code paths.
- If the parser is extended (new date formats, new column aliases, new bank detection rules), please add or update a sample file here so manual testing stays representative.
