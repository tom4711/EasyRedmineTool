namespace EasyRedmineTool.Core.Localization;

using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

public interface ILocalizedRefresh
{
    void RefreshLocalized();
}

/// <summary>Localized UI strings backed by embedded JSON catalogs; bindable through the <c>Item[]</c> indexer.</summary>
public sealed class UiText : INotifyPropertyChanged
{
    private const string ResourcePrefix = "EasyRedmineTool.Core.Localization.";

    private static readonly Dictionary<string, string> Empty = [];

    private const int CompactionInterval = 64;

    private readonly Lock _gate = new();
    private readonly List<WeakReference<ILocalizedRefresh>> _targets = [];
    private ILogger _logger = NullLogger.Instance;

    private IReadOnlyDictionary<string, string> _german = Empty;
    private IReadOnlyDictionary<string, string> _english = Empty;

    private UiText() => ReloadEmbedded(NullLogger.Instance);

    public static UiText Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Get(key);

    public static void Track(ILocalizedRefresh target)
    {
        ArgumentNullException.ThrowIfNull(target);
        Instance.TrackCore(target);
    }

    private void TrackCore(ILocalizedRefresh target)
    {
        lock (_gate)
        {
            _targets.Add(new WeakReference<ILocalizedRefresh>(target));

            if (_targets.Count % CompactionInterval == 0)
            {
                _targets.RemoveAll(static reference => !reference.TryGetTarget(out _));
            }
        }
    }

    public string Get(string key, params object[] args)
    {
        var template = Lookup(UiLanguages.Current.Id == UiLanguages.English.Id ? _english : _german, key)
            ?? Lookup(_german, key)
            ?? key;

        return args.Length == 0
            ? template
            : string.Format(UiLanguages.Current.Culture, template, args);
    }

    internal void Notify()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));

        List<ILocalizedRefresh> live;
        lock (_gate)
        {
            live = new List<ILocalizedRefresh>(_targets.Count);
            foreach (var reference in _targets)
            {
                if (reference.TryGetTarget(out var target))
                {
                    live.Add(target);
                }
            }
        }

        // Callbacks run outside the lock so a refresh may Track or Notify without deadlocking.
        for (var i = live.Count - 1; i >= 0; i--)
        {
            try
            {
                live[i].RefreshLocalized();
            }
            catch (Exception ex)
            {
                // Isolate one failing target; log the exception type only (message may contain user data).
                _logger.LogWarning("UI refresh failed for a view model ({ErrorType}).", ex.GetType().Name);
            }
        }

        lock (_gate)
        {
            _targets.RemoveAll(static reference => !reference.TryGetTarget(out _));
        }
    }

    internal void ReloadEmbedded(ILogger logger)
    {
        _logger = logger;
        _german = LoadEmbedded(UiLanguages.German.Id, logger);
        _english = LoadEmbedded(UiLanguages.English.Id, logger);
        Notify();
    }

    internal void UseCatalogsForTests(IReadOnlyDictionary<string, string> german, IReadOnlyDictionary<string, string> english)
    {
        _german = new Dictionary<string, string>(german);
        _english = new Dictionary<string, string>(english);
        Notify();
    }

    internal void LoadRawForTests(string germanJson, string englishJson, ILogger logger)
    {
        _logger = logger;
        _german = Parse(UiLanguages.German.Id, germanJson, logger);
        _english = Parse(UiLanguages.English.Id, englishJson, logger);
        Notify();
    }

    private static string? Lookup(IReadOnlyDictionary<string, string> catalog, string key) =>
        catalog.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static Dictionary<string, string> LoadEmbedded(string languageId, ILogger logger)
    {
        try
        {
            using var stream = typeof(UiText).Assembly.GetManifestResourceStream($"{ResourcePrefix}{languageId}.json");
            if (stream is null)
            {
                logger.LogWarning("UI catalog {LanguageId} could not be read ({ErrorType}).", languageId, "MissingResource");
                return [];
            }

            return JsonSerializer.Deserialize(stream, UiTextJsonContext.Default.DictionaryStringString) ?? [];
        }
        catch (JsonException ex)
        {
            logger.LogWarning("UI catalog {LanguageId} could not be read ({ErrorType}).", languageId, ex.GetType().Name);
            return [];
        }
    }

    private static Dictionary<string, string> Parse(string languageId, string json, ILogger logger)
    {
        try
        {
            return JsonSerializer.Deserialize(json, UiTextJsonContext.Default.DictionaryStringString) ?? [];
        }
        catch (JsonException ex)
        {
            logger.LogWarning("UI catalog {LanguageId} could not be read ({ErrorType}).", languageId, ex.GetType().Name);
            return [];
        }
    }
}
