using VelocityCredit.AdminApiClient.Configuration;
using VelocityCredit.AdminApiClient.Extensions;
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
builder.Services.AddTransient<IPostConfigureOptions<AdminApiClientOptions>, AdminApiClientOptionsPostConfigure>();

// Register Admin API Client with Authentication for Blazor WebAssembly using configuration binding
builder.Services.AddAdminApiClientForWasm(builder.Configuration);

// Add authorization for Blazor
builder.Services.AddAuthorizationCore();

// Register feature management to power client-side feature toggles
builder.Services.AddFeatureManagement();
builder.Services.AddScoped<IClientFeatureService, ClientFeatureService>();

// Add shared UI component services from VelocityCredit.Ui
builder.Services.AddVelocityCreditUi();

await builder.Build().RunAsync();
