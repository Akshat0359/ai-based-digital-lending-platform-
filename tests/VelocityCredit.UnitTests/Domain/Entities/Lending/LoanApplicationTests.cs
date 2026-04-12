using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Lending;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
[Trait("Entity", "LoanApplication")]
public class LoanApplicationTests
{
    // ── Construction ──────────────────────────────────────────────────────────

    [Fact]
    public void LoanApplication_WhenCreated_HasDraftStatus()
    {
        var app = new LoanApplication();
        app.Status.Should().Be(ApplicationStatus.Draft);
        app.CurrentStep.Should().Be(1);
    }

    // ── UpdateStep ────────────────────────────────────────────────────────────

    [Fact]
    public void UpdateStep_WhenDraft_SavesStep1Json()
    {
        var app = new LoanApplicationBuilder().Build();
        app.UpdateStep(1, "{\"name\":\"Ravi\"}");

        app.CurrentStep.Should().Be(1);
        app.PersonalInfoJson.Should().Be("{\"name\":\"Ravi\"}");
    }

    [Fact]
    public void UpdateStep_WhenDraft_SavesStep2Json()
    {
        var app = new LoanApplicationBuilder().Build();
        app.UpdateStep(2, "{\"income\":60000}");

        app.CurrentStep.Should().Be(2);
        app.FinancialInfoJson.Should().Be("{\"income\":60000}");
    }

    [Fact]
    public void UpdateStep_WhenNotDraft_ThrowsInvalidOperation()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Submitted).Build();
        var act = () => app.UpdateStep(1, "{}");
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*non-Draft*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(99)]
    public void UpdateStep_WithInvalidStepNumber_ThrowsArgumentOutOfRange(int step)
    {
        var app = new LoanApplicationBuilder().Build();
        var act = () => app.UpdateStep(step, "{}");
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── Submit ────────────────────────────────────────────────────────────────

    [Fact]
    public void Submit_WhenDraft_TransitionsToSubmitted()
    {
        var app = new LoanApplicationBuilder().Build();
        app.Submit();

        app.Status.Should().Be(ApplicationStatus.Submitted);
        app.SubmittedAt.Should().NotBeNull();
        app.SubmittedAt!.Value.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.UnderReview)]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Cancelled)]
    public void Submit_WhenNotDraft_ThrowsInvalidOperation(ApplicationStatus status)
    {
        var app = new LoanApplicationBuilder().WithStatus(status).Build();
        var act = () => app.Submit();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── PickUpForReview ───────────────────────────────────────────────────────

    [Fact]
    public void PickUpForReview_WhenSubmitted_TransitionsToUnderReview()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Submitted).Build();
        app.PickUpForReview("admin-001");

        app.Status.Should().Be(ApplicationStatus.UnderReview);
        app.ReviewedBy.Should().Be("admin-001");
    }

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void PickUpForReview_WhenNotSubmitted_ThrowsInvalidOperation(ApplicationStatus status)
    {
        var app = new LoanApplicationBuilder().WithStatus(status).Build();
        var act = () => app.PickUpForReview("admin-001");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Approve ───────────────────────────────────────────────────────────────

    [Fact]
    public void Approve_WhenUnderReview_TransitionsToApproved()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.UnderReview).Build();
        app.Approve("admin-001", "Looks good", null, 95_000m, 24);

        app.Status.Should().Be(ApplicationStatus.Approved);
        app.ReviewedBy.Should().Be("admin-001");
        app.ReviewedAt.Should().NotBeNull();
        app.ApprovedAmount.Should().Be(95_000m);
        app.ApprovedTenureMonths.Should().Be(24);
        app.ExpiresAt.Should().NotBeNull();
        app.ExpiresAt!.Value.Should().BeCloseTo(DateTime.UtcNow.AddDays(30), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Approve_WhenAmountIsNull_UsesRequestedAmount()
    {
        var app = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .WithRequestedAmount(100_000m)
            .Build();

        app.Approve("admin-001", null, null, null, null);

        app.ApprovedAmount.Should().Be(100_000m);
        app.ApprovedTenureMonths.Should().Be(app.RequestedTenureMonths);
    }

    // ── Reject ────────────────────────────────────────────────────────────────

    [Fact]
    public void Reject_WhenUnderReview_TransitionsToRejected()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.UnderReview).Build();
        app.Reject("admin-001", "Insufficient income", "Income below threshold");

        app.Status.Should().Be(ApplicationStatus.Rejected);
        app.RejectionReason.Should().Be("Insufficient income");
        app.ReviewNotes.Should().Be("Income below threshold");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_WithBlankReason_ThrowsArgumentException(string reason)
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.UnderReview).Build();
        var act = () => app.Reject("admin-001", reason);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void Reject_WhenNotUnderReview_ThrowsInvalidOperation(ApplicationStatus status)
    {
        var app = new LoanApplicationBuilder().WithStatus(status).Build();
        var act = () => app.Reject("admin-001", "reason");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Cancel ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.Approved)]
    public void Cancel_WhenAllowedStatus_TransitionsToCancelled(ApplicationStatus status)
    {
        var app = new LoanApplicationBuilder().WithStatus(status).Build();
        app.Cancel("Changed my mind");

        app.Status.Should().Be(ApplicationStatus.Cancelled);
        app.CancelledAt.Should().NotBeNull();
        app.CancellationReason.Should().Be("Changed my mind");
    }

    [Theory]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Cancelled)]
    [InlineData(ApplicationStatus.UnderReview)]
    public void Cancel_WhenNotAllowedStatus_ThrowsInvalidOperation(ApplicationStatus status)
    {
        var app = new LoanApplicationBuilder().WithStatus(status).Build();
        var act = () => app.Cancel();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── IsExpired / GetEffectiveStatus ────────────────────────────────────────

    [Fact]
    public void IsExpired_WhenApprovedAndPastExpiry_ReturnsTrue()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Approved).Build();
        app.ExpiresAt = DateTime.UtcNow.AddDays(-1);  // expired yesterday

        app.IsExpired().Should().BeTrue();
    }

    [Fact]
    public void IsExpired_WhenApprovedAndNotExpired_ReturnsFalse()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Approved).Build();
        app.ExpiresAt = DateTime.UtcNow.AddDays(29);

        app.IsExpired().Should().BeFalse();
    }

    [Fact]
    public void IsExpired_WhenNotApproved_ReturnsFalse()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Submitted).Build();
        app.ExpiresAt = DateTime.UtcNow.AddDays(-1);  // past, but not Approved

        app.IsExpired().Should().BeFalse();
    }

    [Fact]
    public void GetEffectiveStatus_WhenApprovedAndExpired_ReturnsExpired()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Approved).Build();
        app.ExpiresAt = DateTime.UtcNow.AddDays(-1);

        app.GetEffectiveStatus().Should().Be(ApplicationStatus.Expired);
    }

    [Fact]
    public void GetEffectiveStatus_WhenApprovedAndNotExpired_ReturnsApproved()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Approved).Build();
        app.ExpiresAt = DateTime.UtcNow.AddDays(15);

        app.GetEffectiveStatus().Should().Be(ApplicationStatus.Approved);
    }

    [Fact]
    public void GetEffectiveStatus_WhenRejected_ReturnsRejected()
    {
        var app = new LoanApplicationBuilder().WithStatus(ApplicationStatus.Rejected).Build();
        app.GetEffectiveStatus().Should().Be(ApplicationStatus.Rejected);
    }
}
