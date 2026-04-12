# Phase 4 — .NET 10 Integration Guide

> **Last Updated:** 12 April 2026  
> **Purpose:** Integrate ONNX models and Semantic Kernel into VelocityCredit Clean Architecture  
> **Runtime:** .NET 10.0.5 | ONNX Runtime 1.24.4 | Semantic Kernel 1.74.0

---

## 1. NuGet Packages

Add to `Directory.Packages.props`:

```xml
<!-- AI / ML -->
<PackageVersion Include="Microsoft.ML.OnnxRuntime" Version="1.24.4" />
<PackageVersion Include="Microsoft.SemanticKernel" Version="1.74.0" />
<PackageVersion Include="Microsoft.SemanticKernel.Connectors.OpenAI" Version="1.74.0" />
```

Add to `VelocityCredit.Infrastructure.csproj`:

```xml
<PackageReference Include="Microsoft.ML.OnnxRuntime" />
<PackageReference Include="Microsoft.SemanticKernel" />
<PackageReference Include="Microsoft.SemanticKernel.Connectors.OpenAI" />
```

---

## 2. Clean Architecture Placement

### Current Architecture (from codebase analysis)

```
VelocityCredit.Domain          ← Entities, Enums, ValueObjects (NO AI dependencies)
VelocityCredit.Application     ← Handlers, Abstractions, Validators (interfaces only)
VelocityCredit.Infrastructure  ← Implementations, DI, Persistence (ONNX + SK here)
VelocityCredit.Api             ← Controllers, Middleware
```

### Phase 4 Additions

```
src/VelocityCredit.Application/
├── Abstractions/
│   └── AI/                              ← NEW
│       ├── ICreditScoringService.cs
│       ├── ILoanRecommendationService.cs
│       ├── IAnomalyDetectionService.cs
│       ├── IFinancialHealthService.cs
│       └── IChatbotService.cs
├── AI/                                  ← NEW
│   ├── Queries/
│   │   ├── GetCreditScore/
│   │   │   ├── GetCreditScoreQuery.cs
│   │   │   └── GetCreditScoreQueryHandler.cs
│   │   ├── GetLoanRecommendations/
│   │   │   ├── GetLoanRecommendationsQuery.cs
│   │   │   └── GetLoanRecommendationsQueryHandler.cs
│   │   ├── DetectAnomalies/
│   │   │   ├── DetectAnomaliesQuery.cs
│   │   │   └── DetectAnomaliesQueryHandler.cs
│   │   ├── GetFinancialHealth/
│   │   │   ├── GetFinancialHealthQuery.cs
│   │   │   └── GetFinancialHealthQueryHandler.cs
│   │   └── SendChatMessage/
│   │       ├── SendChatMessageQuery.cs
│   │       └── SendChatMessageQueryHandler.cs
│   └── DTOs/
│       ├── CreditScoringFeatures.cs
│       ├── CreditScoreResult.cs
│       ├── LoanRecommendation.cs
│       ├── FinancialHealthResult.cs
│       └── ChatResponse.cs

src/VelocityCredit.Infrastructure/
├── AI/                                  ← NEW
│   ├── Models/                          ← ONNX model files
│   │   ├── credit_scoring_v1.onnx
│   │   ├── loan_recommendation_v1.onnx
│   │   ├── anomaly_detection_v1.onnx
│   │   ├── financial_health_v1.onnx
│   │   └── model_registry.json
│   ├── OnnxCreditScoringService.cs
│   ├── OnnxLoanRecommendationService.cs
│   ├── OnnxAnomalyDetectionService.cs
│   ├── OnnxFinancialHealthService.cs
│   ├── SemanticKernelChatbotService.cs
│   └── Plugins/
│       ├── LoanProductPlugin.cs
│       ├── EligibilityPlugin.cs
│       ├── FaqPlugin.cs
│       └── EmiCalculatorPlugin.cs
```

---

## 3. DI Registration

### Extension Method (following existing pattern from `DependencyInjection.cs`)

```csharp
// src/VelocityCredit.Infrastructure/DependencyInjection.cs
// Add to existing AddInfrastructure method:

public static IServiceCollection AddInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    services.AddDatabase(configuration);
    services.AddAuthenticationServices(configuration, environment);
    services.AddRepositories();
    services.AddInfrastructureServices();
    services.AddAiServices(configuration, environment);  // ← NEW
    return services;
}

/// <summary>
/// Registers AI/ML services: ONNX models (singleton) and chatbot (scoped).
/// </summary>
private static IServiceCollection AddAiServices(
    this IServiceCollection services,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    // ONNX models — register as SINGLETON (InferenceSession is expensive to create)
    // Following .NET 10 ONNX best practice: load once, reuse for all requests
    services.AddSingleton<ICreditScoringService>(sp =>
    {
        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var config = sp.GetRequiredService<IConfiguration>();
        return new OnnxCreditScoringService(env, config);
    });

    services.AddSingleton<ILoanRecommendationService>(sp =>
    {
        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var config = sp.GetRequiredService<IConfiguration>();
        return new OnnxLoanRecommendationService(env, config);
    });

    services.AddSingleton<IAnomalyDetectionService>(sp =>
    {
        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var config = sp.GetRequiredService<IConfiguration>();
        return new OnnxAnomalyDetectionService(env, config);
    });

    services.AddSingleton<IFinancialHealthService>(sp =>
    {
        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var config = sp.GetRequiredService<IConfiguration>();
        return new OnnxFinancialHealthService(env, config);
    });

    // Chatbot — register as SCOPED (per-request conversation state)
    services.AddOptions<OpenAiOptions>()
        .BindConfiguration("OpenAI")
        .ValidateDataAnnotations()
        .ValidateOnStart();

    services.AddScoped<IChatbotService>(sp =>
    {
        var config = sp.GetRequiredService<IConfiguration>();
        var mediator = sp.GetRequiredService<IMediator>();
        return new SemanticKernelChatbotService(config, mediator);
    });

    return services;
}
```

### OpenAiOptions Class

```csharp
// src/VelocityCredit.Infrastructure/AI/OpenAiOptions.cs
using System.ComponentModel.DataAnnotations;

namespace VelocityCredit.Infrastructure.AI;

/// <summary>
/// Configuration options for OpenAI integration (GPT-5.4-nano chatbot).
/// Bind from "OpenAI" section in configuration.
/// </summary>
public sealed class OpenAiOptions
{
    /// <summary>API key — must come from user-secrets (dev) or secret store (prod). Never appsettings.json.</summary>
    [Required]
    [MinLength(1, ErrorMessage = "OpenAI API key must be provided via user-secrets or environment variable.")]
    public string ApiKey { get; set; } = null!;

    /// <summary>Model name (default: gpt-5.4-nano).</summary>
    public string Model { get; set; } = "gpt-5.4-nano";

    /// <summary>Maximum response tokens.</summary>
    public int MaxTokens { get; set; } = 1024;

    /// <summary>Temperature for response generation (0.0–1.0). Lower = more deterministic.</summary>
    public double Temperature { get; set; } = 0.3;
}
```

### Configuration

**⚠️ Do NOT place the OpenAI API key in `appsettings.json`.** Use .NET user-secrets for development and a secret store (Azure Key Vault, AWS Secrets Manager, etc.) for production.

**Development — .NET User Secrets:**
```bash
# Initialize user secrets for the API project (one-time)
cd src/VelocityCredit.Api
dotnet user-secrets init

# Set the API key (stored in %APPDATA%/Microsoft/UserSecrets, NOT in source control)
dotnet user-secrets set "OpenAI:ApiKey" "sk-your-api-key-here"
```

**Production — Environment Variable:**
```bash
# Set via environment variable (Docker, systemd, Azure App Settings, etc.)
export OpenAI__ApiKey="sk-your-api-key-here"
```

**appsettings.json** (non-secret configuration only):

```json
{
  "OpenAI": {
    "Model": "gpt-5.4-nano",
    "MaxTokens": 1024,
    "Temperature": 0.3
  },
  "AI": {
    "ModelsPath": "AI/Models",
    "CreditScoringModel": "credit_scoring_v1.onnx",
    "LoanRecommendationModel": "loan_recommendation_v1.onnx",
    "AnomalyDetectionModel": "anomaly_detection_v1.onnx",
    "FinancialHealthModel": "financial_health_v1.onnx"
  }
}
```

---

## 4. ONNX Service Implementation (Credit Scoring)

```csharp
// src/VelocityCredit.Infrastructure/AI/OnnxCreditScoringService.cs
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using VelocityCredit.Application.Abstractions.AI;

namespace VelocityCredit.Infrastructure.AI;

/// <summary>
/// ONNX Runtime-based credit scoring service.
/// Registered as Singleton — InferenceSession loads model once at startup.
/// Thread-safe: InferenceSession.Run() is safe for concurrent calls.
/// </summary>
public sealed class OnnxCreditScoringService : ICreditScoringService, IDisposable
{
    private readonly InferenceSession _session;
    private readonly string _inputName;

    public OnnxCreditScoringService(
        IWebHostEnvironment env,
        IConfiguration configuration)
    {
        // Read model path from configuration (AI:ModelsPath + AI:CreditScoringModel)
        var modelsPath = configuration["AI:ModelsPath"] ?? Path.Combine("AI", "Models");
        var modelFileName = configuration["AI:CreditScoringModel"] ?? "credit_scoring_v1.onnx";

        // Prefer AppContext.BaseDirectory for runtime-loaded assets.
        // When publishing, ensure ONNX files are copied to output directory.
        var modelPath = Path.Combine(AppContext.BaseDirectory, modelsPath, modelFileName);

        // Fallback to ContentRootPath for local development setups
        if (!File.Exists(modelPath))
        {
            modelPath = Path.Combine(env.ContentRootPath, modelsPath, modelFileName);
        }

        if (!File.Exists(modelPath))
            throw new FileNotFoundException(
                $"ONNX model not found at '{modelPath}'. " +
                $"Ensure the model file is copied to the output directory " +
                $"or update AI:ModelsPath/AI:CreditScoringModel in configuration.");

        var sessionOptions = new SessionOptions
        {
            InterOpNumThreads = Environment.ProcessorCount,
            IntraOpNumThreads = Environment.ProcessorCount,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };

        _session = new InferenceSession(modelPath, sessionOptions);
        _inputName = _session.InputMetadata.Keys.First();
    }

    public Task<CreditScoreResult> PredictDefaultProbabilityAsync(
        CreditScoringFeatures features,
        CancellationToken cancellationToken = default)
    {
        // Build feature vector (MUST match training column order exactly)
        float[] inputData =
        [
            features.CibilScore / 900f,                          // cibil_norm
            (float)Math.Log1p((double)features.MonthlyIncome),   // log_income
            (float)features.DtiRatio,                             // dti
            (float)features.EmploymentType,                       // emp_type (0-5)
            features.AgeBand,                                     // age_band
            features.HasExistingEmi ? 1f : 0f,                   // has_emi
            (float)features.LoanToIncomeRatio,                    // lti
            features.TenureMonths / 60f,                          // tenure_norm
            (float)features.ProductType,                          // product_type (0-3)
        ];

        var tensor = new DenseTensor<float>(inputData, [1, inputData.Length]);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputName, tensor)
        };

        using var results = _session.Run(inputs);

        // LightGBM ONNX output: "probabilities" is a sequence of maps
        var probOutput = results.First(r => r.Name == "probabilities");
        var probabilities = probOutput
            .AsEnumerable<NamedOnnxValue>()
            .First()
            .AsDictionary<long, float>();

        float defaultProb = probabilities.TryGetValue(1, out var prob) ? prob : 0f;

        string riskCategory = defaultProb switch
        {
            < 0.15f => "Low",
            < 0.35f => "Medium",
            < 0.60f => "High",
            _ => "VeryHigh"
        };

        return Task.FromResult(new CreditScoreResult(
            DefaultProbability: defaultProb,
            RiskCategory: riskCategory,
            FeatureImportance: new Dictionary<string, float>
            {
                ["CIBIL Score"] = inputData[0],
                ["Income"] = inputData[1],
                ["DTI Ratio"] = inputData[2],
            }
        ));
    }

    public void Dispose() => _session.Dispose();
}
```

---

## 5. MediatR Handler Pattern

Following existing patterns from `VelocityCredit.Application/Lending/`:

```csharp
// src/VelocityCredit.Application/AI/Queries/GetCreditScore/GetCreditScoreQuery.cs
using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Queries.GetCreditScore;

public record GetCreditScoreQuery : IRequest<Result<CreditScoreResult>>
{
    public Guid BorrowerId { get; init; }
    public Guid LoanProductId { get; init; }
    public decimal LoanAmount { get; init; }
    public int TenureMonths { get; init; }
    public decimal ProposedEmi { get; init; }
}
```

```csharp
// src/VelocityCredit.Application/AI/Queries/GetCreditScore/GetCreditScoreQueryHandler.cs
using MediatR;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.AI.Queries.GetCreditScore;

public class GetCreditScoreQueryHandler
    : IRequestHandler<GetCreditScoreQuery, Result<CreditScoreResult>>
{
    private readonly ICreditScoringService _scoringService;
    private readonly IUnitOfWork _unitOfWork;

    public GetCreditScoreQueryHandler(
        ICreditScoringService scoringService,
        IUnitOfWork unitOfWork)
    {
        _scoringService = scoringService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CreditScoreResult>> Handle(
        GetCreditScoreQuery request,
        CancellationToken cancellationToken)
    {
        var borrower = await _unitOfWork.Borrowers
            .GetByIdAsync(request.BorrowerId, cancellationToken);

        if (borrower is null)
            return Result<CreditScoreResult>.Failure("Borrower not found.");

        if (!borrower.CibilScore.HasValue)
            return Result<CreditScoreResult>.Failure(
                "CIBIL score is not available. Please complete bureau check first.");

        var product = await _unitOfWork.LoanProducts
            .GetByIdAsync(request.LoanProductId, cancellationToken);

        var features = new CreditScoringFeatures(
            CibilScore: borrower.CibilScore.Value,
            MonthlyIncome: borrower.MonthlyIncome,
            DtiRatio: borrower.MonthlyIncome > 0
                ? (borrower.ExistingEmiAmount + request.ProposedEmi) / borrower.MonthlyIncome
                : 1.0m,
            EmploymentType: borrower.EmploymentType,
            AgeBand: CategorizeAge(borrower.GetAge()),
            HasExistingEmi: borrower.ExistingEmiAmount > 0,
            LoanToIncomeRatio: borrower.MonthlyIncome > 0
                ? request.LoanAmount / (borrower.MonthlyIncome * 12)
                : 10.0m,
            TenureMonths: request.TenureMonths,
            ProductType: product?.Type ?? LoanProductType.Personal
        );

        var result = await _scoringService.PredictDefaultProbabilityAsync(
            features, cancellationToken);

        return Result<CreditScoreResult>.Success(result);
    }

    private static int CategorizeAge(int age) => age switch
    {
        < 26 => 0,   // 18-25
        < 36 => 1,   // 26-35
        < 46 => 2,   // 36-45
        < 56 => 3,   // 46-55
        _ => 4        // 56-65
    };
}
```

---

## 6. API Controller

```csharp
// src/VelocityCredit.Api/Controllers/v1/AiController.cs
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers.v1;

[ApiController]
[Route("api/v{version:apiVersion}/ai")]
[ApiVersion("1.0")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly IMediator _mediator;

    public AiController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Get AI-powered credit score for a borrower's loan application.
    /// </summary>
    [HttpPost("credit-score")]
    public async Task<IActionResult> GetCreditScore(
        [FromBody] GetCreditScoreRequest request,
        CancellationToken ct)
    {
        var query = new GetCreditScoreQuery
        {
            BorrowerId = request.BorrowerId,
            LoanProductId = request.LoanProductId,
            LoanAmount = request.LoanAmount,
            TenureMonths = request.TenureMonths,
            ProposedEmi = request.ProposedEmi
        };

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(new { success = true, data = result.Value })
            : BadRequest(new { success = false, message = result.Error });
    }

    /// <summary>
    /// Get AI-powered loan product recommendations for a borrower.
    /// </summary>
    [HttpGet("recommendations/{borrowerId:guid}")]
    public async Task<IActionResult> GetRecommendations(
        Guid borrowerId, CancellationToken ct)
    {
        var query = new GetLoanRecommendationsQuery { BorrowerId = borrowerId };
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(new { success = true, data = result.Value })
            : BadRequest(new { success = false, message = result.Error });
    }

    /// <summary>
    /// Send a message to the AI chatbot.
    /// </summary>
    [HttpPost("chat")]
    public async Task<IActionResult> Chat(
        [FromBody] ChatRequest request,
        CancellationToken ct)
    {
        var userId = User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        var query = new SendChatMessageQuery
        {
            UserId = userId!,
            Message = request.Message,
            ConversationHistory = request.History
        };

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(new { success = true, data = result.Value })
            : BadRequest(new { success = false, message = result.Error });
    }

    /// <summary>
    /// Get financial health assessment for a borrower.
    /// </summary>
    [HttpGet("financial-health/{borrowerId:guid}")]
    public async Task<IActionResult> GetFinancialHealth(
        Guid borrowerId, CancellationToken ct)
    {
        var query = new GetFinancialHealthQuery { BorrowerId = borrowerId };
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(new { success = true, data = result.Value })
            : BadRequest(new { success = false, message = result.Error });
    }
}
```

---

## 7. IUnitOfWork Extension

Following the existing pattern (`IUnitOfWork.cs:40-65`):

```csharp
// Add to IUnitOfWork.cs after "Phase 2: Lending" section:

// ── Phase 4: AI ───────────────────────────────────────────────────────────

/// <summary>Gets the credit assessment repository.</summary>
ICreditAssessmentRepository CreditAssessments { get; }
```

---

## 8. Testing

### Unit Tests

```csharp
// tests/VelocityCredit.UnitTests/Infrastructure/AI/OnnxCreditScoringServiceTests.cs
public class OnnxCreditScoringServiceTests
{
    [Fact]
    public async Task PredictDefaultProbability_ValidFeatures_ReturnsResult()
    {
        // Arrange: Mock service or use test ONNX model
        var features = new CreditScoringFeatures(
            CibilScore: 750,
            MonthlyIncome: 80000m,
            DtiRatio: 0.35m,
            EmploymentType: EmploymentType.Salaried,
            AgeBand: 2,
            HasExistingEmi: true,
            LoanToIncomeRatio: 0.5m,
            TenureMonths: 24,
            ProductType: LoanProductType.Personal
        );

        // Act
        var result = await _service.PredictDefaultProbabilityAsync(features);

        // Assert
        result.DefaultProbability.Should().BeInRange(0f, 1f);
        result.RiskCategory.Should().BeOneOf("Low", "Medium", "High", "VeryHigh");
    }
}
```

### Integration Tests

```csharp
// tests/VelocityCredit.IntegrationTests/AI/CreditScoringIntegrationTests.cs
public class CreditScoringIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task PostCreditScore_AuthenticatedUser_ReturnsScore()
    {
        // Arrange: Create borrower via API, get auth token
        // Act: POST /api/v1/ai/credit-score
        // Assert: 200 OK with valid credit score result
    }
}
```

---

## 9. Performance Considerations

### ONNX Session Best Practices for .NET 10

1. **Singleton InferenceSession** — load once, never per-request
2. **Thread-safe inference** — `InferenceSession.Run()` is thread-safe
3. **Pre-allocated tensors** — reuse `DenseTensor<float>` where possible
4. **Session options tuning:**
   ```csharp
   var options = new SessionOptions
   {
       InterOpNumThreads = Environment.ProcessorCount,
       IntraOpNumThreads = Environment.ProcessorCount,
       GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
       ExecutionMode = ExecutionMode.ORT_SEQUENTIAL  // for small models
   };
   ```
5. **Model file embedded** — include `.onnx` files in output with:
   ```xml
   <ItemGroup>
     <None Include="AI\Models\*.onnx" CopyToOutputDirectory="PreserveNewest" />
   </ItemGroup>
   ```

### Latency Targets

| Service | Expected P50 | Expected P99 | Notes |
|---------|-------------|-------------|-------|
| Credit Scoring | <5ms | <15ms | Single borrower, ~10 features |
| Loan Recommendation | <5ms | <15ms | Single borrower, 4-class output |
| Anomaly Detection | <10ms | <30ms | Batch of ~30 transactions |
| Financial Health | <5ms | <15ms | Single borrower aggregate |
| Chatbot | 500ms–2s | 3s | GPT-5.4-nano API latency |
