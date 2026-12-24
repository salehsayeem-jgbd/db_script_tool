using DbScriptTool.Core.Services;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public sealed class SqlHelperTests
{
    [Theory]
    [InlineData("a]b", "[a]]b]")]
    [InlineData("plain", "[plain]")]
    [InlineData("", "[]")]
    public void Quote_escapes_closing_bracket(string input, string expected) =>
        SqlIdentifier.Quote(input).Should().Be(expected);

    [Theory]
    [InlineData("Left Id", "@Left_Id")]
    [InlineData("a]b", "@a_b")]
    public void Parameter_replaces_invalid_characters(string input, string expected) =>
        SqlIdentifier.Parameter(input).Should().Be(expected);

    [Fact]
    public void Literal_doubles_quotes() => SqlIdentifier.Literal("o'brien").Should().Be("N'o''brien'");

    [Theory]
    [InlineData("nvarchar", 100, 0, 0, "nvarchar(50)")]
    [InlineData("nvarchar", -1, 0, 0, "nvarchar(max)")]
    [InlineData("varchar", 20, 0, 0, "varchar(20)")]
    [InlineData("varbinary", -1, 0, 0, "varbinary(max)")]
    [InlineData("decimal", 9, 18, 2, "decimal(18,2)")]
    [InlineData("datetime2", 8, 27, 7, "datetime2(7)")]
    [InlineData("int", 4, 10, 0, "int")]
    [InlineData("MyType", 4, 10, 0, "[MyType]")]
    public void Type_formatting(string type, int length, int precision, int scale, string expected) =>
        SqlTypeFormatter.Format(type, length, precision, scale).Should().Be(expected);
}
