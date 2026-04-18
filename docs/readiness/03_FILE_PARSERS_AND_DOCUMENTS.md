# 03 — File Parsers & Document Download

> **Status:** 🟡 P1 — Only CSV bank statements parse today, and uploaded KYC / supporting documents cannot be viewed back by testers.

---

## 1. Current State

### Bank-statement parsers

- `ITransactionParser` lives at `src/VelocityCredit.Application/Abstractions/ITransactionParser.cs` (strategy pattern resolved by `TransactionParserResolver`).
- Only one implementation exists: `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs` (HDFC / SBI / ICICI / Axis auto-detection).
- The `FileFormat` enum and `UploadTransactionLogCommand` already accept `Xlsx`, `Xls` and `Pdf`, but any non-CSV upload falls through `TransactionParserResolver.Resolve(...)` and throws `UnsupportedFileFormatException`.

### Document upload / download

- `DocumentsController` exposes `POST /documents/upload` (multipart, 5 MB limit, allowed MIME types) **and** `GET /documents/{id}` + `GET /documents/{id}/download` (ownership-enforced).
- Admin-review flows (`AdminApplicationReview.razor`, `AdminKycReview.razor`) can now preview images/PDFs inline and download the raw file via shared admin download endpoints.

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

### 2.3 Document download endpoint — ✅ Shipped (2026-04)

Implemented in this iteration:

- `GET /api/v1/documents/{id}/download` on `DocumentsController` — borrower-self download with ownership enforcement (direct `Borrower` ownership or via `LoanApplication.BorrowerId`).
- `GET /api/v1/documents/{id}` on `DocumentsController` — metadata-only DTO.
- `GET /api/v1/admin/loans/{loanId}/documents/{documentId}/download` on `AdminLoansController`, gated by `AdminPolicyNames.Lending.ReviewDocuments`.
- `GET /api/v1/admin/applications/{applicationId}/documents/{documentId}/download` on `AdminApplicationsController`, gated by `AdminPolicyNames.Lending.ReviewDocuments`.
- `GET /api/v1/admin/borrowers/{borrowerId}/documents` and `.../documents/{id}/download` on `AdminBorrowersController` — KYC document list + stream for the Admin KYC Review page.
- All endpoints set `Content-Disposition: inline` for `image/*` and `application/pdf`, `attachment` otherwise, and enable HTTP range requests.

### 2.4 Document viewer UI — ✅ Shipped (2026-04)

- `DocumentViewerDialog.razor` in `VelocityCredit.AdminUi/Pages/` renders images inline, PDFs in an `<iframe>`, and falls back to a download-only message for other types.
- Wired into `AdminKycReview.razor` (KYC documents tab) and `AdminApplicationReview.razor` (Documents tab) — each row has both **View** and **Download** actions.
- Shared `velocityCreditDownloads.saveAs` JS helper drives the download button and is loaded from both `Web/wwwroot/index.html` and `AdminWeb/wwwroot/index.html`.

### 2.5 Configuration note — `DocumentStorage:BasePath`

Both `src/VelocityCredit.Api/appsettings.Development.json` and `src/VelocityCredit.AdminApi/appsettings.Development.json` now define:

```json
"DocumentStorage": {
  "BasePath": "/tmp/velocity_credit_uploads",
  "MaxFileSizeBytes": 5242880
}
```

Both APIs **must** point at the same absolute path (use e.g. `C:/velocity_credit_uploads` on Windows dev boxes); a relative path won't work once the two processes run on separate machines.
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
- [x] `GET /documents/{id}/download` endpoint shipped and exercised from at least one page (admin or borrower).
- [ ] PDF parser status (shipped or explicitly deferred) recorded in testing doc 2.
- [ ] `docs/testing/02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md` updated to reflect the final supported upload formats.

---

**Previous:** [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md) · **Next:** [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md)
