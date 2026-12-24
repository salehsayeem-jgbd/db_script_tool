using System.Text;

namespace DbScriptTool.Core.Services;

public static class LikePattern
{
    public const char EscapeChar = '\\';

    /// <summary>Builds a contains-pattern (%text%) escaping %, _, [ and the escape char itself (for ESCAPE '\').</summary>
    public static string Contains(string text)
    {
        var builder = new StringBuilder(text.Length + 2).Append('%');
        foreach (var c in text)
        {
            if (c is '%' or '_' or '[' or EscapeChar)
            {
                builder.Append(EscapeChar);
            }

            builder.Append(c);
        }

        return builder.Append('%').ToString();
    }
}
