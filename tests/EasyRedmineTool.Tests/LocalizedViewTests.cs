namespace EasyRedmineTool.Tests;

using System.Buffers;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using EasyRedmineTool.Core.Localization;

public sealed class LocalizedViewTests
{
    private static readonly string[] AllowedLiterals = ["Time Tracker for Redmine", "https://redmine.example.com/"];

    private static readonly SearchValues<char> UmlautChars = SearchValues.Create("äöüÄÖÜß");

    private static readonly HashSet<string> KnownCatalogKeys = typeof(TextKeys)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral && field.FieldType == typeof(string))
        .Select(field => (string)field.GetRawConstantValue()!)
        .ToHashSet(StringComparer.Ordinal);

    private static readonly Regex CatalogKeyPattern = new(
        @"^[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z0-9_]+)+$",
        RegexOptions.CultureInvariant);

    private static readonly Regex StandardNumericFormatPattern = new(
        @"^[A-Za-z][0-9]{0,2}$",
        RegexOptions.CultureInvariant);

    private static readonly Regex CustomNumericFormatPattern = new(
        @"^[0#.,%‰;+\-()]+$",
        RegexOptions.CultureInvariant);

    private static readonly Regex DateFormatPattern = new(
        @"^(?:(?<![A-Za-z])(?:d{1,4}|M{1,4}|y{1,5}|H{1,2}|h{1,2}|m{1,2}|s{1,2}|f{1,7}|F{1,7}|t{1,2}|z{1,3}|K|g{1,2})(?![A-Za-z])|[ ,.\-/:])+$",
        RegexOptions.CultureInvariant);

    private static readonly Regex MultiCharDateToken = new(
        @"(?<![A-Za-z])(?:d{2,4}|M{2,4}|y{2,5}|H{2}|h{2}|m{2}|s{2}|f{2,7}|F{2,7}|t{2}|z{2,3}|g{2})(?![A-Za-z])",
        RegexOptions.CultureInvariant);

    private static readonly Regex CompositePlaceholderPattern = new(
        @"\{(?:\d+(?:,[+-]?\d+)?(?::(?<fmt>[^}]*))?)\}",
        RegexOptions.CultureInvariant);

    private static readonly Regex InterpolatedPlaceholderPattern = new(
        @"\{\}(?::(?<fmt>[A-Za-z][0-9]{0,2}|[0#.,%‰;+\-()]+))?",
        RegexOptions.CultureInvariant);

    private static readonly Regex UiAttribute = new(
        """(?<![\w.])(?<name>Text|PlaceholderText|Header|ToolTip\.Tip|AutomationProperties\.Name|Content)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)')""",
        RegexOptions.CultureInvariant);

    private static readonly Regex MarkupExtensionText = new(
        @"(?<![\w.])Text\s*=\s*\p{L}",
        RegexOptions.CultureInvariant);

    private static readonly Regex MarkupExtensionStringFormat = new(
        @"(?<![\w.])StringFormat\s*=\s*",
        RegexOptions.CultureInvariant);

    private static readonly string[] LocalizedSourceFiles =
    [
        "src/EasyRedmineTool.Desktop/App.axaml.cs",
        "src/EasyRedmineTool.Mobile/App.axaml.cs",
        "src/EasyRedmineTool.Desktop/Views/AboutView.axaml",
        "src/EasyRedmineTool.Desktop/Views/SettingsView.axaml",
        "src/EasyRedmineTool.Desktop/Views/MainWindow.axaml",
        "src/EasyRedmineTool.Desktop/Views/TicketListView.axaml",
        "src/EasyRedmineTool.Desktop/Views/TimeEntriesView.axaml",
        "src/EasyRedmineTool.Desktop/Views/SeriesBookingView.axaml",
        "src/EasyRedmineTool.Desktop/Views/WeeklySummaryView.axaml",
        "src/EasyRedmineTool.Mobile/Views/SettingsView.axaml",
        "src/EasyRedmineTool.Mobile/Views/MainView.axaml",
        "src/EasyRedmineTool.Mobile/Views/BookView.axaml",
        "src/EasyRedmineTool.Mobile/Views/TodayView.axaml",
        "src/EasyRedmineTool.Mobile/Views/TicketsView.axaml",
        "src/EasyRedmineTool.Desktop/ViewModels/MainWindowViewModel.cs",
        "src/EasyRedmineTool.Mobile/ViewModels/MobileShellViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/TicketListViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/TicketListItemViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/TimeEntriesViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/TodayTimeEntryRowViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/FavoriteTimeEntryRowViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/SeriesBookingViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/SeriesCalendarCellViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/SeriesBookingPreviewRowViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/WeeklySummaryViewModel.cs",
        "src/EasyRedmineTool.Core/ViewModels/WeeklyChartModels.cs",
        "src/EasyRedmineTool.Core/ViewModels/WeeklyHoursRowViewModel.cs",
        "src/EasyRedmineTool.Core/Models/TimeEntries/WeeklyTicketHoursDto.cs",
    ];

    private static readonly Regex XamlIndexerKeyPattern = new(
        @"Binding\s+(?:Path\s*=\s*)?\[(?<key>[^\]]+)\]",
        RegexOptions.CultureInvariant);

    [Fact]
    public void Every_text_key_exists_in_both_catalogs()
    {
        var german = ReadEmbeddedCatalog("de");
        var english = ReadEmbeddedCatalog("en");

        var missingGerman = KnownCatalogKeys.Where(key => !HasTranslation(german, key)).Order().ToList();
        var missingEnglish = KnownCatalogKeys.Where(key => !HasTranslation(english, key)).Order().ToList();

        Assert.True(KnownCatalogKeys.Count > 0, "TextKeys declares no constants.");
        Assert.True(missingGerman.Count == 0, $"Keys missing or empty in de.json: {string.Join(", ", missingGerman)}");
        Assert.True(missingEnglish.Count == 0, $"Keys missing or empty in en.json: {string.Join(", ", missingEnglish)}");
    }

    [Fact]
    public void Every_xaml_indexer_key_exists_in_both_catalogs()
    {
        var german = ReadEmbeddedCatalog("de");
        var english = ReadEmbeddedCatalog("en");
        var offenders = new List<string>();
        var keysSeen = 0;

        foreach (var relativePath in LocalizedSourceFiles.Where(file => file.EndsWith(".axaml", StringComparison.Ordinal)))
        {
            var text = File.ReadAllText(Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));
            foreach (Match match in XamlIndexerKeyPattern.Matches(text))
            {
                keysSeen++;
                var key = match.Groups["key"].Value.Trim();
                if (!HasTranslation(german, key))
                    offenders.Add($"{relativePath}: [{key}] missing or empty in de.json");
                if (!HasTranslation(english, key))
                    offenders.Add($"{relativePath}: [{key}] missing or empty in en.json");
            }
        }

        Assert.True(keysSeen > 0, "No XAML indexer keys found; the scanner pattern no longer matches the views.");
        Assert.True(offenders.Count == 0, $"XAML keys without catalog entries:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void Catalogs_have_the_same_non_empty_key_sequence()
    {
        var german = ReadEmbeddedCatalog("de");
        var english = ReadEmbeddedCatalog("en");

        Assert.NotEmpty(german);
        Assert.NotEmpty(english);
        Assert.Equal(german.Keys, english.Keys);
    }

    [Fact]
    public void Every_localized_source_file_has_no_hardcoded_ui_strings()
    {
        foreach (var relativePath in LocalizedSourceFiles)
            AssertCatalogued(relativePath);
    }

    private static bool HasTranslation(Dictionary<string, string> catalog, string key) =>
        catalog.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value);

    private static Dictionary<string, string> ReadEmbeddedCatalog(string languageId)
    {
        using var stream = typeof(UiText).Assembly.GetManifestResourceStream($"EasyRedmineTool.Core.Localization.{languageId}.json");
        Assert.NotNull(stream);
        return System.Text.Json.JsonSerializer.Deserialize(stream, UiTextJsonContext.Default.DictionaryStringString)
            ?? throw new InvalidOperationException($"Catalog {languageId} deserialized to null.");
    }

    [Fact]
    public void About_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/AboutView.axaml");

    [Fact]
    public void Settings_desktop_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/SettingsView.axaml");

    [Fact]
    public void Settings_mobile_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Mobile/Views/SettingsView.axaml");

    [Fact]
    public void Settings_view_model_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Core/ViewModels/SettingsViewModel.cs");

    [Fact]
    public void Main_window_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/MainWindow.axaml");

    [Fact]
    public void Main_window_view_model_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/ViewModels/MainWindowViewModel.cs");

    [Fact]
    public void Mobile_main_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Mobile/Views/MainView.axaml");

    [Fact]
    public void Mobile_shell_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Mobile/ViewModels/MobileShellViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Mobile_book_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Mobile/Views/BookView.axaml");

    [Fact]
    public void Mobile_today_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Mobile/Views/TodayView.axaml");

    [Fact]
    public void Mobile_tickets_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Mobile/Views/TicketsView.axaml");

    [Fact]
    public void Ticket_list_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/TicketListView.axaml");

    [Fact]
    public void Ticket_list_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/TicketListViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Ticket_list_item_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/TicketListItemViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Time_entries_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/TimeEntriesView.axaml");

    [Fact]
    public void Time_entries_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/TimeEntriesViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Today_time_entry_row_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/TodayTimeEntryRowViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Favorite_time_entry_row_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/FavoriteTimeEntryRowViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Series_booking_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/SeriesBookingView.axaml");

    [Fact]
    public void Series_booking_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/SeriesBookingViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Series_calendar_cell_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/SeriesCalendarCellViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Series_booking_preview_row_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/SeriesBookingPreviewRowViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Weekly_summary_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/WeeklySummaryView.axaml");

    [Fact]
    public void Weekly_summary_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/WeeklySummaryViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Weekly_chart_models_have_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/WeeklyChartModels.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Weekly_hours_row_view_model_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/ViewModels/WeeklyHoursRowViewModel.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Weekly_ticket_hours_dto_has_no_hardcoded_ui_strings()
    {
        const string path = "src/EasyRedmineTool.Core/Models/TimeEntries/WeeklyTicketHoursDto.cs";
        AssertCatalogued(path);
        AssertNoHardcodedSentences(path);
    }

    [Fact]
    public void Sentence_without_umlauts_fails_mobile_shell_sentence_guard() =>
        WithTempCsFile(
            "class Sample {\n    string Title = \"Zeit buchen\";\n    string Progress(string a, string b) => $\"{a} von {b}\";\n}\n",
            relativePath =>
            {
                var ex = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertNoHardcodedSentences(relativePath));
                Assert.Contains("Zeit buchen", ex.Message);
                Assert.Contains("{} von {}", ex.Message);
            });

    [Fact]
    public void Empty_strings_format_patterns_catalog_keys_and_urls_pass_sentence_guard() =>
        WithTempCsFile(
            """
            class Sample
            {
                string Empty = "";
                string Numeric = "0.##";
                string DateDe = "dddd, dd.MM.yyyy";
                string DateEn = "d MMM yyyy";
                string Composite = "{0:F2} {1:0.##}";
                string Key = "shell.progress.label";
                string Url = "https://redmine.example.com/";
            }
            """,
            AssertNoHardcodedSentences);

    [Fact]
    public void Verbatim_multiline_string_with_umlaut_on_second_line_fails() =>
        WithTempCsFile(
            "class Sample {\n    string Value = @\"first line\nsecond line ä\";\n}\n",
            relativePath =>
            {
                var ex = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertCatalogued(relativePath));
                Assert.Contains("first line\nsecond line ä", ex.Message);
            });

    [Fact]
    public void Raw_multiline_string_with_umlaut_on_second_line_fails() =>
        WithTempCsFile(
            "class Sample {\n    string Value = \"\"\"\n        first line\n        second line ö\n        \"\"\";\n}\n",
            relativePath =>
            {
                var ex = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertCatalogued(relativePath));
                Assert.Contains("first line\n        second line ö", ex.Message);
            });

    [Fact]
    public void Comments_with_umlauts_are_not_flagged() =>
        WithTempCsFile(
            "// Kommentar mit ä und \"ü\" sowie @\"ö\"\n/* Blockkommentar\n   mit Ä Ö Ü ß und \"ä\"\n*/\nclass Sample {\n    string Value = \"English only\";\n}\n",
            AssertCatalogued);

    [Fact]
    public void Markup_extension_string_format_with_letters_fails_while_symbol_prefix_passes() =>
        WithTempAxamlFile(
            """
            <UserControl>
              <TextBlock Text="{Binding Id, StringFormat=#\{0\}}" />
              <Button Content="{Binding StringFormat={}{0} h}" />
            </UserControl>
            """,
            relativePath =>
            {
                var ex = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertCatalogued(relativePath));
                Assert.Contains("StringFormat={}{0} h", ex.Message);
                Assert.DoesNotContain("#\\{0\\}", ex.Message);
            });

    private static void WithTempAxamlFile(string contents, Action<string> test)
    {
        var repoRoot = FindRepoRoot();
        var dir = Path.Combine(repoRoot, ".artifacts");
        Directory.CreateDirectory(dir);
        var fileName = $"localized-view-test-{Guid.NewGuid():N}.axaml";
        var fullPath = Path.Combine(dir, fileName);
        File.WriteAllText(fullPath, contents);
        try
        {
            test($".artifacts/{fileName}");
        }
        finally
        {
            File.Delete(fullPath);
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                Directory.Delete(dir);
        }
    }

    private static void WithTempCsFile(string contents, Action<string> test)
    {
        var repoRoot = FindRepoRoot();
        var dir = Path.Combine(repoRoot, ".artifacts");
        Directory.CreateDirectory(dir);
        var fileName = $"localized-view-test-{Guid.NewGuid():N}.cs";
        var fullPath = Path.Combine(dir, fileName);
        File.WriteAllText(fullPath, contents);
        try
        {
            test($".artifacts/{fileName}");
        }
        finally
        {
            File.Delete(fullPath);
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                Directory.Delete(dir);
        }
    }

    internal static void AssertCatalogued(string relativePath)
    {
        var path = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"File not found: {relativePath}");
        var text = File.ReadAllText(path);
        var offenders = new List<string>();

        if (path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase))
        {
            foreach (Match match in UiAttribute.Matches(text))
            {
                var value = match.Groups["value"].Value;
                if (value.StartsWith('{'))
                {
                    if (MarkupExtensionText.IsMatch(value))
                        offenders.Add($"{match.Groups["name"].Value}=\"{value}\" (literal Text= in markup extension)");
                    if (HasLiteralStringFormat(value))
                        offenders.Add($"{match.Groups["name"].Value}=\"{value}\" (literal StringFormat= in markup extension)");
                    continue;
                }

                if (value.Any(char.IsLetter) && !AllowedLiterals.Contains(value, StringComparer.Ordinal))
                    offenders.Add($"{match.Groups["name"].Value}=\"{value}\"");
            }
        }
        else if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var literal in ScanCsStringLiterals(text))
            {
                if (literal.AsSpan().ContainsAny(UmlautChars))
                    offenders.Add($"\"{literal}\"");
            }
        }
        else
        {
            Assert.Fail($"Unsupported file type: {relativePath}");
        }

        Assert.True(offenders.Count == 0,
            $"Hardcoded UI strings in {relativePath}:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    private static void AssertNoHardcodedSentences(string relativePath)
    {
        var path = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"File not found: {relativePath}");
        var text = File.ReadAllText(path);
        var offenders = ScanCsStringLiterals(text)
            .Where(IsHardcodedSentence)
            .Select(literal => $"\"{literal}\"")
            .ToList();

        Assert.True(offenders.Count == 0,
            $"Hardcoded UI sentences in {relativePath}:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    private static bool IsHardcodedSentence(string literal)
    {
        if (string.IsNullOrEmpty(literal))
            return false;

        if (KnownCatalogKeys.Contains(literal) || CatalogKeyPattern.IsMatch(literal))
            return false;

        if (IsUrl(literal))
            return false;

        if (IsFormatPattern(literal))
            return false;

        var stripped = StripFormatPlaceholders(literal);
        return stripped.Contains(' ') && stripped.Any(char.IsLetter);
    }

    private static bool IsUrl(string literal) =>
        (literal.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
         literal.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) &&
        Uri.TryCreate(literal, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static bool IsFormatPattern(string literal)
    {
        if (IsSingleFormatSpecifier(literal))
            return true;

        if (literal.StartsWith("{}:", StringComparison.Ordinal) && IsSingleFormatSpecifier(literal[3..]))
            return true;

        if ((literal.Contains('{') || literal.Contains('}')) && !StripFormatPlaceholders(literal).Any(char.IsLetter))
            return true;

        return false;
    }

    private static bool IsSingleFormatSpecifier(string spec)
    {
        if (string.IsNullOrEmpty(spec))
            return false;

        if (StandardNumericFormatPattern.IsMatch(spec) || CustomNumericFormatPattern.IsMatch(spec))
            return true;

        if (DateFormatPattern.IsMatch(spec) && spec.Any(char.IsLetter) && (!spec.Contains(' ') || MultiCharDateToken.IsMatch(spec)))
            return true;

        return false;
    }

    private static string StripFormatPlaceholders(string literal)
    {
        var withoutComposite = CompositePlaceholderPattern.Replace(
            literal,
            match =>
            {
                var fmt = match.Groups["fmt"];
                return !fmt.Success || fmt.Length == 0 || IsSingleFormatSpecifier(fmt.Value)
                    ? string.Empty
                    : match.Value;
            });

        return InterpolatedPlaceholderPattern.Replace(withoutComposite, string.Empty);
    }

    private static bool HasLiteralStringFormat(string markupExtension)
    {
        foreach (Match match in MarkupExtensionStringFormat.Matches(markupExtension))
        {
            var i = match.Index + match.Length;
            while (i < markupExtension.Length && char.IsWhiteSpace(markupExtension[i]))
                i++;

            var sb = new StringBuilder();
            if (i < markupExtension.Length && markupExtension[i] == '\'')
            {
                i++;
                while (i < markupExtension.Length && markupExtension[i] != '\'')
                {
                    if (markupExtension[i] == '\\' && i + 1 < markupExtension.Length)
                    {
                        sb.Append(markupExtension[i + 1]);
                        i += 2;
                        continue;
                    }

                    sb.Append(markupExtension[i++]);
                }
            }
            else
            {
                var braceDepth = 0;
                while (i < markupExtension.Length)
                {
                    var c = markupExtension[i];
                    if (c == '\\' && i + 1 < markupExtension.Length)
                    {
                        sb.Append(markupExtension[i + 1]);
                        i += 2;
                        continue;
                    }

                    if (c == '{') { braceDepth++; sb.Append(c); i++; continue; }
                    if (c == '}')
                    {
                        if (braceDepth == 0) break;
                        braceDepth--;
                        sb.Append(c);
                        i++;
                        continue;
                    }

                    if (c == ',' && braceDepth == 0) break;
                    sb.Append(c);
                    i++;
                }
            }

            var fmt = sb.ToString().Trim();
            if (fmt.StartsWith("{}", StringComparison.Ordinal))
                fmt = fmt[2..];

            if (!IsFormatPattern(fmt) && StripFormatPlaceholders(fmt).Any(char.IsLetter))
                return true;
        }

        return false;
    }

    private static List<string> ScanCsStringLiterals(string text)
    {
        var literals = new List<string>();
        var i = 0;
        ScanCode(text, ref i, stopAtClosingBraceCount: 0, isVerbatimOrRawHole: false, outerSb: null, literals);
        return literals;
    }

    private static void ScanCode(
        string text,
        ref int i,
        int stopAtClosingBraceCount,
        bool isVerbatimOrRawHole,
        StringBuilder? outerSb,
        List<string> literals)
    {
        var n = text.Length;
        var braceDepth = 0;
        var parenDepth = 0;
        var bracketDepth = 0;

        while (i < n)
        {
            var c = text[i];

            if (c == '/' && i + 1 < n && text[i + 1] == '/')
            {
                i += 2;
                while (i < n && text[i] != '\n' && text[i] != '\r')
                    i++;
                continue;
            }

            if (c == '/' && i + 1 < n && text[i + 1] == '*')
            {
                i += 2;
                while (i < n && !(i + 1 < n && text[i] == '*' && text[i + 1] == '/'))
                    i++;
                if (i + 1 < n)
                    i += 2;
                continue;
            }

            if (c == '\'')
            {
                i++;
                while (i < n && text[i] != '\'' && text[i] != '\r' && text[i] != '\n')
                    i += text[i] == '\\' && i + 1 < n ? 2 : 1;
                if (i < n && text[i] == '\'')
                    i++;
                continue;
            }

            if (c is '"' or '@' or '$' && TryScanStringLiteral(text, ref i, literals))
                continue;

            if (stopAtClosingBraceCount > 0)
            {
                if (c == '(') { parenDepth++; i++; continue; }
                if (c == ')') { if (parenDepth > 0) parenDepth--; i++; continue; }
                if (c == '[') { bracketDepth++; i++; continue; }
                if (c == ']') { if (bracketDepth > 0) bracketDepth--; i++; continue; }
                if (c == '{') { braceDepth++; i++; continue; }
                if (c == '}')
                {
                    if (braceDepth > 0)
                    {
                        braceDepth--;
                        i++;
                        continue;
                    }

                    ConsumeClosingBraces(text, ref i, stopAtClosingBraceCount);
                    return;
                }

                if (c == ':' && braceDepth == 0 && parenDepth == 0 && bracketDepth == 0 &&
                    (i + 1 >= n || text[i + 1] != ':'))
                {
                    i++;
                    outerSb?.Append(':');
                    while (i < n)
                    {
                        if (!isVerbatimOrRawHole && text[i] == '\\' && i + 1 < n)
                        {
                            outerSb?.Append(text, i, 2);
                            i += 2;
                            continue;
                        }

                        if (text[i] == '}')
                        {
                            ConsumeClosingBraces(text, ref i, stopAtClosingBraceCount);
                            return;
                        }

                        outerSb?.Append(text[i]);
                        i++;
                    }

                    return;
                }
            }

            i++;
        }
    }

    private static void ConsumeClosingBraces(string text, ref int i, int count)
    {
        var consumed = 0;
        while (consumed < count && i < text.Length && text[i] == '}')
        {
            consumed++;
            i++;
        }
    }

    private static bool TryScanStringLiteral(string text, ref int i, List<string> literals)
    {
        var n = text.Length;

        var p = i;
        var dollars = 0;
        while (p < n && text[p] == '$')
        {
            dollars++;
            p++;
        }

        var quotes = 0;
        while (p + quotes < n && text[p + quotes] == '"')
            quotes++;

        if (quotes >= 3)
        {
            i = p + quotes;
            var sb = new StringBuilder();
            while (i < n)
            {
                if (text[i] == '"')
                {
                    var q = 0;
                    while (i + q < n && text[i + q] == '"')
                        q++;
                    if (q >= quotes)
                    {
                        i += q;
                        break;
                    }

                    sb.Append(text, i, q);
                    i += q;
                    continue;
                }

                if (dollars > 0 && text[i] == '{')
                {
                    var b = 0;
                    while (i + b < n && text[i + b] == '{')
                        b++;
                    if (b < dollars)
                    {
                        sb.Append(text, i, b);
                        i += b;
                        continue;
                    }

                    if (b > dollars)
                        sb.Append('{', b - dollars);
                    i += b;
                    sb.Append("{}");
                    ScanCode(text, ref i, stopAtClosingBraceCount: dollars, isVerbatimOrRawHole: true, sb, literals);
                    continue;
                }

                sb.Append(text[i]);
                i++;
            }

            literals.Add(sb.ToString());
            return true;
        }

        var isVerbatim = false;
        var isInterpolated = false;
        var prefixLen = 0;

        if (text[i] == '@' && i + 1 < n && text[i + 1] == '"')
        {
            isVerbatim = true;
            prefixLen = 2;
        }
        else if (i + 2 < n &&
                 ((text[i] == '$' && text[i + 1] == '@' && text[i + 2] == '"') ||
                  (text[i] == '@' && text[i + 1] == '$' && text[i + 2] == '"')))
        {
            isVerbatim = true;
            isInterpolated = true;
            prefixLen = 3;
        }

        if (isVerbatim)
        {
            i += prefixLen;
            var sb = new StringBuilder();
            while (i < n)
            {
                if (text[i] == '"')
                {
                    if (i + 1 < n && text[i + 1] == '"')
                    {
                        sb.Append("\"\"");
                        i += 2;
                        continue;
                    }

                    i++;
                    break;
                }

                if (isInterpolated && text[i] == '{')
                {
                    if (i + 1 < n && text[i + 1] == '{')
                    {
                        sb.Append("{{");
                        i += 2;
                        continue;
                    }

                    i++;
                    sb.Append("{}");
                    ScanCode(text, ref i, stopAtClosingBraceCount: 1, isVerbatimOrRawHole: true, sb, literals);
                    continue;
                }

                sb.Append(text[i]);
                i++;
            }

            literals.Add(sb.ToString());
            return true;
        }

        if (text[i] == '"')
        {
            i += 1;
            isInterpolated = false;
        }
        else if (text[i] == '$' && i + 1 < n && text[i + 1] == '"')
        {
            i += 2;
            isInterpolated = true;
        }
        else
        {
            return false;
        }

        {
            var sb = new StringBuilder();
            while (i < n && text[i] != '\r' && text[i] != '\n')
            {
                if (text[i] == '\\')
                {
                    if (i + 1 < n)
                    {
                        sb.Append(text, i, 2);
                        i += 2;
                    }
                    else
                    {
                        sb.Append('\\');
                        i++;
                    }
                    continue;
                }

                if (text[i] == '"')
                {
                    i++;
                    break;
                }

                if (isInterpolated && text[i] == '{')
                {
                    if (i + 1 < n && text[i + 1] == '{')
                    {
                        sb.Append("{{");
                        i += 2;
                        continue;
                    }

                    i++;
                    sb.Append("{}");
                    ScanCode(text, ref i, stopAtClosingBraceCount: 1, isVerbatimOrRawHole: false, sb, literals);
                    continue;
                }

                sb.Append(text[i]);
                i++;
            }

            literals.Add(sb.ToString());
            return true;
        }
    }

    private static string FindRepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "EasyRedmineTool.slnx")))
                    return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not locate the repo root (EasyRedmineTool.slnx).");
    }
}
