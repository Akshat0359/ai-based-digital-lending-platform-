using System.Text.Json.Serialization;

namespace VelocityCredit.Infrastructure.AI.Security;

/// <summary>
/// Represents a single model entry from model_registry.json.
/// Only the fields required for integrity verification are deserialized.
/// </summary>
internal sealed class ModelRegistryEntry
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("fileName")]
    public string FileName { get; init; } = string.Empty;

    [JsonPropertyName("sha256")]
    public string Sha256 { get; init; } = string.Empty;
}

/// <summary>
/// Root object for model_registry.json deserialization.
/// </summary>
internal sealed class ModelRegistry
{
    [JsonPropertyName("models")]
    public List<ModelRegistryEntry> Models { get; init; } = [];
}
