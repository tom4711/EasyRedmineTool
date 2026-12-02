namespace EasyRedmineTool.Tests;

using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;

public sealed class LocalizedViewTests
{
    private static readonly string[] AllowedLiterals = ["Time Tracker for Redmine", "https://redmine.example.com/"];

    private static readonly SearchValues<char> UmlautChars = SearchValues.Create("äöüÄÖÜß");

    private static readonly Regex UiAttribute = new(
        """(?<![\w.])(?<name>Text|PlaceholderText|Header|ToolTip\.Tip|AutomationProperties\.Name|Content)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)')""",
        RegexOptions.CultureInvariant);

    private static readonly Regex MarkupExtensionText = new(
        @"(?<![\w.])Text\s*=\s*\p{L}",
        RegexOptions.CultureInvariant);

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
    public void Mobile_shell_view_model_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Mobile/ViewModels/MobileShellViewModel.cs");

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
