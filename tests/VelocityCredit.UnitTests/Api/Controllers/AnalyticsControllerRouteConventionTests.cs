using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using VelocityCredit.Api.Controllers;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Verifies that Analytics controller route attributes match the documented API surface.
/// These tests prevent documentation drift — if a route template is changed in
/// the controller, this test will fail and prompt a documentation update.
/// </summary>
public sealed class AnalyticsControllerRouteConventionTests
{
    private static readonly Type ControllerType = typeof(AnalyticsController);

    [Fact]
    public void AnalyticsController_BaseRoute_ShouldBeApiVersionedAnalytics()
    {
        var route = ControllerType.GetCustomAttribute<RouteAttribute>();
        route.Should().NotBeNull();
        route!.Template.Should().Be("api/v{version:apiVersion}/analytics");
    }

    [Theory]
    [InlineData(nameof(AnalyticsController.Upload), "POST", "upload")]
    [InlineData(nameof(AnalyticsController.GetLogs), "GET", "logs")]
    [InlineData(nameof(AnalyticsController.GetTransactions), "GET", "logs/{logId}/transactions")]
    [InlineData(nameof(AnalyticsController.GetStatement), "GET", "logs/{logId}/statement")]
    [InlineData(nameof(AnalyticsController.GetIncomeAnalysis), "GET", "logs/{logId}/income")]
    [InlineData(nameof(AnalyticsController.GetExpenseAnalysis), "GET", "logs/{logId}/expenses")]
    [InlineData(nameof(AnalyticsController.GetSavingsAnalysis), "GET", "logs/{logId}/savings")]
    [InlineData(nameof(AnalyticsController.OverrideCategory), "PUT", "transactions/{id}/category")]
    public void AnalyticsController_Endpoint_ShouldHaveExpectedRouteAndVerb(
        string methodName, string expectedVerb, string expectedTemplate)
    {
        var method = ControllerType.GetMethod(methodName);
        method.Should().NotBeNull($"method {methodName} should exist on AnalyticsController");

        var httpAttr = method!.GetCustomAttributes()
            .OfType<HttpMethodAttribute>()
            .SingleOrDefault();

        httpAttr.Should().NotBeNull($"{methodName} should have an HTTP method attribute");
        httpAttr!.HttpMethods.Should().Contain(expectedVerb,
            $"{methodName} should be {expectedVerb}");

        var actualTemplate = httpAttr.Template ?? string.Empty;
        var normalizedActual = actualTemplate.Replace(":guid", "");
        var normalizedExpected = expectedTemplate.Replace(":guid", "");
        normalizedActual.Should().Be(normalizedExpected,
            $"{methodName} route template should match documented API surface");
    }
}
