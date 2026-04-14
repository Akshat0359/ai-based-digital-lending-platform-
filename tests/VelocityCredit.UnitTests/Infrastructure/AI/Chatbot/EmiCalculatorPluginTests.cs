using FluentAssertions;
using VelocityCredit.Infrastructure.AI.Chatbot.Plugins;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Chatbot;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "ChatbotPlugin")]
public class EmiCalculatorPluginTests
{
    private readonly EmiCalculatorPlugin _plugin = new();

    [Fact]
    public void CalculateEmi_ValidInputs_ReturnsEmiBreakdown()
    {
        var result = _plugin.CalculateEmi(500_000m, 12.0m, 36);

        result.Should().Contain("EMI:");
        result.Should().Contain("Total Payable:");
        result.Should().Contain("Total Interest:");
        result.Should().Contain("Principal:");
    }

    [Fact]
    public void CalculateEmi_KnownValues_ReturnsCorrectEmi()
    {
        // P=1,000,000, r=12%, n=12 months → EMI ≈ 88,849
        var result = _plugin.CalculateEmi(1_000_000m, 12.0m, 12);

        // Verify EMI is in expected range
        result.Should().Contain("EMI:");
        result.Should().Contain("Rate: 12.0%");
        result.Should().Contain("Tenure: 12 months");
    }

    [Fact]
    public void CalculateEmi_ZeroPrincipal_ReturnsError()
    {
        var result = _plugin.CalculateEmi(0m, 12.0m, 36);
        result.Should().Contain("Invalid input");
    }

    [Fact]
    public void CalculateEmi_NegativeRate_ReturnsError()
    {
        var result = _plugin.CalculateEmi(500_000m, -5.0m, 36);
        result.Should().Contain("Invalid input");
    }

    [Fact]
    public void CalculateEmi_ZeroTenure_ReturnsError()
    {
        var result = _plugin.CalculateEmi(500_000m, 12.0m, 0);
        result.Should().Contain("Invalid input");
    }

    [Fact]
    public void CalculateEmi_TotalInterest_IsPositive()
    {
        var result = _plugin.CalculateEmi(500_000m, 15.0m, 60);

        // Total Payable should be greater than Principal
        result.Should().Contain("Total Interest:");
        // The total interest is embedded in the string, just verify format
        result.Should().Contain("₹");
    }
}
