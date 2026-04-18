using Microsoft.AspNetCore.Components;
using VelocityCredit.Ui.Theming;

namespace VelocityCredit.Ui.Layouts;

/// <summary>
/// Layout used by the public landing page. Renders a dedicated marketing
/// chrome (fixed top nav + footer) instead of the authenticated MainLayout's
/// drawer, appbar and navigation menu.
/// </summary>
public partial class LandingLayout : LayoutComponentBase, IDisposable
{
    private MudBlazor.MudTheme _theme = default!;

    [Inject]
    private IThemeTokenService ThemeService { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        _theme = ThemeService.GetMudTheme();
        ThemeService.TokensChanged += HandleTokensChanged;
    }

    /// <summary>
    /// Refreshes the MudBlazor theme whenever the shared theme tokens change so the
    /// landing layout stays in sync with the rest of the app.
    /// </summary>
    private void HandleTokensChanged(object? sender, ThemeTokensChangedEventArgs args)
    {
        _theme = ThemeService.GetMudTheme();
        _ = InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Disposes resources by unsubscribing from theme change notifications.
    /// </summary>
    public void Dispose()
    {
        ThemeService.TokensChanged -= HandleTokensChanged;
    }
}
