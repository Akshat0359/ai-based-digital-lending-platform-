namespace VelocityCredit.AdminApi.Authorization;

/// <summary>
/// Contains constants for Admin API authorization policy names.
/// Use these constants instead of magic strings for type safety and consistency.
/// </summary>
public static class AdminPolicyNames
{
    /// <summary>
    /// Role management policies.
    /// Controls access to role CRUD operations.
    /// </summary>
    public static class Roles
    {
        /// <summary>
        /// Policy for viewing/reading roles.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string View = "Admin.Roles.View";

        /// <summary>
        /// Policy for creating new roles.
        /// Required Roles: SuperAdmin, Administrator
        /// </summary>
        public const string Create = "Admin.Roles.Create";

        /// <summary>
        /// Policy for updating existing roles.
        /// Required Roles: SuperAdmin, Administrator
        /// </summary>
        public const string Update = "Admin.Roles.Update";

        /// <summary>
        /// Policy for deleting roles.
        /// Required Roles: SuperAdmin (only)
        /// </summary>
        public const string Delete = "Admin.Roles.Delete";

        /// <summary>
        /// Policy for managing all role operations.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Manage = "Admin.Roles.Manage";
    }

    /// <summary>
    /// User management policies.
    /// Controls access to user CRUD operations.
    /// </summary>
    public static class Users
    {
        /// <summary>
        /// Policy for viewing/reading users.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string View = "Admin.Users.View";

        /// <summary>
        /// Policy for creating new users.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string Create = "Admin.Users.Create";

        /// <summary>
        /// Policy for updating existing users.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string Update = "Admin.Users.Update";

        /// <summary>
        /// Policy for deleting users.
        /// Required Roles: SuperAdmin, Administrator
        /// </summary>
        public const string Delete = "Admin.Users.Delete";

        /// <summary>
        /// Policy for managing all user operations.
        /// Required Roles: SuperAdmin, Administrator
        /// </summary>
        public const string Manage = "Admin.Users.Manage";
    }

    /// <summary>
    /// User-Role assignment policies.
    /// Controls access to role assignment operations.
    /// </summary>
    public static class UserRoles
    {
        /// <summary>
        /// Policy for viewing user role assignments.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string View = "Admin.UserRoles.View";

        /// <summary>
        /// Policy for assigning roles to users.
        /// Required Roles: SuperAdmin, Administrator
        /// </summary>
        public const string Assign = "Admin.UserRoles.Assign";

        /// <summary>
        /// Policy for removing roles from users.
        /// Required Roles: SuperAdmin, Administrator
        /// </summary>
        public const string Remove = "Admin.UserRoles.Remove";

        /// <summary>
        /// Policy for managing all user-role operations.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Manage = "Admin.UserRoles.Manage";
    }

    /// <summary>
    /// Role permission policies.
    /// Controls assignment and removal of permissions from roles.
    /// </summary>
    public static class RolePermissions
    {
        /// <summary>
        /// Policy for viewing role permissions.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string View = "Admin.RolePermissions.View";

        /// <summary>
        /// Policy for assigning permissions to roles.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Assign = "Admin.RolePermissions.Assign";

        /// <summary>
        /// Policy for removing permissions from roles.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Remove = "Admin.RolePermissions.Remove";

        /// <summary>
        /// Policy for managing all role permission operations.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Manage = "Admin.RolePermissions.Manage";
    }

    /// <summary>
    /// User permission policies.
    /// Controls direct permission assignments to users.
    /// </summary>
    public static class UserPermissions
    {
        /// <summary>
        /// Policy for viewing direct user permissions.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string ViewDirect = "Admin.UserPermissions.ViewDirect";

        /// <summary>
        /// Policy for viewing effective user permissions.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string ViewEffective = "Admin.UserPermissions.ViewEffective";

        /// <summary>
        /// Policy for assigning permissions directly to users.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Assign = "Admin.UserPermissions.Assign";

        /// <summary>
        /// Policy for removing permissions directly from users.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Remove = "Admin.UserPermissions.Remove";

        /// <summary>
        /// Policy for managing all user permission operations.
        /// Required Roles: SuperAdmin
        /// </summary>
        public const string Manage = "Admin.UserPermissions.Manage";
    }

    /// <summary>
    /// Permission catalog policies.
    /// Controls read-only access to the permission list.
    /// </summary>
    public static class Permissions
    {
        /// <summary>
        /// Policy for viewing the permission catalog.
        /// Required Roles: SuperAdmin, Administrator, Manager
        /// </summary>
        public const string View = "Admin.Permissions.View";
    }

    /// <summary>
    /// Base admin access policy.
    /// Minimum requirement for accessing any admin endpoint.
    /// </summary>

    /// Lending review and management policies.
    /// Controls access to borrower KYC, application review, loan disbursement, and document verification.
    /// </summary>
    public static class Lending
    {
        /// <summary>View borrower profiles and KYC details. Required Roles: Administrator, Manager.</summary>
        public const string ViewBorrowers = "Admin.Lending.ViewBorrowers";

        /// <summary>Verify or reject borrower KYC. Required Roles: Administrator, Manager.</summary>
        public const string ReviewKyc = "Admin.Lending.ReviewKyc";

        /// <summary>View the application review queue. Required Roles: Administrator, Manager.</summary>
        public const string ViewApplicationQueue = "Admin.Lending.ViewApplicationQueue";

        /// <summary>Pick up and review applications (approve/reject). Required Roles: Administrator, Manager.</summary>
        public const string ReviewApplications = "Admin.Lending.ReviewApplications";

        /// <summary>Assign applications to reviewers. Required Roles: Administrator, Manager.</summary>
        public const string AssignApplications = "Admin.Lending.AssignApplications";

        /// <summary>Mark loans as disbursed. Required Roles: Administrator.</summary>
        public const string DisburseLoan = "Admin.Lending.DisburseLoan";

        /// <summary>Verify or reject documents. Required Roles: Administrator, Manager.</summary>
        public const string ReviewDocuments = "Admin.Lending.ReviewDocuments";
    }

    /// <summary>
    /// Payment management policies.
    /// Controls access to payment administration operations.
    /// </summary>
    public static class Payments
    {
        /// <summary>Policy for viewing payment records. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.Payments.View";

        /// <summary>Policy for processing payment refunds. Required Roles: Administrator.</summary>
        public const string Refund = "Admin.Payments.Refund";

        /// <summary>Policy for reconciling payment records. Required Roles: Administrator.</summary>
        public const string Reconcile = "Admin.Payments.Reconcile";
    }

    /// <summary>
    /// Disbursement management policies.
    /// Controls access to disbursement administration operations.
    /// </summary>
    public static class Disbursements
    {
        /// <summary>Policy for viewing disbursement records. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.Disbursements.View";

        /// <summary>Policy for initiating new disbursements. Required Roles: Administrator.</summary>
        public const string Initiate = "Admin.Disbursements.Initiate";

        /// <summary>Policy for retrying failed disbursements. Required Roles: Administrator.</summary>
        public const string Retry = "Admin.Disbursements.Retry";
    }

    /// <summary>
    /// Analytics administration policies.
    /// Controls access to borrower financial statements.
    /// </summary>
    public static class Analytics
    {
        /// <summary>Policy for viewing analytics and financial statements. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.Analytics.View";
    }

    /// <summary>
    /// Notification administration policies.
    /// Controls access to notification management operations.
    /// </summary>
    public static class Notifications
    {
        /// <summary>Policy for viewing notification records. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.Notifications.View";

        /// <summary>Policy for retrying failed notifications. Required Roles: Administrator.</summary>
        public const string Retry = "Admin.Notifications.Retry";
    }

    /// <summary>
    /// AI administration policies.
    /// Controls access to AI model dashboard, credit score overrides, and anomaly management.
    /// </summary>
    public static class AI
    {
        /// <summary>Policy for viewing AI dashboard and model metrics. Required Roles: Administrator, Manager.</summary>
        public const string ViewDashboard = "Admin.AI.ViewDashboard";

        /// <summary>Policy for viewing all credit assessments. Required Roles: Administrator, Manager.</summary>
        public const string ViewCreditScores = "Admin.AI.ViewCreditScores";

        /// <summary>Policy for overriding credit assessments. Required Roles: Administrator.</summary>
        public const string OverrideCreditScore = "Admin.AI.OverrideCreditScore";

        /// <summary>Policy for viewing and managing anomaly alerts. Required Roles: Administrator, Manager.</summary>
        public const string ManageAnomalies = "Admin.AI.ManageAnomalies";

        /// <summary>Policy for viewing financial health assessments. Required Roles: Administrator, Manager.</summary>
        public const string ViewHealthAssessments = "Admin.AI.ViewHealthAssessments";

        /// <summary>Policy for viewing chatbot usage statistics. Required Roles: Administrator, Manager.</summary>
        public const string ViewChatbotUsage = "Admin.AI.ViewChatbotUsage";
    }

    /// <summary>
    /// Dashboard policies.
    /// Controls access to admin dashboard KPIs and charts.
    /// </summary>
    public static class Dashboard
    {
        /// <summary>Policy for viewing dashboard statistics and charts. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.Dashboard.View";

        /// <summary>Policy for forcing a dashboard snapshot refresh. Required Roles: Administrator.</summary>
        public const string Refresh = "Admin.Dashboard.Refresh";
    }

    /// <summary>
    /// Reconciliation policies.
    /// Controls access to Razorpay reconciliation operations.
    /// </summary>
    public static class Reconciliation
    {
        /// <summary>Policy for viewing reconciliation reports. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.Reconciliation.View";

        /// <summary>Policy for running new reconciliation reports. Required Roles: Administrator.</summary>
        public const string Run = "Admin.Reconciliation.Run";

        /// <summary>Policy for resolving reconciliation items. Required Roles: Administrator.</summary>
        public const string Resolve = "Admin.Reconciliation.Resolve";

        /// <summary>Policy for managing all reconciliation operations. Required Roles: Administrator.</summary>
        public const string Manage = "Admin.Reconciliation.Manage";
    }

    /// <summary>
    /// Audit log policies.
    /// Controls access to admin audit trail.
    /// </summary>
    public static class AuditLog
    {
        /// <summary>Policy for viewing audit log entries. Required Roles: Administrator, Manager.</summary>
        public const string View = "Admin.AuditLog.View";

        /// <summary>Policy for exporting audit log. Required Roles: SuperAdmin only.</summary>
        public const string Export = "Admin.AuditLog.Export";
    }

    /// <summary>
    /// Razorpay webhook inbox policies (Phase 03 §20.3).
    /// Controls access to the inbound Razorpay webhook audit log.
    /// </summary>
    public static class Webhooks
    {
        /// <summary>Policy for viewing the webhook event inbox. Required Roles: SuperAdmin, Administrator, Manager.</summary>
        public const string View = "Admin.Webhooks.View";

        /// <summary>Policy for retrying a failed webhook event. Required Roles: SuperAdmin, Administrator.</summary>
        public const string Retry = "Admin.Webhooks.Retry";

        /// <summary>Policy for marking a stale webhook event resolved. Required Roles: SuperAdmin, Administrator.</summary>
        public const string Resolve = "Admin.Webhooks.Resolve";
    }

    /// <summary>
    /// Razorpay dispute (chargeback) management policies (Phase 03 §20.3).
    /// </summary>
    public static class Disputes
    {
        /// <summary>Policy for viewing dispute records. Required Roles: SuperAdmin, Administrator, Manager.</summary>
        public const string View = "Admin.Disputes.View";

        /// <summary>Policy for submitting evidence on a dispute. Required Roles: SuperAdmin, Administrator.</summary>
        public const string SubmitEvidence = "Admin.Disputes.SubmitEvidence";

        /// <summary>Policy for escalating a dispute (audit-only). Required Roles: SuperAdmin, Administrator.</summary>
        public const string Escalate = "Admin.Disputes.Escalate";
    }

    /// <summary>
    /// Merchant funding ledger policies (Phase 03 §20.3, WS-8).
    /// </summary>
    public static class Funding
    {
        /// <summary>Policy for viewing the funding ledger. Required Roles: SuperAdmin, Administrator, Manager.</summary>
        public const string View = "Admin.Funding.View";

        /// <summary>Policy for recording a manual top-up entry. Required Roles: SuperAdmin, Administrator.</summary>
        public const string Record = "Admin.Funding.Record";
    }

    /// <summary>
    /// Operational diagnostics policies (Phase 03 §20.3, §23.6).
    /// Read-only views over runtime configuration. Named <c>Admin.Diagnostics.*</c>
    /// (rather than <c>System.Diagnostics</c>) to follow the established
    /// <c>Admin.&lt;Area&gt;.&lt;Action&gt;</c> convention and avoid colliding with
    /// the .NET <c>System.Diagnostics</c> namespace in mental model and code search.
    /// </summary>
    public static class Diagnostics
    {
        /// <summary>Policy for viewing runtime diagnostics (e.g. Razorpay settings). Required Roles: SuperAdmin, Administrator, Manager.</summary>
        public const string View = "Admin.Diagnostics.View";
    }

    /// <summary>
    /// Base admin access policy.
    /// Minimum requirement for accessing any admin endpoint.
    /// </summary>
    public const string RequireAdminAccess = "Admin.RequireAdminAccess";
}

