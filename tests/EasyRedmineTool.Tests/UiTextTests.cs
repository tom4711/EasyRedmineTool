namespace EasyRedmineTool.Tests;

using System.Globalization;
using EasyRedmineTool.Core.Localization;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class UiTextTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _ui = CultureInfo.CurrentUICulture;

    public void Dispose()
    {
        UiText.Instance.ReloadEmbedded(NullLogger.Instance);
        UiLanguages.Use("de");
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _ui;
    }

    [Fact]
    public void Embedded_catalogs_have_the_same_keys_and_english_startup_copy()
    {
        UiLanguages.Use("de");
        Assert.Equal("Einstellungen werden geladen …", UiText.Instance[TextKeys.StartupLoading]);
        UiLanguages.Use("en");
        Assert.Equal("Loading settings…", UiText.Instance[TextKeys.StartupLoading]);
        Assert.Equal("W 12", UiText.Instance.Get(TextKeys.WeekLabel, 12));
    }

    [Fact]
    public void Missing_english_value_falls_back_to_german_then_to_the_key()
    {
        UiText.Instance.UseCatalogsForTests(
            new Dictionary<string, string> { ["known"] = "Hallo", ["only.de"] = "Nur deutsch" },
            new Dictionary<string, string> { ["known"] = "Hello", ["only.de"] = "" });
        UiLanguages.Use("en");
        Assert.Equal("Hello", UiText.Instance["known"]);
        Assert.Equal("Nur deutsch", UiText.Instance["only.de"]);
        Assert.Equal("missing.key", UiText.Instance["missing.key"]);
    }

    [Fact]
    public void Unreadable_catalog_json_does_not_throw()
    {
        var logger = new ListLogger();
        UiText.Instance.LoadRawForTests("{", """{"startup.loading":"Loading settings…"}""", logger);
        UiLanguages.Use("de");
        Assert.Equal("startup.loading", UiText.Instance[TextKeys.StartupLoading]);
        Assert.Contains(logger.Messages, message => message.Contains("de", StringComparison.Ordinal));
    }

    [Fact]
    public void A_living_view_model_refreshes_without_being_recreated()
    {
        UiLanguages.Use("de");
        var probe = new Probe();
        Assert.Equal("Einstellungen werden geladen …", probe.Label);
        UiLanguages.Use("en");
        Assert.Equal("Loading settings…", probe.Label);
    }

    private sealed class Probe : EasyRedmineTool.Core.ViewModels.ViewModelBase
    {
        public Probe() => RefreshLocalized();
        public string Label { get; private set; } = "";
        public override void RefreshLocalized()
        {
            Label = UiText.Instance[TextKeys.StartupLoading];
            base.RefreshLocalized();
        }
    }

    private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
