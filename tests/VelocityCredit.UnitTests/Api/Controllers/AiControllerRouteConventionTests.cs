using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using VelocityCredit.Api.Controllers;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Verifies that AI controller route attributes match the documented API surface.
/// These tests prevent documentation drift — if a route template is changed in
/// the controller, this test will fail and prompt a documentation update.
/// </summary>
public sealed class AiControllerRouteConventionTests
{
    private static readonly Type ControllerType = typeof(AiController);

    [Fact]
    public void AiController_BaseRoute_ShouldBeApiVersionedAi()
    {
        var route = ControllerType.GetCustomAttribute<RouteAttribute>();
        route.Should().NotBeNull();
        route!.Template.Should().Be("api/v{version:apiVersion}/ai");
    }

    [Theory]
    [InlineData(nameof(AiController.GetCreditScore), "POST", "credit-score")]
    [InlineData(nameof(AiController.GetCreditAssessmentByBorrower), "GET", "credit-score/{borrowerId}")]
    [InlineData(nameof(AiController.GetCreditAssessmentByApplication), "GET", "credit-score/application/{applicationId}")]
    [InlineData(nameof(AiController.GetRecommendations), "GET", "recommendations/{borrowerId}")]
    [InlineData(nameof(AiController.GetAnomalyAlerts), "GET", "anomalies/{borrowerId}")]
    [InlineData(nameof(AiController.DismissAnomalyAlert), "POST", "anomalies/{alertId}/dismiss")]
    [InlineData(nameof(AiController.GetFinancialHealth), "GET", "financial-health/{borrowerId}")]
    public void AiController_Endpoint_ShouldHaveExpectedRouteAndVerb(
        string methodName, string expectedVerb, string expectedTemplate)
    {
        var method = ControllerType.GetMethod(methodName);
        method.Should().NotBeNull($"method {methodName} should exist on AiController");

        var httpAttr = method!.GetCustomAttributes()
            .OfType<HttpMethodAttribute>()
            .SingleOrDefault();

        httpAttr.Should().NotBeNull($"{methodName} should have an HTTP method attribute");
        httpAttr!.HttpMethods.Should().Contain(expectedVerb,
            $"{methodName} should be {expectedVerb}");

        // Strip :guid constraints for comparison since they're implementation details
        var actualTemplate = httpAttr.Template ?? string.Empty;
        var normalizedActual = actualTemplate.Replace(":guid", "");
        var normalizedExpected = expectedTemplate.Replace(":guid", "");
        normalizedActual.Should().Be(normalizedExpected,
            $"{methodName} route template should match documented API surface");
    }
}
