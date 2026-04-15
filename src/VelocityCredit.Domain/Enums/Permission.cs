namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Defines the permission types that can be granted to roles.
/// Use bitwise operations for combining multiple permissions.
/// </summary>
[Flags]
public enum Permission
{
    /// <summary>
    /// No permissions.
    /// </summary>
    None = 0,

    /// <summary>
    /// Permission to read/view resources.
    /// </summary>
    Read = 1 << 0,  // 1

    /// <summary>
    /// Permission to create new resources.
    /// </summary>
    Create = 1 << 1,  // 2

    /// <summary>
    /// Permission to update/edit existing resources.
    /// </summary>
    Update = 1 << 2,  // 4

    /// <summary>
    /// Permission to delete resources.
    /// </summary>
    Delete = 1 << 3,  // 8

    /// <summary>
    /// Permission to manage user accounts.
    /// </summary>
    ManageUsers = 1 << 4,  // 16

    /// <summary>
    /// Permission to manage roles and permissions.
    /// </summary>
    ManageRoles = 1 << 5,  // 32

    /// <summary>
    /// Permission to access system configuration.
    /// </summary>
    SystemConfiguration = 1 << 6,  // 64

    /// <summary>
    /// Permission to view audit logs.
    /// </summary>
    ViewAuditLogs = 1 << 7,  // 128

    /// <summary>
    /// Permission to export data.
    /// </summary>
    ExportData = 1 << 8,  // 256

    /// <summary>
    /// Permission to import data.
    /// </summary>
    ImportData = 1 << 9,  // 512

    /// <summary>
    /// Permission to manage payments (view, refund, reconcile).
    /// </summary>
    ManagePayments = 1 << 16,  // 65536

    /// <summary>
    /// Permission to manage disbursements (view, initiate, retry).
    /// </summary>
    ManageDisbursements = 1 << 17,  // 131072

    /// <summary>
    /// Permission to manage analytics (view borrower financial statements).
    /// </summary>
    ManageAnalytics = 1 << 18,  // 262144

    /// <summary>
    /// Permission to manage notifications (view, retry failed).
    /// </summary>
    ManageNotifications = 1 << 19,  // 524288

    /// <summary>
    /// Permission to run reconciliation reports and resolve items.
    /// </summary>
    ManageReconciliation = 1 << 20,  // 1048576

    /// <summary>
    /// Permission to view admin audit log entries.
    /// Named "ViewAdminAuditLog" (not "ViewAuditLog") to avoid confusion with the
    /// existing <see cref="ViewAuditLogs"/> flag which gates system-level audit logs.
    /// </summary>
    ViewAdminAuditLog = 1 << 21,  // 2097152

    /// <summary>
    /// Permission to export admin audit log (SuperAdmin only).
    /// </summary>
    ExportAdminAuditLog = 1 << 22,  // 4194304

    /// <summary>
    /// Permission to force dashboard snapshot refresh.
    /// </summary>
    ManageDashboard = 1 << 23,  // 8388608

    /// <summary>
    /// Permission to batch approve/reject loan applications.
    /// </summary>
    BatchReviewApplications = 1 << 24,  // 16777216

    /// <summary>
    /// All permissions combined.
    /// </summary>
    All = Read | Create | Update | Delete | ManageUsers | ManageRoles | 
          SystemConfiguration | ViewAuditLogs | ExportData | ImportData |
          ManagePayments | ManageDisbursements | ManageAnalytics | ManageNotifications |
          ManageReconciliation | ViewAdminAuditLog | ExportAdminAuditLog | ManageDashboard |
          BatchReviewApplications
}
