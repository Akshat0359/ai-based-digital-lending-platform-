using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Admin user management page with search, filtering, pagination, and status toggling.
/// Uses placeholder data until the admin users API endpoint returns UserDetailDto.
/// </summary>
public partial class AdminUserManagement : ComponentBase
{
    private List<UserDetailDto> allUsers = new();
    private string? searchQuery;
    private KycStatus? kycFilter;
    private bool? statusFilter;
    private RiskLevel? riskFilter;
    private bool isLoading;
    private string? errorMessage;
    private MudTable<UserDetailDto> table = null!;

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

    private Task LoadUsersAsync()
    {
        allUsers = GenerateMockUsers();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Server-side data callback for MudTable. Applies filters and pagination to mock data.
    /// </summary>
    private Task<TableData<UserDetailDto>> ServerReload(TableState state, CancellationToken ct)
    {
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

            return Task.FromResult(new TableData<UserDetailDto>
            {
                Items = paged,
                TotalItems = totalCount
            });
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading users: {ex.Message}";
            return Task.FromResult(new TableData<UserDetailDto>
            {
                Items = Array.Empty<UserDetailDto>(),
                TotalItems = 0
            });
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

    private static List<UserDetailDto> GenerateMockUsers()
    {
        var now = DateTime.UtcNow;
        return new List<UserDetailDto>
        {
            new()
            {
                Id = Guid.NewGuid(), FullName = "Rahul Kumar", Email = "rahul.kumar@example.com",
                Phone = "+91-98765-43210", KycStatus = KycStatus.Verified, IsActive = true,
                RegisteredAt = now.AddMonths(-14), LastLoginAt = now.AddHours(-3),
                LoanCount = 3, ActiveLoanCount = 1, TotalOutstanding = 245_000m,
                LatestRiskLevel = RiskLevel.Low, LatestVelocityScore = 782m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Priya Singh", Email = "priya.singh@example.com",
                Phone = "+91-87654-32109", KycStatus = KycStatus.Verified, IsActive = true,
                RegisteredAt = now.AddMonths(-10), LastLoginAt = now.AddDays(-1),
                LoanCount = 2, ActiveLoanCount = 2, TotalOutstanding = 520_000m,
                LatestRiskLevel = RiskLevel.Low, LatestVelocityScore = 810m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Amit Patel", Email = "amit.patel@example.com",
                Phone = "+91-76543-21098", KycStatus = KycStatus.Submitted, IsActive = true,
                RegisteredAt = now.AddMonths(-2), LastLoginAt = now.AddDays(-3),
                LoanCount = 0, ActiveLoanCount = 0, TotalOutstanding = 0m,
                LatestRiskLevel = null, LatestVelocityScore = null
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Sneha Sharma", Email = "sneha.sharma@example.com",
                Phone = "+91-65432-10987", KycStatus = KycStatus.Verified, IsActive = true,
                RegisteredAt = now.AddMonths(-18), LastLoginAt = now.AddHours(-8),
                LoanCount = 5, ActiveLoanCount = 2, TotalOutstanding = 1_80_000m,
                LatestRiskLevel = RiskLevel.Medium, LatestVelocityScore = 650m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Vikram Reddy", Email = "vikram.reddy@example.com",
                Phone = "+91-54321-09876", KycStatus = KycStatus.Rejected, IsActive = false,
                RegisteredAt = now.AddMonths(-6), LastLoginAt = now.AddMonths(-2),
                LoanCount = 1, ActiveLoanCount = 0, TotalOutstanding = 0m,
                LatestRiskLevel = RiskLevel.High, LatestVelocityScore = 420m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Anjali Gupta", Email = "anjali.gupta@example.com",
                Phone = "+91-43210-98765", KycStatus = KycStatus.Pending, IsActive = true,
                RegisteredAt = now.AddDays(-5), LastLoginAt = now.AddDays(-1),
                LoanCount = 0, ActiveLoanCount = 0, TotalOutstanding = 0m,
                LatestRiskLevel = null, LatestVelocityScore = null
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Rajesh Iyer", Email = "rajesh.iyer@example.com",
                Phone = "+91-32109-87654", KycStatus = KycStatus.Verified, IsActive = true,
                RegisteredAt = now.AddMonths(-24), LastLoginAt = now.AddHours(-1),
                LoanCount = 8, ActiveLoanCount = 3, TotalOutstanding = 12_50_000m,
                LatestRiskLevel = RiskLevel.Medium, LatestVelocityScore = 695m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Meera Nair", Email = "meera.nair@example.com",
                Phone = "+91-21098-76543", KycStatus = KycStatus.Verified, IsActive = true,
                RegisteredAt = now.AddMonths(-8), LastLoginAt = now.AddDays(-14),
                LoanCount = 1, ActiveLoanCount = 1, TotalOutstanding = 75_000m,
                LatestRiskLevel = RiskLevel.Low, LatestVelocityScore = 755m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Suresh Menon", Email = "suresh.menon@example.com",
                Phone = "+91-10987-65432", KycStatus = KycStatus.Verified, IsActive = false,
                RegisteredAt = now.AddMonths(-20), LastLoginAt = now.AddMonths(-4),
                LoanCount = 4, ActiveLoanCount = 0, TotalOutstanding = 0m,
                LatestRiskLevel = RiskLevel.VeryHigh, LatestVelocityScore = 320m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Deepika Joshi", Email = "deepika.joshi@example.com",
                Phone = "+91-99887-76655", KycStatus = KycStatus.Submitted, IsActive = true,
                RegisteredAt = now.AddMonths(-1), LastLoginAt = now.AddDays(-2),
                LoanCount = 0, ActiveLoanCount = 0, TotalOutstanding = 0m,
                LatestRiskLevel = null, LatestVelocityScore = null
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Arjun Deshmukh", Email = "arjun.deshmukh@example.com",
                Phone = "+91-88776-65544", KycStatus = KycStatus.Verified, IsActive = true,
                RegisteredAt = now.AddMonths(-12), LastLoginAt = now.AddHours(-6),
                LoanCount = 6, ActiveLoanCount = 2, TotalOutstanding = 8_40_000m,
                LatestRiskLevel = RiskLevel.High, LatestVelocityScore = 480m
            },
            new()
            {
                Id = Guid.NewGuid(), FullName = "Kavita Rao", Email = "kavita.rao@example.com",
                Phone = "+91-77665-54433", KycStatus = KycStatus.Pending, IsActive = true,
                RegisteredAt = now.AddDays(-2), LastLoginAt = null,
                LoanCount = 0, ActiveLoanCount = 0, TotalOutstanding = 0m,
                LatestRiskLevel = null, LatestVelocityScore = null
            },
        };
    }
}
