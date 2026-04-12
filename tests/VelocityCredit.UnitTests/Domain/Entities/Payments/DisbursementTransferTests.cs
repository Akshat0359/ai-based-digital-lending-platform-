using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "DisbursementTransfer")]
public class DisbursementTransferTests
{
    // ── MarkAsProcessing ──────────────────────────────────────────────────────

    [Fact]
    public void MarkAsProcessing_WhenInitiated_TransitionsToProcessing()
    {
        var transfer = CreateTransfer(DisbursementStatus.Initiated);
        transfer.MarkAsProcessing("trf_abc123");

        transfer.Status.Should().Be(DisbursementStatus.Processing);
        transfer.RazorpayTransferId.Should().Be("trf_abc123");
    }

    [Theory]
    [InlineData(DisbursementStatus.Processing)]
    [InlineData(DisbursementStatus.Completed)]
    [InlineData(DisbursementStatus.Failed)]
    [InlineData(DisbursementStatus.Reversed)]
    public void MarkAsProcessing_WhenNotInitiated_ThrowsInvalidOperation(DisbursementStatus status)
    {
        var transfer = CreateTransfer(status);
        var act = () => transfer.MarkAsProcessing("trf_abc123");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkAsProcessing_WithNullTransferId_ThrowsArgumentException()
    {
        var transfer = CreateTransfer(DisbursementStatus.Initiated);
        var act = () => transfer.MarkAsProcessing(null!);
        act.Should().Throw<ArgumentException>();
    }

    // ── MarkAsCompleted ───────────────────────────────────────────────────────

    [Fact]
    public void MarkAsCompleted_WhenProcessing_TransitionsToCompleted()
    {
        var transfer = CreateTransfer(DisbursementStatus.Processing);
        var completedAt = DateTime.UtcNow;

        transfer.MarkAsCompleted("UTR123456789", completedAt);

        transfer.Status.Should().Be(DisbursementStatus.Completed);
        transfer.UtrNumber.Should().Be("UTR123456789");
        transfer.CompletedAt.Should().Be(completedAt);
    }

    [Theory]
    [InlineData(DisbursementStatus.Initiated)]
    [InlineData(DisbursementStatus.Completed)]
    [InlineData(DisbursementStatus.Failed)]
    public void MarkAsCompleted_WhenNotProcessing_ThrowsInvalidOperation(DisbursementStatus status)
    {
        var transfer = CreateTransfer(status);
        var act = () => transfer.MarkAsCompleted("UTR123", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkAsCompleted_WithNullUtr_ThrowsArgumentException()
    {
        var transfer = CreateTransfer(DisbursementStatus.Processing);
        var act = () => transfer.MarkAsCompleted(null!, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    // ── MarkAsFailed ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(DisbursementStatus.Initiated)]
    [InlineData(DisbursementStatus.Processing)]
    public void MarkAsFailed_WhenInitiatedOrProcessing_TransitionsToFailed(DisbursementStatus status)
    {
        var transfer = CreateTransfer(status);
        transfer.MarkAsFailed("Invalid IFSC code");

        transfer.Status.Should().Be(DisbursementStatus.Failed);
        transfer.FailureReason.Should().Be("Invalid IFSC code");
    }

    [Theory]
    [InlineData(DisbursementStatus.Completed)]
    [InlineData(DisbursementStatus.Failed)]
    [InlineData(DisbursementStatus.Reversed)]
    public void MarkAsFailed_WhenTerminal_ThrowsInvalidOperation(DisbursementStatus status)
    {
        var transfer = CreateTransfer(status);
        var act = () => transfer.MarkAsFailed("reason");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Reverse ───────────────────────────────────────────────────────────────

    [Fact]
    public void Reverse_WhenCompleted_TransitionsToReversed()
    {
        var transfer = CreateTransfer(DisbursementStatus.Completed);
        transfer.Reverse("Bank reversal - incorrect account");

        transfer.Status.Should().Be(DisbursementStatus.Reversed);
        transfer.FailureReason.Should().Be("Bank reversal - incorrect account");
    }

    [Theory]
    [InlineData(DisbursementStatus.Initiated)]
    [InlineData(DisbursementStatus.Processing)]
    [InlineData(DisbursementStatus.Failed)]
    [InlineData(DisbursementStatus.Reversed)]
    public void Reverse_WhenNotCompleted_ThrowsInvalidOperation(DisbursementStatus status)
    {
        var transfer = CreateTransfer(status);
        var act = () => transfer.Reverse("reason");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Constructor Defaults ──────────────────────────────────────────────────

    [Fact]
    public void NewTransfer_HasDefaultStatus()
    {
        var transfer = new DisbursementTransfer();
        transfer.Status.Should().Be(DisbursementStatus.Initiated);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static DisbursementTransfer CreateTransfer(
        DisbursementStatus status = DisbursementStatus.Initiated)
    {
        return new DisbursementTransfer
        {
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            Amount = 500_000m,
            Status = status,
            BeneficiaryName = "John Doe",
            BeneficiaryAccountNumber = "1234567890",
            BeneficiaryIfsc = "SBIN0001234",
            InitiatedAt = DateTime.UtcNow,
            InitiatedBy = Guid.NewGuid().ToString(),
        };
    }
}
