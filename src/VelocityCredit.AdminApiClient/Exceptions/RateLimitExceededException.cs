namespace VelocityCredit.AdminApiClient.Exceptions;

/// <summary>
/// Exception thrown when a rate limit is exceeded (HTTP 429 Too Many Requests).
/// Examples: dashboard refresh throttled, audit log export rate limited.
/// </summary>
public sealed class RateLimitExceededException : ApiClientException
{
    /// <summary>
    /// Gets the number of seconds until the next request is allowed, if provided
    /// by the API via the Retry-After header.
    /// </summary>
    public int? RetryAfterSeconds { get; }

    /// <summary>
    /// Gets the error code from the API response, if available.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RateLimitExceededException"/> class.
    /// </summary>
    public RateLimitExceededException(
        string message,
        int? retryAfterSeconds = null,
        string? errorCode = null,
        IEnumerable<string>? errors = null)
        : base(message, 429, errors)
    {
        RetryAfterSeconds = retryAfterSeconds;
        ErrorCode = errorCode;
    }
}
