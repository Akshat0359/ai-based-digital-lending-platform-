using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Abstractions.Repositories.Lending;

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
