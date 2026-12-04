# UI Language English Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship German and English for the desktop app and the iPhone app, chosen in Settings, applied immediately, with dates and hours following that choice.

**Architecture:** A JSON catalog per language lives in Core and is read with a source-generated `JsonSerializerContext`. `UiLanguages` picks `de-DE` or `en-GB`, `UiText` serves the strings, and XAML binds to its indexer. View models that format text subscribe weakly and raise `PropertyChanged` for every property when the language changes. `AppSettings.UiLanguage` stores `"de"` or `"en"`.

**Tech Stack:** .NET 10, Avalonia 12, CommunityToolkit.Mvvm, xUnit, `System.Text.Json` source generation. No new NuGet package.

**Spec:** `docs/superpowers/specs/2026-12-02-ui-language-english-design.md`

## Global Constraints

- Languages are `"de"` and `"en"` only. A third language, a plural framework, and a new NuGet package are out of scope.
- Empty saved language: system culture whose two-letter name is `en` becomes `en`, every other culture becomes `de`. A known saved id wins. An unknown saved id becomes `de` and is rewritten.
- German dates stay `dd.MM.yyyy`, `dd.MM.`, `dddd, dd.MM.yyyy`, `ddd, dd.MM.`. Hours stay `0.##` on `de-DE` plus ` h` (`7,5 h`).
- English uses culture `en-GB` and date pattern `d MMM yyyy` (`2 Dec 2026`), not `02/12/2026`. The other English patterns are `d MMM`, `dddd, d MMM yyyy`, `ddd, d MMM`. Hours are `0.##` on `en-GB` plus ` h` (`7.5 h`).
- `Apply` sets `CultureInfo.CurrentCulture` and `CurrentUICulture`. API payloads, Redmine date strings, and the settings file stay on the invariant culture.
- Hour text boxes that hold a number being edited stay dot-formatted (`7.5`). A language change does not rewrite an open edit field. `TimeEntryHours` stays unchanged and still accepts comma and dot.
- Redmine ticket subjects, activity names, and status names are not translated.
- README, other docs, and App Store text are not edited. Do not change `docs/ios.md`.
- Do not raise the settings schema version. The reader rejects a version above 3. A missing `UiLanguage` deserializes as `""`.
- Language names in the picker are the endonyms `Deutsch` and `English`, not catalog entries.
- Catalog key order in `en.json` matches `de.json`. German is the fallback. An empty value counts as missing. A key missing in both catalogs returns the key. A catalog that fails to parse is logged and treated as empty.
- `UiLanguages.Current` defaults to German so existing tests that expect `6,5 h` keep passing.
- Localization tests restore German and the previous cultures in `finally`. They also disable parallelization inside `EasyRedmineTool.Tests`, because `CurrentCulture` is process-wide.

## File structure

- Create `src/EasyRedmineTool.Core/Localization/UiLanguage.cs` — one language: id, endonym, culture, date patterns.
- Create `src/EasyRedmineTool.Core/Localization/UiLanguages.cs` — registry, `Resolve`, `Use`, `Apply`.
- Create `src/EasyRedmineTool.Core/Localization/UiFormats.cs` — date and hour formatting.
- Create `src/EasyRedmineTool.Core/Localization/UiText.cs` — catalogs, indexer, weak refresh.
- Create `src/EasyRedmineTool.Core/Localization/UiTextJsonContext.cs` — source-generated dictionary JSON.
- Create `src/EasyRedmineTool.Core/Localization/TextKeys.cs` — `const` key names. Later tasks only add constants.
- Create `src/EasyRedmineTool.Core/Localization/de.json` and `en.json` — embedded catalogs. Later tasks only add keys.
- Create `src/EasyRedmineTool.Desktop/Converters/ActivityOptionLabelConverter.cs` and the same class under `src/EasyRedmineTool.Mobile/Converters/` — shows the localized “first available activity” label without changing the stored sentinel.
- Create `tests/EasyRedmineTool.Tests/UiLanguageTests.cs`, `UiFormatsTests.cs`, `UiTextTests.cs`, `UiLanguagePersistenceTests.cs`, `LocalizedViewTests.cs`.
- Modify `AppSettings`, `AppSettingsService.Normalize`, `WorkTargets.FormatHours`, `ViewModelBase`, both `App.axaml.cs` files, both settings views, then every view and view model listed in Tasks 8–17.

---

### Task 1: Language registry and Resolve

**Files:**
- Create: `src/EasyRedmineTool.Core/Localization/UiLanguage.cs`
- Create: `src/EasyRedmineTool.Core/Localization/UiLanguages.cs`
- Test: `tests/EasyRedmineTool.Tests/UiLanguageTests.cs`

**Interfaces:**
- Consumes: nothing
- Produces: `UiLanguage` with `Id`, `Endonym`, `Culture`, `DatePattern`, `ShortDatePattern`, `DateWithWeekdayPattern`, `ShortWeekdayPattern`. `UiLanguages.German`, `UiLanguages.English`, `UiLanguages.All`, `UiLanguages.Current`. `string UiLanguages.Resolve(CultureInfo systemCulture, string? savedId)`.

- [ ] **Step 1: Write the failing test**

```csharp
namespace EasyRedmineTool.Tests;

using System.Globalization;
using EasyRedmineTool.Core.Localization;

public sealed class UiLanguageTests
{
    [Theory]
    [InlineData("en-US", "", "en")]
    [InlineData("en-GB", null, "en")]
    [InlineData("de-AT", "", "de")]
    [InlineData("de-CH", "", "de")]
    [InlineData("fr-FR", "", "de")]
    [InlineData("fr-FR", "en", "en")]
    [InlineData("en-US", "de", "de")]
    [InlineData("de-DE", "fr", "de")]
    public void Resolve_prefers_a_known_saved_id(string system, string? saved, string expected)
    {
        Assert.Equal(expected, UiLanguages.Resolve(CultureInfo.GetCultureInfo(system), saved));
    }

    [Fact]
    public void Registry_uses_the_agreed_cultures_and_endonyms()
    {
        Assert.Equal("de", UiLanguages.German.Id);
        Assert.Equal("Deutsch", UiLanguages.German.Endonym);
        Assert.Equal("de-DE", UiLanguages.German.Culture.Name);
        Assert.Equal("dd.MM.yyyy", UiLanguages.German.DatePattern);
        Assert.Equal("en", UiLanguages.English.Id);
        Assert.Equal("English", UiLanguages.English.Endonym);
        Assert.Equal("en-GB", UiLanguages.English.Culture.Name);
        Assert.Equal("d MMM yyyy", UiLanguages.English.DatePattern);
        Assert.Equal(UiLanguages.German, UiLanguages.Current);
    }
}
```

- [ ] **Step 2: Run the test and confirm it fails**

Run: `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~UiLanguageTests -p:DisableGitVersionTask=true`

Expected: FAIL, `UiLanguages` is not defined.

- [ ] **Step 3: Add the registry**

`UiLanguage` is a sealed class, not a record, so Avalonia can bind to it. `All` holds the same instances `German` and `English` return. `Current` starts as `German`. `Resolve` returns a known saved id unchanged, maps a null or empty saved id from a culture whose `TwoLetterISOLanguageName` equals `en` (ordinal ignore case) to `"en"` and every other culture to `"de"`, and maps any other saved id to `"de"`.

```csharp
namespace EasyRedmineTool.Core.Localization;

using System.Globalization;

public sealed class UiLanguage
{
    public required string Id { get; init; }
    public required string Endonym { get; init; }
    public required CultureInfo Culture { get; init; }
    public required string DatePattern { get; init; }
    public required string ShortDatePattern { get; init; }
    public required string DateWithWeekdayPattern { get; init; }
    public required string ShortWeekdayPattern { get; init; }
}

public static class UiLanguages
{
    public static UiLanguage German { get; } = new()
    {
        Id = "de",
        Endonym = "Deutsch",
        Culture = CultureInfo.GetCultureInfo("de-DE"),
        DatePattern = "dd.MM.yyyy",
        ShortDatePattern = "dd.MM.",
        DateWithWeekdayPattern = "dddd, dd.MM.yyyy",
        ShortWeekdayPattern = "ddd, dd.MM."
    };

    public static UiLanguage English { get; } = new()
    {
        Id = "en",
        Endonym = "English",
        Culture = CultureInfo.GetCultureInfo("en-GB"),
        DatePattern = "d MMM yyyy",
        ShortDatePattern = "d MMM",
        DateWithWeekdayPattern = "dddd, d MMM yyyy",
        ShortWeekdayPattern = "ddd, d MMM"
    };

    public static IReadOnlyList<UiLanguage> All { get; } = [German, English];

    public static UiLanguage Current { get; private set; } = German;

    public static string Resolve(CultureInfo systemCulture, string? savedId)
    {
        if (savedId == German.Id || savedId == English.Id) return savedId;
        if (string.IsNullOrEmpty(savedId))
            return systemCulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase)
                ? English.Id
                : German.Id;
        return German.Id;
    }

    internal static UiLanguage ForId(string? languageId) =>
        languageId == English.Id ? English : German;
}
```

- [ ] **Step 4: Re-run the test**

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/EasyRedmineTool.Core/Localization/UiLanguage.cs src/EasyRedmineTool.Core/Localization/UiLanguages.cs tests/EasyRedmineTool.Tests/UiLanguageTests.cs
git commit -m "$(cat <<'EOF'
Add the German and English language registry.

EOF
)"
```

---

### Task 2: Date and hour formats

**Files:**
- Create: `src/EasyRedmineTool.Core/Localization/UiFormats.cs`
- Modify: `src/EasyRedmineTool.Core/Localization/UiLanguages.cs`
- Modify: `src/EasyRedmineTool.Core/Configuration/WorkTargets.cs`
- Create: `tests/EasyRedmineTool.Tests/AssemblyInfo.cs`
- Test: `tests/EasyRedmineTool.Tests/UiFormatsTests.cs`

**Interfaces:**
- Consumes: `UiLanguages.Current`, `UiLanguages.ForId`
- Produces: `UiLanguages.Use(string? languageId)` sets `Current`, `CurrentCulture`, and `CurrentUICulture`. `UiFormats.Date`, `ShortDate`, `DateWithWeekday`, `ShortWeekday`, and `Hours(double)`. `WorkTargets.FormatHours` delegates to `UiFormats.Hours`.

- [ ] **Step 1: Disable parallel tests and write the failing format test**

Create `tests/EasyRedmineTool.Tests/AssemblyInfo.cs`:

```csharp
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
```

Create `tests/EasyRedmineTool.Tests/UiFormatsTests.cs`:

```csharp
namespace EasyRedmineTool.Tests;

using System.Globalization;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;

public sealed class UiFormatsTests
{
    public UiFormatsTests()
    {
        _culture = CultureInfo.CurrentCulture;
        _ui = CultureInfo.CurrentUICulture;
    }

    private readonly CultureInfo _culture;
    private readonly CultureInfo _ui;

    [Fact]
    public void Formats_follow_the_active_language()
    {
        var day = new DateTime(2026, 12, 2);
        try
        {
            UiLanguages.Use("de");
            Assert.Equal("02.12.2026", UiFormats.Date(day));
            Assert.Equal("02.12.", UiFormats.ShortDate(day));
            Assert.Equal("Mittwoch, 02.12.2026", UiFormats.DateWithWeekday(day));
            Assert.Equal("Mi, 02.12.", UiFormats.ShortWeekday(day));
            Assert.Equal("7,5 h", UiFormats.Hours(7.5));
            Assert.Equal("6,5 h", WorkTargets.FormatHours(6.5));

            UiLanguages.Use("en");
            Assert.Equal("2 Dec 2026", UiFormats.Date(day));
            Assert.Equal("2 Dec", UiFormats.ShortDate(day));
            Assert.Equal("Wednesday, 2 Dec 2026", UiFormats.DateWithWeekday(day));
            Assert.Equal("Wed, 2 Dec", UiFormats.ShortWeekday(day));
            Assert.Equal("7.5 h", UiFormats.Hours(7.5));
            Assert.Equal("en-GB", CultureInfo.CurrentCulture.Name);
            Assert.Equal("en-GB", CultureInfo.CurrentUICulture.Name);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _ui;
        }
    }
}
```

`de-DE` abbreviated weekday for Wednesday is `Mi`. If the assertion fails with `Mi.` instead, the pattern `ddd` already includes the dot on `de-DE`: change `ShortWeekdayPattern` for German to `ddd, dd.MM.` only if the produced string is not exactly `Mi, 02.12.`. Do not change the English expectation.

- [ ] **Step 2: Run the test and confirm it fails**

Run: `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~UiFormatsTests -p:DisableGitVersionTask=true`

Expected: FAIL, `Use` or `UiFormats` is not defined.

- [ ] **Step 3: Implement formats**

Add to `UiLanguages`:

```csharp
public static void Use(string? languageId)
{
    Current = ForId(languageId);
    CultureInfo.CurrentCulture = Current.Culture;
    CultureInfo.CurrentUICulture = Current.Culture;
}
```

`UiFormats` reads only `UiLanguages.Current`:

```csharp
namespace EasyRedmineTool.Core.Localization;

public static class UiFormats
{
    public static string Date(DateTime date) => Format(date, UiLanguages.Current.DatePattern);
    public static string ShortDate(DateTime date) => Format(date, UiLanguages.Current.ShortDatePattern);
    public static string DateWithWeekday(DateTime date) => Format(date, UiLanguages.Current.DateWithWeekdayPattern);
    public static string ShortWeekday(DateTime date) => Format(date, UiLanguages.Current.ShortWeekdayPattern);
    public static string Hours(double hours) =>
        hours.ToString("0.##", UiLanguages.Current.Culture) + " h";

    private static string Format(DateTime date, string pattern) =>
        date.ToString(pattern, UiLanguages.Current.Culture);
}
```

Replace the body of `WorkTargets.FormatHours` with `return UiFormats.Hours(hours);` and add the using.

- [ ] **Step 4: Re-run `UiFormatsTests` and `WorkPreferencesTests`**

Expected: both PASS. `WorkPreferencesTests` still expects `6,5 h` because `Current` defaults to German.

- [ ] **Step 5: Commit**

```bash
git add src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/UiFormatsTests.cs tests/EasyRedmineTool.Tests/AssemblyInfo.cs src/EasyRedmineTool.Core/Configuration/WorkTargets.cs
git commit -m "$(cat <<'EOF'
Format dates and hours with the active UI language.

EOF
)"
```

---

### Task 3: JSON catalogs and UiText

**Files:**
- Create: `src/EasyRedmineTool.Core/Localization/de.json`
- Create: `src/EasyRedmineTool.Core/Localization/en.json`
- Create: `src/EasyRedmineTool.Core/Localization/TextKeys.cs`
- Create: `src/EasyRedmineTool.Core/Localization/UiTextJsonContext.cs`
- Create: `src/EasyRedmineTool.Core/Localization/UiText.cs`
- Modify: `src/EasyRedmineTool.Core/EasyRedmineTool.Core.csproj`
- Modify: `src/EasyRedmineTool.Core/Localization/UiLanguages.cs` (`Use` notifies `UiText`)
- Test: `tests/EasyRedmineTool.Tests/UiTextTests.cs`

**Interfaces:**
- Consumes: `UiLanguages.Current`, `UiLanguages.Use`
- Produces: `UiText.Instance` indexer `string this[string key]`, `string Get(string key, params object[] args)`, `internal void Notify()`. `TextKeys.StartupLoading`, `StartupInitFailedDesktop`, `StartupInitFailedMobile`, `StartupPersistTitle`, `StartupPersistBody`, `StartupRetry`, `StartupQuitAnyway`, `SettingsLanguage`, `WeekLabel`. Embedded resource names `EasyRedmineTool.Core.Localization.de.json` and `EasyRedmineTool.Core.Localization.en.json`.

- [ ] **Step 1: Write the failing test**

```csharp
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

    private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
```

- [ ] **Step 2: Run the test and confirm it fails**

Run: `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~UiTextTests -p:DisableGitVersionTask=true`

Expected: FAIL, `UiText` is not defined.

- [ ] **Step 3: Embed the seed catalogs**

`de.json`:

```json
{
  "startup.loading": "Einstellungen werden geladen …",
  "startup.initFailed.desktop": "Die Anwendung konnte nicht initialisiert werden. Bitte prüfen Sie den Zugriff auf die lokalen Einstellungen.",
  "startup.initFailed.mobile": "Die App konnte nicht gestartet werden. Bitte prüfen Sie den freien Speicher und starten Sie die App neu.",
  "startup.persist.title": "Einstellungen nicht gespeichert",
  "startup.persist.body": "Die letzten Einstellungen konnten nicht gespeichert werden. Sie können es erneut versuchen oder die Anwendung jetzt beenden.",
  "startup.persist.retry": "Erneut versuchen",
  "startup.persist.quit": "Trotzdem beenden",
  "settings.language": "Sprache",
  "week.label": "KW {0}"
}
```

`en.json` uses the same key order:

```json
{
  "startup.loading": "Loading settings…",
  "startup.initFailed.desktop": "The application could not be initialized. Check access to the local settings.",
  "startup.initFailed.mobile": "The app could not start. Check the available storage and start the app again.",
  "startup.persist.title": "Settings not saved",
  "startup.persist.body": "The latest settings could not be saved. You can try again or quit the application now.",
  "startup.persist.retry": "Try again",
  "startup.persist.quit": "Quit anyway",
  "settings.language": "Language",
  "week.label": "W {0}"
}
```

`TextKeys` holds `public const string` fields whose values are those keys: `StartupLoading = "startup.loading"`, `StartupInitFailedDesktop`, `StartupInitFailedMobile`, `StartupPersistTitle`, `StartupPersistBody`, `StartupRetry`, `StartupQuitAnyway`, `SettingsLanguage`, `WeekLabel`.

In the Core csproj:

```xml
<ItemGroup>
  <EmbeddedResource Include="Localization\de.json" />
  <EmbeddedResource Include="Localization\en.json" />
</ItemGroup>
```

`UiTextJsonContext`:

```csharp
using System.Text.Json.Serialization;

[JsonSourceGenerationOptions]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class UiTextJsonContext : JsonSerializerContext;
```

`UiText` is a sealed `INotifyPropertyChanged`. `Instance` loads both embedded streams in the constructor via `ReloadEmbedded`. `Get` looks up the active language, then German, then returns the key. Whitespace values are missing. With arguments it calls `string.Format(UiLanguages.Current.Culture, template, args)`. The indexer calls `Get`. `Notify` raises `PropertyChanged` with `"Item[]"`. `Use` in `UiLanguages` calls `UiText.Instance.Notify()` after setting the culture. `ReloadEmbedded(ILogger logger)` replaces both dictionaries. A missing stream or `JsonException` logs `UI catalog {LanguageId} could not be read ({ErrorType}).` and stores an empty dictionary. Do not log the JSON body.

`internal void UseCatalogsForTests(IReadOnlyDictionary<string, string> german, IReadOnlyDictionary<string, string> english)` copies those dictionaries. `internal void LoadRawForTests(string germanJson, string englishJson, ILogger logger)` parses with `UiTextJsonContext.Default.DictionaryStringString` and uses the same failure path.

- [ ] **Step 4: Re-run `UiTextTests`**

Expected: PASS. Also run `UiFormatsTests` because `Use` now notifies. Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/EasyRedmineTool.Core/Localization src/EasyRedmineTool.Core/EasyRedmineTool.Core.csproj tests/EasyRedmineTool.Tests/UiTextTests.cs
git commit -m "$(cat <<'EOF'
Load German and English UI catalogs from embedded JSON.

EOF
)"
```

---

### Task 4: Weak refresh for living view models

**Files:**
- Modify: `src/EasyRedmineTool.Core/Localization/UiText.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/ViewModelBase.cs`
- Test: `tests/EasyRedmineTool.Tests/UiTextTests.cs` (add one fact)

**Interfaces:**
- Consumes: `UiText.Instance`, `UiLanguages.Use`, `TextKeys.StartupLoading`
- Produces: `UiText.Track(ILocalizedRefresh target)`. `ILocalizedRefresh.RefreshLocalized()`. `ViewModelBase` calls `Track(this)` from its constructor and implements `public virtual void RefreshLocalized() => OnPropertyChanged(string.Empty)`. `Notify` calls `RefreshLocalized` on living targets and drops dead ones.

- [ ] **Step 1: Add the failing fact to `UiTextTests`**

```csharp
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
    public string Label => UiText.Instance[TextKeys.StartupLoading];
}
```

- [ ] **Step 2: Run `UiTextTests` and confirm the new fact fails**

Expected: FAIL, because `Use("en")` does not make `probe.Label` change through a notification the test observes. The getter reads `UiText` live, so the assertion can pass even without `Track` if the getter is called after `Use`. Force the notification path: store the last notified label in the probe.

```csharp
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
```

The fact then fails until `Notify` calls `RefreshLocalized`.

- [ ] **Step 3: Track weak references**

```csharp
public interface ILocalizedRefresh
{
    void RefreshLocalized();
}
```

`UiText` keeps `List<WeakReference<ILocalizedRefresh>>`. `Track` appends one. `Notify` raises `"Item[]"`, then iterates from the end, calls `RefreshLocalized` when the target is alive, and removes the entry when it is not. `ViewModelBase` implements the interface, calls `UiText.Track(this)` in the constructor, and its virtual method raises `OnPropertyChanged(string.Empty)`.

- [ ] **Step 4: Re-run `UiTextTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/EasyRedmineTool.Core/Localization/UiText.cs src/EasyRedmineTool.Core/ViewModels/ViewModelBase.cs tests/EasyRedmineTool.Tests/UiTextTests.cs
git commit -m "$(cat <<'EOF'
Refresh living view models when the UI language changes.

EOF
)"
```

---

### Task 5: Persist UiLanguage

**Files:**
- Modify: `src/EasyRedmineTool.Core/Configuration/AppSettings.cs`
- Modify: `src/EasyRedmineTool.Core/Services/AppSettingsService.cs` (`Normalize` only)
- Test: `tests/EasyRedmineTool.Tests/UiLanguagePersistenceTests.cs`

**Interfaces:**
- Consumes: `AppSettingsService` constructor `(string path, ILogger, ISecretStore?)` is not required; tests use `(string path, ILogger)` as `AppSettingsPersistenceTests` does. Check the existing constructors and use the same one the persistence tests use.
- Produces: `AppSettings.UiLanguage` (`string`, default `""`). `Normalize` copies it with `settings.UiLanguage ?? string.Empty`. No schema change.

- [ ] **Step 1: Write the failing test**

Follow `AppSettingsPersistenceTests`: temp directory, `new AppSettingsService(SettingsPath, NullLogger<AppSettingsService>.Instance)`, `InitializeAsync`, `Update`, `FlushAsync`, second service.

```csharp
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
```

Add a second fact that writes `{"SchemaVersion":3,"AppSettings":{"BaseUrl":"https://a.example","ApiKey":"secret"}}` and asserts `Load().UiLanguage` is `""` after `InitializeAsync`. Do not assert that the file is rewritten.

- [ ] **Step 2: Run the test and confirm it fails**

Run: `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~UiLanguagePersistenceTests -p:DisableGitVersionTask=true`

Expected: FAIL, `UiLanguage` does not exist.

- [ ] **Step 3: Add the property and copy it in `Normalize`**

```csharp
public string UiLanguage { get; set; } = string.Empty;
```

Place it next to `IsDarkMode`. In `Normalize`, add `UiLanguage = settings.UiLanguage ?? string.Empty`.

- [ ] **Step 4: Re-run the persistence test**

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/EasyRedmineTool.Core/Configuration/AppSettings.cs src/EasyRedmineTool.Core/Services/AppSettingsService.cs tests/EasyRedmineTool.Tests/UiLanguagePersistenceTests.cs
git commit -m "$(cat <<'EOF'
Persist the chosen UI language in app settings.

EOF
)"
```

---

### Task 6: Apply, and the settings picker on desktop and iPhone

**Files:**
- Modify: `src/EasyRedmineTool.Core/Localization/UiLanguages.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs`
- Modify: `src/EasyRedmineTool.Desktop/Views/SettingsView.axaml`
- Modify: `src/EasyRedmineTool.Mobile/Views/SettingsView.axaml`
- Test: `tests/EasyRedmineTool.Tests/UiLanguageTests.cs` (add the apply fact)

**Interfaces:**
- Consumes: `UiLanguages.Use`, `AppSettings.UiLanguage`, `IAppSettingsService.Update`, `TextKeys.SettingsLanguage`, `UiText.Instance`
- Produces: `UiLanguages.Apply(string? languageId, bool persist, IAppSettingsService? settings)`. When `persist` is false, it only calls `Use`. When `persist` is true, `settings` is required and `Update` sets `UiLanguage` to `Current.Id` (`de` when the id was unknown).

- [ ] **Step 1: Write the failing apply fact**

Add this stub and fact to `UiLanguageTests`. `IAppSettingsService` has default interface bodies for everything except `Load`, `Save`, and `Update`.

```csharp
private sealed class MemorySettings : EasyRedmineTool.Core.Services.Interfaces.IAppSettingsService
{
    public EasyRedmineTool.Core.Configuration.AppSettings Current { get; } = new();
    public int Updates { get; private set; }
    public string SettingsFilePath => "";
    public EasyRedmineTool.Core.Configuration.AppSettings Load() => Current;
    public void Save(EasyRedmineTool.Core.Configuration.AppSettings settings) { }
    public void Update(Action<EasyRedmineTool.Core.Configuration.AppSettings> configure)
    {
        Updates++;
        configure(Current);
    }
}

[Fact]
public void Apply_persists_only_when_asked_and_unknown_ids_become_german()
{
    var settings = new MemorySettings();
    var culture = CultureInfo.CurrentCulture;
    var ui = CultureInfo.CurrentUICulture;
    try
    {
        UiLanguages.Apply("fr", persist: true, settings);
        Assert.Equal("de", UiLanguages.Current.Id);
        Assert.Equal("de", settings.Current.UiLanguage);
        Assert.Equal(1, settings.Updates);

        UiLanguages.Apply("en", persist: false, settings: null);
        Assert.Equal("en", UiLanguages.Current.Id);
        Assert.Equal(1, settings.Updates);
    }
    finally
    {
        UiLanguages.Use("de");
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = ui;
    }
}
```

- [ ] **Step 2: Run `UiLanguageTests` and confirm the new fact fails**

Expected: FAIL, `Apply` is not defined.

- [ ] **Step 3: Implement Apply and the picker**

```csharp
public static void Apply(string? languageId, bool persist, IAppSettingsService? settings)
{
    Use(languageId);
    if (!persist) return;
    ArgumentNullException.ThrowIfNull(settings);
    var id = Current.Id;
    settings.Update(value => value.UiLanguage = id);
}
```

`SettingsViewModel` gains:

```csharp
public IReadOnlyList<UiLanguage> LanguageOptions => UiLanguages.All;

[ObservableProperty]
private UiLanguage? selectedLanguage;

private bool _isApplyingLanguage;

partial void OnSelectedLanguageChanged(UiLanguage? value)
{
    if (_isApplyingLanguage || value is null || value.Id == UiLanguages.Current.Id) return;
    UiLanguages.Apply(value.Id, persist: true, _appSettingsService);
}
```

At the end of the constructor, set `_isApplyingLanguage`, assign `SelectedLanguage = UiLanguages.Current`, then clear the flag. `Current` is one of the instances in `All`, so the combo matches by reference.

Desktop `SettingsView.axaml`, directly under the title stack and before the connection card:

```xml
<Border Classes="card" Padding="20">
  <StackPanel Spacing="6">
    <TextBlock Classes="form-label" Text="{Binding [settings.language], Source={x:Static loc:UiText.Instance}, x:CompileBindings=False}" />
    <ComboBox HorizontalAlignment="Left"
              MinWidth="220"
              ItemsSource="{Binding LanguageOptions}"
              SelectedItem="{Binding SelectedLanguage}">
      <ComboBox.ItemTemplate>
        <DataTemplate x:DataType="loc:UiLanguage">
          <TextBlock Text="{Binding Endonym}" />
        </DataTemplate>
      </ComboBox.ItemTemplate>
    </ComboBox>
  </StackPanel>
</Border>
```

Add `xmlns:loc="using:EasyRedmineTool.Core.Localization"`. The label binding turns compilation off because the source is a string indexer. The combo itself stays compiled against `SettingsViewModel`.

Mobile `SettingsView.axaml`: the same combo inside a new `Border Classes="card"` as the first child of the `StackPanel` that already has `x:DataType="core:SettingsViewModel"`. Stretch the combo. Add the `loc` namespace.

The other German strings in these views stay until Tasks 9 and 10.

- [ ] **Step 4: Run `UiLanguageTests` and build both UI projects**

Run:

```bash
dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~UiLanguageTests -p:DisableGitVersionTask=true
dotnet build src/EasyRedmineTool.Desktop/EasyRedmineTool.Desktop.csproj -p:DisableGitVersionTask=true
dotnet build src/EasyRedmineTool.Mobile/EasyRedmineTool.Mobile.csproj -p:DisableGitVersionTask=true
```

Expected: test PASS, both builds succeed. If the indexer binding fails to compile, the `x:CompileBindings=False` on that binding is already the spec’s escape hatch; do not turn compilation off for the whole view.

- [ ] **Step 5: Commit**

```bash
git add src/EasyRedmineTool.Core/Localization/UiLanguages.cs src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs src/EasyRedmineTool.Desktop/Views/SettingsView.axaml src/EasyRedmineTool.Mobile/Views/SettingsView.axaml tests/EasyRedmineTool.Tests/UiLanguageTests.cs
git commit -m "$(cat <<'EOF'
Add an immediate German and English picker in settings.

EOF
)"
```

---

### Task 7: Apply the language at startup

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/App.axaml.cs`
- Modify: `src/EasyRedmineTool.Mobile/App.axaml.cs`

**Interfaces:**
- Consumes: `UiLanguages.Resolve`, `UiLanguages.Apply`, `UiText.Instance`, `TextKeys` startup keys, `IAppSettingsService.Load` after `InitializeAsync`
- Produces: both apps call `Apply(Resolve(CultureInfo.CurrentUICulture, null), persist: false, null)` before the loading text is created. After `InitializeAsync`, they call `Resolve(CultureInfo.CurrentUICulture, settings.Load().UiLanguage)` and `Apply` with `persist: true` only when the resolved id differs from the saved value. View models are created after that second `Apply`.

- [ ] **Step 1: Switch the desktop startup strings**

Before the loading `TextBlock` is assigned in `OnFrameworkInitializationCompleted`:

```csharp
UiLanguages.Apply(UiLanguages.Resolve(CultureInfo.CurrentUICulture, null), persist: false, settings: null);
```

The loading text becomes `UiText.Instance[TextKeys.StartupLoading]`. The init-failure text becomes `UiText.Instance[TextKeys.StartupInitFailedDesktop]`. In `InitializeDesktopAsync`, after `InitializeAsync` and the shutdown check:

```csharp
var saved = settings.Load().UiLanguage;
var resolved = UiLanguages.Resolve(CultureInfo.CurrentUICulture, saved);
UiLanguages.Apply(resolved, persist: !string.Equals(saved, resolved, StringComparison.Ordinal), settings);
```

`ShowPersistenceFailureDialogAsync` reads `TextKeys.StartupPersistTitle`, `StartupPersistBody`, `StartupRetry`, and `StartupQuitAnyway` when the dialog is created. The dialog is a snapshot; it is not kept open across a language change.

- [ ] **Step 2: Switch the mobile startup strings**

`EasyRedmineTool.Mobile/App.axaml.cs` has no loading placeholder. Call the same pre-settings `Apply` at the start of `OnFrameworkInitializationCompleted`. After `InitializeAsync`, apply the saved id with the same persist rule, then set `view.DataContext`. The catch text becomes `UiText.Instance[TextKeys.StartupInitFailedMobile]`.

- [ ] **Step 3: Build desktop and mobile**

```bash
dotnet build src/EasyRedmineTool.Desktop/EasyRedmineTool.Desktop.csproj -p:DisableGitVersionTask=true
dotnet build src/EasyRedmineTool.Mobile/EasyRedmineTool.Mobile.csproj -p:DisableGitVersionTask=true
```

Expected: both succeed.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/App.axaml.cs src/EasyRedmineTool.Mobile/App.axaml.cs
git commit -m "$(cat <<'EOF'
Choose the UI language before the first screen is shown.

EOF
)"
```

---

### Task 8: Catalog guard and the About view

**Files:**
- Create: `tests/EasyRedmineTool.Tests/LocalizedViewTests.cs`
- Modify: `src/EasyRedmineTool.Desktop/Views/AboutView.axaml`
- Modify: `src/EasyRedmineTool.Core/Localization/de.json`
- Modify: `src/EasyRedmineTool.Core/Localization/en.json`
- Modify: `src/EasyRedmineTool.Core/Localization/TextKeys.cs`

**Interfaces:**
- Consumes: `UiText.Instance` indexer, embedded catalogs, `TextKeys`
- Produces: `LocalizedViewTests.AssertCatalogued(string relativePath)`. Later tasks call it with a repo-relative path. The test locates the repo by walking parents until `EasyRedmineTool.slnx` exists.

- [ ] **Step 1: Write the failing About fact**

```csharp
[Fact]
public void About_view_has_no_hardcoded_ui_strings() =>
    AssertCatalogued("src/EasyRedmineTool.Desktop/Views/AboutView.axaml");
```

`AssertCatalogued` reads the file. For `.axaml` it fails when `Text`, `PlaceholderText`, `Header`, `ToolTip.Tip`, `AutomationProperties.Name`, or `Content` has a value that contains a letter, does not start with `{`, and is not exactly `Time Tracker for Redmine` or `https://redmine.example.com/`. It also fails when a `{...}` value contains `Text=` followed by a letter, because `MaterialIconTextExt Text=GitHub öffnen` is still a hardcoded label. For `.cs` it fails when a string literal contains `ä`, `ö`, `ü`, `Ä`, `Ö`, `Ü`, or `ß`.

- [ ] **Step 2: Run the fact and confirm it fails**

Run: `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~About_view_has_no_hardcoded_ui_strings -p:DisableGitVersionTask=true`

Expected: FAIL, naming `Über Time Tracker for Redmine` or `GitHub öffnen`.

- [ ] **Step 3: Move the About strings**

Add keys and constants:

| Key | German | English |
|---|---|---|
| `about.title` | `Über Time Tracker for Redmine` | `About Time Tracker for Redmine` |
| `about.subtitle` | `Zeiten in Redmine buchen, ohne Browser-Tab-Chaos.` | `Book time in Redmine without the browser-tab chaos.` |
| `about.version` | `Version` | `Version` |
| `about.openGitHub` | `GitHub öffnen` | `Open GitHub` |
| `about.libraries` | `Verwendete Bibliotheken` | `Libraries used` |

Replace the title, subtitle, version caption, and libraries title with indexer bindings using `Source={x:Static loc:UiText.Instance}` and `x:CompileBindings=False`. `Version` bound to `AboutViewModel.Version` stays a binding. `GitHubUrl` stays a binding. Replace the GitHub button content with a horizontal `StackPanel`: the existing `MaterialIcon Kind="Github"` plus a `TextBlock` bound to `about.openGitHub`. Keep `OpenGitHubCommand`.

Add the `loc` namespace. Every new `TextKeys` constant must exist in both JSON files. Keep `en.json` in the same key order as `de.json`, with the new keys appended.

- [ ] **Step 4: Re-run the About fact and `UiTextTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tests/EasyRedmineTool.Tests/LocalizedViewTests.cs src/EasyRedmineTool.Desktop/Views/AboutView.axaml src/EasyRedmineTool.Core/Localization
git commit -m "$(cat <<'EOF'
Translate the About view and guard against hardcoded UI strings.

EOF
)"
```

---

### Task 9: Desktop settings copy and the activity sentinel

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/Views/SettingsView.axaml`
- Modify: `src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs`
- Modify: `src/EasyRedmineTool.Desktop/Converters/ActivityOptionLabelConverter.cs` (create)
- Modify: catalogs and `TextKeys`
- Test: `tests/EasyRedmineTool.Tests/LocalizedViewTests.cs`

**Interfaces:**
- Consumes: `AssertCatalogued`, `SettingsViewModel.FirstAvailableActivityOption`, `ILocalizedRefresh.RefreshLocalized`
- Produces: the sentinel constant stays the stable in-memory value. The combo shows `UiText` for that sentinel and the server activity name otherwise. `SettingsViewModel` overrides `RefreshLocalized`, calls the base, and re-adds the activity options so the item template runs again.

- [ ] **Step 1: Add failing facts**

`Settings_desktop_view_has_no_hardcoded_ui_strings` for `src/EasyRedmineTool.Desktop/Views/SettingsView.axaml`. `Settings_view_model_has_no_hardcoded_ui_strings` for `src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs`. Extend `AssertCatalogued` for `.cs` files: a string literal that contains an umlaut fails. Run the filter and confirm both fail.

- [ ] **Step 2: Move every user-visible literal in those two files**

Keep `FirstAvailableActivityOption` equal to `"Erste verfügbare"` so `SettingsViewModelTests` can keep assigning that constant. Do not persist it. Add `ActivityOptionLabelConverter` implementing `IValueConverter`. `Convert` returns `UiText.Instance[TextKeys.SettingsFirstActivity]` when the value equals `FirstAvailableActivityOption`; otherwise it returns the value unchanged (server activity names). `ConvertBack` throws `NotSupportedException`.

On the desktop activity `ComboBox`, set an `ItemTemplate` whose `TextBlock` uses this converter. The mobile combo gets the same template in Task 10. Desktop can use a desktop converter type. The template binding must refresh when the language changes: override `RefreshLocalized` in `SettingsViewModel`, call `base.RefreshLocalized()`, remember `SelectedDefaultActivity` and the current option strings, clear `DefaultActivityOptions`, add the sentinel first, then add the other names again, and assign the selection back. The language picker’s `SelectedLanguage` is included in the base notification; its getter is the property, so the instance stays put.

Move the remaining settings sentences into the catalog. German values are the current literals, including punctuation. English is British English, same placeholders. Known strings to preserve meaning for:

- `settings.title` `Einstellungen` / `Settings`
- `settings.localOnly` `Alles wird nur lokal auf diesem Rechner gespeichert.` / `Everything is stored only on this computer.`
- `settings.connection` `Redmine-Verbindung` / `Redmine connection`
- `settings.baseUrl` `Basis-URL` / `Base URL`
- `settings.apiKey` `API-Schlüssel` / `API key`
- `settings.apiKeyHint` the current “Mein Konto › API-Zugriffsschlüssel” sentence / `Find it in Redmine under My account › API access key.`
- `settings.save` `Speichern` / `Save`
- `settings.testConnection` `Verbindung testen` / `Test connection`
- `settings.booking` `Buchen` / `Booking`
- `settings.immediate` `Änderungen gelten sofort.` / `Changes apply immediately.`
- `settings.weeklyTarget` `Wochenziel` / `Weekly target`
- `settings.weeklyTargetName` `Wochenziel in Stunden` / `Weekly target in hours`
- `settings.defaultActivity` `Standard-Aktivität` / `Default activity`
- `settings.defaultActivityHint` the current sentence / `Pre-selected when booking if the project offers it.`
- `settings.firstActivity` `Erste verfügbare` / `First available`
- `settings.apiKeyFileTitle` the current bold sentence / `The API key is stored unencrypted in the settings file`
- `settings.connected` `Verbunden` / `Connected`
- `settings.notConnected` `Keine Verbindung` / `No connection`
- `settings.dailyHint` `Entspricht {0} pro Arbeitstag (Mo–Fr).` / `Equals {0} per working day (Mon–Fri).` The `{0}` is `WorkTargets.FormatHours(...)`.
- `settings.showKey` `Schlüssel anzeigen` / `Show key`
- `settings.hideKey` `Schlüssel verbergen` / `Hide key`
- `settings.keychain` the keychain sentence / `The API key is stored in the device keychain.`
- `settings.plaintext` the unencrypted-file sentence / `The API key is stored unencrypted on this device. Do not share the settings file, and use only a personal API key.`

Replace `MaterialIconTextExt` button labels with an icon plus a bound `TextBlock`, as in Task 8. Status messages that `SettingsViewModel` assigns later in the file (`SavedStateMessage` and the connection-test messages) move in this same task; read the rest of the file and catalog every sentence the user can see. Do not catalog exception details or URLs.

- [ ] **Step 3: Run the two new facts and `SettingsViewModelTests`**

Expected: PASS. The existing test still assigns `FirstAvailableActivityOption`.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/Views/SettingsView.axaml src/EasyRedmineTool.Desktop/Converters/ActivityOptionLabelConverter.cs src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the desktop settings screen.

EOF
)"
```

---

### Task 10: iPhone settings copy

**Files:**
- Modify: `src/EasyRedmineTool.Mobile/Views/SettingsView.axaml`
- Create: `src/EasyRedmineTool.Mobile/Converters/ActivityOptionLabelConverter.cs`
- Modify: catalogs and `TextKeys` for strings that are not already in Task 9
- Test: `LocalizedViewTests`

**Interfaces:**
- Consumes: `AssertCatalogued`, `TextKeys` from Task 9, `ActivityOptionLabelConverter` behaviour
- Produces: the mobile settings view catalogued. Shared sentences reuse Task 9 keys. Mobile-only sentences get new keys.

- [ ] **Step 1: Add the failing fact** for `src/EasyRedmineTool.Mobile/Views/SettingsView.axaml` and run it. Expected: FAIL.

- [ ] **Step 2: Move the literals**

Reuse `settings.apiKey`, `settings.save`, `settings.testConnection`, `settings.defaultActivity`, and `settings.weeklyTarget` when the German text matches. Add mobile-only keys:

| Key | German | English |
|---|---|---|
| `settings.connectionShort` | `Verbindung` | `Connection` |
| `settings.address` | `Redmine-Adresse` | `Redmine address` |
| `settings.apiKeyHint.mobile` | `Zu finden in Redmine unter „Mein Konto“ → „API-Zugriffsschlüssel“.` | `Find it in Redmine under “My account” → “API access key”.` |
| `settings.demo` | `Demo` | `Demo` |
| `settings.demo.idle` | the current idle paragraph | `No Redmine server to hand? The demo shows the app with sample tickets and time entries. A saved connection stays on this device and can be restored afterwards.` |
| `settings.demo.activeRestorable` | the current restorable paragraph | `The demo is on. Bookings stay on this device until you close the app and are not sent to a server. The previous connection is still on this device.` |
| `settings.demo.activeOnly` | the current demo-only paragraph | `The demo is on. Bookings stay on this device until you close the app and are not sent to a server. To use your own Redmine, enter the address and API key above and save.` |
| `settings.demo.start` | `Demo starten` | `Start demo` |
| `settings.demo.restore` | `Vorherige Verbindung wiederherstellen` | `Restore previous connection` |
| `settings.workTime` | `Arbeitszeit` | `Working time` |
| `settings.weeklyTargetHours` | `Wochenziel (Stunden)` | `Weekly target (hours)` |

Copy `ActivityOptionLabelConverter` into the Mobile project (Core does not reference Avalonia, so the converter cannot live in Core). Point the activity combo item template at it.

- [ ] **Step 3: Re-run the fact and build the Mobile project**

Expected: PASS and build succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Mobile/Views/SettingsView.axaml src/EasyRedmineTool.Mobile/Converters/ActivityOptionLabelConverter.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the iPhone settings screen.

EOF
)"
```

---

### Task 11: Desktop shell

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/Views/MainWindow.axaml`
- Modify: `src/EasyRedmineTool.Desktop/ViewModels/MainWindowViewModel.cs`
- Modify: catalogs and `TextKeys`
- Test: two `AssertCatalogued` facts for those paths

**Interfaces:**
- Consumes: `AssertCatalogued`, `UiFormats`, `TextKeys.WeekLabel` is not used here
- Produces: sidebar labels, tooltips, and view-model sentences come from the catalog. `Hell` / `Helles Design` become `Light` / `Light theme`. `Dunkel` becomes `Dark`. The product name `Time Tracker for Redmine` stays a literal and is allowlisted.

- [ ] **Step 1: Add the two facts and confirm they fail**

- [ ] **Step 2: Catalog every user-visible literal in both files**

German values stay character-for-character. English uses British spelling (`Favourite` if the German source says `Favoriten`). Navigation: `Tickets` / `Tickets`, `Zeit buchen` / `Book time`, `Serienbuchung` / `Series booking`, `Auswertung` / `Summary`. Progress and update-banner sentences in `MainWindowViewModel` use `{0}` where they currently interpolate hours or a version. Hours in those sentences are `UiFormats.Hours` or `WorkTargets.FormatHours`, not a new `de-DE` call.

- [ ] **Step 3: Re-run the two facts and `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~MainWindow -p:DisableGitVersionTask=true`**

Expected: the new facts PASS. Existing main-window tests PASS. If one asserts a German window title, change the assertion to the catalog value under `UiLanguages.Use("de")` and restore German in `finally`.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/Views/MainWindow.axaml src/EasyRedmineTool.Desktop/ViewModels/MainWindowViewModel.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the desktop shell.

EOF
)"
```

---

### Task 12: iPhone shell

**Files:**
- Modify: `src/EasyRedmineTool.Mobile/Views/MainView.axaml`
- Modify: `src/EasyRedmineTool.Mobile/ViewModels/MobileShellViewModel.cs`
- Modify: catalogs and `TextKeys`
- Test: two `AssertCatalogued` facts

**Interfaces:**
- Consumes: `AssertCatalogued`, catalog keys from Task 11 when the German text is identical (`Tickets`, `Book time`)
- Produces: tab labels and `PageTitle` come from the catalog. Reuse a key when the German source matches an existing value exactly; otherwise add a new key.

- [ ] **Step 1: Add the facts and confirm they fail**

- [ ] **Step 2: Move the literals**

Tab and title strings that duplicate the desktop navigation reuse those keys. Progress sentences in `MobileShellViewModel` follow the same `{0}` plus `UiFormats.Hours` rule as Task 11.

- [ ] **Step 3: Re-run the facts and build Mobile**

Expected: PASS and build succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Mobile/Views/MainView.axaml src/EasyRedmineTool.Mobile/ViewModels/MobileShellViewModel.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the iPhone shell.

EOF
)"
```

---

### Task 13: Ticket list

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/Views/TicketListView.axaml`
- Modify: `src/EasyRedmineTool.Core/ViewModels/TicketListViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/TicketListItemViewModel.cs`
- Modify: catalogs and `TextKeys`
- Test: three `AssertCatalogued` facts

**Interfaces:**
- Consumes: `UiFormats.Date`, `ILocalizedRefresh`
- Produces: `TicketListItemViewModel` implements `ILocalizedRefresh`, calls `UiText.Track(this)` in its constructor, and `RefreshLocalized` raises `OnPropertyChanged(string.Empty)`. Its last-booked date uses `UiFormats.Date`, not `InvariantCulture`. Project, status, and priority names stay server text.

- [ ] **Step 1: Add the three facts and confirm they fail**

- [ ] **Step 2: Move the literals and the date**

`TicketListItemViewModel` line that formats `last` with `dd.MM.yyyy` and `InvariantCulture` becomes `UiFormats.Date(last)`. Empty-state, filter, and load-status sentences in the view and `TicketListViewModel` go into the catalog. Where a sentence changes for one versus many tickets, add two keys and choose with `count == 1`. Do not add a plural helper.

- [ ] **Step 3: Re-run the facts and `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~TicketList -p:DisableGitVersionTask=true`**

Expected: PASS. Update an assertion that compared a German status sentence so it reads the catalog under German.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/Views/TicketListView.axaml src/EasyRedmineTool.Core/ViewModels/TicketListViewModel.cs src/EasyRedmineTool.Core/ViewModels/TicketListItemViewModel.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the ticket list.

EOF
)"
```

---

### Task 14: Booking and today’s entries

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/Views/TimeEntriesView.axaml`
- Modify: `src/EasyRedmineTool.Core/ViewModels/TimeEntriesViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/TodayTimeEntryRowViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/FavoriteTimeEntryRowViewModel.cs`
- Modify: catalogs and `TextKeys`
- Test: four `AssertCatalogued` facts

**Interfaces:**
- Consumes: `UiFormats`, `TextKeys`
- Produces: display strings use `UiFormats` and the catalog. The two assignments `Hours = entry.Hours.ToString("0.##", CultureInfo.InvariantCulture)` and `Hours = _entry.Hours.ToString("0.##", CultureInfo.InvariantCulture)` in `TodayTimeEntryRowViewModel` stay exactly as they are.

- [ ] **Step 1: Add the four facts and confirm they fail**

- [ ] **Step 2: Move display copy only**

`HoursDisplay` in `TodayTimeEntryRowViewModel` becomes `UiFormats.Hours(_entry.Hours)`. `TimeEntriesViewModel` today’s total uses `UiFormats.Hours`. `FavoriteTimeEntryRowViewModel` date labels use `UiFormats.DateWithWeekday` and `UiFormats.ShortWeekday`. `Kein Datum` becomes a catalog key `booking.noDate` / `No date`. Booking confirmation sentences use `{0}` for the formatted hours and `{1}` for `UiFormats.Date`. Activity fallback `Aktivität #{id}` becomes a catalog template. Do not change the edit-field assignments named above.

- [ ] **Step 3: Re-run the facts and the time-entry test filters `TimeEntries`, `TodayTimeEntry`, and `FavoriteTimeEntry`**

Expected: PASS.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/Views/TimeEntriesView.axaml src/EasyRedmineTool.Core/ViewModels/TimeEntriesViewModel.cs src/EasyRedmineTool.Core/ViewModels/TodayTimeEntryRowViewModel.cs src/EasyRedmineTool.Core/ViewModels/FavoriteTimeEntryRowViewModel.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate booking and today’s time entries.

EOF
)"
```

---

### Task 15: Series booking

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/Views/SeriesBookingView.axaml`
- Modify: `src/EasyRedmineTool.Core/ViewModels/SeriesBookingViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/SeriesCalendarCellViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/SeriesBookingPreviewRowViewModel.cs`
- Modify: catalogs and `TextKeys`
- Test: four `AssertCatalogued` facts

**Interfaces:**
- Consumes: `UiFormats`, `UiText.Track`
- Produces: `SeriesCalendarCellViewModel` and `SeriesBookingPreviewRowViewModel` call `UiText.Track(this)` and implement `RefreshLocalized` as `OnPropertyChanged(string.Empty)`. `DayLabel` uses `UiFormats.ShortDate`. Preview `DateLabel` uses `UiFormats.Date`. `DayOfWeekLabel` uses `Date.ToString("dddd", UiLanguages.Current.Culture)`.

- [ ] **Step 1: Add the four facts and confirm they fail**

- [ ] **Step 2: Move the view, the summary, and the calendar sentences**

The summary at `SeriesBookingViewModel` around the interpolated `$"{selected.Count} Einträge, {totalHours} Stunden gesamt"` becomes two catalog templates chosen with `selected.Count == 1`:

- `series.summary.one`: `1 Eintrag, {0} gesamt` / `1 entry, {0} total`
- `series.summary.many`: `{0} Einträge, {1} gesamt` / `{0} entries, {1} total`

`{0}` or `{1}` that represent hours are `UiFormats.Hours`, not `InvariantCulture`. Calendar `StateText` and `ToolTip` strings (`doppelt`, `gebucht`, `ausgelassen`, and the four tooltip sentences) become keys. Dates inside those tooltips use `UiFormats.Date`. `SeriesBookingView.axaml` placeholders and labels, including `Ticket wählen …` / `Choose a ticket…`, follow the Task 8 binding pattern.

- [ ] **Step 3: Re-run the facts and `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~SeriesBooking -p:DisableGitVersionTask=true`**

Expected: PASS. Adjust assertions that locked a German summary so they use the catalog under German.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/Views/SeriesBookingView.axaml src/EasyRedmineTool.Core/ViewModels/SeriesBookingViewModel.cs src/EasyRedmineTool.Core/ViewModels/SeriesCalendarCellViewModel.cs src/EasyRedmineTool.Core/ViewModels/SeriesBookingPreviewRowViewModel.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate series booking.

EOF
)"
```

---

### Task 16: Weekly summary

**Files:**
- Modify: `src/EasyRedmineTool.Desktop/Views/WeeklySummaryView.axaml`
- Modify: `src/EasyRedmineTool.Core/ViewModels/WeeklySummaryViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/WeeklyChartModels.cs`
- Modify: `src/EasyRedmineTool.Core/ViewModels/WeeklyHoursRowViewModel.cs`
- Modify: `src/EasyRedmineTool.Core/Models/TimeEntries/WeeklyTicketHoursDto.cs`
- Modify: catalogs and `TextKeys`
- Test: five `AssertCatalogued` facts

**Interfaces:**
- Consumes: `TextKeys.WeekLabel`, `UiFormats.Hours`, `UiText.Track`
- Produces: `WeeklyChartBarViewModel.Label` is `UiText.Instance.Get(TextKeys.WeekLabel, Week)`. `ToolTip` uses that label plus `WorkTargets.FormatHours`. `TicketShareRowViewModel` and `WeeklyTicketHoursDto` implement `INotifyPropertyChanged` and `ILocalizedRefresh`, call `UiText.Track(this)`, and `HoursDisplay` uses `UiFormats.Hours` (the DTO’s private `FormatHours` is removed). `WeeklyHoursRowViewModel` already extends `ViewModelBase`; its hour property uses `UiFormats.Hours`.

- [ ] **Step 1: Add the five facts and confirm they fail**

`WeeklyChartModels.cs` contains both `WeeklyChartBarViewModel` and `TicketShareRowViewModel`; one fact covers that file.

- [ ] **Step 2: Move the summary copy and the week label**

Remove the local `CultureInfo.GetCultureInfo("de-DE")` in `WeeklySummaryViewModel`. Quarter and week sentences use the catalog. A week heading that currently says `KW {week}` uses `TextKeys.WeekLabel`.

- [ ] **Step 3: Re-run the facts and `dotnet test tests/EasyRedmineTool.Tests/EasyRedmineTool.Tests.csproj --filter FullyQualifiedName~Weekly -p:DisableGitVersionTask=true`**

Expected: PASS.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Desktop/Views/WeeklySummaryView.axaml src/EasyRedmineTool.Core/ViewModels/WeeklySummaryViewModel.cs src/EasyRedmineTool.Core/ViewModels/WeeklyChartModels.cs src/EasyRedmineTool.Core/ViewModels/WeeklyHoursRowViewModel.cs src/EasyRedmineTool.Core/Models/TimeEntries/WeeklyTicketHoursDto.cs src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the weekly summary.

EOF
)"
```

---

### Task 17: iPhone booking, today, and tickets

**Files:**
- Modify: `src/EasyRedmineTool.Mobile/Views/BookView.axaml`
- Modify: `src/EasyRedmineTool.Mobile/Views/TodayView.axaml`
- Modify: `src/EasyRedmineTool.Mobile/Views/TicketsView.axaml`
- Modify: catalogs and `TextKeys`
- Test: three `AssertCatalogued` facts

**Interfaces:**
- Consumes: keys already added for desktop booking, today, and tickets
- Produces: the three mobile views have no hardcoded UI strings. Identical German source reuses the desktop key. Different wording gets a new key with the `mobile.` prefix.

- [ ] **Step 1: Add the three facts and confirm they fail**

- [ ] **Step 2: Move the literals**

`Bitte wählen …` is `booking.choose` / `Please choose…` if desktop booking has not already added that exact German string. Delete confirmations reuse the desktop key when the German sentence matches `Diesen Zeiteintrag wirklich löschen?` / `Delete this time entry?`. Empty today text that differs from desktop gets `mobile.today.empty`.

- [ ] **Step 3: Re-run the facts and `dotnet test tests/EasyRedmineTool.Mobile.Tests/EasyRedmineTool.Mobile.Tests.csproj -p:DisableGitVersionTask=true`**

Expected: facts PASS and the mobile test project PASS. If a mobile test asserts a German button label, point it at the catalog under German.

- [ ] **Step 4: Commit**

```bash
git add src/EasyRedmineTool.Mobile/Views/BookView.axaml src/EasyRedmineTool.Mobile/Views/TodayView.axaml src/EasyRedmineTool.Mobile/Views/TicketsView.axaml src/EasyRedmineTool.Core/Localization tests/EasyRedmineTool.Tests/LocalizedViewTests.cs
git commit -m "$(cat <<'EOF'
Translate the iPhone booking, today, and ticket screens.

EOF
)"
```

---

### Task 18: Key parity across the whole UI

**Files:**
- Modify: `tests/EasyRedmineTool.Tests/LocalizedViewTests.cs`
- Modify: any catalog key that the new fact shows is missing

**Interfaces:**
- Consumes: `TextKeys`, both JSON files, `AssertCatalogued`
- Produces: one fact that reflects every `public const string` on `TextKeys` and asserts both catalogs contain it, and one fact that runs `AssertCatalogued` on every file from Tasks 7–17 plus `src/EasyRedmineTool.Desktop/App.axaml.cs` and `src/EasyRedmineTool.Mobile/App.axaml.cs`.

- [ ] **Step 1: Add the two facts**

The file list is exactly:

- `src/EasyRedmineTool.Desktop/App.axaml.cs`
- `src/EasyRedmineTool.Mobile/App.axaml.cs`
- `src/EasyRedmineTool.Desktop/Views/AboutView.axaml`
- `src/EasyRedmineTool.Desktop/Views/SettingsView.axaml`
- `src/EasyRedmineTool.Desktop/Views/MainWindow.axaml`
- `src/EasyRedmineTool.Desktop/Views/TicketListView.axaml`
- `src/EasyRedmineTool.Desktop/Views/TimeEntriesView.axaml`
- `src/EasyRedmineTool.Desktop/Views/SeriesBookingView.axaml`
- `src/EasyRedmineTool.Desktop/Views/WeeklySummaryView.axaml`
- `src/EasyRedmineTool.Mobile/Views/SettingsView.axaml`
- `src/EasyRedmineTool.Mobile/Views/MainView.axaml`
- `src/EasyRedmineTool.Mobile/Views/BookView.axaml`
- `src/EasyRedmineTool.Mobile/Views/TodayView.axaml`
- `src/EasyRedmineTool.Mobile/Views/TicketsView.axaml`
- `src/EasyRedmineTool.Desktop/ViewModels/MainWindowViewModel.cs`
- `src/EasyRedmineTool.Mobile/ViewModels/MobileShellViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/TicketListViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/TicketListItemViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/TimeEntriesViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/TodayTimeEntryRowViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/FavoriteTimeEntryRowViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/SeriesBookingViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/SeriesCalendarCellViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/SeriesBookingPreviewRowViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/WeeklySummaryViewModel.cs`
- `src/EasyRedmineTool.Core/ViewModels/WeeklyChartModels.cs`
- `src/EasyRedmineTool.Core/ViewModels/WeeklyHoursRowViewModel.cs`
- `src/EasyRedmineTool.Core/Models/TimeEntries/WeeklyTicketHoursDto.cs`

The XAML scanner also extracts indexer keys matching `Binding [key]` or `Binding Path=[key]` and asserts each key exists in both catalogs. The constant scan does the same for `TextKeys`. A third assertion deserializes both embedded catalogs with `UiTextJsonContext` and asserts the key sequences are equal and non-empty.

- [ ] **Step 2: Run the whole suite**

```bash
dotnet test EasyRedmineTool.slnx -p:DisableGitVersionTask=true
```

Expected: PASS, including the new facts. Fix any file the fact names. Do not allowlist a sentence to make it pass. `Time Tracker for Redmine` and `https://redmine.example.com/` are the only literal exceptions.

- [ ] **Step 3: Commit**

```bash
git add tests/EasyRedmineTool.Tests/LocalizedViewTests.cs src/EasyRedmineTool.Core/Localization
git commit -m "$(cat <<'EOF'
Check that every UI string exists in German and English.

EOF
)"
```
