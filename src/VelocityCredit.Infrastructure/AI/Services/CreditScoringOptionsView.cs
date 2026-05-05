using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// Adapts <see cref="IOptionsMonitor{TOptions}"/> of
/// <see cref="CreditScoringOptions"/> to the layer-pure
/// <see cref="ICreditScoringOptionsView"/>. Keeps the Application layer
/// free of any Infrastructure type while letting handlers read
/// <c>CibilBlendWeight</c> at request time. See Issue #3.
/// </summary>
public sealed class CreditScoringOptionsView : ICreditScoringOptionsView
{
    private readonly IOptionsMonitor<AiOptions> _monitor;

    public CreditScoringOptionsView(IOptionsMonitor<AiOptions> monitor)
    {
        _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
    }

    public CreditScoringOptionsSnapshot Snapshot
    {
        get
        {
            var weight = _monitor.CurrentValue.CreditScoring.CibilBlendWeight;

            // Defensive clamp: misconfigurations must not produce
            // out-of-range probabilities downstream.
            if (weight < 0m) weight = 0m;
            else if (weight > 1m) weight = 1m;

            return new CreditScoringOptionsSnapshot(CibilBlendWeight: weight);
        }
    }
}
