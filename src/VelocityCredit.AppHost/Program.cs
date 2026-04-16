using VelocityCredit.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// ============================================
// DATABASE CONFIGURATION TOGGLE
// ============================================
// Configure via environment variable or default to Docker
// Set VELOCITYCREDIT_USE_LOCAL_DB=true to use local SQL Server
var useLocalDatabase = builder.Configuration["VELOCITYCREDIT_USE_LOCAL_DB"]?.Equals("true", StringComparison.OrdinalIgnoreCase) ?? false;
var useDockerDatabase = !useLocalDatabase;

// ============================================

if (useDockerDatabase)
{
    // Using Docker SQL Server with persistent volume
    var sql = builder.AddSqlServer("sql").WithDataVolume()
        .AddDatabase("velocitycreditdb");

    // Main API
    var api = builder.AddProject<Projects.VelocityCredit_Api>("api")
        .WithReference(sql)  // This injects the Docker connection string
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithExternalHttpEndpoints()
        .WithScalar();

    // Admin API - shares the same database
    var adminApi = builder.AddProject<Projects.VelocityCredit_AdminApi>("admin-api")
        .WithReference(sql)  // Share the same database with main API
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithExternalHttpEndpoints()
        .WithScalar();

    // Blazor WebAssembly - references the API
    var web = builder.AddProject<Projects.VelocityCredit_Web>("web")
        .WithReference(api)  // This configures the API URL for the Web app
        .WithExternalHttpEndpoints();

    // Admin Blazor WebAssembly - references both Admin API and regular API
    // (regular API provides authentication endpoints used by shared UI components)
    var adminWeb = builder.AddProject<Projects.VelocityCredit_AdminWeb>("admin-web")
        .WithReference(adminApi)  // This configures the Admin API URL for the Admin Web app
        .WithReference(api)       // This configures the regular API URL for auth (login/register/logout)
        .WithExternalHttpEndpoints();
}
else
{
    // Using local SQL Server (connection string from appsettings.Development.json)

    // Main API
    var api = builder.AddProject<Projects.VelocityCredit_Api>("api")
        // No .WithReference(sql) - API will use connection string from appsettings.Development.json
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithExternalHttpEndpoints()
        .WithScalar();

    // Admin API
    var adminApi = builder.AddProject<Projects.VelocityCredit_AdminApi>("admin-api")
        // No .WithReference(sql) - Admin API will use connection string from appsettings.Development.json
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithExternalHttpEndpoints()
        .WithScalar();

    // Blazor WebAssembly - references the API
    var web = builder.AddProject<Projects.VelocityCredit_Web>("web")
        .WithReference(api)  // This configures the API URL for the Web app
        .WithExternalHttpEndpoints();

    // Admin Blazor WebAssembly - references both Admin API and regular API
    // (regular API provides authentication endpoints used by shared UI components)
    var adminWeb = builder.AddProject<Projects.VelocityCredit_AdminWeb>("admin-web")
        .WithReference(adminApi)  // This configures the Admin API URL for the Admin Web app
        .WithReference(api)       // This configures the regular API URL for auth (login/register/logout)
        .WithExternalHttpEndpoints();
}

builder.Build().Run();
