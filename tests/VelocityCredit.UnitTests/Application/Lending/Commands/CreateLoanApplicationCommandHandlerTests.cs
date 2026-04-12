using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Commands;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class CreateLoanApplicationCommandHandlerTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static CreateLoanApplicationCommandHandler BuildHandler(
        CommandHandlerTestFixture<CreateLoanApplicationCommandHandler> fixture)
        => fixture.WithHandlerFactory((uow, user, logger) =>
            new CreateLoanApplicationCommandHandler(uow, user, logger)).CreateHandler();

    private static CreateLoanApplicationCommand ValidCommand(Guid productId) => new(
        LoanProductId: productId,
        RequestedAmount: 100_000m,
        RequestedTenureMonths: 24,
        Purpose: "Home renovation");

    // ── Happy Path ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ValidRequest_ReturnsSuccessWithApplicationDto()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var product  = new LoanProductBuilder().Build();
        var command  = ValidCommand(product.Id);

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 1);

        var handler = BuildHandler(fixture);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.ApplicationNumber.Should().MatchRegex(@"VC-\d{8}-\d{5}");
        result.Value.Status.Should().Be(ApplicationStatus.Draft);
    }

    [Fact]
    public async Task Handle_ValidRequest_ApplicationNumberUsesSequence()
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var product  = new LoanProductBuilder().Build();
        var command  = ValidCommand(product.Id);

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 42);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.Value!.ApplicationNumber.Should().EndWith("-00042");
    }

    // ── Guard: Borrower not found ─────────────────────────────────────────────

    [Fact]
    public async Task Handle_NoBorrowerProfile_ReturnsFailure()
    {
        var userId  = Guid.NewGuid();
        var product = new LoanProductBuilder().Build();
        var command = ValidCommand(product.Id);

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupBorrowerNotFound(fixture);
        SetupProduct(fixture, product);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Borrower profile not found");
    }

    // ── Guard: KYC not Verified ───────────────────────────────────────────────

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.Submitted)]
    [InlineData(KycStatus.Rejected)]
    public async Task Handle_KycNotVerified_ReturnsFailure(KycStatus kycStatus)
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(kycStatus).Build();
        var product  = new LoanProductBuilder().Build();
        var command  = ValidCommand(product.Id);

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 1);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("KYC must be Verified");
    }

    // ── Guard: Product not found / inactive ───────────────────────────────────

    [Fact]
    public async Task Handle_ProductNotFound_ReturnsFailure()
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var command  = ValidCommand(Guid.NewGuid());

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupBorrower(fixture, borrower);
        SetupProductNotFound(fixture, command.LoanProductId);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task Handle_InactiveProduct_ReturnsFailure()
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var product  = new LoanProductBuilder().AsInactive().Build();
        var command  = ValidCommand(product.Id);

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 1);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("no longer available");
    }

    // ── Guard: Amount / Tenure out of range ───────────────────────────────────

    [Theory]
    [InlineData(1_000.0)]    // below MinAmount (10 000)
    [InlineData(600_000.0)]  // above MaxAmount (500 000)
    public async Task Handle_AmountOutOfRange_ReturnsFailure(double amountRaw)
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var product  = new LoanProductBuilder().WithAmountRange(10_000m, 500_000m).Build();

        var amount = (decimal)amountRaw;
        var command = new CreateLoanApplicationCommand(
            product.Id, amount, 24, "Test");

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 1);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("amount must be between");
    }

    [Theory]
    [InlineData(1)]   // below MinTenure (3)
    [InlineData(120)] // above MaxTenure (60)
    public async Task Handle_TenureOutOfRange_ReturnsFailure(int tenureMonths)
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var product  = new LoanProductBuilder().WithTenureRange(3, 60).Build();

        var command = new CreateLoanApplicationCommand(
            product.Id, 100_000m, tenureMonths, "Test");

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 1);

        var handler = BuildHandler(fixture);
        var result  = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("tenure must be between");
    }

    // ── Auth guard ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_UnauthenticatedUser_ThrowsUnauthorizedAccessException()
    {
        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithUnauthenticatedUser();

        var handler = BuildHandler(fixture);
        var command = ValidCommand(Guid.NewGuid());

        var act = () => handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ── Repository interaction ────────────────────────────────────────────────

    [Fact]
    public async Task Handle_Success_CallsSaveChanges()
    {
        var userId   = Guid.NewGuid();
        var borrower = new BorrowerBuilder().WithUserId(userId).WithKycStatus(KycStatus.Verified).Build();
        var product  = new LoanProductBuilder().Build();
        var command  = ValidCommand(product.Id);

        var fixture = new CommandHandlerTestFixture<CreateLoanApplicationCommandHandler>()
            .WithAuthenticatedUser(userId);

        SetupRepositories(fixture, borrower, product, seq: 1);

        var handler = BuildHandler(fixture);
        await handler.Handle(command, CancellationToken.None);

        fixture.MockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Setup helpers ─────────────────────────────────────────────────────────

    private static void SetupRepositories(
        CommandHandlerTestFixture<CreateLoanApplicationCommandHandler> fixture,
        Borrower borrower,
        LoanProduct product,
        int seq)
    {
        SetupBorrower(fixture, borrower);
        SetupProduct(fixture, product);

        var mockAppRepo = new Mock<ILoanApplicationRepository>();
        mockAppRepo.Setup(r => r.GetNextApplicationNumberSequenceAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(seq);
        mockAppRepo.Setup(r => r.AddAsync(It.IsAny<LoanApplication>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LoanApplication a, CancellationToken _) =>
            {
                a.LoanProduct = product;
                a.Borrower    = borrower;
                return a;
            });

        fixture.MockUnitOfWork.Setup(u => u.LoanApplications).Returns(mockAppRepo.Object);
        fixture.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private static void SetupBorrower(
        CommandHandlerTestFixture<CreateLoanApplicationCommandHandler> fixture,
        Borrower borrower)
    {
        var mockBorrowerRepo = new Mock<IBorrowerRepository>();
        mockBorrowerRepo.Setup(r => r.GetByUserIdAsync(borrower.UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);
        fixture.MockUnitOfWork.Setup(u => u.Borrowers).Returns(mockBorrowerRepo.Object);
    }

    private static void SetupBorrowerNotFound(
        CommandHandlerTestFixture<CreateLoanApplicationCommandHandler> fixture)
    {
        var mockBorrowerRepo = new Mock<IBorrowerRepository>();
        mockBorrowerRepo.Setup(r => r.GetByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Borrower?)null);
        fixture.MockUnitOfWork.Setup(u => u.Borrowers).Returns(mockBorrowerRepo.Object);
    }

    private static void SetupProduct(
        CommandHandlerTestFixture<CreateLoanApplicationCommandHandler> fixture,
        LoanProduct product)
    {
        var mockProductRepo = new Mock<ILoanProductRepository>();
        mockProductRepo.Setup(r => r.GetByIdAsync(product.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);
        fixture.MockUnitOfWork.Setup(u => u.LoanProducts).Returns(mockProductRepo.Object);
    }

    private static void SetupProductNotFound(
        CommandHandlerTestFixture<CreateLoanApplicationCommandHandler> fixture,
        Guid productId)
    {
        var mockProductRepo = new Mock<ILoanProductRepository>();
        mockProductRepo.Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((LoanProduct?)null);
        fixture.MockUnitOfWork.Setup(u => u.LoanProducts).Returns(mockProductRepo.Object);
    }
}
