using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.AuditLog;

/// <summary>
/// Static mapping helpers between <see cref="AdminAction"/> and
/// <see cref="AuditSeverity"/>. Kept in the Application layer so the
/// audit-log query handler and any downstream callers share one source of
/// truth for the severity classification used in the admin UI.
/// </summary>
internal static class AdminActionCatalogue
{
    /// <summary>
    /// Classifies a single admin action into an audit severity level.
    /// </summary>
    public static AuditSeverity SeverityOf(AdminAction action) => action switch
    {
        AdminAction.ApplicationRejected => AuditSeverity.Critical,
        AdminAction.ApplicationBatchRejected => AuditSeverity.Critical,
        AdminAction.KycRejected => AuditSeverity.Critical,
        AdminAction.DocumentRejected => AuditSeverity.Warning,
        AdminAction.LoanDisbursed => AuditSeverity.Critical,
        AdminAction.DisbursementRetried => AuditSeverity.Warning,
        AdminAction.RefundInitiated => AuditSeverity.Critical,
        AdminAction.CreditScoreOverridden => AuditSeverity.Critical,
        AdminAction.UserDisabled => AuditSeverity.Critical,
        AdminAction.RoleAssigned => AuditSeverity.Critical,
        AdminAction.RoleRemoved => AuditSeverity.Critical,
        AdminAction.PermissionAssigned => AuditSeverity.Critical,
        AdminAction.PermissionRemoved => AuditSeverity.Critical,
        AdminAction.ApplicationBatchApproved => AuditSeverity.Warning,
        AdminAction.NotificationRetried => AuditSeverity.Info,
        AdminAction.AnomalyDetectionTriggered => AuditSeverity.Warning,
        _ => AuditSeverity.Info,
    };

    /// <summary>
    /// Returns every <see cref="AdminAction"/> that classifies to the requested
    /// severity. Used to translate a UI-side severity filter into a concrete
    /// action-set the repository can apply at the SQL level so paging/counts
    /// stay consistent.
    /// </summary>
    public static IReadOnlyCollection<AdminAction> ActionsForSeverity(AuditSeverity severity)
    {
        var result = new List<AdminAction>();
        foreach (AdminAction action in Enum.GetValues(typeof(AdminAction)))
        {
            if (SeverityOf(action) == severity)
            {
                result.Add(action);
            }
        }

        return result;
    }
}
