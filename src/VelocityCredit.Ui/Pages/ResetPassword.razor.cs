using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Authentication;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Reset password page logic that validates the token and updates the user's password.
/// </summary>
public partial class ResetPassword : ComponentBase
{
    private readonly ResetPasswordModel model = new();
    private bool isLoading;
    private bool isSuccess;
    private bool isTokenMissing;
    private string? errorMessage;

    /// <summary>
    /// Gets or sets the authentication API client used to submit the password reset.
    /// </summary>
    [Inject]
    public IAuthenticationApiClient AuthApiClient { get; set; } = default!;

    /// <summary>
    /// Gets or sets the snackbar service for surfacing feedback notifications.
    /// </summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <summary>
    /// Gets or sets the reset token supplied in the query string by the email link.
    /// </summary>
    [SupplyParameterFromQuery(Name = "token")]
    public string? ResetToken { get; set; }

    /// <summary>
    /// Gets or sets the email address supplied in the query string by the email link.
    /// </summary>
    [SupplyParameterFromQuery(Name = "email")]
    public string? Email { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        if (string.IsNullOrWhiteSpace(ResetToken) || string.IsNullOrWhiteSpace(Email))
        {
            isTokenMissing = true;
        }
    }

    /// <summary>
    /// Validates passwords match and submits the reset request with the token from the query string.
    /// </summary>
    /// <returns>A task that completes when the reset attempt has been processed.</returns>
    private async Task HandleResetPasswordAsync()
    {
        if (model.NewPassword != model.ConfirmPassword)
        {
            errorMessage = "Passwords do not match.";
            return;
        }

        isLoading = true;
        errorMessage = null;

        try
        {
            var request = new ResetPasswordRequest
            {
                Email = Email!,
                ResetToken = ResetToken!,
                NewPassword = model.NewPassword
            };

            var response = await AuthApiClient.ResetPasswordAsync(request);

            if (response.Success)
            {
                isSuccess = true;
                Snackbar.Add("Password reset successfully!", Severity.Success);
            }
            else
            {
                errorMessage = response.Message ?? "Password reset failed. The link may have expired — please request a new one.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    private sealed class ResetPasswordModel
    {
        public string NewPassword { get; set; } = string.Empty;

        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
