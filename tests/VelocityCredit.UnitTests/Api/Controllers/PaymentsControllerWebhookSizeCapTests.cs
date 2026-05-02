using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System.Text;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Phase 04 §27.2 — webhook body size cap. Verifies that the webhook
/// endpoint rejects oversize payloads with HTTP 413 *before* HMAC
/// verification runs (defence-in-depth against tamper-DoS).
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public class PaymentsControllerWebhookSizeCapTests
{
    private const int MaxBytes = 1024;

    private readonly Mock<IMediator> _mediator = new();
    private readonly RazorpayOptions _options = new()
    {
        Mode = RazorpayMode.Mock,
        MaxWebhookBodyBytes = MaxBytes,
    };

    private PaymentsController CreateSut(string body, long? contentLength = null, string? signature = "sig")
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        ctx.Request.ContentLength = contentLength ?? body.Length;
        if (signature is not null)
            ctx.Request.Headers["X-Razorpay-Signature"] = signature;

        var controller = new PaymentsController(_mediator.Object, NullLogger<PaymentsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = ctx },
        };
        return controller;
    }

    private IOptionsMonitor<RazorpayOptions> Monitor()
    {
        var m = new Mock<IOptionsMonitor<RazorpayOptions>>();
        m.SetupGet(x => x.CurrentValue).Returns(_options);
        return m.Object;
    }

    [Fact]
    public async Task Webhook_returns_413_when_ContentLength_exceeds_cap()
    {
        var body = new string('x', 32);
        var sut = CreateSut(body, contentLength: MaxBytes + 1);

        var result = await sut.Webhook(Monitor(), CancellationToken.None);

        var status = result.Should().BeOfType<ObjectResult>().Subject;
        status.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        // Mediator must NOT be invoked — body was rejected pre-dispatch.
        _mediator.Verify(m => m.Send(It.IsAny<ProcessWebhookCommand>(), It.IsAny<CancellationToken>()),
            Times.Never());
    }

    [Fact]
    public async Task Webhook_returns_413_when_actual_body_exceeds_cap_despite_lying_ContentLength()
    {
        // Operator-attack scenario: lying Content-Length should not get past
        // the bounded reader.
        var oversize = new string('x', MaxBytes + 100);
        var sut = CreateSut(oversize, contentLength: 16); // lies — body is huge

        var result = await sut.Webhook(Monitor(), CancellationToken.None);

        var status = result.Should().BeOfType<ObjectResult>().Subject;
        status.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        _mediator.Verify(m => m.Send(It.IsAny<ProcessWebhookCommand>(), It.IsAny<CancellationToken>()),
            Times.Never());
    }

    [Fact]
    public async Task Webhook_returns_400_when_signature_header_missing()
    {
        var sut = CreateSut("""{"a":1}""", signature: null);

        var result = await sut.Webhook(Monitor(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        _mediator.Verify(m => m.Send(It.IsAny<ProcessWebhookCommand>(), It.IsAny<CancellationToken>()),
            Times.Never());
    }

    [Fact]
    public async Task Webhook_dispatches_to_mediator_when_body_within_cap()
    {
        var sut = CreateSut("""{"event":"payment.captured"}""");

        _mediator.Setup(m => m.Send(It.IsAny<ProcessWebhookCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await sut.Webhook(Monitor(), CancellationToken.None);

        result.Should().BeOfType<OkResult>();
        _mediator.Verify(m => m.Send(It.IsAny<ProcessWebhookCommand>(), It.IsAny<CancellationToken>()),
            Times.Once());
    }

    [Fact]
    public async Task Webhook_returns_400_when_dispatcher_reports_failure()
    {
        var sut = CreateSut("""{"event":"payment.captured"}""");

        _mediator.Setup(m => m.Send(It.IsAny<ProcessWebhookCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Invalid signature"));

        var result = await sut.Webhook(Monitor(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }
}
