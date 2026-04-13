using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions.Repositories.Payments;

namespace VelocityCredit.Application.Common.Behaviors;

/// <summary>
/// Marker interface for commands that support idempotency via a receipt key.
/// Implementing commands must provide an <see cref="IdempotencyKey"/> that
/// maps to the Payment.Receipt field for deduplication.
/// </summary>
public interface IIdempotentCommand
{
    /// <summary>
    /// The idempotency key used to detect duplicate command executions.
    /// Typically formatted as "vc-emi-{loanId}-{emiId}" (where <c>emiId</c> is the EMI GUID)
    /// or "vc-fc-{loanId}", matching the receipt key formats used by commands in this codebase.
    /// </summary>
    string IdempotencyKey { get; }
}

/// <summary>
/// MediatR pipeline behavior that prevents duplicate command execution for payment operations.
/// Checks the Payment.Receipt field via <see cref="IPaymentRepository"/> as the idempotency key.
/// If a payment with the same receipt already exists and is captured, the command is skipped.
/// </summary>
public class IdempotencyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly ILogger<IdempotencyBehavior<TRequest, TResponse>> _logger;

    public IdempotencyBehavior(
        IPaymentRepository paymentRepository,
        ILogger<IdempotencyBehavior<TRequest, TResponse>> logger)
    {
        _paymentRepository = paymentRepository;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not IIdempotentCommand idempotentCommand)
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }

        var key = idempotentCommand.IdempotencyKey;
        var existing = await _paymentRepository.GetByReceiptAsync(key, cancellationToken);

        if (existing is not null && existing.Status == Domain.Enums.PaymentStatus.Captured)
        {
            _logger.LogInformation(
                "Idempotent skip for {RequestType} with key '{Key}' — payment already captured",
                typeof(TRequest).Name, key);

            // Return default — the caller should handle this as a no-op success
            return default!;
        }

        return await next(cancellationToken).ConfigureAwait(false);
    }
}
