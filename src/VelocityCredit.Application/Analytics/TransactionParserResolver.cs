using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Resolves the appropriate transaction parser based on content type and file extension.
/// </summary>
public class TransactionParserResolver
{
    private readonly IEnumerable<ITransactionParser> _parsers;

    public TransactionParserResolver(IEnumerable<ITransactionParser> parsers) =>
        _parsers = parsers;

    public ITransactionParser Resolve(string contentType, string extension) =>
        _parsers.FirstOrDefault(p => p.CanParse(contentType, extension))
        ?? throw new NotSupportedException($"No parser found for file type '{extension}'");
}
