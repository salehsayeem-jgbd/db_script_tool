using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public sealed class SqlAnalyzerTests
{
    private readonly SqlAnalyzer _analyzer = new();

    private List<AnalysisIssue> Run(string sql, string rule) =>
        _analyzer.Analyze(sql).Issues.Where(i => i.RuleId == rule).ToList();

    [Theory]
    [InlineData("SELECT * FROM dbo.T")]
    [InlineData("select t.* from dbo.T t")]
    [InlineData("SELECT TOP 10 * FROM dbo.T")]
    [InlineData("SELECT DISTINCT * FROM dbo.T")]
    public void SelectStar_positive(string sql) => Run(sql, SqlAnalyzer.SelectStar).Should().ContainSingle();

    [Theory]
    [InlineData("SELECT a, b FROM dbo.T")]
    [InlineData("SELECT COUNT(*) FROM dbo.T")]
    [InlineData("SELECT 2 * 3")]
    [InlineData("IF EXISTS (SELECT * FROM dbo.T) PRINT 1")]
    [InlineData("-- SELECT * FROM x\nSELECT a FROM t")]
    [InlineData("SELECT 'SELECT * FROM x' AS s")]
    public void SelectStar_negative(string sql) => Run(sql, SqlAnalyzer.SelectStar).Should().BeEmpty();

    [Theory]
    [InlineData("DECLARE c CURSOR FOR SELECT a FROM t")]
    [InlineData("declare @c cursor local fast_forward for select 1")]
    [InlineData("DECLARE c INSENSITIVE CURSOR FOR SELECT 1")]
    public void Cursor_positive_is_critical(string sql) =>
        Run(sql, SqlAnalyzer.Cursor).Should().ContainSingle().Which.Severity.Should().Be(IssueSeverity.Critical);

    [Theory]
    [InlineData("SELECT a FROM t")]
    [InlineData("/* DECLARE c CURSOR FOR x */ SELECT 1")]
    [InlineData("SELECT 'DECLARE c CURSOR' AS s")]
    public void Cursor_negative(string sql) => Run(sql, SqlAnalyzer.Cursor).Should().BeEmpty();

    [Theory]
    [InlineData("SELECT a FROM t WHERE n LIKE '%abc'")]
    [InlineData("SELECT a FROM t WHERE n LIKE N'%abc%'")]
    public void LeadingWildcard_positive(string sql) => Run(sql, SqlAnalyzer.LeadingWildcard).Should().ContainSingle();

    [Theory]
    [InlineData("SELECT a FROM t WHERE n LIKE 'abc%'")]
    [InlineData("SELECT a FROM t WHERE n LIKE @p")]
    [InlineData("SELECT 'x LIKE ''%a''' AS s")]
    [InlineData("-- WHERE n LIKE '%a'\nSELECT 1")]
    public void LeadingWildcard_negative(string sql) => Run(sql, SqlAnalyzer.LeadingWildcard).Should().BeEmpty();

    [Theory]
    [InlineData("SELECT a FROM t WHERE UPPER(Name) = 'X'")]
    [InlineData("SELECT a FROM t WHERE YEAR(t.CreatedAt) = 2024")]
    [InlineData("SELECT a FROM t WHERE ISNULL([Name], '') = 'X'")]
    [InlineData("SELECT a FROM t WHERE DATEADD(day, 1, CreatedAt) > @d")]
    public void FunctionInWhere_positive(string sql) => Run(sql, SqlAnalyzer.FunctionInWhere).Should().ContainSingle();

    [Theory]
    [InlineData("SELECT UPPER(Name) FROM t")]
    [InlineData("SELECT a FROM t WHERE Name = UPPER(@n)")]
    [InlineData("SELECT a FROM t WHERE CreatedAt > DATEADD(day, -7, GETDATE())")]
    [InlineData("SELECT a FROM t WHERE Id = CAST(@x AS int)")]
    [InlineData("SELECT a FROM t WHERE Id = 1 -- UPPER(Name)")]
    public void FunctionInWhere_negative(string sql) => Run(sql, SqlAnalyzer.FunctionInWhere).Should().BeEmpty();

    [Fact]
    public void FunctionInWhere_nested_functions_are_reported_once()
    {
        Run("SELECT a FROM t WHERE LEFT(UPPER(Name), 3) = 'ABC'", SqlAnalyzer.FunctionInWhere).Should().ContainSingle();
    }

    [Fact]
    public void NestedSubqueries_positive_at_three_levels()
    {
        const string sql = "SELECT a FROM t WHERE x IN (SELECT y FROM u WHERE z IN (SELECT w FROM v WHERE q IN (SELECT 1)))";

        Run(sql, SqlAnalyzer.NestedSubqueries).Should().ContainSingle();
    }

    [Fact]
    public void NestedSubqueries_negative_at_two_levels_or_siblings()
    {
        Run("SELECT a FROM t WHERE x IN (SELECT y FROM u WHERE z IN (SELECT 1))", SqlAnalyzer.NestedSubqueries).Should().BeEmpty();
        Run("SELECT (SELECT 1), (SELECT 2), (SELECT 3)", SqlAnalyzer.NestedSubqueries).Should().BeEmpty();
    }

    [Fact]
    public void MissingNoLock_positive_reports_once_with_count()
    {
        var issue = Run("SELECT a FROM dbo.T1 JOIN dbo.T2 ON T1.Id = T2.Id", SqlAnalyzer.MissingNoLock).Should().ContainSingle().Subject;

        issue.Severity.Should().Be(IssueSeverity.Suggestion);
        issue.Description.Should().Contain("2 table");
    }

    [Theory]
    [InlineData("SELECT a FROM dbo.T WITH (NOLOCK)")]
    [InlineData("SELECT a FROM dbo.T AS x WITH (NOLOCK) WHERE x.a = 1")]
    [InlineData("SELECT a FROM dbo.T (NOLOCK)")]
    [InlineData("SELECT a FROM #temp")]
    [InlineData("SELECT a FROM @tv")]
    [InlineData("DELETE FROM dbo.T WHERE a = 1")]
    [InlineData("SELECT a FROM dbo.fn_Split(@x)")]
    [InlineData("WITH c AS (SELECT a FROM dbo.T WITH (NOLOCK)) SELECT a FROM c")]
    [InlineData("SELECT 1")]
    public void MissingNoLock_negative(string sql) => Run(sql, SqlAnalyzer.MissingNoLock).Should().BeEmpty();

    [Fact]
    public void ManyOrs_positive_at_threshold()
    {
        Run("SELECT a FROM t WHERE a=1 OR a=2 OR a=3 OR a=4 OR a=5", SqlAnalyzer.ManyOrs).Should().ContainSingle();
    }

    [Theory]
    [InlineData("SELECT a FROM t WHERE a=1 OR a=2 OR a=3")]
    [InlineData("SELECT a FROM t WHERE a=1 ORDER BY a")]
    [InlineData("SELECT a FROM t WHERE x IN (SELECT y FROM u WHERE a=1 OR a=2 OR a=3) OR b=1 OR b=2")]
    [InlineData("SELECT 'a OR b OR c OR d OR e OR f' AS s FROM t WHERE a=1")]
    public void ManyOrs_negative(string sql) => Run(sql, SqlAnalyzer.ManyOrs).Should().BeEmpty();

    [Fact]
    public void Line_numbers_are_one_based_and_unaffected_by_comments()
    {
        const string sql = "-- first\n/* multi\nline */\nSELECT *\nFROM t";

        Run(sql, SqlAnalyzer.SelectStar).Single().Line.Should().Be(4);
    }

    [Fact]
    public void Disabled_rules_are_skipped_and_unknown_rules_default_to_enabled()
    {
        var rules = new Dictionary<string, bool> { [SqlAnalyzer.SelectStar] = false };

        var report = _analyzer.Analyze("SELECT * FROM dbo.T", rules);

        report.Issues.Should().NotContain(i => i.RuleId == SqlAnalyzer.SelectStar);
        report.Issues.Should().Contain(i => i.RuleId == SqlAnalyzer.MissingNoLock);
    }

    [Fact]
    public void Summary_counts_by_severity_and_orders_most_severe_first()
    {
        var report = _analyzer.Analyze("DECLARE c CURSOR FOR SELECT * FROM dbo.T");

        report.Issues[0].Severity.Should().Be(IssueSeverity.Critical);
        report.Summary.Should().Be("3 issue(s): 1 critical, 1 warning(s), 1 suggestion(s).");
    }

    [Fact]
    public void Clean_script_reports_no_issues()
    {
        var report = _analyzer.Analyze("SELECT a FROM dbo.T WITH (NOLOCK) WHERE a = 1");

        report.Issues.Should().BeEmpty();
        report.Summary.Should().Be("No performance issues detected.");
    }

    [Fact]
    public void Empty_and_nested_block_comment_input_is_safe()
    {
        _analyzer.Analyze("").Issues.Should().BeEmpty();
        _analyzer.Analyze("/* a /* SELECT * FROM t */ SELECT * FROM t */ SELECT 1").Issues.Should().BeEmpty();
    }
}
