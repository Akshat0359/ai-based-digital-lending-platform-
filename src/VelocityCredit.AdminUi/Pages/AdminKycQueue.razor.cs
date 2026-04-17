using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.AdminUi.Components;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin KYC verification queue — lists borrower profiles filterable by KYC
/// status with a free-text search across name / email / phone / PAN.
/// Route: /admin/kyc
/// </summary>
public partial class AdminKycQueue : ComponentBase
{
    private KycStatus? kycStatusFilter = KycStatus.Submitted;
    private string? searchQuery;
    private bool isLoading;
    private string? errorMessage;
    private MudTable<BorrowerSummaryDto> table = null!;

    /// <summary>Gets or sets the admin borrowers API client.</summary>
    [Inject]
    public IAdminBorrowersApiClient AdminBorrowersApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>
    /// Server-side data callback for <see cref="MudTable{T}"/>.
    /// </summary>
    private async Task<TableData<BorrowerSummaryDto>> ServerReload(TableState state, CancellationToken ct)
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var pageNumber = state.Page + 1;
            var response = await AdminBorrowersApiClient.GetBorrowersAsync(
                kycStatus: kycStatusFilter,
                search: searchQuery,
                pageNumber: pageNumber,
                pageSize: state.PageSize,
                cancellationToken: ct);

            if (response is { Success: true, Data: not null })
            {
                return new TableData<BorrowerSummaryDto>
                {
                    Items = response.Data.Items,
                    TotalItems = response.Data.TotalCount
                };
            }

            errorMessage = response.Message ?? "Failed to load borrowers.";
            return new TableData<BorrowerSummaryDto>
            {
                Items = Array.Empty<BorrowerSummaryDto>(),
                TotalItems = 0
            };
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading borrowers: {ex.Message}";
            return new TableData<BorrowerSummaryDto>
            {
                Items = Array.Empty<BorrowerSummaryDto>(),
                TotalItems = 0
            };
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task HandleKycFilterChanged(KycStatus? value)
    {
        kycStatusFilter = value;
        await table.ReloadServerData();
    }

    private async Task HandleSearchChanged(string? value)
    {
        searchQuery = value;
        await table.ReloadServerData();
    }

    private async Task ClearFilters()
    {
        kycStatusFilter = null;
        searchQuery = null;
        await table.ReloadServerData();
    }

    private void HandleRowClick(TableRowClickEventArgs<BorrowerSummaryDto> args)
    {
        if (args.Item is not null)
        {
            NavigationManager.NavigateTo($"/admin/kyc/{args.Item.Id}");
        }
    }

    internal static Color GetKycStatusColor(KycStatus status) => KycStatusDisplay.GetColor(status);

    internal static string GetKycStatusIcon(KycStatus status) => KycStatusDisplay.GetIcon(status);

    internal static string FormatAmount(decimal amount) => KycStatusDisplay.FormatAmount(amount);
}
