namespace EasyRedmineTool.Core.Localization;

using System.Text.Json.Serialization;

[JsonSourceGenerationOptions]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class UiTextJsonContext : JsonSerializerContext;
