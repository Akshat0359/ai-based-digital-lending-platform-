using VelocityCredit.AdminApi.Authorization.Requirements;
using VelocityCredit.SharedKernel.Constants;
using Microsoft.AspNetCore.Authorization;

namespace VelocityCredit.AdminApi.Authorization;

/// <summary>
/// Phase 5 authorization policy configurations for Dashboard, Reconciliation,
/// and Audit Log operations.
/// </summary>
public static partial class AdminAuthorizationPolicyExtensions
{
    /// <summary>
    /// Configures authorization policies for admin dashboard operations.
    /// View requires any admin role; Refresh requires Administrator or SuperAdmin.
    /// </summary>
    private static void ConfigureDashboardPolicies(AuthorizationOptions options)
    {
        // View dashboard statistics and charts — accessible by all admin roles
        options.AddPolicy(AdminPolicyNames.Dashboard.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Dashboard",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Force dashboard snapshot refresh — Administrator and SuperAdmin only
        options.AddPolicy(AdminPolicyNames.Dashboard.Refresh, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Refresh Dashboard",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });
    }

    /// <summary>
    /// Configures authorization policies for Razorpay reconciliation operations.
    /// View requires any admin role; Run/Resolve/Manage require Administrator or SuperAdmin.
    /// </summary>
    private static void ConfigureReconciliationPolicies(AuthorizationOptions options)
    {
        // View reconciliation reports — accessible by all admin roles
        options.AddPolicy(AdminPolicyNames.Reconciliation.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Reconciliation",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Run new reconciliation reports — Administrator and SuperAdmin only
        options.AddPolicy(AdminPolicyNames.Reconciliation.Run, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Run Reconciliation",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Resolve reconciliation items — Administrator and SuperAdmin only
        options.AddPolicy(AdminPolicyNames.Reconciliation.Resolve, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Resolve Reconciliation",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Manage all reconciliation operations — Administrator and SuperAdmin only
        options.AddPolicy(AdminPolicyNames.Reconciliation.Manage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage Reconciliation",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });
    }

    /// <summary>
    /// Configures authorization policies for admin audit log access.
    /// View requires any admin role; Export requires SuperAdmin only.
    /// </summary>
    private static void ConfigureAuditLogPolicies(AuthorizationOptions options)
    {
        // View audit log entries — accessible by all admin roles
        options.AddPolicy(AdminPolicyNames.AuditLog.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Audit Log",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Export audit log — SuperAdmin only
        options.AddPolicy(AdminPolicyNames.AuditLog.Export, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Export Audit Log",
                RoleNames.SuperAdmin));
        });
    }
}
