using FluentAssertions;
using Xunit;

namespace VelocityCredit.AdminApiClient.Tests.Authentication.Storage;

/// <summary>
/// Verifies that the AdminApiClient's BrowserLocalTokenStorage shares the same localStorage key
/// as the ApiClient's BrowserLocalTokenStorage, ensuring that a single login populates both clients.
/// </summary>
public class BrowserLocalTokenStorageKeyTests
{
    /// <summary>
    /// Both client libraries must read/write the same localStorage key so that a JWT token
    /// obtained via login (ApiClient) is also available to admin API requests (AdminApiClient).
    /// If this test fails, admin API calls will return 401 after a successful login.
    /// </summary>
    [Fact]
    public void AdminApiClient_StorageKey_ShouldMatch_WellKnown_SharedKey()
    {
        // Use reflection to read the constant since it's internal
        var field = typeof(AdminApiClient.Authentication.Storage.BrowserLocalTokenStorage)
            .GetField("StorageKey",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public);

        field.Should().NotBeNull("BrowserLocalTokenStorage must have a StorageKey field");

        var adminKey = (string)field!.GetValue(null)!;

        // The shared well-known key that ApiClient's BrowserLocalTokenStorage also uses
        const string expectedSharedKey = "velocitycredit_auth_token";

        adminKey.Should().Be(expectedSharedKey,
            "AdminApiClient must use the same localStorage key as ApiClient so that " +
            "tokens stored during login are available for admin API requests");
    }
}
