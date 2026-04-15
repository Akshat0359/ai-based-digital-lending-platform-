using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>Repository for admin notification preferences (one per admin user).</summary>
public interface IAdminNotificationPreferenceRepository
{
    /// <summary>Gets the notification preference for a specific admin user.</summary>
    Task<AdminNotificationPreference?> GetByAdminUserIdAsync(
        Guid adminUserId, CancellationToken ct = default);

    /// <summary>Gets all admin notification preferences (for AdminAlertJob).</summary>
    Task<IReadOnlyList<AdminNotificationPreference>> GetAllAsync(
        CancellationToken ct = default);

    /// <summary>Inserts or updates a notification preference.</summary>
    Task UpsertAsync(AdminNotificationPreference preference, CancellationToken ct = default);
}
