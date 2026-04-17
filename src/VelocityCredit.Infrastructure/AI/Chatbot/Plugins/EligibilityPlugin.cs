using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;

namespace VelocityCredit.Infrastructure.AI.Chatbot.Plugins;

/// <summary>
/// Semantic Kernel plugin that lets the chatbot evaluate whether the
/// currently signed-in borrower is eligible for a loan product. Uses the
/// domain logic on <see cref="Domain.Entities.Lending.LoanProduct.IsEligible"/>.
/// Bridges the chatbot and lending subsystems per <c>GAP_04 §2.4</c>.
/// </summary>
public sealed class EligibilityPlugin
{
    private readonly ILoanProductRepository _productRepository;
    private readonly IBorrowerRepository _borrowerRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<EligibilityPlugin> _logger;

    public EligibilityPlugin(
        ILoanProductRepository productRepository,
        IBorrowerRepository borrowerRepository,
        ICurrentUser currentUser,
        ILogger<EligibilityPlugin> logger)
    {
        _productRepository = productRepository;
        _borrowerRepository = borrowerRepository;
        _currentUser = currentUser;
        _logger = logger;
    }

    [KernelFunction("check_my_eligibility")]
    [Description("Check the currently signed-in user's eligibility for a loan product by its short code (PERSONAL, BUSINESS, EDUCATION, EMERGENCY)")]
    public async Task<string> CheckEligibilityAsync(
        [Description("Loan product code, e.g. PERSONAL, BUSINESS, EDUCATION, EMERGENCY")] string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return "Please tell me which product you're interested in (e.g. PERSONAL).";

        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId)
            || !Guid.TryParse(_currentUser.UserId, out var userId))
        {
            return "Please sign in first so I can check your eligibility against your borrower profile.";
        }

        try
        {
            var product = await _productRepository.GetByCodeAsync(code.Trim(), CancellationToken.None);
            if (product is null)
                return $"No loan product found with code '{code}'.";

            var borrower = await _borrowerRepository.GetByUserIdAsync(userId, CancellationToken.None);
            if (borrower is null)
                return "I don't see a borrower profile for your account yet. Please complete your KYC first.";

            var (isEligible, reasons) = product.IsEligible(borrower);

            var sb = new StringBuilder();
            if (isEligible)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"You meet the baseline eligibility for {product.Name} ({product.Code}).");
                sb.AppendLine("Your actual approval depends on the requested amount/tenure and Debt-to-Income ratio, " +
                              "which are assessed when you submit an application.");
            }
            else
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"You do not currently meet the eligibility criteria for {product.Name} ({product.Code}):");
                foreach (var reason in reasons)
                    sb.AppendLine(CultureInfo.InvariantCulture, $"- {reason}");
            }
            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "EligibilityPlugin.CheckEligibilityAsync failed for code {Code}", code);
            return "I couldn't evaluate eligibility right now. Please try again shortly.";
        }
    }
}
