using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services.Razorpay;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services.Razorpay;

public class DisbursementBalanceGuardTests
{
    private readonly Mock<IRazorpayService> _razorpay = new();

    private DisbursementBalanceGuard CreateGuard(decimal balance, decimal buffer = 10_000m)
    {
        _razorpay.Setup(r => r.GetMerchantBalanceAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RazorpayBalanceSnapshot(balance, "INR", DateTime.UtcNow));

        var options = new RazorpayOptions { DisbursementSafetyBufferRupees = buffer };
        var monitor = Mock.Of<IOptionsMonitor<RazorpayOptions>>(m => m.CurrentValue == options);

        return new DisbursementBalanceGuard(
            _razorpay.Object, monitor, NullLogger<DisbursementBalanceGuard>.Instance);
    }

    [Fact]
    public async Task Sufficient_when_balance_exceeds_amount_plus_buffer()
    {
        var g = CreateGuard(balance: 100_000m, buffer: 10_000m);
        var r = await g.CheckAsync(50_000m);
        r.IsSufficient.Should().BeTrue();
        r.RequiredBalance.Should().Be(60_000m);
    }

    [Fact]
    public async Task Insufficient_when_buffer_violated()
    {
        var g = CreateGuard(balance: 55_000m, buffer: 10_000m);
        var r = await g.CheckAsync(50_000m);
        r.IsSufficient.Should().BeFalse();
        r.CurrentBalance.Should().Be(55_000m);
        r.RequiredBalance.Should().Be(60_000m);
    }

    [Fact]
    public async Task Sufficient_at_exact_threshold()
    {
        var g = CreateGuard(balance: 60_000m, buffer: 10_000m);
        var r = await g.CheckAsync(50_000m);
        r.IsSufficient.Should().BeTrue();
    }

    [Fact]
    public async Task Negative_buffer_treated_as_zero()
    {
        var g = CreateGuard(balance: 50_000m, buffer: -1m);
        var r = await g.CheckAsync(50_000m);
        r.IsSufficient.Should().BeTrue();
        r.RequiredBalance.Should().Be(50_000m);
    }

    [Fact]
    public async Task Zero_amount_throws()
    {
        var g = CreateGuard(balance: 100_000m);
        var act = () => g.CheckAsync(0m);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Negative_amount_throws()
    {
        var g = CreateGuard(balance: 100_000m);
        var act = () => g.CheckAsync(-1m);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }
}
