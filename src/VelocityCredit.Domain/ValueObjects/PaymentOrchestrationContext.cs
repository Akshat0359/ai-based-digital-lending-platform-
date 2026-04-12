namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Tracks correlation, current step, and audit trail for a payment flow.
/// Passed through the RecordEmiPaymentCommandHandler pipeline.
/// Serialised to JSON and stored in Payment.OrchestrationAudit.
/// </summary>
public sealed record PaymentOrchestrationContext
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();
    public string CurrentStep { get; private set; } = "Initialised";
    public Dictionary<string, object> Attributes { get; } = new();
    public List<AuditEntry> AuditTrail { get; } = new();

    /// <summary>Advances the pipeline to the next step, recording the transition.</summary>
    public void AdvanceTo(string step)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(step);
        CurrentStep = step;
        AuditTrail.Add(new AuditEntry(step, DateTimeOffset.UtcNow));
    }

    /// <summary>Stores a named attribute in the context for cross-step data sharing.</summary>
    public void SetAttribute(string key, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        Attributes[key] = value;
    }

    /// <summary>Retrieves a typed attribute, or default if missing or wrong type.</summary>
    public T? GetAttribute<T>(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return Attributes.TryGetValue(key, out var val) && val is T typed ? typed : default;
    }
}

/// <summary>Immutable audit entry recording a pipeline step and its timestamp.</summary>
public record AuditEntry(string Step, DateTimeOffset Timestamp);
