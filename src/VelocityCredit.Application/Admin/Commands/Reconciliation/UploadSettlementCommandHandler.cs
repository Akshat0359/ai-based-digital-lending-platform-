using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Handler for <see cref="UploadSettlementCommand"/>. Parses a Razorpay-style
/// settlement CSV and returns row-level diagnostics. The parsed rows are not
/// yet persisted — the prototype returns a validation summary so admins can
/// review the upload before a subsequent reconciliation run consumes the
/// settlement via <see cref="IRazorpaySettlementService"/>.
/// </summary>
public sealed class UploadSettlementCommandHandler
    : IRequestHandler<UploadSettlementCommand, Result<SettlementUploadResultDto>>
{
    private static readonly string[] RequiredColumns =
    [
        "payment_id",
        "settlement_id",
        "amount",
    ];

    private readonly ILogger<UploadSettlementCommandHandler> _logger;

    public UploadSettlementCommandHandler(ILogger<UploadSettlementCommandHandler> logger)
    {
        _logger = logger;
    }

    public Task<Result<SettlementUploadResultDto>> Handle(
        UploadSettlementCommand request, CancellationToken cancellationToken)
    {
        if (request.FileContent is null || request.FileContent.Length == 0)
        {
            return Task.FromResult(
                Result<SettlementUploadResultDto>.Failure("Settlement file is empty."));
        }

        if (request.SettlementDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return Task.FromResult(
                Result<SettlementUploadResultDto>.Failure(
                    "Settlement date cannot be in the future."));
        }

        var warnings = new List<string>();
        int total = 0;
        int valid = 0;
        int skipped = 0;

        try
        {
            using var reader = new StreamReader(
                new MemoryStream(request.FileContent),
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);

            var headerLine = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(headerLine))
            {
                return Task.FromResult(
                    Result<SettlementUploadResultDto>.Failure("Settlement file has no header row."));
            }

            var headers = SplitCsvLine(headerLine)
                .Select(h => h.Trim().ToLowerInvariant())
                .ToList();

            foreach (var required in RequiredColumns)
            {
                if (!headers.Contains(required))
                {
                    return Task.FromResult(
                        Result<SettlementUploadResultDto>.Failure(
                            $"Required column '{required}' missing from settlement file header."));
                }
            }

            var paymentIdIdx = headers.IndexOf("payment_id");
            var settlementIdIdx = headers.IndexOf("settlement_id");
            var amountIdx = headers.IndexOf("amount");

            string? line;
            int lineNumber = 1;
            while ((line = reader.ReadLine()) is not null)
            {
                lineNumber++;
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                total++;
                var cells = SplitCsvLine(line);
                if (cells.Count <= Math.Max(paymentIdIdx, Math.Max(settlementIdIdx, amountIdx)))
                {
                    skipped++;
                    warnings.Add($"Line {lineNumber}: insufficient columns.");
                    continue;
                }

                var paymentId = cells[paymentIdIdx].Trim();
                var settlementId = cells[settlementIdIdx].Trim();
                var amountRaw = cells[amountIdx].Trim();

                if (string.IsNullOrWhiteSpace(paymentId))
                {
                    skipped++;
                    warnings.Add($"Line {lineNumber}: payment_id is empty.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(settlementId))
                {
                    skipped++;
                    warnings.Add($"Line {lineNumber}: settlement_id is empty.");
                    continue;
                }

                if (!decimal.TryParse(amountRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                    || amount < 0)
                {
                    skipped++;
                    warnings.Add($"Line {lineNumber}: invalid amount '{amountRaw}'.");
                    continue;
                }

                valid++;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse settlement file {FileName}", request.FileName);
            return Task.FromResult(
                Result<SettlementUploadResultDto>.Failure(
                    $"Failed to parse settlement CSV: {ex.Message}"));
        }

        const int maxWarnings = 50;
        if (warnings.Count > maxWarnings)
        {
            var truncated = warnings.Count - maxWarnings;
            warnings = warnings.Take(maxWarnings).ToList();
            warnings.Add($"…and {truncated} more warnings truncated.");
        }

        var result = new SettlementUploadResultDto
        {
            UploadId = Guid.NewGuid(),
            TotalRows = total,
            ValidRows = valid,
            SkippedRows = skipped,
            Warnings = [.. warnings],
        };

        _logger.LogInformation(
            "Settlement upload {UploadId} for {Date}: {Valid} valid / {Skipped} skipped / {Total} total",
            result.UploadId, request.SettlementDate, valid, skipped, total);

        return Task.FromResult(Result<SettlementUploadResultDto>.Success(result));
    }

    /// <summary>
    /// Minimal CSV line splitter supporting quoted fields and escaped quotes.
    /// Does not handle embedded newlines inside a quoted field.
    /// </summary>
    private static List<string> SplitCsvLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            else
            {
                if (c == ',')
                {
                    cells.Add(sb.ToString());
                    sb.Clear();
                }
                else if (c == '"' && sb.Length == 0)
                {
                    inQuotes = true;
                }
                else
                {
                    sb.Append(c);
                }
            }
        }

        cells.Add(sb.ToString());
        return cells;
    }
}
