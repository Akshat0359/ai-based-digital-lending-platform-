using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.JSInterop;
using Moq;
using VelocityCredit.Ui.Services;
using Xunit;

namespace VelocityCredit.Ui.Tests.Services;

/// <summary>
/// Tests for the Phase 03 §22.6 Razorpay JS interop helpers
/// (<c>openHostedUrlInNewTab</c> / <c>prefersReturnTo</c>).
/// </summary>
public sealed class RazorpayInteropTests
{
    [Fact]
    public async Task OpenHostedUrlInNewTabAsync_returns_false_for_blank_url_without_invoking_js()
    {
        var js = new Mock<IJSRuntime>(MockBehavior.Strict);
        var sut = new RazorpayInterop(js.Object);

        (await sut.OpenHostedUrlInNewTabAsync(string.Empty)).Should().BeFalse();
        (await sut.OpenHostedUrlInNewTabAsync(null!)).Should().BeFalse();
        (await sut.OpenHostedUrlInNewTabAsync("   ")).Should().BeFalse();

        js.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task OpenHostedUrlInNewTabAsync_invokes_js_helper_with_url()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<bool>(
                "razorpayInterop.openHostedUrlInNewTab",
                It.Is<object?[]>(a => a.Length == 1 && (string)a[0]! == "https://rzp.example/auth/abc")))
          .ReturnsAsync(true);

        var sut = new RazorpayInterop(js.Object);

        var ok = await sut.OpenHostedUrlInNewTabAsync("https://rzp.example/auth/abc");

        ok.Should().BeTrue();
        js.VerifyAll();
    }

    [Fact]
    public async Task OpenHostedUrlInNewTabAsync_returns_false_when_js_throws()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<bool>(
                It.IsAny<string>(),
                It.IsAny<object?[]>()))
          .ThrowsAsync(new JSException("popup blocked by browser"));

        var sut = new RazorpayInterop(js.Object);

        (await sut.OpenHostedUrlInNewTabAsync("https://rzp.example/x")).Should().BeFalse();
    }

    [Fact]
    public async Task PrefersReturnToAsync_invokes_js_helper_with_url()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>(
                "razorpayInterop.prefersReturnTo",
                It.IsAny<object?[]>()))
          .ReturnsAsync(Mock.Of<Microsoft.JSInterop.Infrastructure.IJSVoidResult>());

        var sut = new RazorpayInterop(js.Object);

        await sut.PrefersReturnToAsync("/my-loans/abc/auto-debit");
        await sut.PrefersReturnToAsync(null);

        js.Verify(j => j.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>(
            "razorpayInterop.prefersReturnTo", It.IsAny<object?[]>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task PrefersReturnToAsync_swallows_js_exceptions()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>(
                It.IsAny<string>(),
                It.IsAny<object?[]>()))
          .ThrowsAsync(new JSException("localStorage disabled"));

        var sut = new RazorpayInterop(js.Object);

        // Should not throw — private-browsing localStorage is best-effort UX polish.
        await sut.Invoking(s => s.PrefersReturnToAsync("/x")).Should().NotThrowAsync();
    }

    [Fact]
    public async Task OpenCheckoutAsync_returns_friendly_error_when_js_unavailable()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<RazorpayCallbackResult>(
                It.IsAny<string>(),
                It.IsAny<object?[]>()))
          .ThrowsAsync(new JSException("Razorpay SDK not loaded"));

        var sut = new RazorpayInterop(js.Object);

        var result = await sut.OpenCheckoutAsync(new RazorpayCheckoutOptions
        {
            KeyId = "rzp_test_x",
            AmountInPaise = 1_000,
            OrderId = "order_x"
        });

        result.Success.Should().BeFalse();
        result.Cancelled.Should().BeFalse();
        result.Error.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ReadReturnToAsync_returns_value_from_js()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<string?>(
                "razorpayInterop.readReturnTo",
                It.IsAny<object?[]>()))
          .ReturnsAsync("/my-loans/abc/auto-debit");

        var sut = new RazorpayInterop(js.Object);

        (await sut.ReadReturnToAsync()).Should().Be("/my-loans/abc/auto-debit");
    }

    [Fact]
    public async Task ReadReturnToAsync_returns_null_when_js_unavailable()
    {
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<string?>(
                It.IsAny<string>(),
                It.IsAny<object?[]>()))
          .ThrowsAsync(new JSException("localStorage disabled"));

        var sut = new RazorpayInterop(js.Object);

        (await sut.ReadReturnToAsync()).Should().BeNull();
    }
}
