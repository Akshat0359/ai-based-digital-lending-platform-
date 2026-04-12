using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.Lending.Queries.LoanProduct;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="LoanProductsController"/>.
/// Covers paging clamp logic, null-→-404 routing, and direct-return paths.
/// </summary>
public sealed class LoanProductsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<LoanProductsController>> _logger = new();
    private readonly LoanProductsController _sut;

    public LoanProductsControllerTests()
    {
        _sut = new LoanProductsController(_mediator.Object, _logger.Object);
    }

    // ── GetProducts ───────────────────────────────────────────────────────────

    [Fact]
    public async Task GetProducts_ReturnsPagedList_With200()
    {
        var paged = PagedResult<LoanProductDto>.Create(
            [new LoanProductDto { Id = Guid.NewGuid() }], 1, 20, 1);

        _mediator.Setup(m => m.Send(It.IsAny<GetLoanProductsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(paged);

        var result = await _sut.GetProducts(1, 20, null, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedResult<LoanProductDto>>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]   // pageNumber < 1 → clamped to 1
    [InlineData(-5, 1)]  // negative → clamped to 1
    public async Task GetProducts_ClampsPageNumberBelow1(int rawPage, int expectedPage)
    {
        GetLoanProductsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanProductsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanProductDto>>, CancellationToken>((q, _) =>
                     captured = (GetLoanProductsQuery)q)
                 .ReturnsAsync(PagedResult<LoanProductDto>.Create([], 1, 20, 0));

        await _sut.GetProducts(rawPage, 20, null, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.PageNumber.Should().Be(expectedPage);
    }

    [Theory]
    [InlineData(0, 1)]    // pageSize < 1 → clamped to 1
    [InlineData(200, 100)] // pageSize > 100 → clamped to 100
    public async Task GetProducts_ClampsPageSize(int rawSize, int expectedSize)
    {
        GetLoanProductsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanProductsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanProductDto>>, CancellationToken>((q, _) =>
                     captured = (GetLoanProductsQuery)q)
                 .ReturnsAsync(PagedResult<LoanProductDto>.Create([], 1, expectedSize, 0));

        await _sut.GetProducts(1, rawSize, null, CancellationToken.None);

        captured!.PageSize.Should().Be(expectedSize);
    }

    // ── GetProduct ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetProduct_WhenFound_Returns200WithProduct()
    {
        var productId = Guid.NewGuid();
        var product = new LoanProductDto { Id = productId };
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanProductByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(product);

        var result = await _sut.GetProduct(productId, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<LoanProductDto>>().Subject;
        body.Data.Should().Be(product);
    }

    [Fact]
    public async Task GetProduct_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanProductByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((LoanProductDto?)null);

        var result = await _sut.GetProduct(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── CalculateEmi ──────────────────────────────────────────────────────────

    [Fact]
    public async Task CalculateEmi_Returns200WithCalculationResult()
    {
        var emi = new EmiCalculationDto
        {
            PrincipalAmount = 100000m,
            InterestRatePerAnnum = 12m,
            TenureMonths = 12,
            EmiAmount = 8884.88m,
            TotalInterest = 6618.56m,
            TotalPayable = 106618.56m
        };
        _mediator.Setup(m => m.Send(It.IsAny<CalculateEmiQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(emi);

        var result = await _sut.CalculateEmi(100000m, 12m, 12, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<EmiCalculationDto>>().Subject;
        body.Data.Should().Be(emi);
    }

    // ── CheckEligibility ──────────────────────────────────────────────────────

    [Fact]
    public async Task CheckEligibility_Returns200WithEligibilityResult()
    {
        var eligibility = new EligibilityResultDto { IsEligible = true };
        _mediator.Setup(m => m.Send(It.IsAny<CheckProductEligibilityQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(eligibility);

        var result = await _sut.CheckEligibility(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<EligibilityResultDto>>().Subject;
        body.Data.Should().Be(eligibility);
    }
}
