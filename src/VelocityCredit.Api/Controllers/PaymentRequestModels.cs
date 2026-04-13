using System.ComponentModel.DataAnnotations;

namespace VelocityCredit.Api.Controllers;

/// <summary>Request to create a Razorpay order for an EMI payment.</summary>
public sealed record CreatePaymentOrderRequest
{
    [Required]
    public Guid LoanId { get; init; }

    [Required]
    public Guid EmiId { get; init; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; init; }
}

/// <summary>Request to verify a Razorpay payment signature after client-side checkout.</summary>
public sealed record VerifyPaymentRequest
{
    [Required]
    public string RazorpayOrderId { get; init; } = string.Empty;

    [Required]
    public string RazorpayPaymentId { get; init; } = string.Empty;

    [Required]
    public string RazorpaySignature { get; init; } = string.Empty;
}

/// <summary>Request to create a Razorpay order for loan foreclosure.</summary>
public sealed record CreateForeclosureOrderRequest
{
    [Required]
    public Guid LoanId { get; init; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; init; }
}

/// <summary>Request to complete a foreclosure payment after Razorpay checkout.</summary>
public sealed record CompleteForeclosureRequest
{
    [Required]
    public Guid LoanId { get; init; }

    [Required]
    public string RazorpayPaymentId { get; init; } = string.Empty;

    [Required]
    public string RazorpaySignature { get; init; } = string.Empty;
}
