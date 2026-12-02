namespace EasyRedmineTool.Core.Services.Interfaces;

/// <summary>
/// Platform-protected storage for secrets such as the Redmine API key (e.g. the iOS Keychain).
/// Implementations may throw; callers treat any exception as a persistence failure.
/// </summary>
public interface ISecretStore
{
    string? Get(string key);
    void Set(string key, string value);
    void Remove(string key);
}
