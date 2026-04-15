using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Background job that runs on the 1st of every month at 5:00 AM IST.
/// Archives admin audit log entries older than 12 months and removes them
/// from the primary table to keep query performance optimal.
/// </summary>
public class AuditLogArchiveJob : BackgroundService
{
    private const int RetentionMonths = 12;
    private const int BatchSize = 10_000;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuditLogArchiveJob> _logger;

    public AuditLogArchiveJob(
        IServiceScopeFactory scopeFactory,
        ILogger<AuditLogArchiveJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = JobSchedulingHelper.CalculateDelayUntilFirstOfMonthIst(5, 0);
            _logger.LogInformation(
                "AuditLogArchiveJob scheduled. Next run in {Delay}", delay);

            await Task.Delay(delay, stoppingToken);
            await ArchiveOldLogsAsync(stoppingToken);
        }
    }

    private async Task ArchiveOldLogsAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting audit log archive job");

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var archiveThreshold = DateTimeOffset.UtcNow.AddMonths(-RetentionMonths);

            var oldRecordCount = await context.AdminAuditLogs
                .AsNoTracking()
                .CountAsync(a => a.CreatedAtUtc < archiveThreshold.DateTime, ct);

            if (oldRecordCount == 0)
            {
                _logger.LogInformation(
                    "No audit logs older than {Months} months found. Archive skipped.",
                    RetentionMonths);
                return;
            }

            _logger.LogInformation(
                "Found {Count} audit logs older than {Threshold} to archive",
                oldRecordCount, archiveThreshold);

            // TODO: Step 1 — Export to archive storage (blob/S3/local file) before deleting.
            // For now, log the intent. Actual archive storage integration should be added
            // before enabling deletion in production.
            _logger.LogWarning(
                "Archive storage not yet implemented. Skipping deletion of {Count} records. " +
                "Records older than {Threshold} are retained in the primary table.",
                oldRecordCount, archiveThreshold);

            // When archive storage is implemented, uncomment:
            // var deleted = await context.AdminAuditLogs
            //     .Where(a => a.CreatedAtUtc < archiveThreshold.DateTime)
            //     .Take(BatchSize)
            //     .ExecuteDeleteAsync(ct);
            // _logger.LogInformation("Archived and deleted {Count} audit log records", deleted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit log archive job failed");
        }
    }
}
