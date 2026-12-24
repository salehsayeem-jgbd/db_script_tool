using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DbScriptTool.Core.Services;

/// <summary>Output is the (re)formatted JSON on success; on failure Output is the unchanged input and Line/Column (1-based) locate the error.</summary>
public sealed record JsonResult(bool Success, string Output, string? Error = null, int? Line = null, int? Column = null);

public static class JsonTools
{
    public static JsonResult Format(string json) => Rewrite(json, indented: true);

    public static JsonResult Minify(string json) => Rewrite(json, indented: false);

    public static JsonResult Validate(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return TryParse(json, out _, out var error) ? new JsonResult(true, json) : error!;
    }

    private static JsonResult Rewrite(string json, bool indented)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (!TryParse(json, out var document, out var error))
        {
            return error!;
        }

        using (document)
        {
            using var stream = new MemoryStream();
            var options = new JsonWriterOptions { Indented = indented, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            using (var writer = new Utf8JsonWriter(stream, options))
            {
                document!.WriteTo(writer);
            }

            return new JsonResult(true, Encoding.UTF8.GetString(stream.ToArray()));
        }
    }

    private static bool TryParse(string json, out JsonDocument? document, out JsonResult? error)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            document = null;
            error = new JsonResult(false, json, "JSON input is empty.");
            return false;
        }

        try
        {
            document = JsonDocument.Parse(json);
            error = null;
            return true;
        }
        catch (JsonException ex)
        {
            document = null;
            error = new JsonResult(
                false,
                json,
                ex.Message,
                ex.LineNumber is { } line ? (int)line + 1 : null,
                ex.BytePositionInLine is { } col ? (int)col + 1 : null);
            return false;
        }
    }
}
