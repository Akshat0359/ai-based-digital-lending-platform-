namespace VelocityCredit.AdminApiClient.Exceptions;

/// <summary>
/// Exception thrown when a resource conflict occurs (HTTP 409 Conflict).
/// Examples: reconciliation already in progress, item already resolved,
/// application already assigned to the specified reviewer.
/// </summary>
public sealed class ConflictException : ApiClientException
{
    /// <summary>
    /// Gets the error code from the API response, if available.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConflictException"/> class.
    /// </summary>
    public ConflictException(string message, string? errorCode = null, IEnumerable<string>? errors = null)
        : base(message, 409, errors)
    {
        ErrorCode = errorCode;
    }
}
