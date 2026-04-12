using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Lending.Queries.LoanProduct;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Loan product catalogue, EMI calculator, and eligibility check endpoints.
/// List and detail endpoints are public (no authentication required).
/// Eligibility check requires authentication.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/loan-products")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class LoanProductsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<LoanProductsController> _logger;

    public LoanProductsController(IMediator mediator, ILogger<LoanProductsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Returns a paged list of active loan products.
    /// </summary>
    /// <param name="pageNumber">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <param name="type">Optional filter by product type.</param>
    /// <response code="200">Paged list of loan products.</response>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LoanProductDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProducts(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] LoanProductType? type = null,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingProducts(pageNumber, pageSize);
        var result = await _mediator.Send(
            new GetLoanProductsQuery(pageNumber, pageSize, type, ActiveOnly: true),
            cancellationToken);

        return Ok(ApiResponse<PagedResult<LoanProductDto>>.Ok(result, "Loan products retrieved successfully"));
    }

    /// <summary>
    /// Returns details of a specific loan product.
    /// </summary>
    /// <param name="id">Loan product ID.</param>
    /// <response code="200">Loan product details.</response>
    /// <response code="404">Loan product not found.</response>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<LoanProductDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProduct(Guid id, CancellationToken cancellationToken)
    {
        LogGettingProduct(id);
        var product = await _mediator.Send(new GetLoanProductByIdQuery(id), cancellationToken);
        if (product is null)
            return NotFound(ApiResponse<object>.Fail($"Loan product {id} not found"));

        return Ok(ApiResponse<LoanProductDto>.Ok(product, "Loan product retrieved successfully"));
    }

    /// <summary>
    /// Calculates EMI for the given principal, annual interest rate, and tenure.
    /// Uses the standard reducing-balance formula: EMI = P×r×(1+r)^n / ((1+r)^n - 1).
    /// </summary>
    /// <param name="principal">Loan principal amount (₹).</param>
    /// <param name="ratePerAnnum">Annual interest rate (e.g. 12.5 for 12.5%).</param>
    /// <param name="tenureMonths">Loan tenure in months.</param>
    /// <response code="200">EMI calculation result.</response>
    /// <response code="400">Invalid input parameters.</response>
    [HttpGet("calculator")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<EmiCalculationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CalculateEmi(
        [FromQuery] decimal principal,
        [FromQuery] decimal ratePerAnnum,
        [FromQuery] int tenureMonths,
        CancellationToken cancellationToken)
    {
        LogCalculatingEmi(principal, ratePerAnnum, tenureMonths);
        var result = await _mediator.Send(
            new CalculateEmiQuery(principal, ratePerAnnum, tenureMonths),
            cancellationToken);

        return Ok(ApiResponse<EmiCalculationDto>.Ok(result, "EMI calculated successfully"));
    }

    /// <summary>
    /// Checks whether the current authenticated borrower is eligible for a specific loan product.
    /// Evaluates DTI ratio, CIBIL score, age, and income requirements.
    /// </summary>
    /// <param name="id">Loan product ID to check eligibility against.</param>
    /// <response code="200">Eligibility result (eligible or not, with reasons).</response>
    /// <response code="404">Loan product not found.</response>
    [HttpGet("{id:guid}/eligibility")]
    [Authorize(Policy = PolicyNames.Borrower.ManageOwn)]
    [ProducesResponseType(typeof(ApiResponse<EligibilityResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CheckEligibility(Guid id, CancellationToken cancellationToken)
    {
        LogCheckingEligibility(id);
        var result = await _mediator.Send(new CheckProductEligibilityQuery(id), cancellationToken);
        return Ok(ApiResponse<EligibilityResultDto>.Ok(result, "Eligibility check completed"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting loan products — page {Page}, size {Size}")]
    private partial void LogGettingProducts(int page, int size);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting loan product {ProductId}")]
    private partial void LogGettingProduct(Guid productId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Calculating EMI: principal={Principal}, rate={Rate}, tenure={Tenure}")]
    private partial void LogCalculatingEmi(decimal principal, decimal rate, int tenure);

    [LoggerMessage(Level = LogLevel.Information, Message = "Checking eligibility for product {ProductId}")]
    private partial void LogCheckingEligibility(Guid productId);

    #endregion
}
