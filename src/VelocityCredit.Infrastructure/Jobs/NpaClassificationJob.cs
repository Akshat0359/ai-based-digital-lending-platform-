using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Background job that runs daily at 3:00 AM IST to classify loans as NPA.
/// Per RBI guidelines, loans with EMIs overdue by 90+ days are classified
/// as Non-Performing Assets (DefaultedNPA status).
/// </summary>
public class NpaClassificationJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NpaClassificationJob> _logger;

    public NpaClassificationJob(
        IServiceScopeFactory scopeFactory,
        ILogger<NpaClassificationJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = JobSchedulingHelper.CalculateDelayUntilIst(3, 0);
        _logger.LogInformation(
            "NpaClassificationJob scheduled. First run in {Delay}", delay);

        await Task.Delay(delay, stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await RunNpaClassificationAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunNpaClassificationAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting NPA classification job");

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var today = JobSchedulingHelper.GetCurrentIstDate();
            var npaThresholdDate = today.AddDays(-90);

            // Find loan IDs that have at least one EMI overdue by 90+ days
            var loanIdsWithNpaEmis = await context.Emis
                .AsNoTracking()
                .Where(e => (e.Status == EmiStatus.Overdue || e.Status == EmiStatus.PartiallyPaid)
                    && e.DueDate <= npaThresholdDate
                    && !e.IsDeleted)
                .Select(e => e.LoanId)
                .Distinct()
                .ToListAsync(ct);

            if (loanIdsWithNpaEmis.Count == 0)
            {
                _logger.LogInformation(
                    "No loans found with EMIs overdue by 90+ days as of {Date}", today);
                return;
            }

            // Load qualifying loans that are still Active (no "Overdue" LoanStatus — overdue is EMI-level)
            var loansToClassify = await context.Loans
                .Where(l => loanIdsWithNpaEmis.Contains(l.Id)
                    && l.Status == LoanStatus.Active
                    && !l.IsDeleted)
                .ToListAsync(ct);

            foreach (var loan in loansToClassify)
            {
                loan.ClassifyAsNpa();
            }

            var affectedCount = loansToClassify.Count;
            if (affectedCount > 0)
            {
                await context.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "NPA classification completed. {Count} loans classified as NPA (90+ DPD as of {Date})",
                affectedCount, today);

            if (affectedCount > 0)
            {
                _logger.LogWarning("{Count} new loans classified as NPA", affectedCount);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "NPA classification job failed");
        }
    }
}
