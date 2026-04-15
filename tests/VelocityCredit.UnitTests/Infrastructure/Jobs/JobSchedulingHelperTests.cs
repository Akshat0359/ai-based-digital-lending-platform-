using FluentAssertions;
using VelocityCredit.Infrastructure.Jobs;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Jobs;

[Trait("Category", "Unit")]
[Trait("Feature", "Jobs")]
public class JobSchedulingHelperTests
{
    [Fact]
    public void CalculateDelayUntilIst_ReturnsPositiveDelay()
    {
        var delay = JobSchedulingHelper.CalculateDelayUntilIst(3, 0);

        delay.Should().BeGreaterThan(TimeSpan.Zero);
        delay.Should().BeLessThanOrEqualTo(TimeSpan.FromHours(24));
    }

    [Fact]
    public void GetCurrentIstDate_ReturnsDate()
    {
        var date = JobSchedulingHelper.GetCurrentIstDate();

        date.Should().BeOnOrAfter(DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-1)));
        date.Should().BeOnOrBefore(DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6)));
    }

    [Fact]
    public void CalculateDelayUntilFirstOfMonthIst_ReturnsPositiveDelay()
    {
        var delay = JobSchedulingHelper.CalculateDelayUntilFirstOfMonthIst(2, 0);

        delay.Should().BeGreaterThan(TimeSpan.Zero);
        delay.TotalDays.Should().BeLessThanOrEqualTo(32);
    }
}
