using System.Globalization;
using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Domain.Entities.Admin;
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

    /// <summary>
    /// Exposed internally so that operators / integration tests can trigger a
    /// single run without waiting for the scheduled delay.
    /// </summary>
    internal async Task ArchiveOldLogsAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting audit log archive job");

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var archiveThreshold = DateTimeOffset.UtcNow.AddMonths(-RetentionMonths);
            var thresholdDate = archiveThreshold.UtcDateTime;

            var oldRecordCount = await context.AdminAuditLogs
                .AsNoTracking()
                .CountAsync(a => a.CreatedAtUtc < thresholdDate, ct);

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

            var archiveDir = ResolveArchiveDirectory();
            Directory.CreateDirectory(archiveDir);

            // Include ticks + short GUID suffix so concurrent / same-second
            // invocations produce distinct file names and FileMode.CreateNew
            // never collides.
            var nowUtc = DateTime.UtcNow;
            var uniqueSuffix = Guid.NewGuid().ToString("N").AsSpan(0, 8).ToString();
            var archivePath = Path.Combine(
                archiveDir,
                $"admin-audit-{nowUtc:yyyyMMddHHmmss}-{nowUtc.Ticks}-{uniqueSuffix}.csv.gz");

            var totalArchived = 0;
            int batchNumber = 0;

            // Write each batch to a single gzip-compressed CSV file. We stream so
            // memory usage stays bounded even when millions of rows qualify.
            // Rows are only deleted from the source table AFTER the batch has
            // been flushed through the writer/gzip layer and synced to disk —
            // this guarantees we never lose audit rows if the process is
            // interrupted between write and delete.
            await using (var fileStream = new FileStream(
                archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await using (var gzip = new GZipStream(fileStream, CompressionLevel.Optimal))
            await using (var writer = new StreamWriter(gzip, new UTF8Encoding(false)))
            {
                writer.NewLine = "\n";
                writer.WriteLine(string.Join(',',
                    "Id", "CreatedAtUtc", "AdminUserId", "AdminUserName",
                    "Action", "TargetEntityType", "TargetEntityId",
                    "Reason", "Notes", "IpAddress", "DurationMs", "IsSuccess",
                    "CorrelationId"));

                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    batchNumber++;

                    var batch = await context.AdminAuditLogs
                        .AsNoTracking()
                        .Where(a => a.CreatedAtUtc < thresholdDate)
                        .OrderBy(a => a.CreatedAtUtc)
                        .Take(BatchSize)
                        .ToListAsync(ct);

                    if (batch.Count == 0)
                    {
                        break;
                    }

                    foreach (var row in batch)
                    {
                        writer.WriteLine(FormatRow(row));
                    }

                    // Push all buffered bytes through the writer → gzip → file
                    // stream chain, then force the OS to fsync the file so the
                    // batch is durably persisted before we delete the source
                    // rows. Without this, an abrupt process exit between the
                    // writes above and ExecuteDeleteAsync below would silently
                    // lose the audit rows that were deleted but not flushed.
                    await writer.FlushAsync(ct);
                    await gzip.FlushAsync(ct);
                    await fileStream.FlushAsync(ct);
                    fileStream.Flush(flushToDisk: true);

                    var ids = batch.Select(r => r.Id).ToList();
                    var deleted = await context.AdminAuditLogs
                        .Where(a => ids.Contains(a.Id))
                        .ExecuteDeleteAsync(ct);

                    totalArchived += deleted;

                    _logger.LogInformation(
                        "Archived batch {BatchNumber}: {Count} records (running total: {Total})",
                        batchNumber, deleted, totalArchived);

                    if (batch.Count < BatchSize)
                    {
                        break;
                    }
                }

                await writer.FlushAsync(ct);
            }

            _logger.LogInformation(
                "Audit log archive complete: {Total} records archived to {Path}",
                totalArchived, archivePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit log archive job failed");
        }
    }

    /// <summary>
    /// Returns the directory archive files are written to. Honours the
    /// <c>AUDIT_ARCHIVE_DIR</c> environment variable so operators can point the
    /// job at a mounted volume, and falls back to a subdirectory under the
    /// OS temporary folder for prototype / local use.
    /// </summary>
    private static string ResolveArchiveDirectory()
    {
        var configured = Environment.GetEnvironmentVariable("AUDIT_ARCHIVE_DIR");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        return Path.Combine(Path.GetTempPath(), "velocity-credit", "admin-audit-archive");
    }

    private static string FormatRow(AdminAuditLog row)
    {
        var ic = CultureInfo.InvariantCulture;
        return string.Join(',',
        [
            Quote(row.Id.ToString()),
            Quote(row.CreatedAtUtc.ToString("O", ic)),
            Quote(row.AdminUserId.ToString()),
            Quote(row.AdminUserName),
            Quote(row.Action.ToString()),
            Quote(row.TargetEntityType),
            Quote(row.TargetEntityId.ToString()),
            Quote(row.Reason ?? string.Empty),
            Quote(row.Notes ?? string.Empty),
            Quote(row.IpAddress ?? string.Empty),
            Quote(row.DurationMs?.ToString(ic) ?? string.Empty),
            Quote(row.IsSuccess ? "true" : "false"),
            Quote(row.CorrelationId.ToString()),
        ]);
    }

    private static string Quote(string value)
    {
        var escaped = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }
}
