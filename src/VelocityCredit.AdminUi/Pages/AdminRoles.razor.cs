using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin roles management page. Lists all application roles from the Admin API and
/// provides a dialog to create new ones.
/// </summary>
public partial class AdminRoles : ComponentBase
{
    private List<RoleDto> roles = new();
    private bool isLoading = true;
    private string? errorMessage;

    // Create-role dialog state
    private bool isCreateDialogOpen;
    private bool isSubmitting;
    private string newRoleName = string.Empty;
    private string? newRoleDescription;
    private MudForm createForm = null!;

    private readonly DialogOptions dialogOptions = new()
    {
        CloseButton = true,
        MaxWidth = MaxWidth.Small,
        FullWidth = true,
    };

    /// <summary>Gets or sets the admin roles API client.</summary>
    [Inject]
    public IAdminRolesApiClient RolesApiClient { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service for notifications.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadRolesAsync();
    }

    private async Task LoadRolesAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await RolesApiClient.GetRolesAsync();

            if (response is { Success: true, Data: not null })
            {
                roles = response.Data
                    .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            else
            {
                errorMessage = response?.Message ?? "Failed to load roles.";
                roles = new List<RoleDto>();
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading roles: {ex.Message}";
            roles = new List<RoleDto>();
        }
        finally
        {
            isLoading = false;
        }
    }

    private void OpenCreateDialog()
    {
        newRoleName = string.Empty;
        newRoleDescription = null;
        isCreateDialogOpen = true;
    }

    private void CloseCreateDialog()
    {
        isCreateDialogOpen = false;
    }

    private async Task SubmitCreateAsync()
    {
        await createForm.Validate();
        if (!createForm.IsValid)
        {
            return;
        }

        isSubmitting = true;
        try
        {
            var request = new CreateRoleRequest
            {
                Name = newRoleName.Trim(),
                Description = string.IsNullOrWhiteSpace(newRoleDescription)
                    ? null
                    : newRoleDescription.Trim(),
            };

            var response = await RolesApiClient.CreateRoleAsync(request);

            if (response is { Success: true, Data: not null })
            {
                Snackbar.Add($"Role \"{response.Data.Name}\" created successfully.",
                    Severity.Success);
                isCreateDialogOpen = false;
                await LoadRolesAsync();
            }
            else
            {
                Snackbar.Add(response?.Message ?? "Failed to create role.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error creating role: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
        }
    }
}
