using DbScriptTool.Core.Services;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public sealed class SqlFormatterServiceTests
{
    private readonly SqlFormatterService _formatter = new();

    [Theory]
    [InlineData("select a,b from t where x=1 and y='z'")]
    [InlineData("create procedure dbo.p @id int as begin select * from dbo.t where id=@id; end")]
    [InlineData("insert into t(a,b) values(1,'x'); update t set a=2 where b='x'; delete from t")]
    [InlineData("select a /* why */ , b from t -- trailing")]
    [InlineData("-- header\nselect  a   from  t")]
    public void Formatting_is_idempotent(string sql)
    {
        var once = _formatter.Format(sql);
        once.Succeeded.Should().BeTrue();

        _formatter.Format(once.Text).Text.Should().Be(once.Text);
    }

    [Fact]
    public void Keywords_are_uppercased_and_clauses_get_line_breaks()
    {
        var result = _formatter.Format("select a,b from t where x=1");

        result.Text.Should().Contain("SELECT").And.Contain("FROM").And.Contain("WHERE");
        result.Text.Split('\n').Length.Should().BeGreaterThan(3);
        result.Note.Should().BeNull();
    }

    [Fact]
    public void Comments_are_preserved_and_noted()
    {
        var result = _formatter.Format("-- keep me\nselect a /* and me */ from t");

        result.Text.Should().Contain("-- keep me").And.Contain("/* and me */").And.Contain("SELECT").And.Contain("FROM");
        result.Note.Should().NotBeNull();
    }

    [Fact]
    public void Parse_error_returns_original_text_and_errors()
    {
        const string bad = "select from from where";

        var result = _formatter.Format(bad);

        result.Succeeded.Should().BeFalse();
        result.Text.Should().Be(bad);
        result.Errors.Should().NotBeEmpty().And.OnlyContain(e => e.StartsWith("Line ", StringComparison.Ordinal));
    }

    [Fact]
    public void Empty_input_is_returned_unchanged()
    {
        _formatter.Format("  ").Text.Should().Be("  ");
    }
}
