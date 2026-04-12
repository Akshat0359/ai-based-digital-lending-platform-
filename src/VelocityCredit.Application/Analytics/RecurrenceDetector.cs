using System.Text.RegularExpressions;

namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Detects recurring transactions by grouping on normalised description and analysing intervals.
/// </summary>
public partial class RecurrenceDetector
{
    public IReadOnlyList<RecurrenceMatch> Detect(
        IReadOnlyList<TransactionForDetection> transactions)
    {
        var results = new List<RecurrenceMatch>();

        var groups = transactions
            .GroupBy(t => NormaliseDescription(t.Description))
            .Where(g => g.Count() >= 2);

        foreach (var group in groups)
        {
            var sorted = group.OrderBy(t => t.TransactionDate).ToList();
            if (sorted.Count < 2) continue;

            var intervals = new List<int>();
            for (var i = 1; i < sorted.Count; i++)
            {
                intervals.Add(
                    sorted[i].TransactionDate.DayNumber
                    - sorted[i - 1].TransactionDate.DayNumber);
            }

            var pattern = DetectPattern(intervals);
            if (pattern is null) continue;

            foreach (var tx in sorted)
            {
                results.Add(new RecurrenceMatch(tx.Id, pattern));
            }
        }

        return results;
    }

    private static string? DetectPattern(List<int> intervals)
    {
        if (intervals.Count == 0) return null;

        // Monthly: 28-32 days, need at least 2 intervals (3 transactions)
        if (intervals.Count >= 2 && intervals.All(i => i is >= 28 and <= 32))
            return "Monthly";

        // Bi-Weekly: 13-16 days
        if (intervals.Count >= 2 && intervals.All(i => i is >= 13 and <= 16))
            return "Bi-Weekly";

        // Weekly: 6-8 days
        if (intervals.Count >= 2 && intervals.All(i => i is >= 6 and <= 8))
            return "Weekly";

        return null;
    }

    private static string NormaliseDescription(string description)
    {
        var lower = description.ToLowerInvariant().Trim();
        return NumberPattern().Replace(lower, "");
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberPattern();
}

public record TransactionForDetection(
    Guid Id,
    string Description,
    DateOnly TransactionDate);

public record RecurrenceMatch(Guid TransactionId, string Pattern);
