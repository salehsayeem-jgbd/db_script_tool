using System.Text.RegularExpressions;
using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

// WHERE-clause rules and the NOLOCK suggestion.
public sealed partial class SqlAnalyzer
{
    private static readonly HashSet<string> NonColumnWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "year", "yy", "yyyy", "quarter", "qq", "q", "month", "mm", "m", "dayofyear", "dy", "y", "day", "dd", "d",
        "week", "wk", "ww", "weekday", "dw", "w", "hour", "hh", "minute", "mi", "n", "second", "ss", "s",
        "millisecond", "ms", "microsecond", "mcs", "nanosecond", "ns", "iso_week",
        "int", "bigint", "smallint", "tinyint", "bit", "varchar", "nvarchar", "char", "nchar", "varbinary", "binary",
        "decimal", "numeric", "float", "real", "money", "date", "datetime", "datetime2", "smalldatetime", "time",
        "datetimeoffset", "uniqueidentifier", "xml", "max",
        "as", "null", "case", "when", "then", "else", "end", "and", "or", "not", "in", "is", "like", "between",
        "exists", "select", "from", "where", "distinct", "top", "all", "asc", "desc", "current_timestamp",
    };

    private static IEnumerable<AnalysisIssue> CheckFunctionInWhere(Source s)
    {
        var reportedSpans = new List<(int Start, int End)>();
        foreach (var region in WhereRegions(s.Code))
        {
            foreach (Match fn in FunctionCallRegex().Matches(s.Code, region.Start).TakeWhile(m => m.Index < region.End))
            {
                if (reportedSpans.Exists(r => fn.Index >= r.Start && fn.Index < r.End))
                {
                    continue;
                }

                var open = fn.Index + fn.Length - 1;
                var close = FindClosingParen(s.Code, open);
                if (!ContainsColumn(s.Code.Substring(open + 1, close - open - 1)))
                {
                    continue;
                }

                reportedSpans.Add((fn.Index, close));
                yield return new AnalysisIssue(
                    FunctionInWhere,
                    IssueSeverity.Warning,
                    $"Function on column in WHERE: {fn.Groups[1].Value.ToUpperInvariant()}",
                    "Wrapping a column in a function prevents index seeks (non-SARGable). Apply the function to the other side of the comparison instead.",
                    s.LineOf(fn.Index));
            }
        }
    }

    private static IEnumerable<AnalysisIssue> CheckManyOrs(Source s)
    {
        foreach (var region in WhereRegions(s.Code))
        {
            var count = CountTopLevelOrs(s.Code, region);
            if (count >= ManyOrsThreshold)
            {
                yield return new AnalysisIssue(
                    ManyOrs,
                    IssueSeverity.Warning,
                    $"WHERE clause contains {count} OR operators",
                    "Many OR branches often defeat index usage. Consider IN (...), UNION ALL, or restructuring the predicate.",
                    s.LineOf(region.Start));
            }
        }
    }

    private static IEnumerable<AnalysisIssue> CheckMissingNoLock(Source s)
    {
        var ctes = CteNames(s.Code);
        var missing = new List<(string Name, int Index)>();
        foreach (Match m in FromJoinRegex().Matches(s.Code))
        {
            var name = m.Groups[1].Value;
            var unqualified = name[(name.LastIndexOf('.') + 1)..].Trim().Trim('[', ']');
            if (name[0] is '#' or '@' || ctes.Contains(unqualified) || IsDeleteFrom(s.Code, m.Index) ||
                unqualified is "inserted" or "deleted")
            {
                continue;
            }

            var end = m.Index + m.Length;
            if (!NoLockHintRegex().IsMatch(s.Code, end) && !ParenFollowsRegex().IsMatch(s.Code, end))
            {
                missing.Add((name, m.Index));
            }
        }

        if (missing.Count > 0)
        {
            yield return new AnalysisIssue(
                MissingNoLock,
                IssueSeverity.Suggestion,
                "Table reference without NOLOCK hint",
                $"{missing.Count} table reference(s) without a NOLOCK hint (first: {missing[0].Name}). " +
                "For read-only reporting queries NOLOCK avoids blocking, but allows dirty reads.",
                s.LineOf(missing[0].Index));
        }
    }

    private static HashSet<string> CteNames(string code) =>
        new(CteRegex().Matches(code).Select(m => m.Groups[1].Value), StringComparer.OrdinalIgnoreCase);

    private static bool IsDeleteFrom(string code, int fromIndex) =>
        code.AsSpan(0, fromIndex).TrimEnd().EndsWith("DELETE", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsColumn(string arguments) =>
        ColumnTokenRegex().Matches(arguments).Any(m =>
            !m.Groups[2].Success && (m.Groups[1].Value[0] == '[' || !NonColumnWords.Contains(m.Groups[1].Value)));

    private static int FindClosingParen(string code, int open)
    {
        var depth = 0;
        for (var i = open; i < code.Length; i++)
        {
            if (code[i] == '(')
            {
                depth++;
            }
            else if (code[i] == ')' && --depth == 0)
            {
                return i;
            }
        }

        return code.Length - 1;
    }

    private static List<(int Start, int End)> WhereRegions(string code)
    {
        var regions = new List<(int, int)>();
        foreach (Match m in WhereRegex().Matches(code))
        {
            var start = m.Index + m.Length;
            regions.Add((start, FindClauseEnd(code, start)));
        }

        return regions;
    }

    private static int FindClauseEnd(string code, int start)
    {
        var depth = 0;
        for (var i = start; i < code.Length; i++)
        {
            var c = code[i];
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                if (depth-- == 0)
                {
                    return i;
                }
            }
            else if (depth == 0 && (c == ';' || (char.IsLetter(c) && !IsWordChar(code, i - 1) && ClauseEndRegex().IsMatch(code, i))))
            {
                return i;
            }
        }

        return code.Length;
    }

    private static int CountTopLevelOrs(string code, (int Start, int End) region)
    {
        var stack = new Stack<bool>();
        var subqueryDepth = 0;
        var count = 0;
        for (var i = region.Start; i < region.End; i++)
        {
            if (code[i] == '(')
            {
                var isSubquery = SubqueryStartRegex().IsMatch(code, i + 1);
                stack.Push(isSubquery);
                subqueryDepth += isSubquery ? 1 : 0;
            }
            else if (code[i] == ')' && stack.Count > 0 && stack.Pop())
            {
                subqueryDepth--;
            }
            else if (subqueryDepth == 0 && !IsWordChar(code, i - 1) && OrKeywordRegex().IsMatch(code, i))
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsWordChar(string code, int index) =>
        index >= 0 && (char.IsLetterOrDigit(code[index]) || code[index] == '_');

    [GeneratedRegex(@"\bWHERE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WhereRegex();

    [GeneratedRegex(@"\G(?:GROUP\s+BY|ORDER\s+BY|HAVING|UNION|INTERSECT|EXCEPT|OPTION|FOR\s+(?:XML|JSON)|SELECT|INSERT|UPDATE|DELETE|MERGE|DECLARE|SET|IF|BEGIN|RETURN|EXEC(?:UTE)?|PRINT|WHILE|GO)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ClauseEndRegex();

    [GeneratedRegex(@"\GOR\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrKeywordRegex();

    [GeneratedRegex(@"\b(UPPER|LOWER|LTRIM|RTRIM|TRIM|SUBSTRING|LEFT|RIGHT|CONVERT|CAST|TRY_CONVERT|TRY_CAST|ISNULL|COALESCE|YEAR|MONTH|DAY|DATEPART|DATENAME|DATEADD|DATEDIFF|EOMONTH|LEN|DATALENGTH|REPLACE|REVERSE|FORMAT|ABS|ROUND|CEILING|FLOOR|STR|CHARINDEX|PATINDEX)\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FunctionCallRegex();

    [GeneratedRegex(@"(?<![@\w.])(\[[^\]]+\]|[A-Za-z_][\w$#]*)(\s*\()?", RegexOptions.CultureInvariant)]
    private static partial Regex ColumnTokenRegex();

    [GeneratedRegex(@"\b(?:FROM|JOIN)\s+((?:\[[^\]]+\]|[#@]?\w+)(?:\s*\.\s*(?:\[[^\]]+\]|\w+))*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FromJoinRegex();

    [GeneratedRegex(@"\G\s*(?:(?:AS\s+)?(?!(?:WITH|ON|WHERE|INNER|LEFT|RIGHT|FULL|CROSS|OUTER|JOIN|GROUP|ORDER|HAVING|UNION|SET|OPTION|FOR|PIVOT|UNPIVOT|TABLESAMPLE)\b)(?:\[[^\]]+\]|\w+)\s*)?(?:WITH\s*)?\(\s*(?:\w+\s*,\s*)*NOLOCK\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoLockHintRegex();

    [GeneratedRegex(@"\G\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ParenFollowsRegex();

    [GeneratedRegex(@"(?:\bWITH|,)\s*([A-Za-z_]\w*)\s*(?:\([^)]*\))?\s*AS\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CteRegex();
}
