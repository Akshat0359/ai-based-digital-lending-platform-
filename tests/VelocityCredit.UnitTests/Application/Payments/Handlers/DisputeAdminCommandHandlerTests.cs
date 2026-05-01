using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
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

/// <summary>Tests for admin dispute commands (Phase 02 §14.3).</summary>
public class DisputeAdminCommandHandlerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IDisputeRepository> _disputes = new();
    private readonly Mock<IDocumentRepository> _docs = new();
    private readonly Mock<IRazorpayService> _rzp = new();
    private readonly Mock<ICurrentUser> _user = new();

    public DisputeAdminCommandHandlerTests()
    {
        _uow.SetupGet(u => u.Disputes).Returns(_disputes.Object);
        _uow.SetupGet(u => u.Documents).Returns(_docs.Object);
        _user.SetupGet(c => c.UserId).Returns(Guid.NewGuid().ToString());
    }

    private static Dispute OpenDispute(string rzpId = "disp_1") =>
        Dispute.Open(
            paymentId: Guid.NewGuid(),
            razorpayDisputeId: rzpId,
            amount: 1000m,
            currency: "INR",
            reason: "chargeback",
            raisedAt: DateTime.UtcNow);

    private static Document Doc(string? razorpayDocId = "doc_evidence_1") => new()
    {
        Id = Guid.NewGuid(),
        FileName = "evidence.pdf",
        StoredFileName = "1.pdf",
        StoragePath = "evidence/1.pdf",
        ContentType = "application/pdf",
        FileSizeBytes = 1024,
        RazorpayDocumentId = razorpayDocId,
    };

    private SubmitDisputeEvidenceCommandHandler EvidenceSut() =>
        new(_uow.Object, _rzp.Object, _user.Object,
            NullLogger<SubmitDisputeEvidenceCommandHandler>.Instance);

    private EscalateDisputeCommandHandler EscalateSut() =>
        new(_uow.Object, _user.Object,
            NullLogger<EscalateDisputeCommandHandler>.Instance);

    // ── SubmitDisputeEvidence ────────────────────────────────────────────────

    [Fact]
    public async Task Submit_returns_failure_when_dispute_not_found()
    {
        _disputes.Setup(d => d.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Dispute?)null);
        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(Guid.NewGuid(), Guid.NewGuid()), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Submit_returns_failure_when_document_not_found()
    {
        var d = OpenDispute();
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Document?)null);

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, Guid.NewGuid()), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("Evidence document");
    }

    [Fact]
    public async Task Submit_rejects_when_dispute_state_invalid()
    {
        var d = OpenDispute();
        d.SubmitEvidence(Guid.NewGuid(), DateTime.UtcNow); // now UnderReview
        var doc = Doc();
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>())).ReturnsAsync(doc);

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, doc.Id), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("UnderReview");
    }

    [Fact]
    public async Task Submit_rejects_when_document_has_no_razorpay_doc_id()
    {
        // Phase 02 §14.4 — Razorpay rejects internal GUIDs; the document
        // must have been mirrored into Razorpay storage first.
        var d = OpenDispute();
        var doc = Doc(razorpayDocId: null);
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>())).ReturnsAsync(doc);

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, doc.Id), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("RazorpayDocumentId");
        d.Status.Should().Be(DisputeStatus.Open); // domain not transitioned
        _rzp.Verify(s => s.SubmitDisputeEvidenceAsync(
                It.IsAny<string>(), It.IsAny<DisputeEvidenceRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Submit_forwards_only_razorpay_doc_id_in_other_documents()
    {
        var d = OpenDispute();
        var doc = Doc(razorpayDocId: "doc_abc123");
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>())).ReturnsAsync(doc);

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, doc.Id), default);

        r.IsSuccess.Should().BeTrue();
        _rzp.Verify(s => s.SubmitDisputeEvidenceAsync(
                "disp_1",
                It.Is<DisputeEvidenceRequest>(req =>
                    req.OtherDocumentIds != null
                    && req.OtherDocumentIds.Count == 1
                    && req.OtherDocumentIds[0] == "doc_abc123"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Submit_calls_razorpay_and_persists_when_open()
    {
        var d = OpenDispute();
        var doc = Doc();
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>())).ReturnsAsync(doc);

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, doc.Id, "merchant fulfilled"), default);

        r.IsSuccess.Should().BeTrue();
        d.Status.Should().Be(DisputeStatus.UnderReview);
        d.EvidenceDocumentId.Should().Be(doc.Id);
        _rzp.Verify(s => s.SubmitDisputeEvidenceAsync(
            "disp_1",
            It.Is<DisputeEvidenceRequest>(req => req.Summary == "merchant fulfilled"),
            It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Submit_returns_failure_when_razorpay_throws()
    {
        var d = OpenDispute();
        var doc = Doc();
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>())).ReturnsAsync(doc);
        _rzp.Setup(s => s.SubmitDisputeEvidenceAsync(
                It.IsAny<string>(), It.IsAny<DisputeEvidenceRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("502"));

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, doc.Id), default);
        r.IsSuccess.Should().BeFalse();
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Submit_fails_when_razorpay_dispute_id_missing()
    {
        var d = OpenDispute();
        d.RazorpayDisputeId = string.Empty; // shouldn't happen, but guard
        var doc = Doc();
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        _docs.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>())).ReturnsAsync(doc);

        var r = await EvidenceSut().Handle(
            new SubmitDisputeEvidenceCommand(d.Id, doc.Id), default);
        r.IsSuccess.Should().BeFalse();
    }

    // ── EscalateDispute ──────────────────────────────────────────────────────

    [Fact]
    public async Task Escalate_returns_failure_when_note_blank()
    {
        var r = await EscalateSut().Handle(
            new EscalateDisputeCommand(Guid.NewGuid(), "   "), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Escalate_returns_failure_when_dispute_not_found()
    {
        _disputes.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Dispute?)null);
        var r = await EscalateSut().Handle(
            new EscalateDisputeCommand(Guid.NewGuid(), "needs review"), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Escalate_succeeds_without_mutating_dispute()
    {
        var d = OpenDispute();
        _disputes.Setup(r => r.GetByIdAsync(d.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d);
        var r = await EscalateSut().Handle(
            new EscalateDisputeCommand(d.Id, "escalating to legal"), default);
        r.IsSuccess.Should().BeTrue();
        d.Status.Should().Be(DisputeStatus.Open);
    }
}
