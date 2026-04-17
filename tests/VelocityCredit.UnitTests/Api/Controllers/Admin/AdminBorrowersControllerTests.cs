using System.Reflection;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.AdminApi.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Application.Lending.Queries.Borrower;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.Api.Controllers.Admin;

/// <summary>
/// Unit tests for <see cref="AdminBorrowersController"/>.
/// Covers VerifyKyc and RejectKyc — both route "not found" errors to 404, others to 400.
/// </summary>
public sealed class AdminBorrowersControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AdminBorrowersController>> _logger = new();
    private readonly AdminBorrowersController _sut;

    public AdminBorrowersControllerTests()
    {
        _sut = new AdminBorrowersController(_mediator.Object, _logger.Object);
    }

    // ── VerifyKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyKyc_WhenSucceeds_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
        body.Success.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyKyc_WhenBorrowerNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("Borrower not found"));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task VerifyKyc_WhenKycNotInSubmittedStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("KYC is not in Submitted status"));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    [Theory]
    [InlineData("borrower not found")]           // lowercase
    [InlineData("Borrower Not Found")]           // title case
    [InlineData("Record not found in database")] // partial match
    public async Task VerifyKyc_WhenErrorContainsNotFound_Returns404(string errorMessage)
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure(errorMessage));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── RejectKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task RejectKyc_WhenSucceeds_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var request = new RejectKycRequest { RejectionReason = "Documents unclear" };
        var result = await _sut.RejectKyc(Guid.NewGuid(), request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
    }

    [Fact]
    public async Task RejectKyc_WhenBorrowerNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("Borrower not found"));

        var request = new RejectKycRequest { RejectionReason = "Test" };
        var result = await _sut.RejectKyc(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task RejectKyc_WhenKycNotInSubmittedStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("KYC must be in Submitted status to reject"));

        var request = new RejectKycRequest { RejectionReason = "Reason" };
        var result = await _sut.RejectKyc(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task RejectKyc_PassesBorrowerIdAndReasonToCommand()
    {
        var borrowerId = Guid.NewGuid();
        const string reason = "Aadhaar photo is blurry";

        RejectKycCommand? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<BorrowerProfileDto>>, CancellationToken>((cmd, _) =>
                     captured = (RejectKycCommand)cmd)
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(new BorrowerProfileDto()));

        var request = new RejectKycRequest { RejectionReason = reason };
        await _sut.RejectKyc(borrowerId, request, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.BorrowerId.Should().Be(borrowerId);
        captured.RejectionReason.Should().Be(reason);
    }

    // ── GetBorrowers (queue) ──────────────────────────────────────────────────

    [Fact]
    public async Task GetBorrowers_ReturnsOkWithPagedResult()
    {
        var page = PagedResult<BorrowerSummaryDto>.Create(
            new List<BorrowerSummaryDto> { new() { Id = Guid.NewGuid(), FullName = "Alice" } },
            pageNumber: 1, pageSize: 20, totalCount: 1);

        _mediator.Setup(m => m.Send(It.IsAny<GetAdminBorrowerQueueQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(page);

        var result = await _sut.GetBorrowers(
            kycStatus: KycStatus.Submitted,
            search: null,
            pageNumber: 1,
            pageSize: 20,
            cancellationToken: CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedResult<BorrowerSummaryDto>>>().Subject;
        body.Data!.Items.Should().HaveCount(1);
        body.Data.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task GetBorrowers_PassesFiltersAndClampsPageSizeToQuery()
    {
        GetAdminBorrowerQueueQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminBorrowerQueueQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<BorrowerSummaryDto>>, CancellationToken>((q, _) =>
                     captured = (GetAdminBorrowerQueueQuery)q)
                 .ReturnsAsync(PagedResult<BorrowerSummaryDto>.Create(
                     Array.Empty<BorrowerSummaryDto>(), 1, 100, 0));

        await _sut.GetBorrowers(
            kycStatus: KycStatus.Submitted,
            search: "alice",
            pageNumber: 0,        // should be clamped up to 1
            pageSize: 500,        // should be clamped down to 100
            cancellationToken: CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.KycStatus.Should().Be(KycStatus.Submitted);
        captured.Search.Should().Be("alice");
        captured.PageNumber.Should().Be(1);
        captured.PageSize.Should().Be(100);
    }

    // ── GetBorrower (detail) ──────────────────────────────────────────────────

    [Fact]
    public async Task GetBorrower_WhenFound_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid(), FirstName = "Alice" };
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminBorrowerByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var result = await _sut.GetBorrower(profile.Id, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
    }

    [Fact]
    public async Task GetBorrower_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminBorrowerByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("Borrower not found"));

        var result = await _sut.GetBorrower(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── Authorization attributes ──────────────────────────────────────────────
    // These tests lock in the per-action policy: read endpoints require
    // ViewBorrowers, mutating KYC actions require ReviewKyc. They guard
    // against regressions where a class-level policy (additive with method
    // policies) would accidentally require BOTH.

    public static TheoryData<string, string> ExpectedPolicyData()
    {
        return new TheoryData<string, string>
        {
            { nameof(AdminBorrowersController.GetBorrowers), AdminPolicyNames.Lending.ViewBorrowers },
            { nameof(AdminBorrowersController.GetBorrower),  AdminPolicyNames.Lending.ViewBorrowers },
            { nameof(AdminBorrowersController.VerifyKyc),    AdminPolicyNames.Lending.ReviewKyc },
            { nameof(AdminBorrowersController.RejectKyc),    AdminPolicyNames.Lending.ReviewKyc },
        };
    }

    [Theory]
    [MemberData(nameof(ExpectedPolicyData))]
    public void Action_HasExpectedAuthorizePolicy(string methodName, string expectedPolicy)
    {
        var method = typeof(AdminBorrowersController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .First(m => m.Name == methodName);

        var policies = method.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                             .Select(a => a.Policy)
                             .ToList();

        policies.Should().ContainSingle()
                         .Which.Should().Be(expectedPolicy);
    }

    [Fact]
    public void Controller_ClassLevelAuthorize_DoesNotPinASpecificPolicy()
    {
        // The class attribute should only enforce authentication — per-action
        // attributes pin the specific policy. A class-level policy here would
        // stack additively with the method policies and force callers to
        // satisfy both ViewBorrowers AND ReviewKyc.
        var classPolicies = typeof(AdminBorrowersController)
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Select(a => a.Policy)
            .ToList();

        classPolicies.Should().OnlyContain(p => string.IsNullOrEmpty(p));
    }

    [Fact]
    public void AdminPolicyNames_LendingPoliciesAreDistinct()
    {
        // Defensive sanity check — the reflection-based tests above compare
        // suffixes, so make sure these two policies haven't converged on the
        // same string (which would make the tests meaningless).
        AdminPolicyNames.Lending.ReviewKyc.Should().NotBe(AdminPolicyNames.Lending.ViewBorrowers);
    }
}
