using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.AdminApi.Middleware;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Infrastructure;
using VelocityCredit.Infrastructure.Persistence;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add service defaults for Aspire (telemetry, health checks, service discovery)
builder.AddServiceDefaults();

// ✅ Configure CORS for Admin Blazor WebAssembly
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowBlazorWasm", policy =>
        {
            policy.AllowAnyOrigin() // Allow any origin in development
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        });
    });
}

// Add services to the container.
builder.Services.AddHttpContextAccessor();

// ✅ Use Infrastructure DependencyInjection extension
// This registers:
// - Database (ApplicationDbContext)
// - JWT Authentication (JwtTokenService, JwtOptions, JWT Bearer middleware)
// - Repositories (UserRepository, RoleRepository, UserRoleRepository, etc.)
// - Infrastructure Services (ICurrentUser, ITimeProvider, IPasswordHasher, etc.)
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment, enableBackgroundJobs: false);

// Add MediatR with behaviors
// Pipeline order: Validation → Idempotency → Transaction → AdminAudit → Performance → Handler
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(VelocityCredit.Application.AssemblyReference).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(IdempotencyBehavior<,>));
    cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
    cfg.AddOpenBehavior(typeof(AdminAuditBehaviour<,>));
    cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
});

// Add FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(VelocityCredit.Application.AssemblyReference).Assembly);

// ✅ Configure Admin Authorization with custom policies and handlers
builder.Services.AddAdminAuthorizationHandlers();
builder.Services.AddAuthorization(options =>
{
    options.ConfigureAdminPolicies();
});

// Add API Versioning
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
});

// Add Health Checks
var connectionString = builder.Configuration.GetConnectionString("velocitycreditdb")
    ?? builder.Configuration.GetConnectionString("Sql")
    ?? throw new InvalidOperationException("Database connection string not configured");

builder.Services.AddHealthChecks()
    .AddSqlServer(
        connectionString,
        healthQuery: "SELECT 1;",
        name: "sql-server",
        failureStatus: HealthStatus.Unhealthy,
        tags: new[] { "db", "sql", "sqlserver" });

// Phase 04 §27.6b — global admin rate limiting. Each admin gets their own
// token-bucket so a runaway script (or compromised token) can't pummel the
// admin surface. The webhook intake lives on the borrower API, not here, so
// this limiter does NOT cover Razorpay webhooks. Tunable via
// "RateLimiting:Admin:*" if Ops needs to tighten/loosen at runtime.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    var perMinute = builder.Configuration.GetValue<int?>("RateLimiting:Admin:PermitsPerMinute") ?? 120;
    var burst = builder.Configuration.GetValue<int?>("RateLimiting:Admin:BurstCapacity") ?? 30;

    // Apply token-bucket per admin (subject claim). Anonymous traffic shares
    // the "anon" partition so an unauthenticated flood is still bounded.
    options.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(
        httpContext =>
        {
            // Skip health endpoints — operators should be able to probe even
            // under load — and the OpenAPI doc endpoint.
            var path = httpContext.Request.Path.Value ?? string.Empty;
            if (path.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/openapi", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/scalar", StringComparison.OrdinalIgnoreCase))
            {
                return System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("noop");
            }

            var partitionKey = httpContext.User?.FindFirst(
                System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anon";

            return System.Threading.RateLimiting.RateLimitPartition.GetTokenBucketLimiter(
                partitionKey,
                _ => new System.Threading.RateLimiting.TokenBucketRateLimiterOptions
                {
                    TokenLimit = burst,
                    QueueLimit = 0,
                    // Replenish every 10 s so that PermitsPerMinute values
                    // that don't divide cleanly by 60 (e.g. 100 → would
                    // truncate to 1 token/s = 60/min under a 1 s period)
                    // are still honoured. With a 10 s period:
                    //   tokensPerPeriod = ceil(perMinute / 6) → 100/min
                    //   replenishes ~17 every 10 s ≈ 102/min ≥ requested.
                    // We round up rather than down so admins never receive
                    // *less* than the configured rate. This is the
                    // conventional behaviour for token-bucket limits and
                    // matches what AspNetCore.RateLimiting samples use.
                    ReplenishmentPeriod = TimeSpan.FromSeconds(10),
                    TokensPerPeriod = Math.Max(1, (int)Math.Ceiling(perMinute / 6.0)),
                    AutoReplenishment = true,
                });
        });
});

builder.Services.AddControllers();

// ✅ Configure OpenAPI with comprehensive documentation
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Info = new()
        {
            Title = "Velocity Credit Admin API",
            Version = "v1",
            Description = """
                ## Velocity Credit Admin API
                
                Administrative API for managing users, roles, and system configuration.
                
                ### Features
                - 🔐 **JWT Authentication** - Secure token-based authentication
                - 👥 **User Management** - Create, read, update, and delete users
                - 🎭 **Role Management** - Manage system roles and permissions
                - 🔗 **Role Assignment** - Assign and remove roles from users
                - 🚀 **System Initialization** - Bootstrap system with roles and super admin
                - 🛡️ **Security Restrictions** - Role-based access control with privilege escalation protection
                
                ### Security
                All endpoints require JWT authentication. Include the token in the `Authorization` header:
                ```
                Authorization: Bearer <your-jwt-token>
                ```
                
                ### Role Hierarchy
                - **SuperAdmin** - Full system access, can manage all users and roles
                - **Administrator** - Can manage users and assign non-privileged roles
                - **Manager** - Can view users and roles, limited management capabilities
                - **User** - Standard user access
                - **Guest** - Read-only access
                
                ### Important Notes
                - SuperAdmin role can only be assigned by another SuperAdmin
                - Administrator role can only be assigned by SuperAdmin
                - Cannot delete the last SuperAdmin in the system
                - Cannot remove your own privileged roles (SuperAdmin/Administrator)
                
                ### Getting Started
                1. Initialize the system using `/api/v1/admin/initialization/initialize`
                2. Authenticate to get a JWT token
                3. Use the token to access protected endpoints
                
                For detailed documentation, visit: [Admin API Documentation](https://github.com/chethandvg/velocity_credit/tree/main/docs)
                """,
            Contact = new()
            {
                Name = "Velocity Credit API Support",
                Email = "support@velocitycredit.com",
                Url = new Uri("https://github.com/chethandvg/velocity_credit")
            },
            License = new()
            {
                Name = "MIT License",
                Url = new Uri("https://opensource.org/licenses/MIT")
            }
        };

        // Add security scheme for JWT Bearer token
        document.Components ??= new();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = """
                    JWT Authorization header using the Bearer scheme.
                    
                    Enter your JWT token in the text input below.
                    
                    Example: "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
                    
                    Note: Do NOT include the "Bearer " prefix - it will be added automatically.
                    """
            }
        };

        // Apply security requirement globally
        document.Security = new List<OpenApiSecurityRequirement>
        {
            new()
            {
                [new OpenApiSecuritySchemeReference("Bearer")] = new List<string>()
            }
        };

        // Add server information
        document.Servers = new List<OpenApiServer>
        {
            new() { Url = "https://localhost:7290", Description = "Local Development (HTTPS)" },
            new() { Url = "http://localhost:5290", Description = "Local Development (HTTP)" }
        };

        // Add tags with descriptions
        document.Tags = new HashSet<OpenApiTag>
        {
            new()
            {
                Name = "Initialization",
                Description = "System initialization and setup endpoints. Used for bootstrapping the application."
            },
            new()
            {
                Name = "Users",
                Description = "User management operations. Create, read, update, and delete users. **Requires Admin access.**"
            },
            new()
            {
                Name = "Roles",
                Description = "Role management operations. Create, read, update, and delete roles. **Requires Admin access.**"
            },
            new()
            {
                Name = "UserRoles",
                Description = "User-role assignment operations. Assign and remove roles from users. **Security restrictions apply.**"
            },
            new()
            {
                Name = "RolePermissions",
                Description = "Role permission operations. View, grant, and revoke permissions from roles. **SuperAdmin required for writes.**"
            },
            new()
            {
                Name = "UserPermissions",
                Description = "Direct user permission operations. Audit and manage user-specific grants. **SuperAdmin required for writes.**"
            },
            new()
            {
                Name = "Permissions",
                Description = "Permission catalog endpoints. Retrieve available permissions for UI dropdowns and audits."
            },
            new()
            {
                Name = "Health",
                Description = "Health check endpoints for monitoring application status."
            }
        };

        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Add Global Exception Handler - Must be first in pipeline
app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.Title = "Velocity Credit Admin API";
        options.WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
        options.Theme = ScalarTheme.Purple;
        options.ShowSidebar = true;
        options.DarkMode = false;
    });
}

app.UseHttpsRedirection();

// ✅ Enable CORS - Must be before Authentication/Authorization
if (app.Environment.IsDevelopment())
{
    app.UseCors("AllowBlazorWasm");
}

// Authentication & Authorization Middleware (ORDER MATTERS!)
app.UseAuthentication(); // First: Identify who you are
// Phase 04 §27.6 — admin token-bucket runs BEFORE authorization so anonymous
// traffic (missing/invalid bearer, unknown principals) is throttled too. If
// we placed it after UseAuthorization, the limiter would only see requests
// that already passed auth, which defeats the abuse-bounding intent.
app.UseRateLimiter();
app.UseAuthorization();  // Second: Check what you can do

app.MapControllers();

// Map health check endpoints
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.ToString(),
                exception = e.Value.Exception?.Message,
                data = e.Value.Data
            }),
            totalDuration = report.TotalDuration.ToString()
        };
        await context.Response.WriteAsJsonAsync(response);
    }
}).WithTags("Health");

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).WithTags("Health");

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false // Only checks that the app is running
}).WithTags("Health");

// Phase 04 §30.4 — Razorpay surface readiness. Returns the same verbose JSON
// shape as /health so operators can spot mode mismatches and credential
// failures at a glance.
app.MapHealthChecks("/health/razorpay", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("razorpay"),
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.ToString(),
                exception = e.Value.Exception?.Message,
                data = e.Value.Data
            }),
            totalDuration = report.TotalDuration.ToString()
        };
        await context.Response.WriteAsJsonAsync(response);
    }
}).WithTags("Health");
// AI readiness — ONNX integrity, OpenAI key, Semantic Kernel build.
// Same shape as /health so testers/Aspire can tell at a glance whether AI
// endpoints will succeed from the Admin surface too.
app.MapHealthChecks("/health/ai", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ai-readiness"),
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.ToString(),
                exception = e.Value.Exception?.Message,
                data = e.Value.Data
            }),
            totalDuration = report.TotalDuration.ToString()
        };
        await context.Response.WriteAsJsonAsync(response);
    }
}).WithTags("Health");

app.MapDefaultEndpoints();

app.Run();
