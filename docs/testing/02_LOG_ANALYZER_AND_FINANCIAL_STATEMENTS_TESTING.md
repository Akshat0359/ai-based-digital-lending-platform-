# Document 2: Log Analyzer & Financial Statements Testing

## Table of Contents

1. [Overview](#1-overview)
2. [Prepare Sample Bank Statement Files](#2-prepare-sample-bank-statement-files)
3. [Upload Bank Statement (Log Analyzer)](#3-upload-bank-statement-log-analyzer)
4. [View Transaction Logs](#4-view-transaction-logs)
5. [View Parsed Transactions](#5-view-parsed-transactions)
6. [Financial Statement Generation](#6-financial-statement-generation)
7. [Income Analysis Testing](#7-income-analysis-testing)
8. [Expense Analysis Testing](#8-expense-analysis-testing)
9. [Savings Analysis Testing](#9-savings-analysis-testing)
10. [Category Override Testing](#10-category-override-testing)
11. [Admin Analytics Testing](#11-admin-analytics-testing)
12. [Negative & Edge Case Testing](#12-negative--edge-case-testing)

---

## 1. Overview

The **Log Analyzer** module processes uploaded bank statement files (CSV format) and:
1. Parses transactions from the file
2. Categorizes each transaction (Salary, Rent, EMI, Groceries, etc.)
3. Detects recurring patterns
4. Generates a **Financial Statement** with income/expense/savings summaries
5. Provides detailed analysis endpoints for Income, Expenses, and Savings

### Architecture Flow

```
Upload CSV → Parse Transactions → Categorize → Detect Recurrence
                                                      ↓
                                            Generate Financial Statement
                                                      ↓
                                    Income / Expense / Savings Analysis
```

### Prerequisites

- ✅ User is registered and logged in (see Document 1)
- ✅ Valid JWT access token available
- ✅ Borrower profile created (see Document 1, Section 8)

---

## 2. Prepare Sample Bank Statement Files

The parser supports **CSV files** with the following recognized column headers.

### Sample CSV File: `sample_bank_statement.csv`

Create a CSV file with the following content for testing. The parser auto-detects column mappings based on headers.

#### Format A: Separate Debit/Credit Columns (Indian bank style)

```csv
Date,Description,Debit,Credit,Balance
01/01/2026,Salary - TCS,,75000.00,175000.00
02/01/2026,Rent Payment - Jan,25000.00,,150000.00
03/01/2026,Grocery - Big Bazaar,4500.00,,145500.00
05/01/2026,EMI - Car Loan,12000.00,,133500.00
07/01/2026,Electricity Bill - BESCOM,2100.00,,131400.00
10/01/2026,Freelance Payment,,15000.00,146400.00
12/01/2026,Online Shopping - Amazon,3200.00,,143200.00
15/01/2026,Mobile Recharge - Jio,499.00,,142701.00
18/01/2026,Restaurant - Barbeque Nation,2800.00,,139901.00
20/01/2026,Mutual Fund SIP,5000.00,,134901.00
25/01/2026,ATM Withdrawal,10000.00,,124901.00
28/01/2026,Insurance Premium - LIC,3500.00,,121401.00
01/02/2026,Salary - TCS,,75000.00,196401.00
02/02/2026,Rent Payment - Feb,25000.00,,171401.00
04/02/2026,Grocery - More Supermarket,3800.00,,167601.00
06/02/2026,EMI - Car Loan,12000.00,,155601.00
08/02/2026,Water Bill,450.00,,155151.00
11/02/2026,Freelance Payment,,12000.00,167151.00
14/02/2026,Gift Shopping - Valentine's,5500.00,,161651.00
20/02/2026,Mutual Fund SIP,5000.00,,156651.00
22/02/2026,Medical Expenses,1500.00,,155151.00
25/02/2026,Internet Bill - ACT,999.00,,154152.00
01/03/2026,Salary - TCS,,75000.00,229152.00
03/03/2026,Rent Payment - Mar,25000.00,,204152.00
05/03/2026,Grocery - Reliance Fresh,4200.00,,199952.00
07/03/2026,EMI - Car Loan,12000.00,,187952.00
10/03/2026,Freelance Payment,,18000.00,205952.00
15/03/2026,Travel - IRCTC,2500.00,,203452.00
20/03/2026,Mutual Fund SIP,5000.00,,198452.00
28/03/2026,Insurance Premium - LIC,3500.00,,194952.00
```

> **Save this file** on your local machine as `sample_bank_statement.csv`

#### Format B: Single Amount Column

```csv
Date,Narration,Amount,Balance
2026-01-01,Salary Credit,75000.00,175000.00
2026-01-02,Rent Payment,-25000.00,150000.00
2026-01-05,EMI Auto Debit,-12000.00,138000.00
2026-01-10,UPI Credit - Freelance,15000.00,153000.00
2026-01-15,Swiggy Food Delivery,-850.00,152150.00
```

#### Format C: HDFC-Style Headers (auto-detected bank)

> ⚠️ **Important:** The CSV parser reads the **first line** as the header row. If your bank statement export includes a preamble line (e.g., `"HDFC Bank Statement,,,,,"`), you must **remove it** before uploading, or the parser will fail to detect column mappings.

```csv
Date,Narration,Withdrawal,Deposit,Closing Balance
01/01/2026,NEFT-SAL-TCS,,75000.00,175000.00
02/01/2026,RENT-PMT-UPI,25000.00,,150000.00
05/01/2026,EMI-CARLOAN-AUTO,12000.00,,138000.00
```

The bank name "HDFC Bank" is auto-detected from the header if it contains "HDFC".

### Supported Date Formats

The parser recognizes these date formats:
- `dd/MM/yyyy` (e.g., 01/01/2026)
- `dd-MM-yyyy` (e.g., 01-01-2026)
- `MM/dd/yyyy` (e.g., 01/01/2026)
- `yyyy-MM-dd` (e.g., 2026-01-01)
- `dd MMM yyyy` (e.g., 01 Jan 2026)

### Supported Column Headers

| Column Type | Recognized Headers |
|-------------|-------------------|
| Date | Any header containing "date" |
| Description | "description", "narration", "particulars", "details" |
| Debit | "debit", "withdrawal", "dr" |
| Credit | "credit", "deposit", "cr" |
| Balance | Any header containing "balance" |
| Amount | Any header containing "amount" |

---

## 3. Upload Bank Statement (Log Analyzer)

### Test 3.1: Upload via UI

**Steps:**
1. Navigate to `/analytics/upload` (Upload Transaction Log page)
2. **Verify page loads** with:
   - File upload area (drag-and-drop supported)
   - Bank name dropdown selector
   - Previous upload history section
3. Select or drag-drop `sample_bank_statement.csv`
4. Optionally select a bank from the dropdown (e.g., "HDFC Bank")
5. Click **Upload**

**Expected Result:**
- ✅ Upload succeeds with success message
- ✅ New log entry appears in the "Previous Uploads" list
- ✅ Parse status shows: `Pending` → `Parsing` → `Parsed` (may happen quickly)
- ✅ Record count displays the number of parsed transactions

### Test 3.2: Upload via API

**Request:**
```http
POST /api/v1/analytics/upload
Authorization: Bearer <your-access-token>
Content-Type: multipart/form-data

Form fields:
  file: [select sample_bank_statement.csv]
  bankName: "HDFC Bank"  (optional)
```

**Using curl:**
```bash
curl -X POST "https://localhost:<port>/api/v1/analytics/upload" \
  -H "Authorization: Bearer <your-access-token>" \
  -F "file=@sample_bank_statement.csv" \
  -F "bankName=HDFC Bank"
```

**Expected Response (201 Created):**
```json
{
  "success": true,
  "message": "Statement uploaded successfully",
  "data": {
    "id": "<transaction-log-guid>",
    "fileName": "sample_bank_statement.csv",
    "createdAtUtc": "2026-04-16T...",
    "recordCount": 30,
    "parseStatus": "Parsed",
    "bankName": "HDFC Bank"
  }
}
```

**What to verify:**
- ✅ `id` is a valid GUID (save this — you'll need it for subsequent tests)
- ✅ `parseStatus` is `Parsed` (or `PartiallyParsed` if some rows had issues)
- ✅ `recordCount` matches the number of transaction rows in the CSV
- ✅ `bankName` is populated (either from hint or auto-detected)

### Test 3.3: Upload Multiple Statements

**Steps:**
1. Upload a second CSV file (Format B or C)
2. **Verify:** Both logs appear in the list, each with its own ID

---

## 4. View Transaction Logs

### Test 4.1: List All Transaction Logs

**Request:**
```http
GET /api/v1/analytics/logs?page=1&pageSize=20
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "<log-guid>",
        "fileName": "sample_bank_statement.csv",
        "createdAtUtc": "...",
        "recordCount": 30,
        "parseStatus": "Parsed",
        "bankName": "HDFC Bank"
      }
    ],
    "totalCount": 1,
    "page": 1,
    "pageSize": 20
  }
}
```

**What to verify:**
- ✅ All uploaded logs are listed
- ✅ Pagination works (try `page=1&pageSize=5`)
- ✅ Each log shows correct record count and parse status

### Test 4.2: Verify Ownership Isolation

**Steps:**
1. Register a **second user** (e.g., `testuser2@example.com`)
2. Login as the second user
3. Call `GET /api/v1/analytics/logs`
4. **Expected:** Empty list — second user should NOT see first user's logs

---

## 5. View Parsed Transactions

### Test 5.1: Get All Transactions for a Log

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/transactions?page=1&pageSize=50
Authorization: Bearer <your-access-token>
```

Replace `{logId}` with the GUID from the upload response.

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "<record-guid>",
        "transactionDate": "2026-01-01",
        "description": "Salary - TCS",
        "amount": 75000.00,
        "transactionType": "Credit",
        "category": "Salary",
        "subCategory": null,
        "isRecurring": true,
        "recurrencePattern": "Monthly",
        "effectiveCategory": "Salary",
        "runningBalance": 175000.00
      },
      {
        "id": "<record-guid>",
        "transactionDate": "2026-01-02",
        "description": "Rent Payment - Jan",
        "amount": 25000.00,
        "transactionType": "Debit",
        "category": "Rent",
        "subCategory": null,
        "isRecurring": true,
        "recurrencePattern": "Monthly",
        "effectiveCategory": "Rent",
        "runningBalance": 150000.00
      }
    ],
    "totalCount": 30,
    "page": 1,
    "pageSize": 50
  }
}
```

**What to verify:**
- ✅ Each transaction has a `category` assigned by the auto-categorization engine
- ✅ `transactionType` is either `Credit` (income) or `Debit` (expense)
- ✅ `isRecurring` flag is set for detected recurring transactions
- ✅ `runningBalance` is populated from the CSV (if available)
- ✅ Amounts use ₹ INR rounding (2 decimal places)

### Test 5.2: Filter by Category

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/transactions?category=Salary
Authorization: Bearer <your-access-token>
```

**Expected:** Only salary transactions returned

### Test 5.3: Filter by Transaction Type

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/transactions?type=Credit
Authorization: Bearer <your-access-token>
```

**Expected:** Only credit (income) transactions returned

### Test 5.4: Filter by Date Range

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/transactions?dateFrom=2026-02-01&dateTo=2026-02-28
Authorization: Bearer <your-access-token>
```

**Expected:** Only February 2026 transactions returned

### Test 5.5: Combined Filters

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/transactions?type=Debit&category=Rent&dateFrom=2026-01-01&dateTo=2026-03-31
Authorization: Bearer <your-access-token>
```

**Expected:** Only rent debit transactions within the date range

---

## 6. Financial Statement Generation

### Test 6.1: Get Financial Statement

The financial statement is auto-generated after successful parsing.

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/statement
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "id": "<statement-guid>",
    "transactionLogId": "<log-guid>",
    "periodStart": "2026-01-01",
    "periodEnd": "2026-03-28",
    "totalIncome": 270000.00,
    "totalExpenses": 175349.00,
    "netSavings": 94651.00,
    "savingsRate": 35.06,
    "averageMonthlyIncome": 90000.00,
    "averageMonthlyExpenses": 58449.67,
    "incomeBreakdown": "{\"Salary\": 225000, \"Freelance\": 45000}",
    "expenseBreakdown": "{\"Rent\": 75000, \"EMI\": 36000, \"Grocery\": 12500, ...}",
    "monthlyTrends": "[{\"month\":\"2026-01\",\"income\":90000,\"expense\":68599}, ...]",
    "topExpenseCategories": "[\"Rent\", \"EMI\", \"Grocery\", \"Investment\", \"Shopping\"]",
    "incomeStabilityScore": 85.5,
    "recurringExpenseTotal": 111000.00,
    "transactionCount": 30,
    "generatedAt": "2026-04-16T..."
  }
}
```

**What to verify:**
- ✅ `periodStart` and `periodEnd` match the first/last transaction dates
- ✅ `totalIncome` = sum of all Credit transactions
- ✅ `totalExpenses` = sum of all Debit transactions
- ✅ `netSavings` = `totalIncome` - `totalExpenses`
- ✅ `savingsRate` = (`netSavings` / `totalIncome`) × 100
- ✅ `incomeBreakdown` is a JSON object with category → amount mapping
- ✅ `expenseBreakdown` is a JSON object with category → amount mapping
- ✅ `monthlyTrends` is a JSON array with monthly income/expense data
- ✅ `topExpenseCategories` lists top 5 expense categories
- ✅ `incomeStabilityScore` is present (requires 3+ months of data)
- ✅ `transactionCount` matches total parsed transactions

---

## 7. Income Analysis Testing

### Test 7.1: Get Income Analysis

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/income
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "totalIncome": 270000.00,
    "averageMonthlyIncome": 90000.00,
    "incomeBreakdown": "{\"Salary\": 225000, \"Freelance\": 45000}",
    "incomeStabilityScore": 85.5,
    "monthlyIncomeTrend": "[{\"month\":\"2026-01\",\"income\":90000}, ...]"
  }
}
```

**What to verify:**
- ✅ `totalIncome` aggregates all Credit transactions
- ✅ `incomeBreakdown` categorizes income sources
- ✅ `incomeStabilityScore` evaluates income consistency (higher = more stable)
- ✅ `monthlyIncomeTrend` shows income per month
- ✅ Salary income is dominant (as expected from test data)

---

## 8. Expense Analysis Testing

### Test 8.1: Get Expense Analysis

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/expenses
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "totalExpenses": 175349.00,
    "averageMonthlyExpenses": 58449.67,
    "expenseBreakdown": "{\"Rent\": 75000, \"EMI\": 36000, \"Grocery\": 12500, ...}",
    "topExpenseCategories": "[\"Rent\", \"EMI\", \"Grocery\", \"Investment\", \"Shopping\"]",
    "monthlyExpenseTrend": "[{\"month\":\"2026-01\",\"expense\":68599}, ...]",
    "recurringExpenseTotal": 111000.00
  }
}
```

**What to verify:**
- ✅ `totalExpenses` aggregates all Debit transactions
- ✅ `expenseBreakdown` categorizes expenses
- ✅ `topExpenseCategories` lists the highest-spend categories
- ✅ `recurringExpenseTotal` sums recurring debit amounts
- ✅ Rent and EMI are identified as recurring expenses

---

## 9. Savings Analysis Testing

### Test 9.1: Get Savings Analysis

**Request:**
```http
GET /api/v1/analytics/logs/{logId}/savings
Authorization: Bearer <your-access-token>
```

**Expected Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "totalIncome": 270000.00,
    "totalExpenses": 175349.00,
    "netSavings": 94651.00,
    "savingsRate": 35.06,
    "monthlySavingsTrend": "[{\"month\":\"2026-01\",\"savings\":21401}, ...]",
    "savingsRateCategory": "Good"
  }
}
```

**What to verify:**
- ✅ `netSavings` = `totalIncome` - `totalExpenses`
- ✅ `savingsRate` percentage is calculated correctly
- ✅ `savingsRateCategory` classifies the savings pattern (e.g., "Good", "Excellent", "Needs Improvement")
- ✅ `monthlySavingsTrend` shows savings per month

### Savings Rate Categories (Expected)

| Savings Rate | Category |
|-------------|----------|
| < 10% | Critical |
| 10–20% | Needs Improvement |
| 20–30% | Average |
| 30–50% | Good |
| > 50% | Excellent |

---

## 10. Category Override Testing

### Test 10.1: Override Auto-Categorized Transaction

Sometimes the auto-categorization may not be accurate. Users can override categories.

**Step 1:** Get a transaction ID from Test 5.1 (e.g., "ATM Withdrawal" which might be categorized as "Cash Withdrawal")

**Step 2:** Override the category

**Request:**
```http
PUT /api/v1/analytics/transactions/{transactionId}/category
Authorization: Bearer <your-access-token>
Content-Type: application/json

{
  "category": "Personal Expenses",
  "subCategory": "Emergency Fund"
}
```

**Expected Response (200 OK):**
- ✅ Transaction returned with updated `category` and `subCategory`
- ✅ `effectiveCategory` reflects the override

### Test 10.2: Verify Override Persists

**Steps:**
1. Fetch the same transaction via `GET /api/v1/analytics/logs/{logId}/transactions`
2. **Expected:** The overridden transaction shows the new category

### Test 10.3: Invalid Category Override (Negative)

| Scenario | Expected |
|----------|----------|
| Empty category | 400 Bad Request |
| Category > 100 chars | 400 Bad Request |
| Non-existent transaction ID | 404 Not Found |
| Transaction belonging to another user | 404 Not Found |

---

## 11. Admin Analytics Testing

> **Prerequisites:** You need Admin API access. Use Admin credentials.

### Test 11.1: View Borrower Financial Statements (Admin)

**Request (Admin API):**
```http
GET /api/v1/admin/borrowers/{borrowerId}/financial-statements?pageNumber=1&pageSize=20
Authorization: Bearer <admin-access-token>
```

**Expected (200 OK):**
- ✅ Admin can see the borrower's transaction logs
- ✅ Includes parse status, record count, and bank name

### Test 11.2: View Specific Financial Statement (Admin)

**Request (Admin API):**
```http
GET /api/v1/admin/analytics/logs/{logId}/statement
Authorization: Bearer <admin-access-token>
```

> **Note:** The admin statement detail route is `GET /api/v1/admin/analytics/logs/{logId}/statement` (defined in `AdminAnalyticsController.GetFinancialStatement`), **not** under `/admin/borrowers/{borrowerId}/financial-statements/{logId}`.

**Expected (200 OK):** Full financial statement details for admin review

---

## 12. Negative & Edge Case Testing

### Test 12.1: Upload Without Authentication

```http
POST /api/v1/analytics/upload
Content-Type: multipart/form-data
(no Authorization header)
```

**Expected:** 401 Unauthorized

### Test 12.2: Upload Empty File

Upload a 0-byte CSV file.
**Expected:** 400 Bad Request — "No file was provided"

### Test 12.3: Upload File Exceeding 10 MB

Create a large CSV file > 10 MB.
**Expected:** 413 Payload Too Large — "File size must not exceed 10 MB"

### Test 12.4: Upload Non-CSV File

Upload a `.pdf` or `.xlsx` file.
**Expected:** Error or unsupported format message (currently only CSV parser is implemented)

### Test 12.5: Upload Malformed CSV

```csv
Date,Description,Debit,Credit,Balance
not-a-date,Test Transaction,abc,,100.00
```

**Expected:**
- Parse status: `PartiallyParsed` or `Failed`
- `parseErrors` field populated with error details

### Test 12.6: Access Another User's Log

1. Login as User B
2. Try `GET /api/v1/analytics/logs/{userA-logId}/transactions`
3. **Expected:** 404 Not Found (ownership enforced)

### Test 12.7: Financial Statement for Unparsed Log

If a log has `ParseStatus = Failed`:
```http
GET /api/v1/analytics/logs/{failed-logId}/statement
```
**Expected:** 404 Not Found

---

## UI Pages to Test

| Page | Route | Key Actions |
|------|-------|-------------|
| Upload Transaction Log | `/analytics/upload` | Upload CSV, view upload history |
| Transaction Viewer | `/analytics/logs/{logId}/transactions` | Browse parsed transactions with filters |
| Financial Statement | `/analytics/logs/{logId}/statement` | View generated financial summary |
| Income Analysis | `/analytics/logs/{logId}/income` | Income breakdown and trends |
| Expense Analysis | `/analytics/logs/{logId}/expenses` | Expense breakdown and top categories |
| Savings Analysis | `/analytics/logs/{logId}/savings` | Savings rate and trends |
| Admin Log Analyzer | Admin page | View all borrower statements |

---

**Previous:** [Document 1: Prerequisites & Authentication](01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md)
**Next:** [Document 3: AI Features & Chatbot Testing](03_AI_FEATURES_AND_CHATBOT_TESTING.md)
