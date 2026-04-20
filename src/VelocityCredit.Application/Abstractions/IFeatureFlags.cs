namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Minimal boolean feature-flag lookup so Application-layer handlers can
/// gate behaviour without taking a direct dependency on
/// <c>Microsoft.Extensions.Configuration</c>. The Infrastructure layer
/// provides the implementation, typically backed by
/// <c>Features:{Name}</c> in application configuration.
/// </summary>
public interface IFeatureFlags
{
    /// <summary>
    /// Returns true when the feature identified by <paramref name="name"/>
    /// is enabled. Unknown / missing flags return <paramref name="defaultValue"/>
    /// (a safe default — handlers must decide whether "enabled" or
    /// "disabled" is safe when the flag is not configured).
    /// </summary>
    bool IsEnabled(string name, bool defaultValue = false);
}
