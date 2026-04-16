using VelocityCredit.AdminApiClient.Configuration;
using VelocityCredit.AdminApiClient.Extensions;
using VelocityCredit.ApiClient.Configuration;
using VelocityCredit.ApiClient.Extensions;
using VelocityCredit.Ui;
using VelocityCredit.Ui.Services;
using VelocityCredit.AdminWeb;
using VelocityCredit.AdminWeb.Configuration;
using VelocityCredit.AdminWeb.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Register strongly-typed options and enable post-configuration fallbacks for Aspire service discovery
builder.Services.AddTransient<IPostConfigureOptions<AdminApiClientOptions>, VelocityCredit.AdminWeb.Configuration.AdminApiClientOptionsPostConfigure>();
builder.Services.AddTransient<IPostConfigureOptions<ApiClientOptions>, VelocityCredit.AdminWeb.Configuration.ApiClientOptionsPostConfigure>();

// Register the regular API Client for WASM — provides the shared authentication infrastructure
// (IAuthenticationService, IAuthenticationApiClient, ITokenStorage, AuthenticationMessageHandler,
// AuthenticationStateProvider, etc.) required by the VelocityCredit.Ui shared components and
// reused by VelocityCredit.AdminApiClient. Auth endpoints live on the main API, not the Admin API.
builder.Services.AddApiClientForWasm(builder.Configuration);

// Register the Admin API typed HTTP clients. This reuses the authentication infrastructure
// registered above — it does NOT re-register ITokenStorage, AuthenticationMessageHandler, or
// AuthenticationStateProvider, so there are no DI conflicts between the two libraries.
builder.Services.AddAdminApiClientForWasm(builder.Configuration);

// Add authorization for Blazor
builder.Services.AddAuthorizationCore();

// Register feature management to power client-side feature toggles
builder.Services.AddFeatureManagement();
builder.Services.AddScoped<IClientFeatureService, ClientFeatureService>();

// Add shared UI component services from VelocityCredit.Ui
builder.Services.AddVelocityCreditUi();

await builder.Build().RunAsync();
