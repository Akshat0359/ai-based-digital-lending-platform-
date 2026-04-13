using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Application.Common.Behaviors;

/// <summary>
/// Marker interface for commands that require a database transaction.
/// When a command implements this interface, the <see cref="TransactionBehavior{TRequest,TResponse}"/>
/// pipeline behavior will automatically wrap the handler execution in a DB transaction.
/// </summary>
public interface ITransactionalCommand { }

/// <summary>
/// MediatR pipeline behavior that wraps command handlers marked with
/// <see cref="ITransactionalCommand"/> in a database transaction.
/// Commits on success; rolls back on any exception — but only if
/// <em>this behavior</em> successfully opened the transaction.
/// </summary>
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
