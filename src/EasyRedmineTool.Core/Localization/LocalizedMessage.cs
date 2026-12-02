namespace EasyRedmineTool.Core.Localization;

/// <summary>
/// A status or warning line kept as state (catalog key plus raw arguments, or a literal text) so it is
/// rendered in the active language each time it is read instead of being frozen at the moment it was set.
/// </summary>
/// <remarks>
/// <see cref="double"/> arguments are rendered as hours and <see cref="DateTime"/> arguments as dates through
/// <see cref="UiFormats"/>; every other argument is passed through unchanged. Literal text (for example a
/// message returned by a service) is not translated.
/// </remarks>
public readonly struct LocalizedMessage
{
    private readonly string? _key;
    private readonly object[]? _args;
    private readonly string? _literal;

    private LocalizedMessage(string? key, object[]? args, string? literal)
    {
        _key = key;
        _args = args;
        _literal = literal;
    }

    public static LocalizedMessage None => default;

    public static LocalizedMessage Literal(string? text) =>
        string.IsNullOrEmpty(text) ? default : new LocalizedMessage(null, null, text);

    public static LocalizedMessage FromKey(string key, params object[] args)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return new LocalizedMessage(key, args, null);
    }

    public bool IsEmpty => _key is null && string.IsNullOrEmpty(_literal);

    public bool IsKey(string key) => string.Equals(_key, key, StringComparison.Ordinal);

    public string Render()
    {
        if (_key is null)
        {
            return _literal ?? string.Empty;
        }

        var args = _args ?? [];
        var rendered = new object[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            rendered[i] = args[i] switch
            {
                double hours => UiFormats.Hours(hours),
                DateTime date => UiFormats.Date(date),
                var other => other
            };
        }

        return UiText.Instance.Get(_key, rendered);
    }

    public override string ToString() => Render();
}
