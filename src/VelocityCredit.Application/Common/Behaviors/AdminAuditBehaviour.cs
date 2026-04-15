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

        _ = Guid.TryParse(_currentUser.UserId, out var adminUserId);
        var adminUserName = _currentUser.UserId ?? "Unknown";

        _logger.LogDebug(
            "Admin audit: {RequestName} by {AdminUser} on {EntityType}/{EntityId} [CorrelationId={CorrelationId}]",
            requestName, adminUserName, auditableCommand.TargetEntityType,
            auditableCommand.TargetEntityId, correlationId);

        // Capture previous state before the command executes
        string? previousState = null;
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

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next(cancellationToken).ConfigureAwait(false);
            stopwatch.Stop();

            // Capture new state after successful execution
            string? newState = null;
            try
            {
                newState = await _stateSnapshotService
                    .CaptureStateAsync(auditableCommand.TargetEntityType, auditableCommand.TargetEntityId, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to capture new state for {EntityType}/{EntityId}",
                    auditableCommand.TargetEntityType, auditableCommand.TargetEntityId);
            }

            var auditLog = AdminAuditLog.Create(
                adminUserId: adminUserId,
                adminUserName: adminUserName,
                action: auditableCommand.AuditAction,
                targetEntityType: auditableCommand.TargetEntityType,
                targetEntityId: auditableCommand.TargetEntityId,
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
                auditableCommand.TargetEntityId, adminUserName, stopwatch.ElapsedMilliseconds);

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
            await LogFailureInSeparateScopeAsync(
                adminUserId, adminUserName, auditableCommand, correlationId,
                ex.Message, stopwatch.ElapsedMilliseconds, cancellationToken).ConfigureAwait(false);

            throw;
        }
    }

    private async Task LogFailureInSeparateScopeAsync(
        Guid adminUserId,
        string adminUserName,
        IAuditableAdminCommand command,
        Guid correlationId,
        string errorMessage,
        long durationMs,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _serviceScopeFactory.CreateAsyncScope();
            var scopedUnitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var failureLog = AdminAuditLog.CreateFailure(
                adminUserId: adminUserId,
                adminUserName: adminUserName,
                action: command.AuditAction,
                targetEntityType: command.TargetEntityType,
                targetEntityId: command.TargetEntityId,
                errorMessage: errorMessage,
                correlationId: correlationId);

            failureLog.SetDuration(durationMs);

            await scopedUnitOfWork.AdminAuditLogs.AddAsync(failureLog, cancellationToken).ConfigureAwait(false);
            await scopedUnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _logger.LogInformation(
                "Failure audit entry saved for {Action} on {EntityType}/{EntityId}",
                command.AuditAction, command.TargetEntityType, command.TargetEntityId);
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
