using System.Text.RegularExpressions;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

public sealed partial class SqlAnalyzer : ISqlAnalyzer
{
    public const string SelectStar = "SELECT_STAR";
    public const string Cursor = "CURSOR";
    public const string LeadingWildcard = "LEADING_WILDCARD";
    public const string FunctionInWhere = "FUNCTION_IN_WHERE";
    public const string NestedSubqueries = "NESTED_SUBQUERIES";
    public const string MissingNoLock = "MISSING_NOLOCK";
    public const string ManyOrs = "MANY_ORS";

    public const int NestedSubqueryThreshold = 3;
    public const int ManyOrsThreshold = 4;

    private sealed record Source(string NoComments, string Code)
    {
        public int LineOf(int index) => Code.AsSpan(0, index).Count('\n') + 1;
    }

    private static readonly (string Id, Func<Source, IEnumerable<AnalysisIssue>> Run)[] Rules =
    [
        (SelectStar, CheckSelectStar),
        (Cursor, CheckCursor),
        (LeadingWildcard, CheckLeadingWildcard),
        (FunctionInWhere, CheckFunctionInWhere),
        (NestedSubqueries, CheckNestedSubqueries),
        (MissingNoLock, CheckMissingNoLock),
        (ManyOrs, CheckManyOrs),
    ];

    public static IReadOnlyList<string> RuleIds { get; } = Rules.Select(r => r.Id).ToArray();

    public AnalysisReport Analyze(string sql, IReadOnlyDictionary<string, bool>? enabledRules = null)
    {
        ArgumentNullException.ThrowIfNull(sql);

        var masked = SqlTextMasker.Mask(sql);
        var source = new Source(masked.WithoutComments, masked.CodeOnly);

        var issues = Rules
            .Where(r => enabledRules is null || !enabledRules.TryGetValue(r.Id, out var on) || on)
            .SelectMany(r => r.Run(source))
            .OrderByDescending(i => i.Severity)
            .ThenBy(i => i.Line)
            .ToList();

        return new AnalysisReport(issues, Summarize(issues));
    }

    private static string Summarize(List<AnalysisIssue> issues)
    {
        if (issues.Count == 0)
        {
            return "No performance issues detected.";
        }

        var critical = issues.Count(i => i.Severity == IssueSeverity.Critical);
        var warnings = issues.Count(i => i.Severity == IssueSeverity.Warning);
        var suggestions = issues.Count(i => i.Severity == IssueSeverity.Suggestion);
        return $"{issues.Count} issue(s): {critical} critical, {warnings} warning(s), {suggestions} suggestion(s).";
    }

    private static IEnumerable<AnalysisIssue> CheckSelectStar(Source s)
    {
        foreach (var m in SelectStarRegex().Matches(s.Code).Where(m => !IsExistsSubquery(s.Code, m.Index)))
        {
            yield return new AnalysisIssue(
                SelectStar,
                IssueSeverity.Warning,
                "SELECT * used",
                "Select only the columns you need: it reduces IO and keeps the query stable when the schema changes.",
                s.LineOf(m.Index));
        }
    }

    private static bool IsExistsSubquery(string code, int index)
    {
        var before = code.AsSpan(0, index).TrimEnd();
        return before.EndsWith("(", StringComparison.Ordinal) &&
               before[..^1].TrimEnd().EndsWith("EXISTS", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<AnalysisIssue> CheckCursor(Source s) =>
        CursorRegex().Matches(s.Code).Select(m => new AnalysisIssue(
            Cursor,
            IssueSeverity.Critical,
            "CURSOR used",
            "Cursors process rows one at a time. Prefer set-based statements where possible.",
            s.LineOf(m.Index)));

    private static IEnumerable<AnalysisIssue> CheckLeadingWildcard(Source s) =>
        LeadingWildcardRegex().Matches(s.NoComments)
            .Where(m => string.Equals(s.Code.Substring(m.Index, 4), "LIKE", StringComparison.OrdinalIgnoreCase))
            .Select(m => new AnalysisIssue(
                LeadingWildcard,
                IssueSeverity.Warning,
                "LIKE with leading wildcard",
                "A pattern starting with % cannot use an index seek and forces a scan.",
                s.LineOf(m.Index)));

    private static IEnumerable<AnalysisIssue> CheckNestedSubqueries(Source s)
    {
        var stack = new Stack<bool>();
        var depth = 0;
        for (var i = 0; i < s.Code.Length; i++)
        {
            if (s.Code[i] == '(')
            {
                var isSubquery = SubqueryStartRegex().IsMatch(s.Code, i + 1);
                stack.Push(isSubquery);
                if (isSubquery && ++depth == NestedSubqueryThreshold)
                {
                    yield return new AnalysisIssue(
                        NestedSubqueries,
                        IssueSeverity.Warning,
                        $"Subqueries nested {NestedSubqueryThreshold} or more levels deep",
                        "Deeply nested subqueries are hard to read and optimise. Consider CTEs or joins.",
                        s.LineOf(i));
                }
            }
            else if (s.Code[i] == ')' && stack.Count > 0 && stack.Pop())
            {
                depth--;
            }
        }
    }

    [GeneratedRegex(@"\bSELECT\s+(?:(?:ALL|DISTINCT)\s+)?(?:TOP\s*(?:\(\s*\w+\s*\)|\w+)\s+(?:PERCENT\s+)?)?(?:(?:\[[^\]]+\]|\w+)\s*\.\s*)*\*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SelectStarRegex();

    [GeneratedRegex(@"\bDECLARE\s+@?\w+\s+(?:(?:INSENSITIVE|SCROLL)\s+)*CURSOR\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CursorRegex();

    [GeneratedRegex(@"\bLIKE\s+N?'%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingWildcardRegex();

    [GeneratedRegex(@"\G\s*SELECT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SubqueryStartRegex();
}
