using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Infrastructure.AI.Chatbot.Plugins;

/// <summary>
/// Semantic Kernel plugin that lets the chatbot surface live loan-product
/// data (catalogue + details) pulled from the lending module. Bridges the
/// chatbot and lending subsystems per <c>docs/gap-analysis/GAP_04 §2.4</c>.
/// </summary>
public sealed class LoanProductPlugin
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<LoanProductPlugin> _logger;

    public LoanProductPlugin(
        IUnitOfWork unitOfWork,
        ILogger<LoanProductPlugin> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    [KernelFunction("list_loan_products")]
    [Description("List all active loan products (name, code, interest-rate range, amount range, tenure range)")]
    public async Task<string> ListLoanProductsAsync(CancellationToken cancellationToken = default)
    {
        IEnumerable<LoanProduct> products;
        try
        {
            products = await _unitOfWork.LoanProducts.GetAllActiveAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LoanProductPlugin.ListLoanProductsAsync failed");
            return "Unable to look up loan products right now. Please try again shortly.";
        }

        var list = products.ToList();
        if (list.Count == 0)
            return "No active loan products are currently available.";

        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"Active loan products ({list.Count}):");
        foreach (var p in list)
        {
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"- {p.Name} ({p.Code}): {p.InterestRatePerAnnum}% p.a., " +
                $"amount ₹{p.MinAmount:N0}–₹{p.MaxAmount:N0}, tenure {p.MinTenureMonths}–{p.MaxTenureMonths} months.");
        }
        return sb.ToString().TrimEnd();
    }

    [KernelFunction("get_loan_product_details")]
    [Description("Get full details for a specific loan product by its short code (PERSONAL, BUSINESS, EDUCATION, EMERGENCY)")]
    public async Task<string> GetLoanProductDetailsAsync(
        [Description("Loan product code, e.g. PERSONAL, BUSINESS, EDUCATION, EMERGENCY")] string code,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            return "Please specify a product code (e.g. PERSONAL).";

        LoanProduct? product;
        try
        {
            product = await _unitOfWork.LoanProducts.GetByCodeAsync(code.Trim(), cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LoanProductPlugin.GetLoanProductDetailsAsync failed for code {Code}", code);
            return "Unable to look up that loan product right now. Please try again shortly.";
        }

        if (product is null)
            return $"No loan product found with code '{code}'.";

        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"{product.Name} ({product.Code})");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Type: {product.Type}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Interest rate: {product.InterestRatePerAnnum}% p.a.");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Processing fee: {product.ProcessingFeePercent}% of loan amount");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Amount range: ₹{product.MinAmount:N0} – ₹{product.MaxAmount:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Tenure range: {product.MinTenureMonths} – {product.MaxTenureMonths} months");
        if (product.MinCibilScore is int minCibil)
            sb.AppendLine(CultureInfo.InvariantCulture, $"Minimum CIBIL: {minCibil}");
        if (product.MinMonthlyIncome is decimal minIncome)
            sb.AppendLine(CultureInfo.InvariantCulture, $"Minimum monthly income: ₹{minIncome:N0}");
        if (product.MaxDebtToIncomeRatio is decimal maxDti)
            sb.AppendLine(CultureInfo.InvariantCulture, $"Maximum DTI ratio: {maxDti:P0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Age eligibility: {product.MinAgeYears} – {product.MaxAgeYears} years");
        if (!string.IsNullOrWhiteSpace(product.Description))
            sb.AppendLine(CultureInfo.InvariantCulture, $"About: {product.Description}");
        return sb.ToString().TrimEnd();
    }
}
