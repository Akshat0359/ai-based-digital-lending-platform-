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

    [Fact]
    public void NewTransfer_HasDefaultRetryFields()
    {
        var transfer = new DisbursementTransfer();
        transfer.RetryCount.Should().Be(0);
        transfer.MaxRetries.Should().Be(3);
        transfer.LastRetryAt.Should().BeNull();
        transfer.LastRetryBy.Should().BeNull();
        transfer.RetryReason.Should().BeNull();
    }

    // ── CanRetry ──────────────────────────────────────────────────────────────

    [Fact]
    public void CanRetry_WhenFailedAndRetriesRemaining_ReturnsTrue()
    {
        var transfer = CreateTransfer(DisbursementStatus.Failed);
        transfer.RetryCount = 0;
        transfer.CanRetry().Should().BeTrue();
    }

    [Fact]
    public void CanRetry_WhenFailedButMaxRetriesReached_ReturnsFalse()
    {
        var transfer = CreateTransfer(DisbursementStatus.Failed);
        transfer.RetryCount = 3;
        transfer.CanRetry().Should().BeFalse();
    }

    [Theory]
    [InlineData(DisbursementStatus.Initiated)]
    [InlineData(DisbursementStatus.Processing)]
    [InlineData(DisbursementStatus.Completed)]
    [InlineData(DisbursementStatus.Reversed)]
    public void CanRetry_WhenNotFailed_ReturnsFalse(DisbursementStatus status)
    {
        var transfer = CreateTransfer(status);
        transfer.CanRetry().Should().BeFalse();
    }

    // ── IncrementRetry ────────────────────────────────────────────────────────

    [Fact]
    public void IncrementRetry_WhenCanRetry_IncrementsAndResetsToInitiated()
    {
        var transfer = CreateTransfer(DisbursementStatus.Failed);
        transfer.RetryCount = 1;
        var adminUserId = Guid.NewGuid();

        transfer.IncrementRetry(adminUserId, "Retry after IFSC correction");

        transfer.RetryCount.Should().Be(2);
        transfer.Status.Should().Be(DisbursementStatus.Initiated);
        transfer.LastRetryBy.Should().Be(adminUserId);
        transfer.LastRetryAt.Should().NotBeNull();
        transfer.RetryReason.Should().Be("Retry after IFSC correction");
        transfer.FailureReason.Should().BeNull();
    }

    [Fact]
    public void IncrementRetry_WhenCannotRetry_ThrowsInvalidOperation()
    {
        var transfer = CreateTransfer(DisbursementStatus.Failed);
        transfer.RetryCount = 3; // Max reached

        var act = () => transfer.IncrementRetry(Guid.NewGuid(), "reason");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void IncrementRetry_WhenNotFailed_ThrowsInvalidOperation()
    {
        var transfer = CreateTransfer(DisbursementStatus.Completed);

        var act = () => transfer.IncrementRetry(Guid.NewGuid(), "reason");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void IncrementRetry_WithNullReason_ThrowsArgumentException()
    {
        var transfer = CreateTransfer(DisbursementStatus.Failed);

        var act = () => transfer.IncrementRetry(Guid.NewGuid(), null!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void FullRetryFlow_SucceedsOnSecondRetry()
    {
        var transfer = CreateTransfer(DisbursementStatus.Initiated);
        var adminId = Guid.NewGuid();

        // First attempt fails
        transfer.MarkAsProcessing("trf_001");
        transfer.MarkAsFailed("IFSC invalid");
        transfer.RetryCount.Should().Be(0);

        // First retry
        transfer.IncrementRetry(adminId, "IFSC corrected");
        transfer.Status.Should().Be(DisbursementStatus.Initiated);
        transfer.RetryCount.Should().Be(1);

        // Second attempt fails
        transfer.MarkAsProcessing("trf_002");
        transfer.MarkAsFailed("Bank timeout");

        // Second retry succeeds
        transfer.IncrementRetry(adminId, "Bank confirmed active");
        transfer.MarkAsProcessing("trf_003");
        transfer.MarkAsCompleted("UTR123456789", DateTime.UtcNow);

        transfer.Status.Should().Be(DisbursementStatus.Completed);
        transfer.RetryCount.Should().Be(2);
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
