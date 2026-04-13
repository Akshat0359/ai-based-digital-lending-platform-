using FluentAssertions;
using VelocityCredit.Domain.Enums;
using VelocityCredit.SharedKernel.Constants;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Enums;

public class PermissionTests
{
    [Theory]
    [InlineData(Permission.ManagePayments, 65536)]
    [InlineData(Permission.ManageDisbursements, 131072)]
    [InlineData(Permission.ManageAnalytics, 262144)]
    [InlineData(Permission.ManageNotifications, 524288)]
    public void PermissionValue_Should_MatchExpected_When_Checked(Permission permission, int expected)
    {
        ((int)permission).Should().Be(expected);
    }

    [Theory]
    [InlineData(Permission.ManagePayments)]
    [InlineData(Permission.ManageDisbursements)]
    [InlineData(Permission.ManageAnalytics)]
    [InlineData(Permission.ManageNotifications)]
    public void All_Should_IncludePermission_When_CheckedWithHasFlag(Permission permission)
    {
        Permission.All.HasFlag(permission).Should().BeTrue();
    }

    [Fact]
    public void PermissionValues_Should_BeUnique_When_ComparedBitwise()
    {
        var values = Enum.GetValues<Permission>()
            .Where(p => p != Permission.None && p != Permission.All)
            .Select(p => (int)p)
            .ToList();

        for (var i = 0; i < values.Count; i++)
        {
            for (var j = i + 1; j < values.Count; j++)
            {
                (values[i] & values[j]).Should().Be(0,
                    $"permissions {values[i]} and {values[j]} should not overlap");
            }
        }
    }

    [Fact]
    public void Flags_Should_CombineCorrectly_When_UsingBitwiseOr()
    {
        var combined = Permission.ManagePayments | Permission.ManageDisbursements;

        combined.HasFlag(Permission.ManagePayments).Should().BeTrue();
        combined.HasFlag(Permission.ManageDisbursements).Should().BeTrue();
        combined.HasFlag(Permission.ManageAnalytics).Should().BeFalse();
        combined.HasFlag(Permission.ManageNotifications).Should().BeFalse();
    }

    [Fact]
    public void All_Should_ContainEveryDefinedPermission_When_Checked()
    {
        var allIndividual = Enum.GetValues<Permission>()
            .Where(p => p != Permission.None && p != Permission.All)
            .Aggregate(Permission.None, (current, p) => current | p);

        Permission.All.Should().Be(allIndividual);
    }
}

public class PermissionNamesTests
{
    [Theory]
    [InlineData("payments:view")]
    [InlineData("payments:refund")]
    [InlineData("payments:reconcile")]
    [InlineData("payments:manage")]
    public void PaymentConstants_Should_MatchExpected_When_Checked(string expected)
    {
        var constants = new[]
        {
            PermissionNames.Payments.View,
            PermissionNames.Payments.Refund,
            PermissionNames.Payments.Reconcile,
            PermissionNames.Payments.Manage
        };

        constants.Should().Contain(expected);
    }

    [Fact]
    public void GetAllPaymentPermissions_Should_ReturnAllPaymentValues_When_Called()
    {
        var result = PermissionNames.GetAllPaymentPermissions();

        result.Should().BeEquivalentTo(new[]
        {
            "payments:view", "payments:refund",
            "payments:reconcile", "payments:manage"
        });
    }

    [Fact]
    public void GetAllDisbursementPermissions_Should_ReturnAllDisbursementValues_When_Called()
    {
        var result = PermissionNames.GetAllDisbursementPermissions();

        result.Should().BeEquivalentTo(new[]
        {
            "disbursements:view", "disbursements:initiate",
            "disbursements:retry", "disbursements:manage"
        });
    }

    [Fact]
    public void GetAllAnalyticsPermissions_Should_ReturnAllAnalyticsValues_When_Called()
    {
        var result = PermissionNames.GetAllAnalyticsPermissions();

        result.Should().BeEquivalentTo(new[]
        {
            "analytics:view", "analytics:manage"
        });
    }

    [Fact]
    public void GetAllNotificationPermissions_Should_ReturnAllNotificationValues_When_Called()
    {
        var result = PermissionNames.GetAllNotificationPermissions();

        result.Should().BeEquivalentTo(new[]
        {
            "notifications:view", "notifications:retry",
            "notifications:manage"
        });
    }

    [Theory]
    [InlineData("payments:view")]
    [InlineData("payments:refund")]
    [InlineData("disbursements:initiate")]
    [InlineData("analytics:view")]
    [InlineData("notifications:retry")]
    public void GetAllPermissions_Should_IncludeNewPermission_When_Called(string expected)
    {
        var result = PermissionNames.GetAllPermissions();

        result.Should().Contain(expected);
    }

    [Fact]
    public void GetAllPermissions_Should_ContainAllCategoryPermissions_When_Called()
    {
        var all = PermissionNames.GetAllPermissions();

        var combined = PermissionNames.GetAllProductPermissions()
            .Concat(PermissionNames.GetAllUserPermissions())
            .Concat(PermissionNames.GetAllRolePermissions())
            .Concat(PermissionNames.GetAllPaymentPermissions())
            .Concat(PermissionNames.GetAllDisbursementPermissions())
            .Concat(PermissionNames.GetAllAnalyticsPermissions())
            .Concat(PermissionNames.GetAllNotificationPermissions())
            .ToArray();

        all.Should().BeEquivalentTo(combined);
    }
}
