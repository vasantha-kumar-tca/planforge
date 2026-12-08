using System.Text;
using System.Text.Json;

namespace ReqMapper.Agents.ExternalTools;

/// <summary>Turns what an external tool returned into plain text for the model. An MCP-style result is a JSON object whose <c>content</c> items carry the text.</summary>
internal static class ExternalToolResultText
{
    /// <summary>The text of a result, and whether the server flagged it as an error.</summary>
    public static (string Text, bool IsError) Read(object? result) => result switch
    {
        null => (string.Empty, false),
        string text => (text, false),
        JsonElement element => ReadJson(element),
        _ => (result.ToString() ?? string.Empty, false),
    };

    private static (string Text, bool IsError) ReadJson(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return (element.GetString() ?? string.Empty, false);
        }

        bool isError = element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty("isError", out JsonElement flag)
            && flag.ValueKind == JsonValueKind.True;

        StringBuilder text = new();
        AppendStrings(element, text);

        return (text.ToString().TrimEnd(), isError);
    }

    /// <summary>Text of the <c>text</c> properties and plain strings; type names and flags are not part of the answer.</summary>
    private static void AppendStrings(JsonElement element, StringBuilder text)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                text.AppendLine(element.GetString());
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    AppendStrings(item, text);
                }

                break;
            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject().Where(property => property.Name is not ("type" or "isError")))
                {
                    AppendStrings(property.Value, text);
                }

                break;
        }
    }
}
