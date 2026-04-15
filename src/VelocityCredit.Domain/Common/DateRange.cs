namespace VelocityCredit.Domain.Common;

/// <summary>
/// Represents an inclusive date range. Used for reconciliation periods,
/// dashboard date filters, and financial year calculations.
/// </summary>
public readonly record struct DateRange
{
    public DateOnly Start { get; }
    public DateOnly End { get; }

    public DateRange(DateOnly start, DateOnly end)
    {
        if (end < start)
            throw new ArgumentException(
                $"End date ({end}) must be on or after start date ({start}).");

        Start = start;
        End = end;
    }

    /// <summary>Returns true if the given date falls within this range (inclusive).</summary>
    public bool Contains(DateOnly date) => date >= Start && date <= End;

    /// <summary>Returns true if this range shares at least one day with <paramref name="other"/>.</summary>
    public bool OverlapsWith(DateRange other) => Start <= other.End && other.Start <= End;

    /// <summary>Number of days in the range (inclusive).</summary>
    public int DurationDays => End.DayNumber - Start.DayNumber + 1;

    /// <summary>Returns the date range for the current calendar month.</summary>
    public static DateRange ThisMonth()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var start = new DateOnly(today.Year, today.Month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        return new DateRange(start, end);
    }

    /// <summary>Returns the date range for the current calendar quarter.</summary>
    public static DateRange ThisQuarter()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var quarterStart = ((today.Month - 1) / 3) * 3 + 1;
        var start = new DateOnly(today.Year, quarterStart, 1);
        var end = start.AddMonths(3).AddDays(-1);
        return new DateRange(start, end);
    }

    /// <summary>
    /// Returns the date range for the current India Financial Year (April 1 – March 31).
    /// Example: In April 2026 this returns April 1 2026 – March 31 2027.
    /// </summary>
    public static DateRange ThisFinancialYear()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fyStartYear = today.Month >= 4 ? today.Year : today.Year - 1;
        var start = new DateOnly(fyStartYear, 4, 1);
        var end = new DateOnly(fyStartYear + 1, 3, 31);
        return new DateRange(start, end);
    }
}
