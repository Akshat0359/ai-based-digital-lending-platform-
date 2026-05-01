using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Payments;

/// <summary>
/// Mapping extensions for Phase-03 DTOs: refunds, disputes, auto-debit charges,
/// extended mandate status, and funding-ledger entries.
/// </summary>
internal static class RazorpayCompletionMappings
{
    internal static RefundDto ToDto(this Refund r) => new()
    {
        Id = r.Id,
        PaymentId = r.PaymentId,
        RazorpayRefundId = r.RazorpayRefundId,
        Amount = r.Amount,
        Currency = r.Currency,
        Reason = r.Reason,
        Status = r.Status,
        InitiatedAt = r.InitiatedAt,
        ProcessedAt = r.ProcessedAt,
        ArnNumber = r.ArnNumber,
        FailureReason = r.FailureReason,
    };

    internal static DisputeDto ToDto(this Dispute d) => new()
    {
        Id = d.Id,
        PaymentId = d.PaymentId,
        RazorpayDisputeId = d.RazorpayDisputeId,
        Amount = d.Amount,
        Currency = d.Currency,
        Reason = d.Reason,
        Status = d.Status,
        RaisedAt = d.RaisedAt,
        RespondBy = d.RespondBy,
        EvidenceDocumentId = d.EvidenceDocumentId,
        EvidenceSubmittedAt = d.EvidenceSubmittedAt,
        Resolution = d.Resolution,
        ResolvedAt = d.ResolvedAt,
    };

    internal static AutoDebitChargeDto ToChargeDto(this Payment p, int? installmentNumber) => new()
    {
        PaymentId = p.Id,
        PaymentNumber = p.PaymentNumber,
        InstallmentNumber = installmentNumber,
        Amount = p.Amount,
        Status = p.Status,
        ChargedAt = p.CapturedAt ?? p.InitiatedAt,
    };

    internal static AutoDebitMandateStatusDto ToStatusDto(this AutoDebitMandate m) => new()
    {
        Id = m.Id,
        LoanId = m.LoanId,
        Status = m.Status,
        RazorpaySubscriptionId = m.RazorpaySubscriptionId,
        AuthenticatedAt = m.AuthenticatedAt,
        ActivatedAt = m.ActivatedAt,
        MaxAmount = m.EffectiveMaxAmount,
        Frequency = m.Frequency,
        AuthType = m.AuthType,
        BankAccountLast4 = m.BankAccountLast4,
        TotalChargedCount = m.TotalChargedCount,
        LastChargedAt = m.LastChargedAt,
        LastChargeAmount = m.LastChargeAmount,
        NextDebitDate = m.NextDebitDate,
        ConsentDocumentId = m.ConsentDocumentId,
        RowVersion = m.RowVersion,
    };

    internal static FundingLedgerEntryDto ToDto(this MerchantFundingLedger e) => new()
    {
        Id = e.Id,
        OccurredAt = e.OccurredAt,
        Direction = e.Direction,
        Amount = e.Amount,
        SignedAmount = e.SignedAmount,
        BalanceAfter = e.BalanceAfter,
        Currency = e.Currency,
        Source = e.Source,
        ReferenceId = e.ReferenceId,
        RelatedDisbursementTransferId = e.RelatedDisbursementTransferId,
        Notes = e.Notes,
    };
}
