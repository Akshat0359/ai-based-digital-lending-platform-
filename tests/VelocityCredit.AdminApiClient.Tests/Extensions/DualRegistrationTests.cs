using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VelocityCredit.AdminApiClient.Extensions;
using VelocityCredit.ApiClient.Extensions;
using Xunit;

namespace VelocityCredit.AdminApiClient.Tests.Extensions;

/// <summary>
/// Verifies that both VelocityCredit.ApiClient and VelocityCredit.AdminApiClient can be
/// registered in the same DI container without HttpClient factory name collisions.
/// Both libraries have identically-named types (e.g. IAdminApplicationsApiClient) in
/// different namespaces; if explicit client names are not used, AddHttpClient throws
/// an AggregateException at startup.
/// </summary>
public class DualRegistrationTests
{
    private static IConfiguration BuildMinimalConfig()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ApiClient:BaseUrl"] = "https://localhost:7123",
                ["ApiClient:TimeoutSeconds"] = "30",
                ["AdminApiClient:BaseUrl"] = "https://localhost:7290",
                ["AdminApiClient:TimeoutSeconds"] = "30",
                ["Authentication:AutoAttachToken"] = "false",
            })
            .Build();
    }

    [Fact]
    public void RegisteringBothApiClientAndAdminApiClient_ShouldNotThrow()
    {
        // Arrange
        var config = BuildMinimalConfig();
        var services = new ServiceCollection();
        services.AddLogging();

        // Act — register both client libraries exactly as AdminWeb does
        var act = () =>
        {
            services.AddApiClientForWasm(config);
            services.AddAdminApiClientForWasm(config);
        };

        // Assert — should not throw AggregateException about duplicate HttpClient names
        act.Should().NotThrow();
    }

    [Fact]
    public void BuildingServiceProvider_WithBothClients_ShouldSucceed()
    {
        // Arrange
        var config = BuildMinimalConfig();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApiClientForWasm(config);
        services.AddAdminApiClientForWasm(config);

        // Act — building the provider validates the entire DI graph
        var act = () => services.BuildServiceProvider(validateScopes: false);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void ResolvingOverlappingAdminClients_ShouldReturnCorrectTypes()
    {
        // Arrange
        var config = BuildMinimalConfig();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApiClientForWasm(config);
        services.AddAdminApiClientForWasm(config);
        var sp = services.BuildServiceProvider(validateScopes: false);

        // Act — resolve the overlapping interface names from their respective namespaces
        var apiClientApplications = sp.GetService<VelocityCredit.ApiClient.Services.IAdminApplicationsApiClient>();
        var adminApiClientApplications = sp.GetService<VelocityCredit.AdminApiClient.Services.IAdminApplicationsApiClient>();

        // Assert — both should resolve to different implementation types
        apiClientApplications.Should().NotBeNull();
        adminApiClientApplications.Should().NotBeNull();
        apiClientApplications.Should().BeOfType<VelocityCredit.ApiClient.Services.AdminApplicationsApiClient>();
        adminApiClientApplications.Should().BeOfType<VelocityCredit.AdminApiClient.Services.AdminApplicationsApiClient>();
    }
}
