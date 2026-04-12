using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Authentication;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Forgot password page logic that initiates a password reset email for the supplied address.
/// </summary>
public partial class ForgotPassword : ComponentBase
{
    private readonly ForgotPasswordModel model = new();
    private bool isLoading;
    private bool isSuccess;
    private string? errorMessage;

    /// <summary>
    /// Gets or sets the authentication API client used to request a password reset.
    /// </summary>
    [Inject]
    public IAuthenticationApiClient AuthApiClient { get; set; } = default!;

    /// <summary>
    /// Gets or sets the snackbar service for surfacing feedback notifications.
    /// </summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <summary>
    /// Submits the forgot-password request and transitions to the confirmation state on success.
    /// </summary>
    /// <remarks>
    /// Always shows the success state even when the email is not found to prevent user enumeration
    /// attacks — the API follows the same convention.
    /// </remarks>
    /// <returns>A task that completes when the request has been processed.</returns>
    private async Task HandleForgotPasswordAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var request = new ForgotPasswordRequest { Email = model.Email };
            var response = await AuthApiClient.ForgotPasswordAsync(request);

            // Always show success to prevent user enumeration
            if (response.Success || response.Message != null)
            {
                isSuccess = true;
                Snackbar.Add("Reset link sent! Check your inbox.", Severity.Success);
            }
            else
            {
                // Unexpected failure — surface a generic message
                errorMessage = "Unable to process your request. Please try again later.";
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

    private sealed class ForgotPasswordModel
    {
        public string Email { get; set; } = string.Empty;
    }
}
