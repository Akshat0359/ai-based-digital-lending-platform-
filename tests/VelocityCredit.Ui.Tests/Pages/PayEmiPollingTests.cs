using FluentAssertions;
using Moq;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Services;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Phase 03 §22.4 — webhook-rescue polling on the EMI-pay page.
/// Tests the <see cref="PayEmi.PollForCapturedPaymentAsync"/> internal helper.
/// </summary>
public sealed class PayEmiPollingTests
{
    private static PayEmi NewPage(IPaymentsApiClient client) => new()
    {
        PaymentsApiClient = client,
        LoansApiClient = new Mock<ILoansApiClient>().Object,
        RazorpayInterop = new Mock<IRazorpayInterop>().Object,
        Navigation = new TestNavigationManager(),
    };

    [Fact]
    public async Task Returns_immediately_when_first_poll_shows_Captured()
    {
        var paymentId = Guid.NewGuid();
        var client = new Mock<IPaymentsApiClient>();
        client.Setup(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(ApiResponse<PaymentDetailDto>.Ok(
                  new PaymentDetailDto { Id = paymentId, Status = PaymentStatus.Captured }));

        var page = NewPage(client.Object);

        var result = await page.PollForCapturedPaymentAsync(paymentId, maxAttempts: 5, delayMs: 1);

        result.Should().NotBeNull();
        result!.Status.Should().Be(PaymentStatus.Captured);
        client.Verify(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Returns_when_poll_eventually_shows_Failed()
    {
        var paymentId = Guid.NewGuid();
        var client = new Mock<IPaymentsApiClient>();
        var calls = 0;
        client.Setup(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(() =>
              {
                  calls++;
                  return ApiResponse<PaymentDetailDto>.Ok(new PaymentDetailDto
                  {
                      Id = paymentId,
                      Status = calls < 3 ? PaymentStatus.Processing : PaymentStatus.Failed,
                  });
              });

        var page = NewPage(client.Object);

        var result = await page.PollForCapturedPaymentAsync(paymentId, maxAttempts: 5, delayMs: 1);

        result.Should().NotBeNull();
        result!.Status.Should().Be(PaymentStatus.Failed);
        calls.Should().Be(3);
    }

    [Fact]
    public async Task Returns_null_when_max_attempts_exhausted_without_terminal_status()
    {
        var paymentId = Guid.NewGuid();
        var client = new Mock<IPaymentsApiClient>();
        client.Setup(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(ApiResponse<PaymentDetailDto>.Ok(
                  new PaymentDetailDto { Id = paymentId, Status = PaymentStatus.Processing }));

        var page = NewPage(client.Object);

        var result = await page.PollForCapturedPaymentAsync(paymentId, maxAttempts: 4, delayMs: 1);

        result.Should().BeNull();
        client.Verify(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()), Times.Exactly(4));
    }

    [Fact]
    public async Task Swallows_transient_errors_and_keeps_polling()
    {
        var paymentId = Guid.NewGuid();
        var client = new Mock<IPaymentsApiClient>();
        var calls = 0;
        client.Setup(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(() =>
              {
                  calls++;
                  if (calls == 1) throw new HttpRequestException("transient 502");
                  return ApiResponse<PaymentDetailDto>.Ok(
                      new PaymentDetailDto { Id = paymentId, Status = PaymentStatus.Captured });
              });

        var page = NewPage(client.Object);

        var result = await page.PollForCapturedPaymentAsync(paymentId, maxAttempts: 5, delayMs: 1);

        result.Should().NotBeNull();
        result!.Status.Should().Be(PaymentStatus.Captured);
        calls.Should().Be(2);
    }

    [Fact]
    public async Task Returns_null_immediately_when_token_already_cancelled()
    {
        var paymentId = Guid.NewGuid();
        var client = new Mock<IPaymentsApiClient>();
        client.Setup(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(ApiResponse<PaymentDetailDto>.Ok(
                  new PaymentDetailDto { Id = paymentId, Status = PaymentStatus.Processing }));

        var page = NewPage(client.Object);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var result = await page.PollForCapturedPaymentAsync(paymentId, maxAttempts: 5, delayMs: 1, ct: cts.Token);

        result.Should().BeNull();
        client.Verify(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Returns_null_when_token_cancels_during_delay()
    {
        var paymentId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        var client = new Mock<IPaymentsApiClient>();
        client.Setup(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(() =>
              {
                  // cancel the CTS as soon as we observe the first call so
                  // the subsequent Task.Delay throws OperationCanceled.
                  cts.Cancel();
                  return ApiResponse<PaymentDetailDto>.Ok(
                      new PaymentDetailDto { Id = paymentId, Status = PaymentStatus.Processing });
              });

        var page = NewPage(client.Object);

        var result = await page.PollForCapturedPaymentAsync(paymentId, maxAttempts: 5, delayMs: 50, ct: cts.Token);

        result.Should().BeNull();
        client.Verify(c => c.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class TestNavigationManager : Microsoft.AspNetCore.Components.NavigationManager
    {
        public TestNavigationManager() => Initialize("https://localhost/", "https://localhost/");
        protected override void NavigateToCore(string uri, bool forceLoad) { /* no-op */ }
    }
}
