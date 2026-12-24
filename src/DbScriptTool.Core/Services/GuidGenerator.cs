using System.Globalization;

namespace DbScriptTool.Core.Services;

public static class GuidGenerator
{
    public const int MinCount = 1;
    public const int MaxCount = 1000;

    public static IReadOnlyList<string> Generate(int count, bool uppercase = false, bool braces = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, MinCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxCount);

        var format = braces ? "B" : "D";
        var result = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var text = Guid.NewGuid().ToString(format, CultureInfo.InvariantCulture);
            result.Add(uppercase ? text.ToUpperInvariant() : text);
        }

        return result;
    }
}
