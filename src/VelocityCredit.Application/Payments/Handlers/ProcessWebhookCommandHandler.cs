using MediatR;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Thin façade over <see cref="IWebhookDispatcher"/>. Phase 02 §10.1 collapsed
/// the legacy single-event-type webhook flow into the dispatcher + per-type
/// <c>IWebhookEventHandler</c> registry; this handler exists so that callers
/// continue to dispatch via MediatR (e.g. the
/// <c>PaymentsController.Webhook</c> endpoint).
/// </summary>
public class ProcessWebhookCommandHandler
    : IRequestHandler<ProcessWebhookCommand, Result>
{
    private readonly IWebhookDispatcher _dispatcher;

    public ProcessWebhookCommandHandler(IWebhookDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public Task<Result> Handle(
        ProcessWebhookCommand request,
        CancellationToken cancellationToken) =>
        _dispatcher.DispatchAsync(
            request.RawBody,
            request.SignatureHeader,
            request.SourceIp,
            cancellationToken);
}
