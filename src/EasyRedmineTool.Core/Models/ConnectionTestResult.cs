namespace EasyRedmineTool.Core.Models;

public class ConnectionTestResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    /// <summary>Catalog key the message was rendered from; lets the UI re-render it after a language switch.</summary>
    public string? MessageKey { get; set; }
    public object[] MessageArgs { get; set; } = [];
    public string? UserDisplayName { get; set; }
}
