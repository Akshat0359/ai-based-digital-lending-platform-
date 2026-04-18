namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Categorises every significant admin action for the immutable audit trail.
/// Each value maps to a specific admin operation recorded in AdminAuditLog.
/// </summary>
public enum AdminAction
{
    // ── Application Review ────────────────────────────────────────────────────
    ApplicationApproved = 1,
    ApplicationRejected = 2,
    ApplicationRequestedMoreInfo = 3,
    ApplicationAssignedToReviewer = 4,
    ApplicationBatchApproved = 5,
    ApplicationBatchRejected = 6,

    // ── KYC ───────────────────────────────────────────────────────────────────
    KycVerified = 10,
    KycRejected = 11,

    // ── Documents ─────────────────────────────────────────────────────────────
    DocumentVerified = 20,
    DocumentRejected = 21,

    // ── Loan ──────────────────────────────────────────────────────────────────
    LoanDisbursed = 30,
    DisbursementRetried = 31,

    // ── Payments ──────────────────────────────────────────────────────────────
    RefundInitiated = 40,
    PaymentReconciled = 41,
    ReconciliationReportGenerated = 42,
    ReconciliationItemResolved = 43,
    SettlementUploaded = 44,

    // ── Credit Assessment ─────────────────────────────────────────────────────
    CreditScoreOverridden = 50,

    // ── User Management ───────────────────────────────────────────────────────
    UserDisabled = 60,
    UserEnabled = 61,

    // ── Roles & Permissions ───────────────────────────────────────────────────
    RoleAssigned = 70,
    RoleRemoved = 71,
    PermissionAssigned = 72,
    PermissionRemoved = 73,

    // ── Notifications ─────────────────────────────────────────────────────────
    NotificationRetried = 80,

    // ── Anomaly ───────────────────────────────────────────────────────────────
    AnomalyAlertDismissed = 90,
    AnomalyDetectionTriggered = 91,

    // ── Dashboard ─────────────────────────────────────────────────────────────
    DashboardSnapshotRefreshed = 100,
}
