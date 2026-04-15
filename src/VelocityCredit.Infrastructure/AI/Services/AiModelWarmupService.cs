using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Security;

namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// Hosted service that pre-warms ONNX model sessions at startup.
/// Runs model integrity verification first, then executes a dummy inference
/// on each model to warm JIT compilation and reduce first-request latency.
/// </summary>
public sealed class AiModelWarmupService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AiModelWarmupService> _logger;

    public AiModelWarmupService(
        IServiceProvider serviceProvider,
        ILogger<AiModelWarmupService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var totalStopwatch = Stopwatch.StartNew();

        _logger.LogInformation("AI model warmup starting");

        // Step 1: Verify model integrity — fail fast if any model is tampered/corrupt
        var verifyStopwatch = Stopwatch.StartNew();
        var verifier = _serviceProvider.GetRequiredService<ModelIntegrityVerifier>();
        verifier.VerifyAllModels();
        verifyStopwatch.Stop();

        _logger.LogInformation(
            "Model integrity verification completed in {ElapsedMs}ms",
            verifyStopwatch.ElapsedMilliseconds);

        // Step 2: Warm each ONNX model with a dummy inference
        await WarmCreditScoringAsync(cancellationToken);
        await WarmLoanRecommendationAsync(cancellationToken);
        await WarmAnomalyDetectionAsync(cancellationToken);
        await WarmFinancialHealthAsync(cancellationToken);

        totalStopwatch.Stop();

        _logger.LogInformation(
            "AI model warmup completed in {ElapsedMs}ms",
            totalStopwatch.ElapsedMilliseconds);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task WarmCreditScoringAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var service = _serviceProvider.GetRequiredService<ICreditScoringService>();
            var dummyFeatures = new CreditScoringFeatures(
                MonthlyIncome: 50_000m,
                EmploymentTenureYears: 5,
                DtiRatio: 0.25m,
                Age: 35,
                HasExistingEmi: false,
                TimesPastDue30: 0,
                TimesPastDue60: 0,
                TimesDelinquent: 0,
                ActiveTradeLines: 5,
                TotalTradeLines: 8,
                UnsecuredTradeLines: 2,
                SecuredTradeLines: 3,
                CreditProductTypeCount: 3,
                TotalEnquiries: 2,
                EducationLevel: 2,
                MaritalStatus: 1,
                Gender: 0);

            await service.PredictDefaultProbabilityAsync(dummyFeatures, cancellationToken);

            _logger.LogInformation(
                "Credit scoring model warmed in {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Credit scoring model warmup failed");
        }
    }

    private async Task WarmLoanRecommendationAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var service = _serviceProvider.GetRequiredService<ILoanRecommendationService>();
            var dummyFeatures = new LoanRecommendationFeatures(
                CibilNormalized: 750f / 900f,
                LogIncome: MathF.Log(1 + 50_000f),
                DtiRatio: 0.3f,
                EmploymentType: 1,
                LoanToIncome: 0.5f,
                InterestRate: 12.5f,
                GradeEncoded: 3f,
                HasExistingDebt: 0);

            await service.RecommendAsync(dummyFeatures, cancellationToken);

            _logger.LogInformation(
                "Loan recommendation model warmed in {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Loan recommendation model warmup failed");
        }
    }

    private async Task WarmAnomalyDetectionAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var service = _serviceProvider.GetRequiredService<IAnomalyDetectionService>();
            var dummyTransactions = new List<TransactionFeatures>
            {
                new(
                    Amount: 2500m,
                    AmountZScore: 0.3f,
                    Hour: 14,
                    DayOfWeek: 2,
                    IsNight: false,
                    TransactionCount24h: 3,
                    ChannelEncoded: 0,
                    DaysSinceFirstTransaction: 365)
            };

            await service.DetectAnomaliesAsync(dummyTransactions, cancellationToken);

            _logger.LogInformation(
                "Anomaly detection model warmed in {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Anomaly detection model warmup failed");
        }
    }

    private async Task WarmFinancialHealthAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var service = _serviceProvider.GetRequiredService<IFinancialHealthService>();
            var dummyFeatures = new FinancialHealthFeatures(
                CreditUtilization: 0.2f,
                Age: 40,
                DebtToIncomeRatio: 0.15f,
                MonthlyIncome: 80_000f,
                OpenCreditLines: 5,
                RealEstateLoans: 1,
                Dependents: 1,
                PastDue30_59: 0,
                PastDue60_89: 0,
                PastDue90Plus: 0);

            await service.ClassifyHealthAsync(dummyFeatures, cancellationToken);

            _logger.LogInformation(
                "Financial health model warmed in {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Financial health model warmup failed");
        }
    }
}
