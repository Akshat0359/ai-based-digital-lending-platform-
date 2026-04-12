using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Authentication;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Email verification page that automatically confirms the user's email address on load
/// using the token and user ID supplied via query string.
/// </summary>
public partial class EmailVerification : ComponentBase
{
    private bool isVerifying = true;
    private bool isSuccess;
    private string? errorMessage;

    /// <summary>
    /// Gets or sets the authentication API client used to confirm the email address.
    /// </summary>
    [Inject]
    public IAuthenticationApiClient AuthApiClient { get; set; } = default!;

    /// <summary>
    /// Gets or sets the snackbar service for surfacing feedback notifications.
    /// </summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <summary>
    /// Gets or sets the user ID supplied in the query string by the verification email.
    /// </summary>
    [SupplyParameterFromQuery(Name = "userId")]
    public string? UserId { get; set; }

    /// <summary>
    /// Gets or sets the confirmation token supplied in the query string by the verification email.
    /// </summary>
    [SupplyParameterFromQuery(Name = "token")]
    public string? ConfirmationToken { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await VerifyEmailAsync();
    }

    /// <summary>
    /// Automatically verifies the email address using the query string parameters.
    /// </summary>
    /// <returns>A task that completes when verification has finished.</returns>
    private async Task VerifyEmailAsync()
    {
        if (string.IsNullOrWhiteSpace(UserId) || string.IsNullOrWhiteSpace(ConfirmationToken))
        {
            isVerifying = false;
            errorMessage = "Invalid verification link. Missing required parameters.";
            return;
        }

        try
        {
            var request = new ConfirmEmailRequest
            {
                UserId = UserId,
                ConfirmationToken = ConfirmationToken
            };

            var response = await AuthApiClient.ConfirmEmailAsync(request);

            if (response.Success)
            {
                isSuccess = true;
                Snackbar.Add("Email verified successfully!", Severity.Success);
            }
            else
            {
                errorMessage = response.Message ?? "Email verification failed. The link may have expired.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred during verification: {ex.Message}";
        }
        finally
        {
            isVerifying = false;
        }
    }
}
