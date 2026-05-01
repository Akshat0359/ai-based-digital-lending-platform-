using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Admin-driven dispute evidence submission. Records the evidence document
/// on the local <c>Dispute</c> aggregate (transitioning Open → UnderReview)
/// and forwards the contest payload to Razorpay. Phase 02 §14.3.
/// </summary>
public class SubmitDisputeEvidenceCommandHandler
    : BaseCommandHandler, IRequestHandler<SubmitDisputeEvidenceCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public SubmitDisputeEvidenceCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<SubmitDisputeEvidenceCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result> Handle(
        SubmitDisputeEvidenceCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("submit dispute evidence");

        var dispute = await _unitOfWork.Disputes.GetByIdAsync(request.DisputeId, cancellationToken);
        if (dispute is null)
            return Result.Failure("Dispute not found");

        var document = await _unitOfWork.Documents.GetByIdAsync(request.EvidenceDocumentId, cancellationToken);
        if (document is null)
            return Result.Failure("Evidence document not found");

        if (string.IsNullOrEmpty(dispute.RazorpayDisputeId))
            return Result.Failure("Dispute is not linked to a Razorpay disp_id and cannot be contested.");

        // Razorpay's contest API expects Razorpay-uploaded document IDs (`doc_xxx`),
        // not internal GUIDs. The document must have been mirrored into Razorpay
        // storage out-of-band, populating `Document.RazorpayDocumentId`. We refuse
        // to send an internal id here because Razorpay would reject it server-side.
        if (string.IsNullOrEmpty(document.RazorpayDocumentId))
            return Result.Failure(
                "Evidence document has not been uploaded to Razorpay yet " +
                "(Document.RazorpayDocumentId is null). Mirror the document via the " +
                "Razorpay documents API and store the returned doc_xxx id before contesting.");

        // Domain-level transition first — it enforces the state-machine rule
        // (only Open disputes accept evidence) before we commit to the
        // outbound Razorpay call.
        var rowVersion = dispute.RowVersion;
        try
        {
            dispute.SubmitEvidence(request.EvidenceDocumentId, DateTime.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(ex.Message);
        }

        try
        {
            var evidence = new DisputeEvidenceRequest(
                Summary: request.Summary,
                ShippingProofUrl: null,
                BillingProofUrl: null,
                CancellationProofUrl: null,
                CustomerCommunication: request.CustomerCommunication,
                ProofOfServiceUrl: null,
                ExplanationLetter: null,
                RefundConfirmation: null,
                AccessActivityLog: null,
                OtherEvidence: null,
                OtherDocumentIds: new[] { document.RazorpayDocumentId! });

            await _razorpay.SubmitDisputeEvidenceAsync(
                dispute.RazorpayDisputeId, evidence, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Razorpay dispute evidence submission failed for {DisputeId}",
                dispute.RazorpayDisputeId);
            return Result.Failure($"Failed to submit dispute evidence: {ex.Message}");
        }

        await _unitOfWork.Disputes.UpdateAsync(dispute, rowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Dispute {DisputeId} (Razorpay {RzpDisputeId}) evidence submitted by {UserId}; note={Note}",
            dispute.Id, dispute.RazorpayDisputeId,
            CurrentUser.UserId ?? "<unknown>", request.Note ?? "—");

        return Result.Success();
    }
}

/// <summary>
/// Admin-only escalation of a dispute. Internal-only: no Razorpay call. The
/// handler appends an audit-trail entry via the <c>AdminAuditLog</c> sink
/// (recorded automatically by the <c>AdminAuditBehaviour</c> when the command
/// implements <c>IAuditableAdminCommand</c>; here we log explicitly because
/// the in-flight dispute aggregate is not mutated). Phase 02 §14.3.
/// </summary>
public class EscalateDisputeCommandHandler
    : BaseCommandHandler, IRequestHandler<EscalateDisputeCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;

    public EscalateDisputeCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<EscalateDisputeCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        EscalateDisputeCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("escalate dispute");

        if (string.IsNullOrWhiteSpace(request.Note))
            return Result.Failure("Escalation note is required");

        var dispute = await _unitOfWork.Disputes.GetByIdAsync(request.DisputeId, cancellationToken);
        if (dispute is null)
            return Result.Failure("Dispute not found");

        Logger.LogWarning(
            "Dispute {DisputeId} (Razorpay {RzpDisputeId}) escalated by {UserId}: {Note}",
            dispute.Id,
            dispute.RazorpayDisputeId,
            CurrentUser.UserId ?? "<unknown>",
            request.Note);

        // No domain mutation — escalation is informational. The audit row is
        // emitted by the AdminAuditBehaviour pipeline (or by the structured
        // log scope above for environments without an audit sink).
        return Result.Success();
    }
}
