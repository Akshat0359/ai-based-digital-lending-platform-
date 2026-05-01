using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Handlers;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Handlers;

/// <summary>Tests for borrower-initiated Pause/Resume auto-debit handlers (Phase 02 §11.8).</summary>
public class PauseResumeAutoDebitHandlerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IAutoDebitMandateRepository> _mandates = new();
    private readonly Mock<IBorrowerRepository> _borrowers = new();
    private readonly Mock<IRazorpayService> _rzp = new();
    private readonly Mock<ICurrentUser> _user = new();

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid BorrowerId = Guid.NewGuid();

    public PauseResumeAutoDebitHandlerTests()
    {
        _uow.SetupGet(u => u.AutoDebitMandates).Returns(_mandates.Object);
        _uow.SetupGet(u => u.Borrowers).Returns(_borrowers.Object);
        _user.SetupGet(c => c.UserId).Returns(UserId.ToString());
        _borrowers.Setup(b => b.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower { Id = BorrowerId });
    }

    private static AutoDebitMandate ActiveMandate() => BuildMandate(MandateStatus.Active);
    private static AutoDebitMandate PausedMandate() => BuildMandate(MandateStatus.Paused);

    private static AutoDebitMandate BuildMandate(MandateStatus status)
    {
        var m = new AutoDebitMandate
        {
            Id = Guid.NewGuid(),
            BorrowerId = BorrowerId,
            LoanId = Guid.NewGuid(),
            MaxAmount = 5000m,
        };
        m.Authenticate("sub_1", "cust_1", "emandate", "1234", DateTime.UtcNow);
        if (status == MandateStatus.Authenticated) return m;
        m.Activate(DateTime.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)));
        if (status == MandateStatus.Active) return m;
        if (status == MandateStatus.Paused) m.Pause();
        return m;
    }

    private PauseAutoDebitCommandHandler PauseSut() =>
        new(_uow.Object, _rzp.Object, _user.Object, NullLogger<PauseAutoDebitCommandHandler>.Instance);
    private ResumeAutoDebitCommandHandler ResumeSut() =>
        new(_uow.Object, _rzp.Object, _user.Object, NullLogger<ResumeAutoDebitCommandHandler>.Instance);

    // ── Pause ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Pause_returns_failure_when_mandate_not_found()
    {
        _mandates.Setup(m => m.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AutoDebitMandate?)null);
        var r = await PauseSut().Handle(new PauseAutoDebitCommand(Guid.NewGuid()), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Pause_returns_failure_when_borrower_does_not_own_mandate()
    {
        var mandate = ActiveMandate();
        mandate.BorrowerId = Guid.NewGuid();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await PauseSut().Handle(new PauseAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Pause_idempotent_when_already_paused()
    {
        var mandate = PausedMandate();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await PauseSut().Handle(new PauseAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeTrue();
        _rzp.Verify(s => s.PauseSubscriptionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Pause_rejects_non_active_status()
    {
        var mandate = BuildMandate(MandateStatus.Authenticated);
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await PauseSut().Handle(new PauseAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("Authenticated");
    }

    [Fact]
    public async Task Pause_calls_razorpay_and_transitions_to_paused()
    {
        var mandate = ActiveMandate();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await PauseSut().Handle(new PauseAutoDebitCommand(mandate.Id, "Travel"), default);

        r.IsSuccess.Should().BeTrue();
        mandate.Status.Should().Be(MandateStatus.Paused);
        _rzp.Verify(s => s.PauseSubscriptionAsync("sub_1", It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Pause_propagates_razorpay_failure_without_local_transition()
    {
        var mandate = ActiveMandate();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        _rzp.Setup(s => s.PauseSubscriptionAsync("sub_1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Razorpay 502"));
        var r = await PauseSut().Handle(new PauseAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeFalse();
        mandate.Status.Should().Be(MandateStatus.Active);
    }

    [Fact]
    public async Task Pause_throws_when_user_not_authenticated()
    {
        _user.SetupGet(c => c.UserId).Returns((string?)null);
        Func<Task> act = () => PauseSut().Handle(new PauseAutoDebitCommand(Guid.NewGuid()), default);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ── Resume ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Resume_returns_failure_when_mandate_not_found()
    {
        _mandates.Setup(m => m.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AutoDebitMandate?)null);
        var r = await ResumeSut().Handle(new ResumeAutoDebitCommand(Guid.NewGuid()), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Resume_idempotent_when_already_active()
    {
        var mandate = ActiveMandate();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await ResumeSut().Handle(new ResumeAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeTrue();
        _rzp.Verify(s => s.ResumeSubscriptionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Resume_rejects_non_paused_status()
    {
        var mandate = BuildMandate(MandateStatus.Authenticated);
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await ResumeSut().Handle(new ResumeAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("Paused");
    }

    [Fact]
    public async Task Resume_calls_razorpay_and_transitions_to_active()
    {
        var mandate = PausedMandate();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await ResumeSut().Handle(new ResumeAutoDebitCommand(mandate.Id), default);

        r.IsSuccess.Should().BeTrue();
        mandate.Status.Should().Be(MandateStatus.Active);
        _rzp.Verify(s => s.ResumeSubscriptionAsync("sub_1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Resume_uses_existing_next_debit_when_available()
    {
        var mandate = PausedMandate();
        var previous = mandate.NextDebitDate;
        previous.Should().NotBeNull();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        var r = await ResumeSut().Handle(new ResumeAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeTrue();
        mandate.NextDebitDate.Should().Be(previous!.Value);
    }

    [Fact]
    public async Task Resume_propagates_razorpay_failure_without_local_transition()
    {
        var mandate = PausedMandate();
        _mandates.Setup(m => m.GetByIdAsync(mandate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mandate);
        _rzp.Setup(s => s.ResumeSubscriptionAsync("sub_1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("net down"));
        var r = await ResumeSut().Handle(new ResumeAutoDebitCommand(mandate.Id), default);
        r.IsSuccess.Should().BeFalse();
        mandate.Status.Should().Be(MandateStatus.Paused);
    }
}
