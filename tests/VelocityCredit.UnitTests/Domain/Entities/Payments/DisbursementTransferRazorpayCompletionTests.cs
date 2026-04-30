using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

/// <summary>
/// Tests for the Phase-01 Razorpay-Completion additions to <see cref="DisbursementTransfer"/>:
/// <c>Source</c>, <c>LastWebhookEventId</c>, <c>RetrySuffix</c>, <c>BuildReferenceId</c>,
/// and the <c>RecordWebhookSync</c> / <c>RecordPollingSync</c> helpers.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "DisbursementTransfer")]
public class DisbursementTransferRazorpayCompletionTests
{
    [Fact]
    public void NewDisbursement_DefaultsSourceToWebhookAndRetrySuffixToZero()
    {
        var d = NewTransfer();
        d.Source.Should().Be(DisbursementSource.Webhook);
        d.RetrySuffix.Should().Be(0);
        d.LastWebhookEventId.Should().BeNull();
    }

    [Fact]
    public void BuildReferenceId_HasVcdPrefixAndRetrySuffix()
    {
        var d = NewTransfer();
        var refId = d.BuildReferenceId();
        refId.Should().StartWith("VCD-");
        refId.Should().EndWith("-0");
    }

    [Fact]
    public void IncrementRetry_BumpsRetrySuffix_SoReferenceIdIsUnique()
    {
        var d = NewTransfer();
        d.MarkAsProcessing("trf_1");
        d.MarkAsFailed("first failure");

        var firstRefId = d.BuildReferenceId();

        d.IncrementRetry(Guid.NewGuid(), "retry once");

        d.RetrySuffix.Should().Be(1);
        d.RetryCount.Should().Be(1);
        var secondRefId = d.BuildReferenceId();

        secondRefId.Should().NotBe(firstRefId);
        secondRefId.Should().EndWith("-1");
    }

    [Fact]
    public void RecordWebhookSync_SetsSourceAndStampsLastWebhookEventId()
    {
        var d = NewTransfer();
        var eventId = Guid.NewGuid();

        d.RecordWebhookSync(eventId);

        d.Source.Should().Be(DisbursementSource.Webhook);
        d.LastWebhookEventId.Should().Be(eventId);
    }

    [Fact]
    public void RecordWebhookSync_WithEmptyEventId_Throws()
    {
        var d = NewTransfer();
        var act = () => d.RecordWebhookSync(Guid.Empty);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RecordPollingSync_SetsSourceAndClearsLastWebhookEventId()
    {
        var d = NewTransfer();
        d.RecordWebhookSync(Guid.NewGuid());
        d.RecordPollingSync();

        d.Source.Should().Be(DisbursementSource.Polling);
        d.LastWebhookEventId.Should().BeNull();
    }

    private static DisbursementTransfer NewTransfer() =>
        new()
        {
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            Amount = 100_000m,
            BeneficiaryName = "Test Borrower",
            BeneficiaryAccountNumber = "XXXX1234",
            BeneficiaryIfsc = "HDFC0001234",
            InitiatedBy = "admin-1",
            InitiatedAt = DateTime.UtcNow,
        };
}
