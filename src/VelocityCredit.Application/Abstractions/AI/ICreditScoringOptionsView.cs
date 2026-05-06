namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// Layer-pure projection of the running credit-scoring configuration.
/// Implemented in <c>VelocityCredit.Infrastructure</c> on top of
/// <c>IOptionsMonitor&lt;CreditScoringOptions&gt;</c>; lets Application
/// handlers read the post-hoc CIBIL blend weight without taking a
/// dependency on Infrastructure-owned option types.
/// </summary>
/// <remarks>
/// See Issue #3 / the Phase 4.1 training notebook
/// (<c>docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_1_Credit_Scoring_Model_Training.ipynb</c>):
/// CIBIL is intentionally excluded from the model's feature vector to
/// prevent training-time data leakage. The trainer's stated intent is that
/// the customer-facing Velocity Score is computed by combining the model's
/// default-probability output with the CIBIL bureau score externally —
/// that combination step is owned by the Application layer.
/// </remarks>
public interface ICreditScoringOptionsView
{
    /// <summary>Snapshot of the current options. Cheap to call; never null.</summary>
    CreditScoringOptionsSnapshot Snapshot { get; }
}

/// <summary>
/// Immutable record exposing the safe-to-display members of the
/// credit-scoring options.
/// </summary>
/// <param name="CibilBlendWeight">
/// Weight (0.0–1.0) given to the CIBIL-implied prior when blending with
/// the LightGBM model's default probability. The combined probability is
/// <c>(1 - w) · model_p + w · clamp((900 - cibil) / 600, 0, 1)</c>.
/// 0 = ignore CIBIL (model-only); 1 = ignore the model (CIBIL-only).
/// Default 0.5 keeps both signals balanced.
/// </param>
public sealed record CreditScoringOptionsSnapshot(
    decimal CibilBlendWeight);
