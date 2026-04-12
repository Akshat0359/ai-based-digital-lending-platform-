using VelocityCredit.Domain.Entities.Notifications;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Notifications;

[Trait("Category", "Unit")]
[Trait("Feature", "Notifications")]
[Trait("Entity", "Notification")]
public class NotificationTests
{
    // ── MarkAsSending ─────────────────────────────────────────────────────────

    [Fact]
    public void MarkAsSending_WhenQueued_TransitionsToSending()
    {
        var notification = CreateNotification(NotificationStatus.Queued);
        notification.MarkAsSending();

        notification.Status.Should().Be(NotificationStatus.Sending);
        notification.RetryCount.Should().Be(1);
    }

    [Fact]
    public void MarkAsSending_WhenFailedWithRetriesRemaining_TransitionsToSending()
    {
        var notification = CreateNotification(NotificationStatus.Failed);
        notification.RetryCount = 1;
        notification.MaxRetries = 3;

        notification.MarkAsSending();

        notification.Status.Should().Be(NotificationStatus.Sending);
        notification.RetryCount.Should().Be(2);
    }

    [Fact]
    public void MarkAsSending_WhenFailedWithNoRetriesRemaining_ThrowsInvalidOperation()
    {
        var notification = CreateNotification(NotificationStatus.Failed);
        notification.RetryCount = 3;
        notification.MaxRetries = 3;

        var act = () => notification.MarkAsSending();
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(NotificationStatus.Sending)]
    [InlineData(NotificationStatus.Sent)]
    public void MarkAsSending_WhenSendingOrSent_ThrowsInvalidOperation(NotificationStatus status)
    {
        var notification = CreateNotification(status);
        var act = () => notification.MarkAsSending();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkAsSent ────────────────────────────────────────────────────────────

    [Fact]
    public void MarkAsSent_WhenSending_TransitionsToSent()
    {
        var notification = CreateNotification(NotificationStatus.Sending);
        var sentAt = DateTime.UtcNow;

        notification.MarkAsSent("sendgrid_msg_123", sentAt);

        notification.Status.Should().Be(NotificationStatus.Sent);
        notification.ExternalId.Should().Be("sendgrid_msg_123");
        notification.SentAt.Should().Be(sentAt);
    }

    [Fact]
    public void MarkAsSent_ClearsFailureReasonFromPriorRetry()
    {
        var notification = CreateNotification(NotificationStatus.Queued);

        // Simulate: first attempt fails, retry succeeds
        notification.MarkAsSending();
        notification.MarkAsFailed("Timeout");
        notification.FailureReason.Should().Be("Timeout");

        notification.MarkAsSending();
        notification.MarkAsSent("ext_id", DateTime.UtcNow);

        notification.Status.Should().Be(NotificationStatus.Sent);
        notification.FailureReason.Should().BeNull();
    }

    [Theory]
    [InlineData(NotificationStatus.Queued)]
    [InlineData(NotificationStatus.Sent)]
    [InlineData(NotificationStatus.Failed)]
    public void MarkAsSent_WhenNotSending_ThrowsInvalidOperation(NotificationStatus status)
    {
        var notification = CreateNotification(status);
        var act = () => notification.MarkAsSent("ext_id", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkAsFailed ──────────────────────────────────────────────────────────

    [Fact]
    public void MarkAsFailed_WhenSending_TransitionsToFailed()
    {
        var notification = CreateNotification(NotificationStatus.Sending);
        notification.MarkAsFailed("SMTP connection timeout");

        notification.Status.Should().Be(NotificationStatus.Failed);
        notification.FailureReason.Should().Be("SMTP connection timeout");
    }

    [Fact]
    public void MarkAsFailed_WithNullReason_ThrowsArgumentException()
    {
        var notification = CreateNotification(NotificationStatus.Sending);
        var act = () => notification.MarkAsFailed(null!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MarkAsFailed_WithWhitespaceReason_ThrowsArgumentException()
    {
        var notification = CreateNotification(NotificationStatus.Sending);
        var act = () => notification.MarkAsFailed("  ");
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(NotificationStatus.Queued)]
    [InlineData(NotificationStatus.Sent)]
    [InlineData(NotificationStatus.Failed)]
    public void MarkAsFailed_WhenNotSending_ThrowsInvalidOperation(NotificationStatus status)
    {
        var notification = CreateNotification(status);
        var act = () => notification.MarkAsFailed("reason");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Retry Flow ────────────────────────────────────────────────────────────

    [Fact]
    public void FullRetryFlow_SucceedsOnThirdAttempt()
    {
        var notification = CreateNotification(NotificationStatus.Queued);
        notification.MaxRetries = 3;

        // Attempt 1: Fail
        notification.MarkAsSending();
        notification.MarkAsFailed("Timeout");
        notification.RetryCount.Should().Be(1);

        // Attempt 2: Fail
        notification.MarkAsSending();
        notification.MarkAsFailed("Timeout");
        notification.RetryCount.Should().Be(2);

        // Attempt 3: Succeed
        notification.MarkAsSending();
        notification.MarkAsSent("ext_id", DateTime.UtcNow);
        notification.Status.Should().Be(NotificationStatus.Sent);
        notification.RetryCount.Should().Be(3);
    }

    // ── Constructor Defaults ──────────────────────────────────────────────────

    [Fact]
    public void NewNotification_HasDefaultValues()
    {
        var notification = new Notification();

        notification.Status.Should().Be(NotificationStatus.Queued);
        notification.RetryCount.Should().Be(0);
        notification.MaxRetries.Should().Be(3);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Notification CreateNotification(
        NotificationStatus status = NotificationStatus.Queued)
    {
        return new Notification
        {
            UserId = Guid.NewGuid(),
            Channel = NotificationChannel.Email,
            Type = NotificationType.PaymentConfirmation,
            Subject = "Payment Confirmed",
            Body = "Your EMI payment of ₹10,000 has been confirmed.",
            Recipient = "borrower@example.com",
            Status = status,
        };
    }
}
