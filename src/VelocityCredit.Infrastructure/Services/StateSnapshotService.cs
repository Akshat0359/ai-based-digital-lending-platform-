using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Captures JSON snapshots of entity state for admin audit logging.
/// Uses a dictionary-based strategy to serialize relevant fields per entity type.
/// All reads use AsNoTracking for performance.
/// </summary>
public class StateSnapshotService : IStateSnapshotService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<StateSnapshotService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private delegate Task<string?> SnapshotCapture(ApplicationDbContext db, Guid entityId, CancellationToken ct);

    private static readonly Dictionary<string, SnapshotCapture> SnapshotStrategies = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LoanApplication"] = CaptureLoanApplicationAsync,
        ["Payment"] = CapturePaymentAsync,
        ["DisbursementTransfer"] = CaptureDisbursementTransferAsync,
        ["Notification"] = CaptureNotificationAsync,
        ["ApplicationUser"] = CaptureApplicationUserAsync,
        ["ReconciliationItem"] = CaptureReconciliationItemAsync,
        ["ReconciliationReport"] = CaptureReconciliationReportAsync,
        ["DashboardSnapshot"] = CaptureDashboardSnapshotAsync,
    };

    public StateSnapshotService(ApplicationDbContext dbContext, ILogger<StateSnapshotService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<string?> CaptureStateAsync(string entityType, Guid entityId, CancellationToken ct = default)
    {
        if (!SnapshotStrategies.TryGetValue(entityType, out var capture))
        {
            _logger.LogDebug("No snapshot strategy for entity type {EntityType}", entityType);
            return null;
        }

        try
        {
            return await capture(_dbContext, entityId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to capture state for {EntityType}/{EntityId}", entityType, entityId);
            return null;
        }
    }

    private static async Task<string?> CaptureLoanApplicationAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.LoanApplications
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.Status, e.ReviewedBy, e.ReviewNotes })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CapturePaymentAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.Payments
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.Status, e.ReconciliationStatus, e.ReconciliationNotes })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CaptureDisbursementTransferAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.DisbursementTransfers
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.Status, e.RetryCount, e.RazorpayTransferId })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CaptureNotificationAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.Notifications
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.Status, e.RetryCount })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CaptureApplicationUserAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.Users
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.LockoutEnd, e.LockoutEnabled })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CaptureReconciliationItemAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.ReconciliationItems
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.Resolution, e.ResolvedBy })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CaptureReconciliationReportAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.ReconciliationReports
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.Status })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }

    private static async Task<string?> CaptureDashboardSnapshotAsync(
        ApplicationDbContext db, Guid entityId, CancellationToken ct)
    {
        var entity = await db.DashboardSnapshots
            .AsNoTracking()
            .Where(e => e.Id == entityId)
            .Select(e => new { e.GeneratedAt })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return entity is null ? null : JsonSerializer.Serialize(entity, JsonOptions);
    }
}
