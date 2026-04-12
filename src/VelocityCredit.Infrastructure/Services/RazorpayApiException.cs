namespace VelocityCredit.Infrastructure.Services;

public class RazorpayApiException : Exception
{
    public string Code { get; }
    public string Description { get; }
    public string? Field { get; }

    public RazorpayApiException(string code, string description, string? field = null)
        : base($"Razorpay error [{code}]: {description}" + (field != null ? $" (field: {field})" : ""))
    {
        Code = code;
        Description = description;
        Field = field;
    }
}
