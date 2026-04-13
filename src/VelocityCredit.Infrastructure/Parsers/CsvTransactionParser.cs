using System.Globalization;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.Parsers;

public class CsvTransactionParser : ITransactionParser
{
    private static readonly string[] DateFormats =
        ["dd/MM/yyyy", "dd-MM-yyyy", "MM/dd/yyyy", "yyyy-MM-dd", "dd MMM yyyy"];

    public bool CanParse(string contentType, string fileExtension) =>
        fileExtension.Equals(".csv", StringComparison.OrdinalIgnoreCase) ||
        contentType.Contains("csv", StringComparison.OrdinalIgnoreCase);

    public async Task<ParseResult> ParseAsync(
        Stream fileStream, CancellationToken ct = default)
    {
        var rows = new List<RawTransactionRow>();
        var errors = new List<ParseError>();

        using var reader = new StreamReader(fileStream);

        // Read header line
        var headerLine = await reader.ReadLineAsync(ct);
        if (string.IsNullOrWhiteSpace(headerLine))
            return new ParseResult(rows, errors, null, null);

        // Detect bank from header
        var detectedBank = DetectBank(headerLine);

        var columns = ParseCsvLine(headerLine);
        var mapping = MapColumns(columns);

        if (mapping.DateIndex < 0 || (mapping.AmountIndex < 0 && mapping.DebitIndex < 0 && mapping.CreditIndex < 0))
        {
            errors.Add(new ParseError(
                1, "Header",
                "Could not detect required columns (Date, Amount/Debit/Credit)"));
            return new ParseResult(rows, errors, detectedBank, null);
        }

        var rowNumber = 1;
        string? line;
        while ((line = await reader.ReadLineAsync(ct)) is not null)
        {
            ct.ThrowIfCancellationRequested();
            rowNumber++;

            if (string.IsNullOrWhiteSpace(line)) continue;

            var fields = ParseCsvLine(line);
            try
            {
                var row = ParseRow(fields, mapping, rowNumber);
                if (row is not null) rows.Add(row);
            }
            catch (Exception ex)
            {
                errors.Add(new ParseError(rowNumber, "Row", ex.Message));
            }
        }

        return new ParseResult(rows, errors, detectedBank, null);
    }

    // ── Row Parsing ──────────────────────────────────────────────────────────

    private static RawTransactionRow? ParseRow(string[] fields, ColumnMapping mapping, int rowNumber)
    {
        if (fields.Length <= mapping.DateIndex) return null;

        var dateStr = fields[mapping.DateIndex].Trim();
        if (!TryParseDate(dateStr, out var date)) return null;

        var description = mapping.DescriptionIndex >= 0
            && fields.Length > mapping.DescriptionIndex
                ? fields[mapping.DescriptionIndex].Trim()
                : string.Empty;

        decimal amount;
        TransactionType type;

        if (mapping.AmountIndex >= 0 && fields.Length > mapping.AmountIndex)
        {
            var raw = CleanAmount(fields[mapping.AmountIndex]);
            if (!decimal.TryParse(
                raw, NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
                return null;

            type = amount >= 0 ? TransactionType.Credit : TransactionType.Debit;
            amount = Math.Abs(amount);
        }
        else
        {
            decimal debit = 0, credit = 0;

            if (mapping.DebitIndex >= 0 && fields.Length > mapping.DebitIndex)
                decimal.TryParse(
                    CleanAmount(fields[mapping.DebitIndex]),
                    NumberStyles.Number, CultureInfo.InvariantCulture, out debit);

            if (mapping.CreditIndex >= 0 && fields.Length > mapping.CreditIndex)
                decimal.TryParse(
                    CleanAmount(fields[mapping.CreditIndex]),
                    NumberStyles.Number, CultureInfo.InvariantCulture, out credit);

            if (debit > 0) { amount = debit; type = TransactionType.Debit; }
            else if (credit > 0) { amount = credit; type = TransactionType.Credit; }
            else return null;
        }

        decimal? balance = null;
        if (mapping.BalanceIndex >= 0 && fields.Length > mapping.BalanceIndex
            && decimal.TryParse(
                CleanAmount(fields[mapping.BalanceIndex]),
                NumberStyles.Number, CultureInfo.InvariantCulture, out var bal))
        {
            balance = bal;
        }

        return new RawTransactionRow(date, description, amount, type, balance, rowNumber);
    }

    // ── Date Parsing ─────────────────────────────────────────────────────────

    private static bool TryParseDate(string input, out DateOnly result)
    {
        foreach (var fmt in DateFormats)
        {
            if (DateOnly.TryParseExact(
                input, fmt, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out result))
                return true;
        }

        result = default;
        return false;
    }

    // ── Column Mapping ───────────────────────────────────────────────────────

    private static ColumnMapping MapColumns(string[] headers)
    {
        int date = -1, desc = -1, amount = -1, debit = -1, credit = -1, balance = -1;

        for (var i = 0; i < headers.Length; i++)
        {
            var h = headers[i].Trim().ToLowerInvariant();

            if (date < 0 && h.Contains("date"))
                date = i;
            else if (desc < 0 && (h.Contains("description") || h.Contains("narration")
                || h.Contains("particulars") || h.Contains("details")))
                desc = i;
            else if (debit < 0 && (h.Contains("debit")
                || h.Contains("withdrawal") || h == "dr"))
                debit = i;
            else if (credit < 0 && (h.Contains("credit")
                || h.Contains("deposit") || h == "cr"))
                credit = i;
            else if (balance < 0 && h.Contains("balance"))
                balance = i;
            else if (amount < 0 && h.Contains("amount"))
                amount = i;
        }

        return new ColumnMapping(date, desc, amount, debit, credit, balance);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string CleanAmount(string raw) =>
        raw.Replace("₹", "").Replace("Rs", "").Replace("INR", "")
           .Replace(",", "").Replace(" ", "").Trim();

    private static string? DetectBank(string header)
    {
        var upper = header.ToUpperInvariant();
        if (upper.Contains("HDFC")) return "HDFC Bank";
        if (upper.Contains("STATE BANK") || upper.Contains("SBI")) return "State Bank of India";
        if (upper.Contains("ICICI")) return "ICICI Bank";
        return null;
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var inQuotes = false;
        var current = new System.Text.StringBuilder();

        foreach (var c in line)
        {
            if (c == '"') { inQuotes = !inQuotes; continue; }
            if (c == ',' && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(c);
        }

        fields.Add(current.ToString());
        return fields.ToArray();
    }

    private record ColumnMapping(
        int DateIndex,
        int DescriptionIndex,
        int AmountIndex,
        int DebitIndex,
        int CreditIndex,
        int BalanceIndex);
}
