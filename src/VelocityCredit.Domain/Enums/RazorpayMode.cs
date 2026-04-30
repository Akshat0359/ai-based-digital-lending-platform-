namespace VelocityCredit.Domain.Enums;

/// <summary>
/// The operating mode of the Razorpay integration. Selected via configuration
/// (<c>Razorpay:Mode</c>) and used to drive every behaviour difference between
/// offline tests, sandbox/test mode, and production live mode.
/// </summary>
/// <remarks>
/// Defined in <c>docs/PhasePlans/RazorpayCompletion/01-OVERVIEW_AND_DOMAIN.md</c> §2.1, §5.
/// </remarks>
public enum RazorpayMode
{
    /// <summary>In-process test double; no network calls. Used by unit tests and offline demos.</summary>
    Mock = 0,

    /// <summary>Razorpay Test Mode — real API at <c>https://api.razorpay.com/v1/</c> with <c>rzp_test_*</c> keys.</summary>
    Sandbox = 1,

    /// <summary>Razorpay live production — real money moves; <c>rzp_live_*</c> keys required.</summary>
    Live = 2,
}
