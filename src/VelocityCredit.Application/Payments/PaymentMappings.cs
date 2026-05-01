using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Payments;

/// <summary>
/// Extension methods for mapping Payment domain entities to DTOs.
/// Follows the same pattern as <see cref="Lending.LendingMappings"/>.
/// </summary>
internal static class PaymentMappings
{
    internal static PaymentSummaryDto ToSummaryDto(this Payment p, string loanNumber = "") => new()
    {
        Id = p.Id,
        PaymentNumber = p.PaymentNumber,
        Amount = p.Amount,
        Status = p.Status,
        PaymentType = p.PaymentType,
        PaymentMethod = p.PaymentMethod,
        CapturedAt = p.CapturedAt,
        LoanNumber = loanNumber
    };

    internal static PaymentDetailDto ToDetailDto(this Payment p) => new()
    {
        Id = p.Id,
        PaymentNumber = p.PaymentNumber,
        LoanId = p.LoanId,
        EmiId = p.EmiId,
        Amount = p.Amount,
        Currency = p.Currency,
        Status = p.Status,
        PaymentType = p.PaymentType,
        PaymentMethod = p.PaymentMethod,
        PaymentMethodDetail = p.PaymentMethodDetail,
        RazorpayOrderId = p.RazorpayOrderId,
        RazorpayPaymentId = p.RazorpayPaymentId,
        Receipt = p.Receipt,
        FailureReason = p.FailureReason,
        RefundId = p.RefundId,
        RefundAmount = p.RefundAmount,
        RefundedAt = p.RefundedAt,
        GatewayFee = p.GatewayFee,
        GatewayTax = p.GatewayTax,
        InitiatedAt = p.InitiatedAt,
        CapturedAt = p.CapturedAt,
        SettledAt = p.SettledAt,
        ReconciliationStatus = p.ReconciliationStatus,
        StatusHistory = [.. p.StatusHistory.OrderBy(h => h.ChangedAt).Select(h => h.ToDto())],
        RowVersion = p.RowVersion
    };

    internal static PaymentStatusHistoryDto ToDto(this PaymentStatusHistory h) => new()
    {
        FromStatus = h.FromStatus,
        ToStatus = h.ToStatus,
        ChangedBy = h.ChangedBy,
        ChangedAt = h.ChangedAt,
        Notes = h.Notes
    };

    internal static DisbursementTransferDto ToDto(this DisbursementTransfer t) => new()
    {
        Id = t.Id,
        LoanId = t.LoanId,
        Amount = t.Amount,
        Status = t.Status,
        UtrNumber = t.UtrNumber,
        BeneficiaryName = t.BeneficiaryName,
        MaskedAccountNumber = MaskAccountNumber(t.BeneficiaryAccountNumber),
        BeneficiaryIfsc = t.BeneficiaryIfsc,
        FailureReason = t.FailureReason,
        InitiatedAt = t.InitiatedAt,
        CompletedAt = t.CompletedAt,
        InitiatedBy = t.InitiatedBy,
        Source = t.Source,
        RowVersion = t.RowVersion
    };

    internal static AutoDebitMandateDto ToDto(this AutoDebitMandate m) => new()
    {
        Id = m.Id,
        LoanId = m.LoanId,
        Status = m.Status,
        MaxAmount = m.MaxAmount,
        Frequency = m.Frequency,
        AuthType = m.AuthType,
        BankAccountLast4 = m.BankAccountLast4,
        AuthenticatedAt = m.AuthenticatedAt,
        ActivatedAt = m.ActivatedAt,
        NextDebitDate = m.NextDebitDate,
        RowVersion = m.RowVersion
    };

    internal static PaymentReceiptDto ToReceiptDto(this Payment p, Loan loan, Emi? emi) => new()
    {
        PaymentNumber = p.PaymentNumber,
        Amount = p.Amount,
        Date = p.CapturedAt ?? p.InitiatedAt,
        LoanNumber = loan.LoanNumber,
        EmiInstallmentNumber = emi?.InstallmentNumber,
        PaymentMethod = p.PaymentMethod,
        Status = p.Status
    };

    private static string MaskAccountNumber(string accountNumber)
    {
        if (string.IsNullOrEmpty(accountNumber) || accountNumber.Length < 4)
            return "XXXX";

        return $"XXXX{accountNumber[^4..]}";
    }
}
