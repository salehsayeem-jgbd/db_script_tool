using System.Runtime.CompilerServices;
using FluentAssertions;

namespace DbScriptTool.Core.Tests;

/// <summary>Minimal golden-file helper. Files live in Golden/ next to the tests; set UPDATE_GOLDEN=1 to (re)write them.</summary>
internal static class Golden
{
    public static void Verify(string actual, string fileName, [CallerFilePath] string callerPath = "")
    {
        var path = Path.Combine(Path.GetDirectoryName(callerPath)!, "Golden", fileName);
        var normalized = actual.Replace("\r\n", "\n", StringComparison.Ordinal);

        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, normalized);
            return;
        }

        File.Exists(path).Should().BeTrue($"golden file {fileName} must exist (run with UPDATE_GOLDEN=1 to create)");
        File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal).Should().Be(normalized);
    }
}
