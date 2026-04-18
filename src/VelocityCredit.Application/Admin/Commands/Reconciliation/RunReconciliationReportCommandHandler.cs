using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Handler for <see cref="RunReconciliationReportCommand"/>. Delegates the
/// actual matching algorithm to <see cref="IReconciliationEngine"/> which is
/// responsible for creating the <c>ReconciliationReport</c> and its line items.
/// </summary>
public sealed class RunReconciliationReportCommandHandler
    : IRequestHandler<RunReconciliationReportCommand, Result<Guid>>
{
    private readonly IReconciliationEngine _engine;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<RunReconciliationReportCommandHandler> _logger;

    public RunReconciliationReportCommandHandler(
        IReconciliationEngine engine,
        ICurrentUser currentUser,
        ILogger<RunReconciliationReportCommandHandler> logger)
    {
        _engine = engine;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        RunReconciliationReportCommand request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
        {
            return Result<Guid>.Failure("PeriodEnd must be on or after PeriodStart.");
        }

        if (request.PeriodEnd > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return Result<Guid>.Failure("PeriodEnd cannot be in the future.");
        }

        if (request.PeriodEnd.DayNumber - request.PeriodStart.DayNumber >= 90)
        {
            return Result<Guid>.Failure("Reconciliation period cannot exceed 90 days.");
        }

        if (string.IsNullOrWhiteSpace(_currentUser.UserId)
            || !Guid.TryParse(_currentUser.UserId, out var adminId))
        {
            return Result<Guid>.Failure("Current admin user could not be resolved.");
        }

        try
        {
            var result = await _engine.RunAsync(
                request.PeriodStart, request.PeriodEnd, adminId, cancellationToken);

            _logger.LogInformation(
                "Reconciliation report {ReportId} generated (matched={Matched}, unmatched={Unmatched}, missing={Missing}, mismatch={Mismatch})",
                result.ReportId,
                result.MatchedCount,
                result.UnmatchedInRazorpayCount,
                result.MissingInRazorpayCount,
                result.AmountMismatchCount);

            return Result<Guid>.Success(result.ReportId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(ex, "Reconciliation run rejected for {Start}–{End}",
                request.PeriodStart, request.PeriodEnd);
            return Result<Guid>.Failure(ex.Message);
        }
    }
}
