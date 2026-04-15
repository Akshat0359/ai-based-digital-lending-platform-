namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Provides the current request's correlation ID for audit log linking.
/// </summary>
public interface ICorrelationIdProvider
{
    /// <summary>Gets the correlation ID for the current request.</summary>
    Guid CorrelationId { get; }
}
