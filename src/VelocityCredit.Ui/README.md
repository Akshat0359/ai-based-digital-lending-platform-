# Velocity Credit UI – Blazor Component Library



VelocityCredit.Ui is a Razor Class Library that provides reusable Blazor components, layouts, and pages for the Velocity Credit platform. Built with **MudBlazor**, it delivers a consistent, modern UI experience across Blazor Server, WebAssembly, and Hybrid applications.

## ✨ Features

- ✅ **Platform-Agnostic** - Works with Blazor Server, WebAssembly, and Hybrid (MAUI)
- ✅ **MudBlazor Integration** - Built on Material Design components
- ✅ **Authentication-Aware** - Components adapt to user authentication state
- ✅ **Reusable Layouts** - Pre-built application shell with navigation
- ✅ **State Management** - Built-in busy/error state handling
- ✅ **Theme Customization** - Runtime theme token service
- ✅ **Sample Pages** - Login, registration, products, and more

## 📦 Component Inventory

### Layouts

| Component | Description |
|-----------|-------------|
| **MainLayout** | Application shell with app bar, navigation drawer, and MudBlazor providers |

### Navigation

| Component | Description |
|-----------|-------------|
| **NavMenu** | Responsive navigation drawer with authentication-aware links |
| **RedirectToLogin** | Automatic login redirection for unauthenticated users |

### State Management

| Component | Description |
|-----------|-------------|
| **BusyBoundary** | Displays loading indicators, error alerts, and retry affordances |

### Loading & Busy-State Components (`Components/Loading/`)

Reusable loading primitives used throughout the app (page loaders, partial overlays, button busy states, skeleton placeholders). Styles live in `wwwroot/css/loading.css`; reference it from your host `index.html` **before** the landing stylesheet.

| Component | Description |
|-----------|-------------|
| **VcSpinner** | Ring spinner with 5 sizes (`ExtraSmall`→`ExtraLarge`) and 6 colour modes. Defaults to `SpinnerColor.Inherit` (picks up `currentColor`). |
| **VcLoadingOverlay** | Full-screen or container-bound overlay. Variants: `Translucent` (glassy), `Solid` (opaque dark), `Light` (opaque light). Optional `Message`, `SubMessage`, and child slot. Renders nothing when `IsVisible=false`. |
| **VcButtonSpinner** | Inline busy indicator for buttons. Scales with surrounding font-size, swaps `Label` ⇄ `BusyLabel` automatically. |
| **VcLoadingScreen** | Full-page branded Razor splash matching the boot loader. Supports `IsHidden` for fade-out transitions. |
| **VcSkeleton** | Text / title / circle / block / custom shimmer placeholders. `Light=true` for light backgrounds. |

**Usage examples:**

```razor
@* Full-screen spinner *@
<VcLoadingOverlay IsFullScreen="true" IsVisible="@_loading" Message="Submitting..." />

@* Section overlay — parent must be position: relative *@
<div style="position: relative;">
    <VcLoadingOverlay IsVisible="@_fetching" Message="Fetching loans..." />
    @* ...content... *@
</div>

@* Button busy state *@
<MudButton Disabled="@_saving" OnClick="SaveAsync">
    <VcButtonSpinner IsBusy="@_saving" Label="Save" BusyLabel="Saving..." />
</MudButton>

@* Skeleton placeholders while data loads *@
<VcSkeleton Variant="VcSkeleton.SkeletonVariant.Title" />
<VcSkeleton />
<VcSkeleton Width="70%" />
```

**Design notes (do not regress):**
- `.vc-spinner` intentionally does **not** hard-code a colour so `SpinnerColor.Inherit` actually inherits. Opt into a brand colour via a modifier class (e.g. `Color="SpinnerColor.Secondary"`).
- The boot loader in each host `index.html` sits at `z-index: 9000`. A safety rule in `loading.css` raises `#blazor-error-ui` to `z-index: 10000` and (in browsers with `:has()`) hides the loader entirely when the Blazor error strip becomes visible, so a failed WASM boot never traps the user behind the splash. When editing either the host `index.html` or the boot-loader CSS, keep these invariants — tests in `tests/VelocityCredit.Ui.Tests/Components/Loading/` pin the component-side contracts.
- All animations respect `prefers-reduced-motion`.

### Application Pages

| Page | Route | Purpose |
|------|-------|---------|
| **Index** | `/` | Landing page (requires authentication) |
| **Login** | `/login` | Email/password login form |
| **Register** | `/register` | User registration form |
| **Dashboard** | `/dashboard` | Borrower dashboard with KYC, loan, and EMI summaries |
| **Products** | `/products` | Product catalog with CRUD operations (requires authentication) |
| **LoanProducts** | `/loans` | Browse available loan products |
| **EmiCalculator** | `/loans/calculator` | EMI calculation tool |
| **LoanApply** | `/loans/apply` | Multi-step loan application wizard |
| **MyLoans** | `/my-loans` | Borrower's active and past loans |
| **CreditAssessment** | `/ai/credit-score` | AI credit score gauge, risk factors, improvement suggestions |
| **LoanRecommendations** | `/ai/recommendations` | AI-recommended loan products with eligibility and match % |
| **ChatbotPage** | `/ai/chat` | Full-page AI chatbot with conversation history sidebar |
| **FinancialInsights** | `/ai/insights` | Financial health score, risk factor bars, anomaly alerts |
| **AdminAiDashboard** | `/admin/ai-dashboard` | Admin AI model metrics, chatbot usage, alert summary |
| **Counter** | `/counter` | Sample counter page for testing |
| **FetchData** | `/fetchdata` | Sample weather forecast page |

### State Services

| Service | Description |
|---------|-------------|
| **UiState** | Aggregates UI state services (busy state, theme, etc.) |
| **BusyState** | Tracks in-flight operations, loading messages, and errors |
| **IRazorpayInterop** | C# wrapper around `wwwroot/js/razorpay-checkout.js`. Exposes `OpenCheckoutAsync` (Razorpay Checkout SDK), `PrintReceiptAsync`, `OpenHostedUrlInNewTabAsync(string?)` (popup-blocker-aware; JS-side host allow-list of `*.razorpay.com` / `*.rzp.io`), `PrefersReturnToAsync(string?)` and `ReadReturnToAsync()` for the auto-debit "resume after return from Razorpay" flow. All members swallow `JSException` so private-browsing / SDK-not-loaded environments degrade gracefully. Phase 03 §22.6. |

## 🚀 Getting Started

### 1. Add Project Reference

```bash
dotnet add reference ..\VelocityCredit.Ui\VelocityCredit.Ui.csproj
```

### 2. Register Services

In your `Program.cs` (Blazor Server, WebAssembly, or Hybrid):

```csharp
using VelocityCredit.Ui;
using VelocityCredit.Ui.Theming;

builder.Services.AddVelocityCreditUi(options =>
{
    // Optional: Customize theme tokens
 options.Tokens.Colors.Primary = "#1D4ED8";
    options.Tokens.Colors.Secondary = "#10B981";
});
```

### 3. Update `_Imports.razor`

```razor
@using VelocityCredit.Ui
@using VelocityCredit.Ui.Components.Navigation
@using VelocityCredit.Ui.Components.Routing
@using VelocityCredit.Ui.Components.State
@using VelocityCredit.Ui.Layouts
@using VelocityCredit.Ui.Pages
@using MudBlazor
```

### 4. Include MudBlazor Assets

Add to your `index.html` (WebAssembly) or `_Host.cshtml` (Server):

```html
<!-- In <head> -->
<link href="https://fonts.googleapis.com/css?family=Roboto:300,400,500,700&display=swap" rel="stylesheet" />
<link href="_content/MudBlazor/MudBlazor.min.css" rel="stylesheet" />

<!-- Before closing </body> -->
<script src="_content/MudBlazor/MudBlazor.min.js"></script>
```

### 5. Use MainLayout

In your `App.razor`:

```razor
<Router AppAssembly="@typeof(App).Assembly">
    <Found Context="routeData">
        <RouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)" />
    </Found>
    <NotFound>
        <LayoutView Layout="@typeof(MainLayout)">
    <p>Sorry, there's nothing at this address.</p>
      </LayoutView>
    </NotFound>
</Router>
```

## 🎨 Theming

### Default Theme

MainLayout automatically configures MudBlazor theme with:
- Primary color: `#594AE2` (purple)
- Material Design 3 palette
- Dark mode support (via `MudThemeProvider`)

### Customizing Theme Tokens

Override design tokens at startup:

```csharp
builder.Services.AddVelocityCreditUi(options =>
{
    options.Tokens.Colors.Primary = "#1D4ED8";
    options.Tokens.Colors.Background = "#F9FAFB";
    options.Tokens.Typography.FontFamily = "Inter, sans-serif";
});
```

### Runtime Theme Changes

Use `IThemeTokenService` to change theme at runtime:

```csharp
@inject IThemeTokenService ThemeService

private void SwitchToDarkMode()
{
    ThemeService.ApplyOverrides(tokens =>
    {
        tokens.Colors.Background = "#1C1B1F";
        tokens.Colors.Surface = "#1C1B1F";
        tokens.Colors.OnBackground = "#E6E1E5";
    });
}
```

The `MainLayout` automatically listens for `IThemeTokenService.TokensChanged` and updates the MudBlazor theme.

## 🔐 Authentication Integration

Components adapt to authentication state using Blazor's `AuthorizeView`:

### NavMenu Example

```razor
<AuthorizeView>
    <Authorized>
        <MudNavLink Href="/products" Icon="@Icons.Material.Filled.ShoppingCart">
            Products
        </MudNavLink>
        <MudNavLink @onclick="LogoutAsync" Icon="@Icons.Material.Filled.Logout">
            Logout
        </MudNavLink>
    </Authorized>
    <NotAuthorized>
        <MudNavLink Href="/login" Icon="@Icons.Material.Filled.Login">
    Login
        </MudNavLink>
  <MudNavLink Href="/register" Icon="@Icons.Material.Filled.PersonAdd">
         Register
        </MudNavLink>
    </NotAuthorized>
</AuthorizeView>
```

### Protecting Pages

Use `[Authorize]` attribute and `RedirectToLogin`:

```razor
@page "/protected"
@attribute [Authorize]

<AuthorizeView>
    <Authorized>
        <h3>Protected Content</h3>
    </Authorized>
<NotAuthorized>
 <RedirectToLogin />
    </NotAuthorized>
</AuthorizeView>
```

## 🛠️ State Management

### Using BusyState

The `BusyState` service provides centralized loading and error state management:

```csharp
@inject UiState State

private async Task LoadDataAsync()
{
    State.Busy.SetBusy("Loading products...");
    
    try
    {
        var products = await ProductsClient.GetProductsAsync();
   State.Busy.SetSuccess("Products loaded successfully!");
    }
    catch (Exception ex)
    {
        State.Busy.SetError("Failed to load products", ex.Message);
    }
}
```

### Using BusyBoundary Component

Wrap your content with `BusyBoundary` to display loading/error states:

```razor
<BusyBoundary OnRetry="LoadDataAsync">
    @if (products.Any())
    {
        <ProductList Items="@products" />
  }
</BusyBoundary>
```

**Features:**
- Displays loading spinner when `BusyState.IsBusy`
- Shows error alert when `BusyState.HasError`
- Provides retry button that calls `OnRetry` callback

## 📋 Component API Reference

### MainLayout

**Parameters:** None

**Features:**
- MudThemeProvider with runtime theme support
- MudDialogProvider for dialogs
- MudSnackbarProvider for notifications
- MudPopoverProvider for popovers
- Responsive navigation drawer
- App bar with title and menu toggle

### NavMenu

**Parameters:** None

**Features:**
- Adapts links based on authentication state
- Home, Counter, Products, Login/Logout links
- Icons from Material Design
- Mobile-responsive

### RedirectToLogin

**Parameters:**
- `ReturnUrl` (string, optional) - URL to redirect to after login

**Usage:**
```razor
<RedirectToLogin ReturnUrl="/products" />
```

### BusyBoundary

**Parameters:**
- `OnRetry` (EventCallback, optional) - Callback for retry button

**Usage:**
```razor
<BusyBoundary OnRetry="@LoadDataAsync">
    <ChildContent>
        <!-- Your content here -->
    </ChildContent>
</BusyBoundary>
```

## ♿ Accessibility

The library follows accessibility best practices:

### Required Practices

- ✅ **Semantic HTML** - Proper landmarks (`<header>`, `<nav>`, `<main>`)
- ✅ **ARIA Labels** - All icon buttons have `aria-label`
- ✅ **Keyboard Navigation** - Full keyboard support via MudBlazor
- ✅ **Focus Management** - Visible focus indicators

### Testing

**Manual Testing:**
1. Navigate with Tab/Shift+Tab
2. Activate with Enter/Space
3. Test with screen reader (NVDA, JAWS, VoiceOver)

**Automated Testing:**
```bash
cd tests/VelocityCredit.Ui.Tests
dotnet test --filter "Category=Accessibility"
```

## 🧪 Testing

### Unit Tests

The library includes bUnit tests for all components:

```bash
cd tests/VelocityCredit.Ui.Tests
dotnet test
```

**Test Coverage:**
- Component rendering
- Authentication state changes
- Theme customization
- Busy state management
- Navigation behavior

## 📦 Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| `Microsoft.AspNetCore.Components.Web` | 10.0.5 | Blazor component model |
| `Microsoft.AspNetCore.Components.Authorization` | 10.0.5 | Authentication/authorization |
| `MudBlazor` | 8.0.0 | Material Design components |
| `VelocityCredit.ApiClient` | - | API client with authentication |
| `VelocityCredit.Contracts` | - | Shared DTOs |

## 🤝 Contributing

When adding new components:

1. **Place in appropriate folder:**
   - `Components/` - Reusable components
   - `Layouts/` - Layout components
   - `Pages/` - Routable pages

2. **Add XML documentation:**
   ```csharp
   /// <summary>
   /// Displays a list of products with pagination.
   /// </summary>
   ```

3. **Follow MudBlazor patterns:**
   - Use MudBlazor components as building blocks
   - Maintain consistent styling
   - Support dark mode

4. **Update inventory:**
   - Add component to this README
   - Include description and usage example

5. **Write tests:**
   - Add bUnit test in `VelocityCredit.Ui.Tests`
   - Test component rendering and interactions

## 🔗 Related Projects

- **[VelocityCredit.Web](../VelocityCredit.Web/README.md)** - Blazor WebAssembly application
- **[VelocityCredit.ApiClient](../VelocityCredit.ApiClient/README.md)** - HTTP client library
- **[VelocityCredit.Api](../VelocityCredit.Api/README.md)** - Backend API

## 📚 Additional Resources

- **[MudBlazor Documentation](https://mudblazor.com/)**
- **[Blazor Documentation](https://learn.microsoft.com/en-us/aspnet/core/blazor/)**
- **[Material Design 3](https://m3.material.io/)**
- **[WCAG 2.2 Guidelines](https://www.w3.org/WAI/WCAG22/quickref/)**

---

**Platform Support**: Blazor Server, WebAssembly, Hybrid  
**Target Framework**: .NET 10.0  
**Version**: 1.0  
**Last Updated**: 2025-01-23  
**Maintainer**: Velocity Credit Development Team

