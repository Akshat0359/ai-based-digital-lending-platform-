using VelocityCredit.AdminApi.Authorization.Requirements;
using VelocityCredit.SharedKernel.Constants;
using Microsoft.AspNetCore.Authorization;

namespace VelocityCredit.AdminApi.Authorization;

/// <summary>
/// Extension methods for configuring Admin API authorization policies.
/// </summary>
public static class AdminAuthorizationPolicyExtensions
{
    /// <summary>
    /// Configures all Admin API authorization policies.
    /// </summary>
    public static void ConfigureAdminPolicies(this AuthorizationOptions options)
    {
        // Base admin access policy - minimum requirement for any admin endpoint
        options.AddPolicy(AdminPolicyNames.RequireAdminAccess, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.RequireRole(RoleNames.SuperAdmin, RoleNames.Administrator, RoleNames.Manager);
        });

        // Configure role management policies
        ConfigureRolePolicies(options);

        // Configure user management policies
        ConfigureUserPolicies(options);

        // Configure user-role assignment policies
        ConfigureUserRolePolicies(options);

        // Configure role permission policies
        ConfigureRolePermissionPolicies(options);

        // Configure user permission policies
        ConfigureUserPermissionPolicies(options);

        // Configure permission catalog policies
        ConfigurePermissionCatalogPolicies(options);

        // Configure lending review policies
        ConfigureLendingPolicies(options);

        // Configure payment management policies
        ConfigurePaymentPolicies(options);

        // Configure disbursement management policies
        ConfigureDisbursementPolicies(options);

        // Configure analytics policies
        ConfigureAnalyticsPolicies(options);

        // Configure notification management policies
        ConfigureNotificationPolicies(options);

        // Configure AI management policies
        ConfigureAiPolicies(options);

        // Configure dashboard policies
        ConfigureDashboardPolicies(options);

        // Configure reconciliation policies
        ConfigureReconciliationPolicies(options);

        // Configure audit log policies
        ConfigureAuditLogPolicies(options);
    }

    /// <summary>
    /// Configures authorization policies for role management operations.
    /// </summary>

    /// </summary>

    private static void ConfigureRolePolicies(AuthorizationOptions options)
    {
        // View roles - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.Roles.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Roles",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Create roles - accessible by SuperAdmin and Administrator
        options.AddPolicy(AdminPolicyNames.Roles.Create, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Create Role",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Update roles - accessible by SuperAdmin and Administrator
        options.AddPolicy(AdminPolicyNames.Roles.Update, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Update Role",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Delete roles - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.Roles.Delete, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Delete Role",
                RoleNames.SuperAdmin));
        });

        // Manage roles - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.Roles.Manage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage Roles",
                RoleNames.SuperAdmin));
        });
    }

    /// <summary>
    /// Configures authorization policies for user management operations.
    /// </summary>
    private static void ConfigureUserPolicies(AuthorizationOptions options)
    {
        // View users - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.Users.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Users",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Create users - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.Users.Create, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Create User",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Update users - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.Users.Update, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Update User",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Delete users - accessible by SuperAdmin and Administrator
        options.AddPolicy(AdminPolicyNames.Users.Delete, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Delete User",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Manage users - accessible by SuperAdmin and Administrator
        options.AddPolicy(AdminPolicyNames.Users.Manage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage Users",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });
    }

    /// <summary>
    /// Configures authorization policies for user-role assignment operations.
    /// </summary>
    private static void ConfigureUserRolePolicies(AuthorizationOptions options)
    {
        // View user roles - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.UserRoles.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View User Roles",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Assign roles - accessible by SuperAdmin and Administrator
        options.AddPolicy(AdminPolicyNames.UserRoles.Assign, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Assign Role to User",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Remove roles - accessible by SuperAdmin and Administrator
        options.AddPolicy(AdminPolicyNames.UserRoles.Remove, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Remove Role from User",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // Manage user roles - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.UserRoles.Manage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage User Roles",
                RoleNames.SuperAdmin));
        });
    }

    /// <summary>
    /// Configures authorization policies for role permission operations.
    /// </summary>
    private static void ConfigureRolePermissionPolicies(AuthorizationOptions options)
    {
        // View role permissions - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.RolePermissions.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Role Permissions",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Assign permissions to roles - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.RolePermissions.Assign, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Assign Permissions to Role",
                RoleNames.SuperAdmin));
        });

        // Remove permissions from roles - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.RolePermissions.Remove, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Remove Permissions from Role",
                RoleNames.SuperAdmin));
        });

        // Manage all role permission operations - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.RolePermissions.Manage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage Role Permissions",
                RoleNames.SuperAdmin));
        });
    }

    /// <summary>
    /// Configures authorization policies for user permission operations.
    /// </summary>
    private static void ConfigureUserPermissionPolicies(AuthorizationOptions options)
    {
        // View direct user permissions - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.UserPermissions.ViewDirect, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Direct User Permissions",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // View effective user permissions - accessible by SuperAdmin, Administrator, and Manager
        options.AddPolicy(AdminPolicyNames.UserPermissions.ViewEffective, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Effective User Permissions",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        // Assign permissions to users - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.UserPermissions.Assign, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Assign Permissions to User",
                RoleNames.SuperAdmin));
        });

        // Remove permissions from users - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.UserPermissions.Remove, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Remove Permissions from User",
                RoleNames.SuperAdmin));
        });

        // Manage user permissions - accessible by SuperAdmin only
        options.AddPolicy(AdminPolicyNames.UserPermissions.Manage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage User Permissions",
                RoleNames.SuperAdmin));
        });
    }

    /// <summary>
    /// Configures authorization policies for viewing the permission catalog.
    /// </summary>
    private static void ConfigurePermissionCatalogPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.Permissions.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Permissions",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });
    }

    /// <summary>
    /// Configures authorization policies for lending review operations.
    /// KYC and application review require Administrator or Manager.
    /// Loan disbursement requires Administrator only.
    /// </summary>
    private static void ConfigureLendingPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.Lending.ViewBorrowers, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Borrowers",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Lending.ReviewKyc, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Review KYC",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Lending.ViewApplicationQueue, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Application Queue",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Lending.ReviewApplications, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Review Applications",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Lending.DisburseLoan, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Disburse Loan",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        options.AddPolicy(AdminPolicyNames.Lending.ReviewDocuments, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Review Documents",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });
    }

    /// <summary>
    /// Configures authorization policies for payment management operations.
    /// View requires Administrator or Manager. Refund and Reconcile require Administrator.
    /// </summary>
    private static void ConfigurePaymentPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.Payments.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Payments",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Payments.Refund, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Refund Payment",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        options.AddPolicy(AdminPolicyNames.Payments.Reconcile, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Reconcile Payment",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });
    }

    /// <summary>
    /// Configures authorization policies for disbursement management operations.
    /// View requires Administrator or Manager. Initiate and Retry require Administrator.
    /// </summary>
    private static void ConfigureDisbursementPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.Disbursements.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Disbursements",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Disbursements.Initiate, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Initiate Disbursement",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        options.AddPolicy(AdminPolicyNames.Disbursements.Retry, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Retry Disbursement",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });
    }

    /// <summary>
    /// Configures authorization policies for analytics operations.
    /// Requires Administrator or Manager role.
    /// </summary>
    private static void ConfigureAnalyticsPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.Analytics.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Analytics",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });
    }

    /// <summary>
    /// Configures authorization policies for notification management operations.
    /// View requires Administrator or Manager. Retry requires Administrator.
    /// </summary>
    private static void ConfigureNotificationPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.Notifications.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Notifications",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Notifications.Retry, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Retry Notification",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });
    }

    /// <summary>
    /// Configures authorization policies for AI management operations.
    /// Dashboard/view requires Administrator or Manager. Override requires Administrator.
    /// </summary>
    private static void ConfigureAiPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPolicyNames.AI.ViewDashboard, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View AI Dashboard",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.AI.ViewCreditScores, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Credit Scores",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.AI.OverrideCreditScore, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Override Credit Score",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        options.AddPolicy(AdminPolicyNames.AI.ManageAnomalies, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Manage Anomalies",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.AI.ViewHealthAssessments, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Health Assessments",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.AI.ViewChatbotUsage, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Chatbot Usage",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });
    }

    /// <summary>
    /// Configures authorization policies for admin dashboard operations.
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

