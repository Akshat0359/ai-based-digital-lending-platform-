using VelocityCredit.Api.Authorization.Requirements;
using VelocityCredit.SharedKernel.Constants;
using Microsoft.AspNetCore.Authorization;

namespace VelocityCredit.Api.Authorization;

/// <summary>
/// Extension methods for configuring Velocity Credit authorization policies.
/// </summary>
public static class AuthorizationPolicyExtensions
{
    /// <summary>
    /// Configures all Velocity Credit authorization policies.
    /// </summary>
    public static void ConfigureVelocityCreditPolicies(this AuthorizationOptions options)
    {
        // Email verification policy
        options.AddPolicy(PolicyNames.EmailVerified, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new EmailVerifiedRequirement());
        });

        // Two-factor authentication policy
        options.AddPolicy(PolicyNames.TwoFactorEnabled, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new TwoFactorEnabledRequirement());
        });

        // Role-based policies
        options.AddPolicy(PolicyNames.RequireUserRole, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new MinimumRoleRequirement(RoleNames.User));
        });

        options.AddPolicy(PolicyNames.RequireManagerRole, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new MinimumRoleRequirement(RoleNames.Manager));
        });

        options.AddPolicy(PolicyNames.RequireAdminRole, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new MinimumRoleRequirement(RoleNames.Administrator));
        });

        options.AddPolicy(PolicyNames.RequireSuperAdminRole, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new MinimumRoleRequirement(RoleNames.SuperAdmin));
        });

        // Resource ownership policy
        options.AddPolicy(PolicyNames.ResourceOwner, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new ResourceOwnerRequirement());
        });

        // Permission-based policies for Products
        ConfigureProductPolicies(options);

        // Simple authenticated-user policies for Lending
        ConfigureLendingPolicies(options);

        // Simple authenticated-user policies for Payments, Analytics, Notifications
        ConfigurePaymentPolicies(options);
        ConfigureAnalyticsPolicies(options);
        ConfigureNotificationPolicies(options);

        // Simple authenticated-user policies for AI endpoints
        ConfigureAiPolicies(options);
    }

    /// <summary>
    /// Configures permission-based authorization policies for product operations.
    /// Uses strongly-typed permission constants from Domain layer.
    /// </summary>
    private static void ConfigureProductPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(PolicyNames.Products.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new PermissionRequirement(PermissionNames.Products.Read));
        });

        options.AddPolicy(PolicyNames.Products.Create, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new PermissionRequirement(PermissionNames.Products.Create));
        });

        options.AddPolicy(PolicyNames.Products.Update, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new PermissionRequirement(PermissionNames.Products.Update));
        });

        options.AddPolicy(PolicyNames.Products.Delete, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new PermissionRequirement(PermissionNames.Products.Delete));
        });
    }

    /// <summary>
    /// Configures simple authenticated-user policies for Lending endpoints.
    /// Resource-level ownership checks are performed inside the CQRS handlers.
    /// </summary>
    private static void ConfigureLendingPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(PolicyNames.Borrower.ManageOwn, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.LoanApplications.ManageOwn, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.Loans.ViewOwn, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.Documents.ManageOwn, policy =>
            policy.RequireAuthenticatedUser());
    }

    /// <summary>
    /// Configures simple authenticated-user policies for Payment endpoints.
    /// Resource-level ownership checks are performed inside the CQRS handlers.
    /// </summary>
    private static void ConfigurePaymentPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(PolicyNames.Payments.ManageOwn, policy =>
            policy.RequireAuthenticatedUser());
    }

    /// <summary>
    /// Configures simple authenticated-user policies for Analytics endpoints.
    /// Resource-level ownership checks are performed inside the CQRS handlers.
    /// </summary>
    private static void ConfigureAnalyticsPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(PolicyNames.Analytics.ManageOwn, policy =>
            policy.RequireAuthenticatedUser());
    }

    /// <summary>
    /// Configures simple authenticated-user policies for Notification endpoints.
    /// Resource-level ownership checks are performed inside the CQRS handlers.
    /// </summary>
    private static void ConfigureNotificationPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(PolicyNames.Notifications.ViewOwn, policy =>
            policy.RequireAuthenticatedUser());
    }

    /// <summary>
    /// Configures simple authenticated-user policies for AI endpoints.
    /// Resource-level ownership checks are performed inside the CQRS handlers.
    /// </summary>
    private static void ConfigureAiPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(PolicyNames.AI.CreditScore, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.AI.Recommendations, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.AI.Chatbot, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.AI.Anomalies, policy =>
            policy.RequireAuthenticatedUser());

        options.AddPolicy(PolicyNames.AI.FinancialHealth, policy =>
            policy.RequireAuthenticatedUser());
    }
}

