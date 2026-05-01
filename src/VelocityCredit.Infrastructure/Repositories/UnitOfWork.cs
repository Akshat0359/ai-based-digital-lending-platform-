using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Infrastructure.Persistence;
using VelocityCredit.Infrastructure.Repositories.Admin;
using VelocityCredit.Infrastructure.Repositories.AI;
using VelocityCredit.Infrastructure.Repositories.Analytics;
using VelocityCredit.Infrastructure.Repositories.Lending;
using VelocityCredit.Infrastructure.Repositories.Payments;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.Infrastructure.Repositories;

/// <summary>
/// Implementation of Unit of Work pattern using Entity Framework Core.
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _context;
    private readonly ITimeProvider _timeProvider;
    private readonly ILoggerFactory _loggerFactory;
    private IDbContextTransaction? _currentTransaction;

    // Phase 1 repositories (lazy-initialized)
    private IProductRepository? _productRepository;
    private IUserRepository? _userRepository;
    private IRoleRepository? _roleRepository;
    private IPermissionRepository? _permissionRepository;
    private IRolePermissionRepository? _rolePermissionRepository;
    private IUserPermissionRepository? _userPermissionRepository;
    private IUserRoleRepository? _userRoleRepository;
    private IEmailConfirmationTokenRepository? _emailConfirmationTokenRepository;
    private IPasswordResetTokenRepository? _passwordResetTokenRepository;

    // Phase 2 repositories (lazy-initialized)
    private IBorrowerRepository? _borrowerRepository;
    private ILoanProductRepository? _loanProductRepository;
    private ILoanApplicationRepository? _loanApplicationRepository;
    private ILoanRepository? _loanRepository;
    private IEmiRepository? _emiRepository;
    private IDocumentRepository? _documentRepository;
    private IGuarantorRepository? _guarantorRepository;
    private IApplicationStatusHistoryRepository? _applicationStatusHistoryRepository;
    private ILoanStatusHistoryRepository? _loanStatusHistoryRepository;
    private IBureauCheckHistoryRepository? _bureauCheckHistoryRepository;

    // Phase 3 repositories (lazy-initialized)
    private IPaymentRepository? _paymentRepository;
    private IPaymentStatusHistoryRepository? _paymentStatusHistoryRepository;
    private IDisbursementTransferRepository? _disbursementTransferRepository;
    private IAutoDebitMandateRepository? _autoDebitMandateRepository;
    private IRefundRepository? _refundRepository;
    private IDisputeRepository? _disputeRepository;
    private ITransactionLogRepository? _transactionLogRepository;
    private ITransactionRecordRepository? _transactionRecordRepository;
    private IFinancialStatementRepository? _financialStatementRepository;
    private INotificationRepository? _notificationRepository;

    // Phase 4 repositories (lazy-initialized)
    private ICreditAssessmentRepository? _creditAssessmentRepository;
    private ILoanRecommendationRepository? _loanRecommendationRepository;
    private IChatConversationRepository? _chatConversationRepository;
    private IAnomalyAlertRepository? _anomalyAlertRepository;
    private IFinancialHealthAssessmentRepository? _financialHealthAssessmentRepository;

    // Phase 5 repositories (lazy-initialized)
    private IAdminAuditLogRepository? _adminAuditLogRepository;
    private IReconciliationReportRepository? _reconciliationReportRepository;
    private IReconciliationItemRepository? _reconciliationItemRepository;
    private IDashboardSnapshotRepository? _dashboardSnapshotRepository;
    private IAdminNotificationPreferenceRepository? _adminNotificationPreferenceRepository;

    // Razorpay-completion repositories (lazy-initialized)
    private IWebhookEventRepository? _webhookEventRepository;
    private IMerchantFundingLedgerRepository? _merchantFundingLedgerRepository;

    public UnitOfWork(
        ApplicationDbContext context,
        ITimeProvider timeProvider,
        ILoggerFactory loggerFactory)
    {
        _context = context;
        _timeProvider = timeProvider;
        _loggerFactory = loggerFactory;
    }

    // ── Phase 1 Properties ────────────────────────────────────────────────────

    public IProductRepository Products => _productRepository ??= new ProductRepository(_context);
    public IUserRepository Users => _userRepository ??= new UserRepository(_context);
    public IRoleRepository Roles => _roleRepository ??= new RoleRepository(_context);
    public IPermissionRepository Permissions => _permissionRepository ??= new PermissionRepository(_context);
    public IRolePermissionRepository RolePermissions =>
        _rolePermissionRepository ??= new RolePermissionRepository(_context);
    public IUserPermissionRepository UserPermissions =>
        _userPermissionRepository ??= new UserPermissionRepository(_context);
    public IUserRoleRepository UserRoles => _userRoleRepository ??= new UserRoleRepository(_context);
    public IEmailConfirmationTokenRepository EmailConfirmationTokens =>
        _emailConfirmationTokenRepository ??= new EmailConfirmationTokenRepository(
            _context, _timeProvider,
            _loggerFactory.CreateLogger<EmailConfirmationTokenRepository>());
    public IPasswordResetTokenRepository PasswordResetTokens =>
        _passwordResetTokenRepository ??= new PasswordResetTokenRepository(
            _context, _timeProvider,
            _loggerFactory.CreateLogger<PasswordResetTokenRepository>());

    // ── Phase 2 Properties ────────────────────────────────────────────────────

    public IBorrowerRepository Borrowers =>
        _borrowerRepository ??= new BorrowerRepository(_context);

    public ILoanProductRepository LoanProducts =>
        _loanProductRepository ??= new LoanProductRepository(_context);

    public ILoanApplicationRepository LoanApplications =>
        _loanApplicationRepository ??= new LoanApplicationRepository(_context);

    public ILoanRepository Loans =>
        _loanRepository ??= new LoanRepository(_context);

    public IEmiRepository Emis =>
        _emiRepository ??= new EmiRepository(_context);

    public IDocumentRepository Documents =>
        _documentRepository ??= new DocumentRepository(_context);

    public IGuarantorRepository Guarantors =>
        _guarantorRepository ??= new GuarantorRepository(_context);

    public IApplicationStatusHistoryRepository ApplicationStatusHistory =>
        _applicationStatusHistoryRepository ??= new ApplicationStatusHistoryRepository(_context);

    public ILoanStatusHistoryRepository LoanStatusHistory =>
        _loanStatusHistoryRepository ??= new LoanStatusHistoryRepository(_context);

    public IBureauCheckHistoryRepository BureauCheckHistory =>
        _bureauCheckHistoryRepository ??= new BureauCheckHistoryRepository(_context);

    // ── Phase 3 Properties ────────────────────────────────────────────────────

    public IPaymentRepository Payments =>
        _paymentRepository ??= new PaymentRepository(_context);

    public IPaymentStatusHistoryRepository PaymentStatusHistory =>
        _paymentStatusHistoryRepository ??= new PaymentStatusHistoryRepository(_context);

    public IDisbursementTransferRepository DisbursementTransfers =>
        _disbursementTransferRepository ??= new DisbursementTransferRepository(_context);

    public IAutoDebitMandateRepository AutoDebitMandates =>
        _autoDebitMandateRepository ??= new AutoDebitMandateRepository(_context);

    public IRefundRepository Refunds =>
        _refundRepository ??= new RefundRepository(_context);

    public IDisputeRepository Disputes =>
        _disputeRepository ??= new DisputeRepository(_context);

    public ITransactionLogRepository TransactionLogs =>
        _transactionLogRepository ??= new TransactionLogRepository(_context);

    public ITransactionRecordRepository TransactionRecords =>
        _transactionRecordRepository ??= new TransactionRecordRepository(_context);

    public IFinancialStatementRepository FinancialStatements =>
        _financialStatementRepository ??= new FinancialStatementRepository(_context);

    public INotificationRepository Notifications =>
        _notificationRepository ??= new NotificationRepository(_context);

    // ── Phase 4 Properties ────────────────────────────────────────────────────

    public ICreditAssessmentRepository CreditAssessments =>
        _creditAssessmentRepository ??= new CreditAssessmentRepository(_context);

    public ILoanRecommendationRepository LoanRecommendations =>
        _loanRecommendationRepository ??= new LoanRecommendationRepository(_context);

    public IChatConversationRepository ChatConversations =>
        _chatConversationRepository ??= new ChatConversationRepository(_context);

    public IAnomalyAlertRepository AnomalyAlerts =>
        _anomalyAlertRepository ??= new AnomalyAlertRepository(_context);

    public IFinancialHealthAssessmentRepository FinancialHealthAssessments =>
        _financialHealthAssessmentRepository ??= new FinancialHealthAssessmentRepository(_context);

    // ── Phase 5 Properties ────────────────────────────────────────────────────

    public IAdminAuditLogRepository AdminAuditLogs =>
        _adminAuditLogRepository ??= new AdminAuditLogRepository(_context);

    public IReconciliationReportRepository ReconciliationReports =>
        _reconciliationReportRepository ??= new ReconciliationReportRepository(_context);

    public IReconciliationItemRepository ReconciliationItems =>
        _reconciliationItemRepository ??= new ReconciliationItemRepository(_context);

    public IDashboardSnapshotRepository DashboardSnapshots =>
        _dashboardSnapshotRepository ??= new DashboardSnapshotRepository(_context);

    public IAdminNotificationPreferenceRepository AdminNotificationPreferences =>
        _adminNotificationPreferenceRepository ??= new AdminNotificationPreferenceRepository(_context);

    // ── Razorpay Completion (Phase 02) Properties ─────────────────────────────

    public IWebhookEventRepository WebhookEvents =>
        _webhookEventRepository ??= new WebhookEventRepository(_context);

    public IMerchantFundingLedgerRepository MerchantFundingLedger =>
        _merchantFundingLedgerRepository ??= new MerchantFundingLedgerRepository(_context);

    // ── Transaction & Persistence ─────────────────────────────────────────────

    public async Task<TResult> ExecuteWithRetryAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(
            state: operation,
            operation: async (_, op, ct) => await op(),
            verifySucceeded: null,
            cancellationToken: cancellationToken);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction != null)
            throw new InvalidOperationException("A transaction is already in progress");

        _currentTransaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction == null)
            throw new InvalidOperationException("No transaction in progress");

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await _currentTransaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await RollbackTransactionAsync(cancellationToken);
            throw;
        }
        finally
        {
            _currentTransaction?.Dispose();
            _currentTransaction = null;
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction == null)
            throw new InvalidOperationException("No transaction in progress");

        try
        {
            await _currentTransaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            _currentTransaction?.Dispose();
            _currentTransaction = null;
        }
    }

    public void Dispose()
    {
        _currentTransaction?.Dispose();
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}
