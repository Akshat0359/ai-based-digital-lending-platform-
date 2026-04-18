using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Application.Common.Behaviors;

/// <summary>
/// Marker interface for commands that require a database transaction.
/// When a command implements this interface, the <see cref="TransactionBehavior{TRequest,TResponse}"/>
/// pipeline behavior will automatically wrap the handler execution in a DB transaction.
/// </summary>
/// <remarks>
/// <para>
/// <b>Do NOT mark a command with this interface if its handler performs
/// non-idempotent external side effects</b> (e.g. payment-gateway calls,
/// outbound webhooks, message-broker publishes). The DbContext is configured
/// with <c>EnableRetryOnFailure</c>, so any flow that wraps a user-initiated
/// transaction in <c>IExecutionStrategy.ExecuteAsync</c> may re-execute the
/// handler body on a transient failure and double-issue those side effects.
/// </para>
/// <para>
/// Handlers that need a transaction <em>and</em> contain external side
/// effects must instead self-manage their unit of work (see
/// <c>IUnitOfWork.ExecuteWithRetryAsync</c>) and structure code so the
/// external call either runs once outside the retried delegate or is
/// guarded by an idempotency key.
/// </para>
/// </remarks>
public interface ITransactionalCommand { }

/// <summary>
/// MediatR pipeline behavior that wraps command handlers marked with
/// <see cref="ITransactionalCommand"/> in a database transaction.
/// Commits on success; rolls back on any exception — but only if
/// <em>this behavior</em> successfully opened the transaction.
/// </summary>
/// <remarks>
/// This behavior calls <c>BeginTransactionAsync</c> directly. When the
/// underlying provider uses a retrying execution strategy
/// (<c>EnableRetryOnFailure</c>), EF Core requires the unit of work to be
/// run through <c>CreateExecutionStrategy().ExecuteAsync(...)</c>. We do
/// <em>not</em> wrap <c>next()</c> in the execution strategy here because
/// retrying an arbitrary handler delegate would silently re-execute any
/// non-idempotent side effects it performs (see remarks on
/// <see cref="ITransactionalCommand"/>). Handlers that genuinely need both
/// transactional atomicity and retry resilience must self-manage their
/// unit of work via <c>IUnitOfWork.ExecuteWithRetryAsync</c>.
/// </remarks>
public class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<TransactionBehavior<TRequest, TResponse>> _logger;

    public TransactionBehavior(IUnitOfWork unitOfWork, ILogger<TransactionBehavior<TRequest, TResponse>> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ITransactionalCommand)
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }

        var requestName = typeof(TRequest).Name;
        _logger.LogDebug("Beginning transaction for {RequestName}", requestName);

        // Track whether we successfully started a transaction so we only
        // roll back our own transaction — not an outer caller's.
        var transactionStarted = false;
        try
        {
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            transactionStarted = true;

            var response = await next(cancellationToken).ConfigureAwait(false);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            _logger.LogDebug("Committed transaction for {RequestName}", requestName);
            return response;
        }
        catch (Exception ex)
        {
            if (transactionStarted)
            {
                _logger.LogError(ex, "Rolling back transaction for {RequestName}", requestName);
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(rollbackEx, "Rollback also failed for {RequestName}", requestName);
                }
            }
            else
            {
                _logger.LogError(ex, "Transaction could not be started for {RequestName}", requestName);
            }

            throw;
        }
    }
}
