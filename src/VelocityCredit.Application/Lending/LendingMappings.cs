using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Lending;

/// <summary>
/// Static mapping helpers for the Lending domain.
/// Keeps handler code clean — no AutoMapper dependency required.
/// </summary>
internal static class LendingMappings
{
    // ── Borrower ──────────────────────────────────────────────────────────────

    internal static BorrowerProfileDto ToDto(this Borrower b) => new()
    {
        Id = b.Id,
        UserId = b.UserId,
        FirstName = b.FirstName,
        LastName = b.LastName,
        DateOfBirth = b.DateOfBirth,
        Gender = b.Gender,
        Age = b.GetAge(),
        PanNumber = b.PanNumber,
        AadhaarLastFourDigits = b.AadhaarLastFourDigits,
        PhoneNumber = b.PhoneNumber,
        Email = b.Email,
        AddressLine1 = b.AddressLine1,
        AddressLine2 = b.AddressLine2,
        City = b.City,
        State = b.State,
        PinCode = b.PinCode,
        EmploymentType = b.EmploymentType,
        EmployerName = b.EmployerName,
        MonthlyIncome = b.MonthlyIncome,
        ExistingEmiAmount = b.ExistingEmiAmount,
        CibilScore = b.CibilScore,
        CibilScoreSource = b.CibilScoreSource,
        CibilScoreCheckedAtUtc = b.CibilScoreCheckedAtUtc,
        CibilScoreExpiresAtUtc = b.CibilScoreExpiresAtUtc,
        CibilScoreProviderReference = b.CibilScoreProviderReference,
        KycStatus = b.KycStatus,
        KycSubmittedAt = b.KycSubmittedAt,
        KycVerifiedAt = b.KycVerifiedAt,
        KycRejectionReason = b.KycRejectionReason,
        RowVersion = b.RowVersion
    };

    internal static BorrowerSummaryDto ToSummaryDto(this Borrower b) => new()
    {
        Id = b.Id,
        UserId = b.UserId,
        FullName = $"{b.FirstName} {b.LastName}".Trim(),
        Email = b.Email,
        PhoneNumber = b.PhoneNumber,
        PanNumber = b.PanNumber,
        City = b.City,
        State = b.State,
        KycStatus = b.KycStatus,
        KycSubmittedAt = b.KycSubmittedAt,
        KycVerifiedAt = b.KycVerifiedAt,
        KycRejectionReason = b.KycRejectionReason,
        MonthlyIncome = b.MonthlyIncome,
        CibilScore = b.CibilScore,
        CibilScoreSource = b.CibilScoreSource,
        CibilScoreCheckedAtUtc = b.CibilScoreCheckedAtUtc,
        CibilScoreExpiresAtUtc = b.CibilScoreExpiresAtUtc,
        CreatedAtUtc = b.CreatedAtUtc,
    };

    // ── LoanProduct ───────────────────────────────────────────────────────────

    internal static LoanProductDto ToDto(this LoanProduct p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Code = p.Code,
        Type = p.Type,
        Description = p.Description,
        InterestRatePerAnnum = p.InterestRatePerAnnum,
        ProcessingFeePercent = p.ProcessingFeePercent,
        MinAmount = p.MinAmount,
        MaxAmount = p.MaxAmount,
        MinTenureMonths = p.MinTenureMonths,
        MaxTenureMonths = p.MaxTenureMonths,
        MinCibilScore = p.MinCibilScore,
        MinMonthlyIncome = p.MinMonthlyIncome,
        MaxDebtToIncomeRatio = p.MaxDebtToIncomeRatio,
        MinAgeYears = p.MinAgeYears,
        MaxAgeYears = p.MaxAgeYears,
        PrepaymentPenaltyPercent = p.PrepaymentPenaltyPercent,
        LatePenaltyRatePerAnnum = p.LatePenaltyRatePerAnnum,
        GracePeriodDays = p.GracePeriodDays,
        RequiredDocuments = p.GetRequiredDocuments(),
        IsActive = p.IsActive,
        RowVersion = p.RowVersion
    };

    // ── LoanApplication ───────────────────────────────────────────────────────

    internal static LoanApplicationSummaryDto ToSummaryDto(this LoanApplication a) => new()
    {
        Id = a.Id,
        ApplicationNumber = a.ApplicationNumber,
        ProductName = a.LoanProduct?.Name ?? string.Empty,
        ProductType = a.LoanProduct?.Type ?? default,
        RequestedAmount = a.RequestedAmount,
        RequestedTenureMonths = a.RequestedTenureMonths,
        Status = a.GetEffectiveStatus(),
        CreatedAtUtc = a.CreatedAtUtc,
        SubmittedAt = a.SubmittedAt,
        ExpiresAt = a.ExpiresAt
    };

    internal static LoanApplicationDetailDto ToDetailDto(this LoanApplication a) => new()
    {
        Id = a.Id,
        ApplicationNumber = a.ApplicationNumber,
        BorrowerId = a.BorrowerId,
        BorrowerName = a.Borrower is null
            ? string.Empty
            : $"{a.Borrower.FirstName} {a.Borrower.LastName}",
        LoanProductId = a.LoanProductId,
        ProductName = a.LoanProduct?.Name ?? string.Empty,
        ProductType = a.LoanProduct?.Type ?? default,
        RequestedAmount = a.RequestedAmount,
        RequestedTenureMonths = a.RequestedTenureMonths,
        Purpose = a.Purpose,
        Status = a.GetEffectiveStatus(),
        CurrentStep = a.CurrentStep,
        PersonalInfoJson = a.PersonalInfoJson,
        FinancialInfoJson = a.FinancialInfoJson,
        CreatedAtUtc = a.CreatedAtUtc,
        SubmittedAt = a.SubmittedAt,
        ReviewedBy = a.ReviewedBy,
        ReviewedAt = a.ReviewedAt,
        ReviewNotes = a.ReviewNotes,
        ApprovalConditions = a.ApprovalConditions,
        ApprovedAmount = a.ApprovedAmount,
        ApprovedTenureMonths = a.ApprovedTenureMonths,
        ExpiresAt = a.ExpiresAt,
        RejectionReason = a.RejectionReason,
        CancellationReason = a.CancellationReason,
        Documents = [.. a.Documents.Select(d => d.ToDto())],
        Guarantors = [.. a.Guarantors.Select(g => g.ToDto())],
        RowVersion = a.RowVersion
    };

    /// <summary>
    /// Admin-facing detail: includes full borrower profile and computed DTI / proposed EMI.
    /// </summary>
    internal static AdminApplicationDetailDto ToAdminDetailDto(this LoanApplication a)
    {
        decimal proposedEmi = 0m;
        if (a.LoanProduct is not null)
        {
            decimal amount = a.ApprovedAmount ?? a.RequestedAmount;
            int tenure = a.ApprovedTenureMonths ?? a.RequestedTenureMonths;
            proposedEmi = EmiCalculation.Calculate(amount, a.LoanProduct.InterestRatePerAnnum, tenure).EmiAmount;
        }

        decimal dtiRatio = 0m;
        if (a.Borrower?.MonthlyIncome > 0)
            dtiRatio = (a.Borrower.ExistingEmiAmount + proposedEmi) / a.Borrower.MonthlyIncome;

        return new AdminApplicationDetailDto
        {
            Id = a.Id,
            ApplicationNumber = a.ApplicationNumber,
            BorrowerId = a.BorrowerId,
            BorrowerName = a.Borrower is null
                ? string.Empty
                : $"{a.Borrower.FirstName} {a.Borrower.LastName}",
            LoanProductId = a.LoanProductId,
            ProductName = a.LoanProduct?.Name ?? string.Empty,
            ProductType = a.LoanProduct?.Type ?? default,
            RequestedAmount = a.RequestedAmount,
            RequestedTenureMonths = a.RequestedTenureMonths,
            Purpose = a.Purpose,
            Status = a.GetEffectiveStatus(),
            CurrentStep = a.CurrentStep,
            PersonalInfoJson = a.PersonalInfoJson,
            FinancialInfoJson = a.FinancialInfoJson,
            CreatedAtUtc = a.CreatedAtUtc,
            SubmittedAt = a.SubmittedAt,
            ReviewedBy = a.ReviewedBy,
            ReviewedAt = a.ReviewedAt,
            ReviewNotes = a.ReviewNotes,
            ApprovalConditions = a.ApprovalConditions,
            ApprovedAmount = a.ApprovedAmount,
            ApprovedTenureMonths = a.ApprovedTenureMonths,
            ExpiresAt = a.ExpiresAt,
            RejectionReason = a.RejectionReason,
            CancellationReason = a.CancellationReason,
            Documents = [.. a.Documents.Select(d => d.ToDto())],
            Guarantors = [.. a.Guarantors.Select(g => g.ToDto())],
            RowVersion = a.RowVersion,
            Borrower = a.Borrower?.ToDto(),
            DtiRatio = dtiRatio,
            ProposedEmi = proposedEmi,
            CreditAssessmentId = a.CreditAssessmentId,
        };
    }

    // ── Document ──────────────────────────────────────────────────────────────

    internal static DocumentDto ToDto(this Document d) => new()
    {
        Id = d.Id,
        DocumentType = d.DocumentType,
        FileName = d.FileName,
        ContentType = d.ContentType,
        FileSizeBytes = d.FileSizeBytes,
        VerificationStatus = d.VerificationStatus,
        RejectionReason = d.RejectionReason,
        CreatedAtUtc = d.CreatedAtUtc
    };

    // ── Guarantor ─────────────────────────────────────────────────────────────

    internal static GuarantorDto ToDto(this Guarantor g) => new()
    {
        Id = g.Id,
        Name = g.Name,
        Relationship = g.Relationship,
        PhoneNumber = g.PhoneNumber,
        Email = g.Email,
        PanNumber = g.PanNumber,
        EmploymentType = g.EmploymentType,
        MonthlyIncome = g.MonthlyIncome
    };

    // ── Loan ──────────────────────────────────────────────────────────────────

    internal static LoanSummaryDto ToSummaryDto(this Loan l) => new()
    {
        Id = l.Id,
        LoanNumber = l.LoanNumber,
        // Loan has no direct LoanProduct nav — go through Application
        ProductName = l.Application?.LoanProduct?.Name ?? string.Empty,
        ProductType = l.Application?.LoanProduct?.Type ?? default,
        PrincipalAmount = l.PrincipalAmount,
        EmiAmount = l.EmiAmount,
        TenureMonths = l.TenureMonths,
        Status = l.Status,
        NextEmiDueDate = l.NextEmiDueDate,
        OutstandingAmount = l.OutstandingAmount,
        OverdueEmiCount = l.OverdueEmiCount
    };

    internal static LoanDetailDto ToDetailDto(this Loan l) => new()
    {
        Id = l.Id,
        LoanNumber = l.LoanNumber,
        ApplicationId = l.ApplicationId,
        ApplicationNumber = l.Application?.ApplicationNumber ?? string.Empty,
        BorrowerId = l.BorrowerId,
        BorrowerName = l.Application?.Borrower is null
            ? string.Empty
            : $"{l.Application.Borrower.FirstName} {l.Application.Borrower.LastName}",
        LoanProductId = l.LoanProductId,
        ProductName = l.Application?.LoanProduct?.Name ?? string.Empty,
        PrincipalAmount = l.PrincipalAmount,
        InterestRatePerAnnum = l.InterestRatePerAnnum,
        TenureMonths = l.TenureMonths,
        EmiAmount = l.EmiAmount,
        TotalInterest = l.TotalInterest,
        TotalPayable = l.TotalPayable,
        ProcessingFee = l.ProcessingFee,
        Status = l.Status,
        DisbursedAmount = l.DisbursedAmount,
        DisbursedAt = l.DisbursedAt,
        OutstandingPrincipal = l.OutstandingPrincipal,
        OutstandingAmount = l.OutstandingAmount,
        NextEmiDueDate = l.NextEmiDueDate,
        PaidEmiCount = l.PaidEmiCount,
        OverdueEmiCount = l.OverdueEmiCount,
        ClosedAt = l.ClosedAt,
        ClosureType = l.ClosureType,
        Emis = [.. l.Emis.OrderBy(e => e.InstallmentNumber).Select(e => e.ToDto())],
        StatusHistory = [.. l.StatusHistory.OrderBy(h => h.ChangedAt).Select(h => h.ToDto())],
        RowVersion = l.RowVersion
    };

    // ── Emi ───────────────────────────────────────────────────────────────────

    internal static EmiDto ToDto(this Emi e) => new()
    {
        Id = e.Id,
        InstallmentNumber = e.InstallmentNumber,
        DueDate = e.DueDate,
        TotalAmount = e.TotalAmount,
        PrincipalComponent = e.PrincipalComponent,
        InterestComponent = e.InterestComponent,
        RemainingBalance = e.RemainingBalance,
        Status = e.Status,
        PaidAmount = e.PaidAmount,
        PaidAt = e.PaidAt,
        LateFee = e.LateFee
    };

    // ── LoanStatusHistory ─────────────────────────────────────────────────────

    internal static LoanStatusHistoryDto ToDto(this LoanStatusHistory h) => new()
    {
        FromStatus = h.FromStatus,
        ToStatus = h.ToStatus,
        ChangedBy = h.ChangedBy,
        ChangedAt = h.ChangedAt,
        Notes = h.Notes
    };
}
