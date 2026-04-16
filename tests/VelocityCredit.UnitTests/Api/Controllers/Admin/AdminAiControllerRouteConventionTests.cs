using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using VelocityCredit.AdminApi.Controllers;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers.Admin;

/// <summary>
/// Verifies that Admin AI controller route attributes match the documented API surface.
/// These tests prevent documentation drift — if a route template is changed in
/// the controller, this test will fail and prompt a documentation update.
/// </summary>
public sealed class AdminAiControllerRouteConventionTests
{
    private static readonly Type ControllerType = typeof(AdminAiController);

    [Fact]
    public void AdminAiController_BaseRoute_ShouldBeApiVersionedAdminAi()
    {
        var route = ControllerType.GetCustomAttribute<RouteAttribute>();
        route.Should().NotBeNull();
        route!.Template.Should().Be("api/v{version:apiVersion}/admin/ai");
    }

    [Theory]
    [InlineData(nameof(AdminAiController.GetDashboard), "GET", "dashboard")]
    [InlineData(nameof(AdminAiController.GetAllCreditScores), "GET", "credit-scores")]
    [InlineData(nameof(AdminAiController.GetCreditScore), "GET", "credit-scores/{id}")]
    [InlineData(nameof(AdminAiController.OverrideCreditScore), "PUT", "credit-scores/{id}/override")]
    [InlineData(nameof(AdminAiController.RunAnomalyDetection), "POST", "anomalies/run")]
    public void AdminAiController_Endpoint_ShouldHaveExpectedRouteAndVerb(
        string methodName, string expectedVerb, string expectedTemplate)
    {
        var method = ControllerType.GetMethod(methodName);
        method.Should().NotBeNull($"method {methodName} should exist on AdminAiController");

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
