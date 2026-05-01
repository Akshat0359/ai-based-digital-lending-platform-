using VelocityCredit.AdminApi.Authorization.Requirements;
using VelocityCredit.SharedKernel.Constants;
using Microsoft.AspNetCore.Authorization;

namespace VelocityCredit.AdminApi.Authorization;

/// <summary>
/// Phase 03 (Razorpay completion) authorization policies for the new admin
/// areas: Webhook Inbox, Disputes, Funding Ledger, and operational diagnostics.
/// Phase 03 §20.3.
/// </summary>
public static partial class AdminAuthorizationPolicyExtensions
{
    /// <summary>
    /// Registers all Phase 03 policies. Invoked from
    /// <see cref="ConfigureAdminPolicies(AuthorizationOptions)"/>.
    /// </summary>
    private static void ConfigureRazorpayCompletionPolicies(AuthorizationOptions options)
    {
        // ── Webhook Inbox ────────────────────────────────────────────────────
        options.AddPolicy(AdminPolicyNames.Webhooks.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Webhook Inbox",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Webhooks.Retry, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Retry Webhook Event",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        options.AddPolicy(AdminPolicyNames.Webhooks.Resolve, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Resolve Webhook Event",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // ── Disputes ─────────────────────────────────────────────────────────
        options.AddPolicy(AdminPolicyNames.Disputes.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Disputes",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Disputes.SubmitEvidence, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Submit Dispute Evidence",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        options.AddPolicy(AdminPolicyNames.Disputes.Escalate, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Escalate Dispute",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // ── Funding Ledger ───────────────────────────────────────────────────
        options.AddPolicy(AdminPolicyNames.Funding.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Funding Ledger",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });

        options.AddPolicy(AdminPolicyNames.Funding.Record, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "Record Funding Top-Up",
                RoleNames.SuperAdmin,
                RoleNames.Administrator));
        });

        // ── Diagnostics ──────────────────────────────────────────────────────
        options.AddPolicy(AdminPolicyNames.Diagnostics.View, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.Requirements.Add(new AdminRoleRequirement(
                "View Diagnostics",
                RoleNames.SuperAdmin,
                RoleNames.Administrator,
                RoleNames.Manager));
        });
    }
}
