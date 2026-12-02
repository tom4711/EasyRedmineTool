namespace EasyRedmineTool.Tests;

using System.Text.RegularExpressions;

public sealed class LocalizedViewTests
{
    private static readonly string[] AllowedLiterals = ["Time Tracker for Redmine", "https://redmine.example.com/"];

    private static readonly Regex UiAttribute = new(
        """(?<![\w.])(?<name>Text|PlaceholderText|Header|ToolTip\.Tip|AutomationProperties\.Name|Content)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)')""",
        RegexOptions.CultureInvariant);

    private static readonly Regex MarkupExtensionText = new(
        @"(?<![\w.])Text\s*=\s*\p{L}",
        RegexOptions.CultureInvariant);

    private static readonly Regex StringLiteral = new(
        """"(?:[^"\\\r\n]|\\.)*"""",
        RegexOptions.CultureInvariant);

    [Fact]
    public void About_view_has_no_hardcoded_ui_strings() =>
        AssertCatalogued("src/EasyRedmineTool.Desktop/Views/AboutView.axaml");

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
            foreach (Match match in StringLiteral.Matches(text))
            {
                if (match.Value.IndexOfAny(['ä', 'ö', 'ü', 'Ä', 'Ö', 'Ü', 'ß']) >= 0)
                    offenders.Add(match.Value);
            }
        }
        else
        {
            Assert.Fail($"Unsupported file type: {relativePath}");
        }

        Assert.True(offenders.Count == 0,
            $"Hardcoded UI strings in {relativePath}:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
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
