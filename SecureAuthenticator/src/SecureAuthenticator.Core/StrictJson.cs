using System.Text.Json;
namespace SecureAuthenticator.Core;
public static class StrictJson
{
    public static JsonDocument Parse(string text, int maxLength = CapacityLimits.MaximumJsonCharacters)
    {
        if (text.Length > maxLength) throw new FormatException("JSON 文件过大。");
        JsonDocument? document = null;
        try
        {
            document = JsonDocument.Parse(text.TrimStart('\uFEFF'), new JsonDocumentOptions { MaxDepth = 16 });
            Validate(document.RootElement);
            return document;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        { document?.Dispose(); throw new FormatException("JSON 格式无效、嵌套过深或包含重复字段。"); }
    }
    private static void Validate(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in value.EnumerateObject())
            {
                if (!keys.Add(property.Name)) throw new FormatException();
                Validate(property.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray()) Validate(item);
    }
}
