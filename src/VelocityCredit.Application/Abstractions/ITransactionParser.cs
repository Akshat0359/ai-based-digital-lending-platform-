using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Parses bank statement files into structured transaction rows.
/// </summary>
public interface ITransactionParser
{
    bool CanParse(string contentType, string fileExtension);
    Task<ParseResult> ParseAsync(Stream fileStream, CancellationToken ct = default);
}

public record ParseResult(
    IReadOnlyList<RawTransactionRow> Rows,
    IReadOnlyList<ParseError> Errors,
    string? DetectedBankName,
    string? DetectedAccountLast4);

public record RawTransactionRow(
    DateOnly TransactionDate,
    string Description,
    decimal Amount,
    TransactionType Type,
    decimal? RunningBalance,
    int RowNumber);

public record ParseError(int RowNumber, string Column, string Message);
