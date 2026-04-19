using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.AI.Chatbot.Plugins;

/// <summary>
/// Semantic Kernel plugin that lets the chatbot answer personalised questions
/// about the *currently signed-in* borrower — their profile summary, recent
/// loan applications, active loans, and latest credit-score assessment.
/// Closes the §2.4 gap in <c>docs/readiness/06_AI_AND_CONFIGURATION.md</c>.
/// </summary>
/// <remarks>
/// <para>
/// Every function here resolves the borrower from <see cref="ICurrentUser"/> —
/// the LLM never supplies a user id or a borrower id as a tool argument. This
/// is deliberate: if the chatbot ever hallucinated a <c>borrower_id</c>
/// argument we must not trust it. Any data here is scoped to the authenticated
/// caller; unauthenticated callers get a polite sign-in prompt.
/// </para>
/// <para>
/// Amounts are rendered in plain rupees without currency API lookups so we
/// don't ship PII/financial figures through an external service, and the
/// Aadhaar / PAN / phone / email fields are deliberately <em>not</em> exposed
/// — the chatbot is a convenience layer, not a KYC endpoint.
/// </para>
/// </remarks>
public sealed class BorrowerProfilePlugin
{
    /// <summary>How many recent applications / active loans to surface in summaries.</summary>
    private const int RecentItemsCap = 5;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<BorrowerProfilePlugin> _logger;

    public BorrowerProfilePlugin(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<BorrowerProfilePlugin> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    [KernelFunction("get_my_profile_summary")]
    [Description("Return a summary of the currently signed-in borrower's lending profile: income, existing EMIs, DTI, KYC status, employment, CIBIL score, and age. Never reveals PAN / Aadhaar / phone / email.")]
    public async Task<string> GetMyProfileSummaryAsync(CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authMessage))
            return authMessage;

        try
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null)
                return "I don't see a borrower profile on your account yet. Please complete KYC first.";

            var dti = borrower.MonthlyIncome == 0
                ? "n/a (monthly income is 0)"
                : (borrower.ExistingEmiAmount / borrower.MonthlyIncome).ToString("P0", CultureInfo.InvariantCulture);

            var sb = new StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"Profile summary for {borrower.FirstName}:");
            sb.AppendLine(CultureInfo.InvariantCulture, $"- KYC status: {borrower.KycStatus}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Age: {borrower.GetAge()} years");
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Employment: {borrower.EmploymentType}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Monthly income: ₹{borrower.MonthlyIncome:N0}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Existing EMI obligations: ₹{borrower.ExistingEmiAmount:N0}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Debt-to-Income ratio: {dti}");
            if (borrower.CibilScore is int cibil)
            {
                if (borrower.CibilScoreSource is BureauScoreSource source)
                {
                    var sourceLabel = source switch
                    {
                        BureauScoreSource.Bureau => "credit bureau",
                        BureauScoreSource.Mock => "demo bureau provider",
                        BureauScoreSource.AdminManual => "admin override",
                        _ => source.ToString(),
                    };
                    var checkedAt = borrower.CibilScoreCheckedAtUtc?.ToString(
                        "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    sb.AppendLine(CultureInfo.InvariantCulture,
                        $"- CIBIL score: {cibil} (source: {sourceLabel}, checked: {checkedAt ?? "n/a"})");
                }
                else
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"- CIBIL score: {cibil}");
                }
            }
            else
                sb.AppendLine("- CIBIL score: not available yet (run a bureau check)");
            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BorrowerProfilePlugin.GetMyProfileSummaryAsync failed");
            return "I couldn't pull up your profile right now. Please try again shortly.";
        }
    }

    [KernelFunction("get_my_loan_applications")]
    [Description("List the currently signed-in borrower's most recent loan applications with their application number, requested amount, tenure, and status.")]
    public async Task<string> GetMyLoanApplicationsAsync(CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authMessage))
            return authMessage;

        try
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null)
                return "I don't see a borrower profile on your account yet. Please complete KYC first.";

            var (page, total) = await _unitOfWork.LoanApplications.GetByBorrowerIdAsync(
                borrower.Id, status: null, pageNumber: 1, pageSize: RecentItemsCap, cancellationToken);

            var list = page.OrderByDescending(a => a.SubmittedAt ?? a.CreatedAtUtc).ToList();
            if (list.Count == 0)
                return "You don't have any loan applications yet. Head to **Apply for a Loan** to start one.";

            var sb = new StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"Your recent loan applications (showing {list.Count} of {total}):");
            foreach (var app in list)
            {
                var status = app.GetEffectiveStatus();
                var submitted = app.SubmittedAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    ?? "not yet submitted";
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"- #{app.ApplicationNumber}: ₹{app.RequestedAmount:N0} for {app.RequestedTenureMonths} months — status: {status} (submitted: {submitted}).");
            }
            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BorrowerProfilePlugin.GetMyLoanApplicationsAsync failed");
            return "I couldn't pull up your applications right now. Please try again shortly.";
        }
    }

    [KernelFunction("get_my_active_loans")]
    [Description("List the currently signed-in borrower's active (disbursed) loans with outstanding principal, EMI, next EMI due date, and overdue EMI count.")]
    public async Task<string> GetMyActiveLoansAsync(CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authMessage))
            return authMessage;

        try
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null)
                return "I don't see a borrower profile on your account yet. Please complete KYC first.";

            var (page, _) = await _unitOfWork.Loans.GetByBorrowerIdAsync(
                borrower.Id, status: LoanStatus.Active, pageNumber: 1, pageSize: RecentItemsCap, cancellationToken);
            var list = page.ToList();
            if (list.Count == 0)
                return "You don't have any active loans right now.";

            var sb = new StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"Your active loans ({list.Count}):");
            foreach (var loan in list)
            {
                var nextDue = loan.NextEmiDueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    ?? "n/a";
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"- #{loan.LoanNumber}: outstanding ₹{loan.OutstandingAmount:N0}, EMI ₹{loan.EmiAmount:N0}, " +
                    $"next due {nextDue}, overdue EMIs: {loan.OverdueEmiCount}.");
            }
            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BorrowerProfilePlugin.GetMyActiveLoansAsync failed");
            return "I couldn't pull up your active loans right now. Please try again shortly.";
        }
    }

    [KernelFunction("get_my_latest_credit_score")]
    [Description("Return the currently signed-in borrower's most recent AI credit-score assessment: VelocityScore, risk level, default probability, and when it was assessed.")]
    public async Task<string> GetMyLatestCreditScoreAsync(CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authMessage))
            return authMessage;

        try
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null)
                return "I don't see a borrower profile on your account yet. Please complete KYC first.";

            var assessment = await _unitOfWork.CreditAssessments
                .GetLatestByBorrowerIdAsync(borrower.Id, cancellationToken);

            if (assessment is null)
                return "You don't have an AI credit-score assessment yet. " +
                       "Open the Credit Assessment page and click **Get AI Credit Score** to generate one.";

            return string.Join(Environment.NewLine,
                $"Your most recent VelocityScore: {assessment.VelocityScore} ({assessment.RiskLevel} risk).",
                $"Default probability: {assessment.DefaultProbability:P1}.",
                $"Assessed on: {assessment.AssessedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC.",
                "Open the **Credit Assessment** page for the full breakdown and improvement suggestions.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BorrowerProfilePlugin.GetMyLatestCreditScoreAsync failed");
            return "I couldn't pull up your latest credit score right now. Please try again shortly.";
        }
    }

    /// <summary>
    /// Resolves the signed-in user id from <see cref="ICurrentUser"/>. Plugins
    /// must never trust a user id coming from LLM tool arguments — always
    /// derive it server-side.
    /// </summary>
    private bool TryGetAuthenticatedUserId(out Guid userId, out string message)
    {
        userId = Guid.Empty;
        if (!_currentUser.IsAuthenticated
            || string.IsNullOrWhiteSpace(_currentUser.UserId)
            || !Guid.TryParse(_currentUser.UserId, out userId))
        {
            message = "Please sign in first so I can pull up your personalised information.";
            return false;
        }

        message = string.Empty;
        return true;
    }
}
