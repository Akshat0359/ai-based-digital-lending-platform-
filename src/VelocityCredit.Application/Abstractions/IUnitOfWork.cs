using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Defines a unit of work for managing transactions and repositories.
/// </summary>
public interface IUnitOfWork : IDisposable
{
    // ── Phase 1: Products & Identity ─────────────────────────────────────────

    /// <summary>Gets the product repository.</summary>
    IProductRepository Products { get; }

    /// <summary>Gets the user repository.</summary>
    IUserRepository Users { get; }

    /// <summary>Gets the role repository.</summary>
    IRoleRepository Roles { get; }

    /// <summary>Gets the permission repository.</summary>
    IPermissionRepository Permissions { get; }

    /// <summary>Gets the role-permission repository.</summary>
    IRolePermissionRepository RolePermissions { get; }

    /// <summary>Gets the user-permission repository.</summary>
    IUserPermissionRepository UserPermissions { get; }

    /// <summary>Gets the user-role repository.</summary>
    IUserRoleRepository UserRoles { get; }

    /// <summary>Gets the email confirmation token repository.</summary>
    IEmailConfirmationTokenRepository EmailConfirmationTokens { get; }

    /// <summary>Gets the password reset token repository.</summary>
    IPasswordResetTokenRepository PasswordResetTokens { get; }

    // ── Phase 2: Lending ──────────────────────────────────────────────────────

    /// <summary>Gets the borrower profile repository.</summary>
    IBorrowerRepository Borrowers { get; }

    /// <summary>Gets the loan product repository.</summary>
    ILoanProductRepository LoanProducts { get; }

    /// <summary>Gets the loan application repository.</summary>
    ILoanApplicationRepository LoanApplications { get; }

    /// <summary>Gets the loan repository.</summary>
    ILoanRepository Loans { get; }

    /// <summary>Gets the EMI schedule repository.</summary>
    IEmiRepository Emis { get; }

    /// <summary>Gets the document metadata repository.</summary>
    IDocumentRepository Documents { get; }

    /// <summary>Gets the guarantor repository.</summary>
    IGuarantorRepository Guarantors { get; }

    /// <summary>Gets the application status history (audit log) repository.</summary>
    IApplicationStatusHistoryRepository ApplicationStatusHistory { get; }

    /// <summary>Gets the loan status history (audit log) repository.</summary>
    ILoanStatusHistoryRepository LoanStatusHistory { get; }

    /// <summary>Gets the bureau-check history (append-only audit log) repository.</summary>
    IBureauCheckHistoryRepository BureauCheckHistory { get; }

    // ── Phase 3: Payments ─────────────────────────────────────────────────────

    /// <summary>Gets the payment repository.</summary>
    IPaymentRepository Payments { get; }

    /// <summary>Gets the payment status history repository.</summary>
    IPaymentStatusHistoryRepository PaymentStatusHistory { get; }

    /// <summary>Gets the disbursement transfer repository.</summary>
    IDisbursementTransferRepository DisbursementTransfers { get; }

    /// <summary>Gets the auto-debit mandate repository.</summary>
    IAutoDebitMandateRepository AutoDebitMandates { get; }

    /// <summary>Gets the refund repository (Phase 02 §17.1).</summary>
    IRefundRepository Refunds { get; }

    /// <summary>Gets the dispute repository (Phase 02 §17.1).</summary>
    IDisputeRepository Disputes { get; }

    // ── Phase 3: Analytics ────────────────────────────────────────────────────

    /// <summary>Gets the transaction log repository.</summary>
    ITransactionLogRepository TransactionLogs { get; }

    /// <summary>Gets the transaction record repository.</summary>
    ITransactionRecordRepository TransactionRecords { get; }

    /// <summary>Gets the financial statement repository.</summary>
    IFinancialStatementRepository FinancialStatements { get; }

    // ── Phase 3: Notifications ────────────────────────────────────────────────

    /// <summary>Gets the notification repository.</summary>
    INotificationRepository Notifications { get; }

    // ── Phase 4: AI ───────────────────────────────────────────────────────────

    /// <summary>Gets the credit assessment repository.</summary>
    ICreditAssessmentRepository CreditAssessments { get; }

    /// <summary>Gets the loan recommendation repository.</summary>
    ILoanRecommendationRepository LoanRecommendations { get; }

    /// <summary>Gets the chat conversation repository.</summary>
    IChatConversationRepository ChatConversations { get; }

    /// <summary>Gets the anomaly alert repository.</summary>
    IAnomalyAlertRepository AnomalyAlerts { get; }

    /// <summary>Gets the financial health assessment repository.</summary>
    IFinancialHealthAssessmentRepository FinancialHealthAssessments { get; }

    // ── Phase 5: Admin ────────────────────────────────────────────────────────

    /// <summary>Gets the admin audit log repository (append-only).</summary>
    IAdminAuditLogRepository AdminAuditLogs { get; }

    /// <summary>Gets the reconciliation report repository.</summary>
    IReconciliationReportRepository ReconciliationReports { get; }

    /// <summary>Gets the reconciliation item repository.</summary>
    IReconciliationItemRepository ReconciliationItems { get; }

    /// <summary>Gets the dashboard snapshot repository.</summary>
    IDashboardSnapshotRepository DashboardSnapshots { get; }

    /// <summary>Gets the admin notification preference repository.</summary>
    IAdminNotificationPreferenceRepository AdminNotificationPreferences { get; }

    /// <summary>Gets the inbound Razorpay webhook audit-log repository (Phase 02 §10.1).</summary>
    IWebhookEventRepository WebhookEvents { get; }

    /// <summary>Gets the merchant funding ledger repository (Phase 02 §16.1).</summary>
    IMerchantFundingLedgerRepository MerchantFundingLedger { get; }

    // ── Transaction & Persistence ─────────────────────────────────────────────

    /// <summary>
    /// Executes an operation with retry logic for transient failures.
    /// Required when using transactions with database retry-on-failure strategies.
    /// </summary>
    Task<TResult> ExecuteWithRetryAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default);

    /// <summary>Saves all pending changes to the database.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Begins a new database transaction.</summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Commits the current transaction.</summary>
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Rolls back the current transaction.</summary>
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}
