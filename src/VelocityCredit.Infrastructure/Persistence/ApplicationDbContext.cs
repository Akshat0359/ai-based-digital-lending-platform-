using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.Entities;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Entities.Identity;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Notifications;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Reflection;

namespace VelocityCredit.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    private readonly ICurrentUser _currentUser;
    private readonly ITimeProvider _time;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ICurrentUser currentUser,
        ITimeProvider time) : base(options)
    {
        _currentUser = currentUser;
        _time = time;
    }

    // Business DbSets
    public DbSet<Product> Products => Set<Product>();

    // Identity DbSets
    public DbSet<ApplicationUser> Users => Set<ApplicationUser>();
    public DbSet<ApplicationRole> Roles => Set<ApplicationRole>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    /// <summary>
    /// Exposes all discrete application permissions for assignment to roles or users.
    /// </summary>
    public DbSet<ApplicationPermission> Permissions => Set<ApplicationPermission>();

    /// <summary>
    /// Provides access to role-permission junction entities supporting authorization policies.
    /// </summary>
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    /// <summary>
    /// Provides access to user-permission junction entities for direct permission grants.
    /// </summary>
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();

    // Token DbSets for secure authentication flows
    public DbSet<EmailConfirmationToken> EmailConfirmationTokens => Set<EmailConfirmationToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    // Lending DbSets — Phase 2
    public DbSet<Borrower> Borrowers => Set<Borrower>();
    public DbSet<LoanProduct> LoanProducts => Set<LoanProduct>();
    public DbSet<LoanApplication> LoanApplications => Set<LoanApplication>();
    public DbSet<ApplicationStatusHistory> ApplicationStatusHistory => Set<ApplicationStatusHistory>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<Emi> Emis => Set<Emi>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Guarantor> Guarantors => Set<Guarantor>();
    public DbSet<LoanStatusHistory> LoanStatusHistory => Set<LoanStatusHistory>();
    public DbSet<BureauCheckHistory> BureauCheckHistory => Set<BureauCheckHistory>();

    // Payment DbSets — Phase 3
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentStatusHistory> PaymentStatusHistory => Set<PaymentStatusHistory>();
    public DbSet<DisbursementTransfer> DisbursementTransfers => Set<DisbursementTransfer>();
    public DbSet<AutoDebitMandate> AutoDebitMandates => Set<AutoDebitMandate>();

    // Analytics DbSets — Phase 3
    public DbSet<TransactionLog> TransactionLogs => Set<TransactionLog>();
    public DbSet<TransactionRecord> TransactionRecords => Set<TransactionRecord>();
    public DbSet<FinancialStatement> FinancialStatements => Set<FinancialStatement>();

    // Notification DbSets — Phase 3
    public DbSet<Notification> Notifications => Set<Notification>();

    // AI DbSets — Phase 4
    public DbSet<CreditAssessment> CreditAssessments => Set<CreditAssessment>();
    public DbSet<LoanRecommendation> LoanRecommendations => Set<LoanRecommendation>();
    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<AnomalyAlert> AnomalyAlerts => Set<AnomalyAlert>();
    public DbSet<FinancialHealthAssessment> FinancialHealthAssessments => Set<FinancialHealthAssessment>();

    // Admin DbSets — Phase 5
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<ReconciliationReport> ReconciliationReports => Set<ReconciliationReport>();
    public DbSet<ReconciliationItem> ReconciliationItems => Set<ReconciliationItem>();
    public DbSet<DashboardSnapshot> DashboardSnapshots => Set<DashboardSnapshot>();
    public DbSet<AdminNotificationPreference> AdminNotificationPreferences => Set<AdminNotificationPreference>();

    // Razorpay webhook audit log — Phase 02 (Razorpay Completion)
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Scan & apply IEntityTypeConfiguration<T> from this assembly
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // Phase 02 Wave 1 — the Refund and Dispute domain entities (introduced
        // in Phase 01 as navigation collections on Payment) are intentionally
        // excluded from the relational model until Phase 02 WS-5 / WS-6 land
        // their dedicated EF configurations. Auto-shadow-mapping them here
        // would generate the wrong schema (no enum-as-string conversions, no
        // string lengths, no idempotency indexes). Once WS-5 / WS-6 add
        // RefundConfiguration and DisputeConfiguration these calls will be
        // removed and the proper tables created in a follow-up migration.
        modelBuilder.Ignore<Domain.Entities.Payments.Refund>();
        modelBuilder.Ignore<Domain.Entities.Payments.Dispute>();

        // Global query filter for soft delete on all entities implementing ISoftDeletable
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
            {
                var method = typeof(ApplicationDbContext)
                    .GetMethod(nameof(SetSoftDeleteFilter), BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(entityType.ClrType);

                method.Invoke(null, new object[] { modelBuilder });
            }
        }
    }

    private static void SetSoftDeleteFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ISoftDeletable
        => builder.Entity<TEntity>().HasQueryFilter(e => !e.IsDeleted);

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditing();
        ApplySoftDeleteTransform();
        return await base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyAuditing()
    {
        var now = _time.UtcNow;
        var user = _currentUser.UserId;

        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.CreatedBy = user;
            }

            if (entry.State == EntityState.Modified)
            {
                entry.Entity.ModifiedAtUtc = now;
                entry.Entity.ModifiedBy = user;
            }
        }
    }

    private void ApplySoftDeleteTransform()
    {
        var now = _time.UtcNow;
        var user = _currentUser.UserId;

        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>()
                     .Where(e => e.State == EntityState.Deleted))
        {
            entry.State = EntityState.Modified;
            entry.Entity.IsDeleted = true;
            entry.Entity.DeletedAtUtc = now;
            entry.Entity.DeletedBy = user;
        }
    }
}
