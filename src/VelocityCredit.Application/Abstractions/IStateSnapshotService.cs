namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Captures a JSON snapshot of an entity's relevant fields for audit logging.
/// Used by AdminAuditBehaviour to record before/after state.
/// </summary>
public interface IStateSnapshotService
{
    /// <summary>
    /// Captures the current state of the specified entity as a JSON string.
    /// Returns null if the entity is not found or the entity type is not supported.
    /// </summary>
    Task<string?> CaptureStateAsync(string entityType, Guid entityId, CancellationToken ct = default);
}
