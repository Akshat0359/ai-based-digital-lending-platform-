using FluentAssertions;
using VelocityCredit.Infrastructure.AI.Chatbot.Plugins;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Chatbot;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "ChatbotPlugin")]
public class FaqPluginTests
{
    private readonly FaqPlugin _plugin = new();

    [Fact]
    public void SearchFaq_CibilQuery_ReturnsCibilInfo()
    {
        var result = _plugin.SearchFaq("What is the minimum CIBIL score requirement?");
        result.Should().Contain("CIBIL");
    }

    [Fact]
    public void SearchFaq_DocumentsQuery_ReturnsDocInfo()
    {
        var result = _plugin.SearchFaq("What documents are required for a personal loan?");
        result.Should().ContainEquivalentOf("document");
    }

    [Fact]
    public void SearchFaq_InterestRateQuery_ReturnsRateInfo()
    {
        var result = _plugin.SearchFaq("What are the interest rate ranges?");
        result.Should().Contain("%");
    }

    [Fact]
    public void SearchFaq_EmiFormulaQuery_ReturnsFormula()
    {
        var result = _plugin.SearchFaq("EMI calculation formula");
        result.Should().Contain("EMI");
    }

    [Fact]
    public void SearchFaq_EmptyQuery_ReturnsPrompt()
    {
        var result = _plugin.SearchFaq("");
        result.Should().Contain("provide a question");
    }

    [Fact]
    public void SearchFaq_UnrelatedQuery_ReturnsFallback()
    {
        var result = _plugin.SearchFaq("What is the weather today in Mumbai?");
        result.Should().ContainEquivalentOf("couldn't find");
    }

    [Fact]
    public void SearchFaq_PrepaymentQuery_ReturnsPenaltyInfo()
    {
        var result = _plugin.SearchFaq("Is there a prepayment penalty?");
        result.Should().ContainEquivalentOf("prepayment");
    }

    [Fact]
    public void SearchFaq_ProcessingTimeQuery_ReturnsTimeInfo()
    {
        var result = _plugin.SearchFaq("How long does processing take?");
        result.Should().ContainEquivalentOf("processing");
    }

    [Fact]
    public void SearchFaq_MissedPaymentQuery_ReturnsConsequences()
    {
        var result = _plugin.SearchFaq("What happens if I miss a payment?");
        result.Should().ContainEquivalentOf("late payment");
    }
}
