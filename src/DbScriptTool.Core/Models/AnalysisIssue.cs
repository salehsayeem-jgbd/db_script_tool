namespace DbScriptTool.Core.Models;

public enum IssueSeverity
{
    Suggestion,
    Warning,
    Critical,
}

public sealed record AnalysisIssue(
    string RuleId,
    IssueSeverity Severity,
    string Title,
    string Description,
    int? Line = null);
