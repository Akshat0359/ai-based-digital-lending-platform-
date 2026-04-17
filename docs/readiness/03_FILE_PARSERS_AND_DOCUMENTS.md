# 03 — File Parsers & Document Download

> **Status:** 🟡 P1 — Only CSV bank statements parse today, and uploaded KYC / supporting documents cannot be viewed back by testers.

---

## 1. Current State

### Bank-statement parsers

- `ITransactionParser` lives at `src/VelocityCredit.Application/Abstractions/ITransactionParser.cs` (strategy pattern resolved by `TransactionParserResolver`).
- Only one implementation exists: `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs` (HDFC / SBI / ICICI / Axis auto-detection).
- The `FileFormat` enum and `UploadTransactionLogCommand` already accept `Xlsx`, `Xls` and `Pdf`, but any non-CSV upload falls through `TransactionParserResolver.Resolve(...)` and throws `UnsupportedFileFormatException`.

### Document upload / download

- `DocumentsController` exposes only `POST /documents/upload` (multipart, 5 MB limit, allowed MIME types).
- **There is no `GET /documents/{id}` or `GET /documents/{id}/download`** — testers can upload PAN/Aadhaar/salary slip files but cannot see what was actually stored against their application.
- Admin-review flows (`AdminApplicationReview.razor`) show document metadata but cannot render the file.

---

## 2. What Remains to Implement

### 2.1 Excel parser (`ExcelTransactionParser`) — P1

- Add `src/VelocityCredit.Infrastructure/Parsers/ExcelTransactionParser.cs` implementing `ITransactionParser`.
- Library choice:
  - **Preferred:** `ClosedXML` (MIT license — unambiguous for commercial use).
  - **Alternative:** `EPPlus` (Polyform Non-Commercial — only viable if a commercial license is acquired).
- Auto-detect the header row (first row where `Date`, `Description`, `Debit`, `Credit`, `Amount`, `Balance` are recognisable).
- Reuse the HDFC/SBI/ICICI column maps from `CsvTransactionParser` where possible.
- Register in `Infrastructure/DependencyInjection.cs` alongside the CSV parser.
- Add unit tests mirroring the existing `CsvTransactionParserTests` for at least one sample workbook per bank.

### 2.2 PDF parser (`PdfTransactionParser`) — P2

- Add `src/VelocityCredit.Infrastructure/Parsers/PdfTransactionParser.cs`.
- Library choice: `PdfPig` (Apache 2.0) — text extraction + basic table detection.
- Strategy: extract text by page → detect transaction-row regex patterns per-bank → normalise into `RawTransactionRow`.
- **Explicitly out of scope for the prototype** unless a real PDF sample is required for a manual-test run. Document this in the testing doc.

### 2.3 Document download endpoint — P1

- Add `GET /documents/{id}/download` to `DocumentsController`:
  - Enforce ownership (borrower can only read own documents) or admin role.
  - Stream the underlying blob (current `IDocumentStorage` already supports retrieval — verify method name in `src/VelocityCredit.Infrastructure/Storage/`).
  - Content-Type comes from the stored `Document.ContentType`.
  - Content-Disposition: `inline; filename="<original>"` for previewable types, `attachment` otherwise.
- Add `GET /documents/{id}` returning metadata-only DTO (for breadcrumbs and thumbnails).

### 2.4 Document viewer UI — P2

- New shared component `DocumentPreview.razor` in `VelocityCredit.Ui/Components/`:
  - For `image/*` → `<img src="...">`.
  - For `application/pdf` → `<iframe src="...">`.
  - Otherwise → "Download" button only.
- Reuse it from:
  - `AdminApplicationReview.razor` — document verification step.
  - `LoanApply.razor` — step 3 review of uploaded docs.
  - `BorrowerOnboarding.razor` — KYC review page.

---

## 3. Workaround for manual testing **today**

### Statements

- Testers must prepare a CSV only. Sample formats are documented in [`docs/testing/02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md`](../testing/02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md).
- Any XLSX/PDF should be converted to CSV before upload.

### Document verification

- Admins can verify documents by row ID in the DB or via the existing `AdminBorrowersController.VerifyKyc` + document-verify admin endpoints, without previewing the actual file content. Document this clearly so testers know not to expect a preview.

---

## 4. Exit criteria (sign-off for this document)

- [ ] `ExcelTransactionParser` shipped and unit-tested **or** testing docs explicitly state "XLSX/XLS not supported in this prototype; use CSV".
- [ ] `GET /documents/{id}/download` endpoint shipped and exercised from at least one page (admin or borrower).
- [ ] PDF parser status (shipped or explicitly deferred) recorded in testing doc 2.
- [ ] `docs/testing/02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md` updated to reflect the final supported upload formats.

---

**Previous:** [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md) · **Next:** [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md)
