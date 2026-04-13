namespace VelocityCredit.SharedKernel.Constants;

/// <summary>
/// Defines permission claim values used throughout the application.
/// Permissions follow the pattern: {resource}:{action}
/// </summary>
public static class PermissionNames
{
    /// <summary>
    /// Product resource permissions.
    /// </summary>
    public static class Products
    {
        /// <summary>
        /// Permission to read/view products.
        /// </summary>
        public const string Read = "products:read";

        /// <summary>
        /// Permission to create new products.
        /// </summary>
        public const string Create = "products:create";

        /// <summary>
        /// Permission to update existing products.
        /// </summary>
        public const string Update = "products:update";

        /// <summary>
        /// Permission to delete products.
        /// </summary>
        public const string Delete = "products:delete";

        /// <summary>
        /// Permission to manage all product operations (CRUD).
        /// </summary>
        public const string Manage = "products:manage";
    }

    /// <summary>
    /// User management permissions.
    /// </summary>
    public static class Users
    {
        /// <summary>
        /// Permission to read/view users.
        /// </summary>
        public const string Read = "users:read";

        /// <summary>
        /// Permission to create new users.
        /// </summary>
        public const string Create = "users:create";

        /// <summary>
        /// Permission to update existing users.
        /// </summary>
        public const string Update = "users:update";

        /// <summary>
        /// Permission to delete users.
        /// </summary>
        public const string Delete = "users:delete";

        /// <summary>
        /// Permission to manage all user operations (CRUD).
        /// </summary>
        public const string Manage = "users:manage";
    }

    /// <summary>
    /// Role management permissions.
    /// </summary>
    public static class Roles
    {
        /// <summary>
        /// Permission to read/view roles.
        /// </summary>
        public const string Read = "roles:read";

        /// <summary>
        /// Permission to create new roles.
        /// </summary>
        public const string Create = "roles:create";

        /// <summary>
        /// Permission to update existing roles.
        /// </summary>
        public const string Update = "roles:update";

        /// <summary>
        /// Permission to delete roles.
        /// </summary>
        public const string Delete = "roles:delete";

        /// <summary>
        /// Permission to manage all role operations (CRUD).
        /// </summary>
        public const string Manage = "roles:manage";
    }

    /// <summary>
    /// Payment management permissions.
    /// </summary>
    public static class Payments
    {
        /// <summary>Permission to view payment records.</summary>
        public const string View = "payments:view";

        /// <summary>Permission to process payment refunds.</summary>
        public const string Refund = "payments:refund";

        /// <summary>Permission to reconcile payment records.</summary>
        public const string Reconcile = "payments:reconcile";

        /// <summary>Permission to manage all payment operations.</summary>
        public const string Manage = "payments:manage";
    }

    /// <summary>
    /// Disbursement management permissions.
    /// </summary>
    public static class Disbursements
    {
        /// <summary>Permission to view disbursement records.</summary>
        public const string View = "disbursements:view";

        /// <summary>Permission to initiate new disbursements.</summary>
        public const string Initiate = "disbursements:initiate";

        /// <summary>Permission to retry failed disbursements.</summary>
        public const string Retry = "disbursements:retry";

        /// <summary>Permission to manage all disbursement operations.</summary>
        public const string Manage = "disbursements:manage";
    }

    /// <summary>
    /// Analytics management permissions.
    /// </summary>
    public static class Analytics
    {
        /// <summary>Permission to view analytics and financial statements.</summary>
        public const string View = "analytics:view";

        /// <summary>Permission to manage all analytics operations.</summary>
        public const string Manage = "analytics:manage";
    }

    /// <summary>
    /// Notification management permissions.
    /// </summary>
    public static class Notifications
    {
        /// <summary>Permission to view notification records.</summary>
        public const string View = "notifications:view";

        /// <summary>Permission to retry failed notifications.</summary>
        public const string Retry = "notifications:retry";

        /// <summary>Permission to manage all notification operations.</summary>
        public const string Manage = "notifications:manage";
    }

    /// <summary>
    /// Gets all product permissions as an array.
    /// </summary>
    public static string[] GetAllProductPermissions() =>
    [
        Products.Read, Products.Create, Products.Update,
        Products.Delete, Products.Manage
    ];

    /// <summary>
    /// Gets all user permissions as an array.
    /// </summary>
    public static string[] GetAllUserPermissions() =>
    [
        Users.Read, Users.Create, Users.Update,
        Users.Delete, Users.Manage
    ];

    /// <summary>
    /// Gets all role permissions as an array.
    /// </summary>
    public static string[] GetAllRolePermissions() =>
    [
        Roles.Read, Roles.Create, Roles.Update,
        Roles.Delete, Roles.Manage
    ];

    /// <summary>
    /// Gets all payment permissions as an array.
    /// </summary>
    public static string[] GetAllPaymentPermissions() =>
    [
        Payments.View, Payments.Refund,
        Payments.Reconcile, Payments.Manage
    ];

    /// <summary>
    /// Gets all disbursement permissions as an array.
    /// </summary>
    public static string[] GetAllDisbursementPermissions() =>
    [
        Disbursements.View, Disbursements.Initiate,
        Disbursements.Retry, Disbursements.Manage
    ];

    /// <summary>
    /// Gets all analytics permissions as an array.
    /// </summary>
    public static string[] GetAllAnalyticsPermissions() =>
    [
        Analytics.View, Analytics.Manage
    ];

    /// <summary>
    /// Gets all notification permissions as an array.
    /// </summary>
    public static string[] GetAllNotificationPermissions() =>
    [
        Notifications.View, Notifications.Retry, Notifications.Manage
    ];

    /// <summary>
    /// Gets all permissions in the system.
    /// </summary>
    public static string[] GetAllPermissions()
    {
        return GetAllProductPermissions()
            .Concat(GetAllUserPermissions())
            .Concat(GetAllRolePermissions())
            .Concat(GetAllPaymentPermissions())
            .Concat(GetAllDisbursementPermissions())
            .Concat(GetAllAnalyticsPermissions())
            .Concat(GetAllNotificationPermissions())
            .ToArray();
    }
}
