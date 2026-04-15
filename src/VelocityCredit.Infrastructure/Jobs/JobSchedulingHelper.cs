namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Helper for calculating initial delay until a target IST (India Standard Time) schedule.
/// Used by all scheduled background jobs to align execution to IST business hours.
/// </summary>
internal static class JobSchedulingHelper
{
    private static readonly TimeSpan IstOffset = TimeSpan.FromHours(5.5);

    /// <summary>
    /// Calculates the delay from now until the next occurrence of the specified IST time.
    /// If the time has already passed today, returns delay until the same time tomorrow.
    /// </summary>
    public static TimeSpan CalculateDelayUntilIst(int hour, int minute)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var nowIst = nowUtc.ToOffset(IstOffset);

        var targetIst = new DateTimeOffset(
            nowIst.Year, nowIst.Month, nowIst.Day, hour, minute, 0, IstOffset);

        if (targetIst <= nowUtc)
            targetIst = targetIst.AddDays(1);

        return targetIst - nowUtc;
    }

    /// <summary>Gets the current IST date.</summary>
    public static DateOnly GetCurrentIstDate()
    {
        var istNow = DateTimeOffset.UtcNow.ToOffset(IstOffset);
        return DateOnly.FromDateTime(istNow.DateTime);
    }

    /// <summary>
    /// Calculates delay until the next first-of-month at the specified IST time.
    /// </summary>
    public static TimeSpan CalculateDelayUntilFirstOfMonthIst(int hour, int minute)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var nowIst = nowUtc.ToOffset(IstOffset);

        var targetMonth = nowIst.Day == 1 && nowIst.TimeOfDay < new TimeSpan(hour, minute, 0)
            ? nowIst
            : nowIst.AddMonths(1);

        var targetIst = new DateTimeOffset(
            targetMonth.Year, targetMonth.Month, 1, hour, minute, 0, IstOffset);

        return targetIst - nowUtc;
    }
}
