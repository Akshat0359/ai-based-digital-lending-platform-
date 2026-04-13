using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="PaymentsController"/>.
/// Covers CreateOrder, Verify, GetHistory, GetPayment, GetReceipt,
/// CreateForeclosureOrder, and CompleteForeclosure.
/// </summary>
public sealed class PaymentsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<PaymentsController>> _logger = new();
    private readonly PaymentsController _sut;

    public PaymentsControllerTests()
    {
        _sut = new PaymentsController(_mediator.Object, _logger.Object);
    }

    // ── CreateOrder ───────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateOrder_WhenSuccess_Returns200WithPaymentOrder()
    {
        var dto = new PaymentOrderDto { PaymentId = Guid.NewGuid(), RazorpayOrderId = "order_123", Amount = 5000m };
        _mediator.Setup(m => m.Send(It.IsAny<CreatePaymentOrderCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentOrderDto>.Success(dto));

        var request = new CreatePaymentOrderRequest { LoanId = Guid.NewGuid(), EmiId = Guid.NewGuid(), Amount = 5000m };
        var result = await _sut.CreateOrder(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PaymentOrderDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task CreateOrder_WhenFailure_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<CreatePaymentOrderCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentOrderDto>.Failure("Invalid amount"));

        var request = new CreatePaymentOrderRequest { LoanId = Guid.NewGuid(), EmiId = Guid.NewGuid(), Amount = -1m };
        var result = await _sut.CreateOrder(request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── Verify ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Verify_WhenSuccess_Returns200WithVerification()
    {
        var dto = new PaymentVerificationDto { IsValid = true, PaymentId = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<VerifyPaymentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentVerificationDto>.Success(dto));

        var request = new VerifyPaymentRequest
        {
            RazorpayOrderId = "order_123",
            RazorpayPaymentId = "pay_456",
            RazorpaySignature = "sig_789"
        };
        var result = await _sut.Verify(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PaymentVerificationDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task Verify_WhenFailure_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyPaymentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentVerificationDto>.Failure("Invalid signature"));

        var request = new VerifyPaymentRequest
        {
            RazorpayOrderId = "order_123",
            RazorpayPaymentId = "pay_456",
            RazorpaySignature = "bad_sig"
        };
        var result = await _sut.Verify(request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── GetHistory ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetHistory_Returns200WithPagedResult()
    {
        var paged = new PagedPaymentResult(
            [new PaymentSummaryDto { Id = Guid.NewGuid(), Amount = 3000m }], 1, 1, 20);

        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentHistoryQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PagedPaymentResult>.Success(paged));

        var result = await _sut.GetHistory(null, null, 1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedPaymentResult>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    public async Task GetHistory_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetPaymentHistoryQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentHistoryQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedPaymentResult>>, CancellationToken>((q, _) =>
                     captured = (GetPaymentHistoryQuery)q)
                 .ReturnsAsync(Result<PagedPaymentResult>.Success(
                     new PagedPaymentResult([], 0, 1, 20)));

        await _sut.GetHistory(null, null, rawPage, 20, CancellationToken.None);

        captured!.PageNumber.Should().Be(expectedPage);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(500, 100)]
    public async Task GetHistory_ClampsPageSize(int rawSize, int expectedSize)
    {
        GetPaymentHistoryQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentHistoryQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedPaymentResult>>, CancellationToken>((q, _) =>
                     captured = (GetPaymentHistoryQuery)q)
                 .ReturnsAsync(Result<PagedPaymentResult>.Success(
                     new PagedPaymentResult([], 0, 1, expectedSize)));

        await _sut.GetHistory(null, null, 1, rawSize, CancellationToken.None);

        captured!.PageSize.Should().Be(expectedSize);
    }

    // ── GetPayment ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetPayment_WhenFound_Returns200()
    {
        var dto = new PaymentDetailDto { Id = Guid.NewGuid(), Amount = 5000m };
        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentDetailDto>.Success(dto));

        var result = await _sut.GetPayment(dto.Id, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PaymentDetailDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task GetPayment_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentDetailDto>.Failure("Payment not found"));

        var result = await _sut.GetPayment(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetReceipt ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetReceipt_WhenFound_Returns200()
    {
        var dto = new PaymentReceiptDto { PaymentNumber = "PAY-001", Amount = 5000m };
        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentReceiptQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentReceiptDto>.Success(dto));

        var result = await _sut.GetReceipt(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PaymentReceiptDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task GetReceipt_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetPaymentReceiptQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentReceiptDto>.Failure("Payment not found"));

        var result = await _sut.GetReceipt(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── CreateForeclosureOrder ────────────────────────────────────────────────

    [Fact]
    public async Task CreateForeclosureOrder_WhenSuccess_Returns200()
    {
        var dto = new PaymentOrderDto { PaymentId = Guid.NewGuid(), RazorpayOrderId = "order_fc_1", Amount = 50000m };
        _mediator.Setup(m => m.Send(It.IsAny<CreateForeclosureOrderCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentOrderDto>.Success(dto));

        var request = new CreateForeclosureOrderRequest { LoanId = Guid.NewGuid(), Amount = 50000m };
        var result = await _sut.CreateForeclosureOrder(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PaymentOrderDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task CreateForeclosureOrder_WhenFailure_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<CreateForeclosureOrderCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentOrderDto>.Failure("Loan is already closed"));

        var request = new CreateForeclosureOrderRequest { LoanId = Guid.NewGuid(), Amount = 50000m };
        var result = await _sut.CreateForeclosureOrder(request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── CompleteForeclosure ───────────────────────────────────────────────────

    [Fact]
    public async Task CompleteForeclosure_WhenSuccess_Returns200()
    {
        var dto = new PaymentDetailDto { Id = Guid.NewGuid(), Amount = 50000m };
        _mediator.Setup(m => m.Send(It.IsAny<CompleteForeclosurePaymentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentDetailDto>.Success(dto));

        var request = new CompleteForeclosureRequest
        {
            LoanId = Guid.NewGuid(),
            RazorpayPaymentId = "pay_fc_1",
            RazorpaySignature = "sig_fc_1"
        };
        var result = await _sut.CompleteForeclosure(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PaymentDetailDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task CompleteForeclosure_WhenFailure_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<CompleteForeclosurePaymentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PaymentDetailDto>.Failure("Signature mismatch"));

        var request = new CompleteForeclosureRequest
        {
            LoanId = Guid.NewGuid(),
            RazorpayPaymentId = "pay_fc_1",
            RazorpaySignature = "bad_sig"
        };
        var result = await _sut.CompleteForeclosure(request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }
}
