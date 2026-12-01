namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Configuration;

public interface IAppSettingsService
{
    string SettingsFilePath { get; }
    /// <summary>True when the API key is kept in a platform secret store instead of the settings file.</summary>
    bool IsApiKeyStoredSecurely => false;
    string? LastPersistenceError => null;
    event EventHandler<PersistenceFailedEventArgs>? PersistenceFailed { add { } remove { } }
    event EventHandler? PersistenceSucceeded { add { } remove { } }

    Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task FlushAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    AppSettings Load();
    void Save(AppSettings settings);
    void Update(Action<AppSettings> configure);
}
