using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Abstractions;

public sealed record AnalysisReport(IReadOnlyList<AnalysisIssue> Issues, string Summary);

public interface ISqlAnalyzer
{
    /// <summary>Static, text-based performance analysis. Rules missing from <paramref name="enabledRules"/> are enabled.</summary>
    AnalysisReport Analyze(string sql, IReadOnlyDictionary<string, bool>? enabledRules = null);
}
