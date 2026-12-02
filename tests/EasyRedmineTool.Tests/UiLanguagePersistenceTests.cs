namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class UiLanguagePersistenceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ert-ui-language-" + Guid.NewGuid().ToString("N"));
    private string SettingsPath => Path.Combine(_directory, "settings.json");
    private AppSettingsService Create() => new(SettingsPath, NullLogger<AppSettingsService>.Instance);

    public UiLanguagePersistenceTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose() => Directory.Delete(_directory, true);

    [Fact]
    public async Task Ui_language_roundtrips_and_old_files_stay_empty()
    {
        var service = Create();
        await service.InitializeAsync();
        Assert.Equal("", service.Load().UiLanguage);
        service.Update(settings => settings.UiLanguage = "en");
        await service.FlushAsync();

        var restarted = Create();
        await restarted.InitializeAsync();
        Assert.Equal("en", restarted.Load().UiLanguage);
    }

    [Fact]
    public async Task Old_schema3_file_without_ui_language_loads_as_empty_string()
    {
        var identity = ConnectionIdentity.Get("https://a.example", "secret");
        var revision = Guid.NewGuid().ToString("N");
        var cachePath = SettingsPath + ".tickets." + identity + "." + revision + ".json";
        await File.WriteAllTextAsync(
            cachePath,
            "{\"ConnectionIdentity\":\"" + identity + "\",\"TicketCacheRevision\":\"" + revision + "\",\"CachedTickets\":[]}");
        await File.WriteAllTextAsync(
            SettingsPath,
            "{\"SchemaVersion\":3,\"ConnectionIdentity\":\"" + identity + "\",\"TicketCacheRevision\":\"" + revision + "\",\"AppSettings\":{\"BaseUrl\":\"https://a.example\",\"ApiKey\":\"secret\"}}");

        var service = Create();
        await service.InitializeAsync();

        Assert.Null(service.LastPersistenceError);
        Assert.Equal("https://a.example", service.Load().BaseUrl);
        Assert.Equal("", service.Load().UiLanguage);
    }

    [Fact]
    public void Normalize_converts_null_ui_language_to_empty_string()
    {
        var normalized = AppSettingsService.Normalize(new AppSettings { UiLanguage = null! });

        Assert.Equal("", normalized.UiLanguage);
    }
}
