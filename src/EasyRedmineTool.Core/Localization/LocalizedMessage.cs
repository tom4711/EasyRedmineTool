namespace EasyRedmineTool.Core.Localization;

/// <summary>
/// A status or warning line kept as state (catalog key plus raw arguments, or a literal text) so it is
/// rendered in the active language each time it is read instead of being frozen at the moment it was set.
/// </summary>
/// <remarks>
/// <see cref="double"/> arguments are rendered as hours and <see cref="DateTime"/> arguments as dates through
/// <see cref="UiFormats"/>; an <see cref="Exception"/> argument renders as its message each time, so a catalog
/// prefix inside that message follows the active language while the exception text itself stays as thrown;
/// every other argument is passed through unchanged. Literal text is not translated.
/// </remarks>
public readonly struct LocalizedMessage
{
    private readonly string? _key;
    private readonly object[]? _args;
    private readonly string? _literal;
    private readonly Exception? _exception;

    private LocalizedMessage(string? key, object[]? args, string? literal, Exception? exception = null)
    {
        _key = key;
        _args = args;
        _literal = literal;
        _exception = exception;
    }

    public static LocalizedMessage None => default;

    public static LocalizedMessage Literal(string? text) =>
        string.IsNullOrEmpty(text) ? default : new LocalizedMessage(null, null, text);

    public static LocalizedMessage FromKey(string key, params object[] args)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return new LocalizedMessage(key, args, null);
    }

    /// <summary>Renders <see cref="Exception.Message"/> in the language active at read time.</summary>
    public static LocalizedMessage FromException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return new LocalizedMessage(null, null, null, exception);
    }

    public bool IsEmpty => _exception is null && _key is null && string.IsNullOrEmpty(_literal);

    public bool IsKey(string key) => string.Equals(_key, key, StringComparison.Ordinal);

    public string Render()
    {
        if (_exception is not null)
        {
            return _exception.Message;
        }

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
                Exception exception => exception.Message,
                var other => other
            };
        }

        return UiText.Instance.Get(_key, rendered);
    }

    public override string ToString() => Render();
}
