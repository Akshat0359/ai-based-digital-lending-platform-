using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Common.Behaviors;

/// <summary>
/// MediatR pipeline behavior that automatically creates audit log entries for
/// admin commands implementing <see cref="IAuditableAdminCommand"/>.
/// Captures before/after state snapshots and records the action in the audit log.
/// On failure, uses a separate DI scope to persist the failure audit entry even
/// if the main transaction is rolled back.
/// </summary>
public class AdminAuditBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICurrentUser _currentUser;
    private readonly IStateSnapshotService _stateSnapshotService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ICorrelationIdProvider _correlationIdProvider;
    private readonly ILogger<AdminAuditBehaviour<TRequest, TResponse>> _logger;

    public AdminAuditBehaviour(
        ICurrentUser currentUser,
        IStateSnapshotService stateSnapshotService,
        IUnitOfWork unitOfWork,
        IServiceScopeFactory serviceScopeFactory,
        ICorrelationIdProvider correlationIdProvider,
        ILogger<AdminAuditBehaviour<TRequest, TResponse>> logger)
    {
        _currentUser = currentUser;
        _stateSnapshotService = stateSnapshotService;
        _unitOfWork = unitOfWork;
        _serviceScopeFactory = serviceScopeFactory;
        _correlationIdProvider = correlationIdProvider;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not IAuditableAdminCommand auditableCommand)
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }

        var requestName = typeof(TRequest).Name;
        var correlationId = _correlationIdProvider.CorrelationId;
        var adminUserName = _currentUser.UserId ?? "Unknown";

        if (!Guid.TryParse(_currentUser.UserId, out var adminUserId))
        {
            _logger.LogWarning(
                "Skipping admin audit for {RequestName} on {EntityType}/{EntityId} because the current user ID is not a valid GUID. UserId={UserId} [CorrelationId={CorrelationId}]",
                requestName, auditableCommand.TargetEntityType, auditableCommand.TargetEntityId,
                _currentUser.UserId, correlationId);

            return await next(cancellationToken).ConfigureAwait(false);
        }

        _logger.LogDebug(
            "Admin audit: {RequestName} by {AdminUser} on {EntityType}/{EntityId} [CorrelationId={CorrelationId}]",
            requestName, adminUserName, auditableCommand.TargetEntityType,
            auditableCommand.TargetEntityId, correlationId);

        // For create operations the target entity ID may not be known until after execution.
        // Only capture previous state when a real entity ID is provided.
        string? previousState = null;
        if (auditableCommand.TargetEntityId != Guid.Empty)
        {
            try
            {
                previousState = await _stateSnapshotService
                    .CaptureStateAsync(auditableCommand.TargetEntityType, auditableCommand.TargetEntityId, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to capture previous state for {EntityType}/{EntityId}",
                    auditableCommand.TargetEntityType, auditableCommand.TargetEntityId);
            }
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next(cancellationToken).ConfigureAwait(false);
            stopwatch.Stop();

            // Resolve the effective entity ID: for create operations where the command
            // has TargetEntityId == Guid.Empty, attempt to extract the created entity
            // ID from a Result<Guid> response.
            var effectiveEntityId = ResolveEntityId(auditableCommand.TargetEntityId, response);

            // Capture new state after successful execution
            string? newState = null;
            if (effectiveEntityId != Guid.Empty)
            {
                try
                {
                    newState = await _stateSnapshotService
                        .CaptureStateAsync(auditableCommand.TargetEntityType, effectiveEntityId, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to capture new state for {EntityType}/{EntityId}",
                        auditableCommand.TargetEntityType, effectiveEntityId);
                }
            }

            var auditLog = AdminAuditLog.Create(
                adminUserId: adminUserId,
                adminUserName: adminUserName,
                action: auditableCommand.AuditAction,
                targetEntityType: auditableCommand.TargetEntityType,
                targetEntityId: effectiveEntityId,
                previousState: previousState,
                newState: newState,
                reason: auditableCommand.Reason,
                correlationId: correlationId);

            auditLog.SetDuration(stopwatch.ElapsedMilliseconds);

            await _unitOfWork.AdminAuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _logger.LogInformation(
                "Admin audit logged: {Action} on {EntityType}/{EntityId} by {AdminUser} ({DurationMs}ms)",
                auditableCommand.AuditAction, auditableCommand.TargetEntityType,
                effectiveEntityId, adminUserName, stopwatch.ElapsedMilliseconds);

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _logger.LogError(ex,
                "Admin command {RequestName} failed after {DurationMs}ms. Logging failure audit entry.",
                requestName, stopwatch.ElapsedMilliseconds);

            // Use a separate scope so the failure audit entry persists
            // even if the main transaction is rolled back.
            // Use CancellationToken.None so the failure audit is not cancelled
            // if the original request token is already cancelled.
            await LogFailureInSeparateScopeAsync(
                adminUserId, adminUserName, auditableCommand, correlationId,
                ex.Message, stopwatch.ElapsedMilliseconds).ConfigureAwait(false);

            throw;
        }
    }

    /// <summary>
    /// Resolves the effective entity ID for audit logging. For create operations
    /// where the command sets TargetEntityId to Guid.Empty, attempts to extract
    /// the created entity ID from a Result&lt;Guid&gt; response.
    /// </summary>
    private static Guid ResolveEntityId(Guid commandEntityId, TResponse response)
    {
        if (commandEntityId != Guid.Empty)
            return commandEntityId;

        // Try to extract from Result<Guid> responses
        if (response is Result<Guid> guidResult && guidResult.IsSuccess && guidResult.Value != Guid.Empty)
            return guidResult.Value;

        return commandEntityId;
    }

    private async Task LogFailureInSeparateScopeAsync(
        Guid adminUserId,
        string adminUserName,
        IAuditableAdminCommand command,
        Guid correlationId,
        string errorMessage,
        long durationMs)
    {
        try
        {
            await using var scope = _serviceScopeFactory.CreateAsyncScope();
            var scopedUnitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Resolve entity ID: for create-operation failures, use command's TargetEntityId
            // which may be Guid.Empty — generate a placeholder so the audit log is still persisted.
            var targetEntityId = command.TargetEntityId != Guid.Empty
                ? command.TargetEntityId
                : Guid.NewGuid();

            var failureLog = AdminAuditLog.CreateFailure(
                adminUserId: adminUserId,
                adminUserName: adminUserName,
                action: command.AuditAction,
                targetEntityType: command.TargetEntityType,
                targetEntityId: targetEntityId,
                errorMessage: errorMessage,
                correlationId: correlationId);

            failureLog.SetDuration(durationMs);

            // Use CancellationToken.None so failure auditing is not cancelled
            // if the original request token is already cancelled.
            await scopedUnitOfWork.AdminAuditLogs.AddAsync(failureLog, CancellationToken.None).ConfigureAwait(false);
            await scopedUnitOfWork.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

            _logger.LogInformation(
                "Failure audit entry saved for {Action} on {EntityType}/{EntityId}",
                command.AuditAction, command.TargetEntityType, targetEntityId);
        }
        catch (Exception auditEx)
        {
            _logger.LogCritical(auditEx,
                "CRITICAL: Failed to save failure audit entry for {Action} on {EntityType}/{EntityId}. " +
                "Original error: {OriginalError}",
                command.AuditAction, command.TargetEntityType, command.TargetEntityId, errorMessage);
        }
    }
}
