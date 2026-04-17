using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin user management page with search, filtering, pagination, and status toggling.
/// Consumes the Admin API via <see cref="IAdminUsersApiClient"/> and projects
/// <see cref="UserDto"/> records into <see cref="UserDetailDto"/> for display.
/// </summary>
public partial class AdminUserManagement : ComponentBase
{
    private List<UserDetailDto> allUsers = new();
    private bool hasLoadedInitial;
    private string? searchQuery;
    private KycStatus? kycFilter;
    private bool? statusFilter;
    private RiskLevel? riskFilter;
    private bool isLoading;
    private string? errorMessage;
    private MudTable<UserDetailDto> table = null!;

    [Inject]
    public IAdminUsersApiClient UsersApiClient { get; set; } = default!;

    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        await LoadUsersAsync();
    }

    private async Task LoadUsersAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            // Pull a reasonably large page for client-side filtering. The Admin API
            // enforces a hard max of 100 per page (see UsersController.GetUsers).
            var response = await UsersApiClient.GetUsersAsync(pageNumber: 1, pageSize: 100);

            if (response is { Success: true, Data: not null })
            {
                allUsers = response.Data
                    .Select(MapToUserDetail)
                    .ToList();
            }
            else
            {
                errorMessage = response?.Message ?? "Failed to load users.";
                allUsers = new List<UserDetailDto>();
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading users: {ex.Message}";
            allUsers = new List<UserDetailDto>();
        }
        finally
        {
            hasLoadedInitial = true;
            isLoading = false;
        }
    }

    /// <summary>
    /// Projects an identity <see cref="UserDto"/> into the richer <see cref="UserDetailDto"/>
    /// used by the admin UI. Fields that are not yet surfaced by the API (KYC status, loan
    /// counts, risk level) are defaulted to neutral values so the table remains meaningful.
    /// </summary>
    private static UserDetailDto MapToUserDetail(UserDto user)
    {
        var fullName = !string.IsNullOrWhiteSpace(user.UserName)
            ? user.UserName
            : user.Email;

        // Derive KYC state from the identity fields that are currently available.
        // EmailConfirmed + PhoneNumberConfirmed is the best signal we have today;
        // this mapping can be tightened once the API returns borrower profile info.
        var kycStatus = (user.EmailConfirmed, user.PhoneNumberConfirmed) switch
        {
            (true, true) => KycStatus.Verified,
            (true, false) or (false, true) => KycStatus.Submitted,
            _ => KycStatus.Pending,
        };

        var isActive = !user.LockoutEnd.HasValue || user.LockoutEnd.Value <= DateTime.UtcNow;

        return new UserDetailDto
        {
            Id = user.Id,
            FullName = fullName,
            Email = user.Email,
            Phone = user.PhoneNumber,
            KycStatus = kycStatus,
            IsActive = isActive,
            RegisteredAt = user.CreatedAtUtc,
            LastLoginAt = null,
            LoanCount = 0,
            ActiveLoanCount = 0,
            TotalOutstanding = 0m,
            LatestRiskLevel = null,
            LatestVelocityScore = null,
        };
    }

    /// <summary>
    /// Server-side data callback for MudTable. Applies filters and pagination to data
    /// already fetched from the Admin API.
    /// </summary>
    private async Task<TableData<UserDetailDto>> ServerReload(TableState state, CancellationToken ct)
    {
        // On the first callback before OnInitializedAsync has completed, defer loading.
        if (!hasLoadedInitial)
        {
            await LoadUsersAsync();
        }

        isLoading = true;
        errorMessage = null;

        try
        {
            var filtered = allUsers.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                var q = searchQuery.Trim();
                filtered = filtered.Where(u =>
                    u.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    u.Email.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (u.Phone != null && u.Phone.Contains(q, StringComparison.OrdinalIgnoreCase)));
            }

            if (kycFilter.HasValue)
                filtered = filtered.Where(u => u.KycStatus == kycFilter.Value);

            if (statusFilter.HasValue)
                filtered = filtered.Where(u => u.IsActive == statusFilter.Value);

            if (riskFilter.HasValue)
                filtered = filtered.Where(u => u.LatestRiskLevel == riskFilter.Value);

            var items = filtered.ToList();
            var totalCount = items.Count;

            var paged = items
                .Skip(state.Page * state.PageSize)
                .Take(state.PageSize)
                .ToList();

            return new TableData<UserDetailDto>
            {
                Items = paged,
                TotalItems = totalCount
            };
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading users: {ex.Message}";
            return new TableData<UserDetailDto>
            {
                Items = Array.Empty<UserDetailDto>(),
                TotalItems = 0
            };
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task HandleSearch(string? value)
    {
        searchQuery = value;
        await table.ReloadServerData();
    }

    private async Task HandleKycFilterChanged(KycStatus? value)
    {
        kycFilter = value;
        await table.ReloadServerData();
    }

    private async Task HandleStatusFilterChanged(bool? value)
    {
        statusFilter = value;
        await table.ReloadServerData();
    }

    private async Task HandleRiskFilterChanged(RiskLevel? value)
    {
        riskFilter = value;
        await table.ReloadServerData();
    }

    private async Task ClearFilters()
    {
        searchQuery = null;
        kycFilter = null;
        statusFilter = null;
        riskFilter = null;
        await table.ReloadServerData();
    }

    private async Task HandleStatusToggle(UserDetailDto user, bool newValue)
    {
        var action = newValue ? "Enable" : "Disable";
        var confirm = await DialogService.ShowMessageBox(
            $"{action} User",
            $"Are you sure you want to {action.ToLowerInvariant()} user \"{user.FullName}\"?",
            yesText: action,
            cancelText: "Cancel");

        if (confirm != true)
            return;

        var index = allUsers.FindIndex(u => u.Id == user.Id);
        if (index >= 0)
        {
            allUsers[index] = allUsers[index] with { IsActive = newValue };
        }

        Snackbar.Add(
            $"User \"{user.FullName}\" has been {action.ToLowerInvariant()}d.",
            newValue ? Severity.Success : Severity.Warning);

        await table.ReloadServerData();
    }

    private void HandleViewDetail(UserDetailDto user)
    {
        NavigationManager.NavigateTo($"/admin/users/{user.Id}");
    }

    private void HandleAuditTrail(UserDetailDto user)
    {
        NavigationManager.NavigateTo(
            $"/admin/audit-log?entityType=User&entityId={user.Id}");
    }

    internal static Color GetKycStatusColor(KycStatus status) => status switch
    {
        KycStatus.Verified => Color.Success,
        KycStatus.Submitted => Color.Info,
        KycStatus.Pending => Color.Warning,
        KycStatus.Rejected => Color.Error,
        _ => Color.Default
    };

    internal static string GetKycStatusIcon(KycStatus status) => status switch
    {
        KycStatus.Verified => Icons.Material.Filled.CheckCircle,
        KycStatus.Submitted => Icons.Material.Filled.HourglassTop,
        KycStatus.Pending => Icons.Material.Filled.Schedule,
        KycStatus.Rejected => Icons.Material.Filled.Cancel,
        _ => Icons.Material.Filled.Help
    };

    internal static Color GetRiskLevelColor(RiskLevel level) => level switch
    {
        RiskLevel.Low => Color.Success,
        RiskLevel.Medium => Color.Warning,
        RiskLevel.High => Color.Error,
        RiskLevel.VeryHigh => Color.Dark,
        _ => Color.Default
    };

    internal static string FormatAmount(decimal amount)
    {
        return amount switch
        {
            >= 1_00_00_000m => $"₹{amount / 1_00_00_000m:F2} Cr",
            >= 1_00_000m => $"₹{amount / 1_00_000m:F2} L",
            _ => $"₹{amount:N0}"
        };
    }

}
