using System.Text.RegularExpressions;
using DbScriptTool.Core.Services;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public sealed class DevUtilitiesTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void Guid_count_bounds_are_accepted(int count) => GuidGenerator.Generate(count).Should().HaveCount(count);

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    [InlineData(-5)]
    public void Guid_count_outside_range_throws(int count) =>
        ((Action)(() => GuidGenerator.Generate(count))).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void Guid_default_is_lowercase_without_braces_and_unique()
    {
        var guids = GuidGenerator.Generate(50);

        guids.Should().OnlyHaveUniqueItems();
        guids.Should().OnlyContain(g => Regex.IsMatch(g, "^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$"));
    }

    [Fact]
    public void Guid_uppercase_and_braces()
    {
        GuidGenerator.Generate(5, uppercase: true, braces: true)
            .Should().OnlyContain(g => Regex.IsMatch(g, "^\\{[0-9A-F]{8}(-[0-9A-F]{4}){3}-[0-9A-F]{12}\\}$"));
    }

    [Fact]
    public void Json_format_indents_and_minify_compacts_without_escaping_unicode()
    {
        const string input = "{\"a\":1,\"b\":[1,2],\"c\":\"é<>\",\"n\":1.50}";

        var pretty = JsonTools.Format(input);
        var compact = JsonTools.Minify(pretty.Output);

        pretty.Success.Should().BeTrue();
        pretty.Output.Should().Contain("\n").And.Contain("é<>").And.Contain("1.50");
        compact.Output.Should().Be(input);
    }

    [Fact]
    public void Json_format_is_idempotent()
    {
        var once = JsonTools.Format("{\"a\":{\"b\":[1,{\"c\":null}]}}").Output;

        JsonTools.Format(once).Output.Should().Be(once);
    }

    [Fact]
    public void Json_validate_reports_line_and_column_and_keeps_input()
    {
        const string bad = "{\n  \"a\": 1,\n  \"b\": }\n";

        var result = JsonTools.Validate(bad);

        result.Success.Should().BeFalse();
        result.Output.Should().Be(bad);
        result.Line.Should().Be(3);
        result.Column.Should().BeGreaterThan(0);
        result.Error.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Json_empty_input_is_invalid(string input)
    {
        JsonTools.Validate(input).Success.Should().BeFalse();
        JsonTools.Format(input).Success.Should().BeFalse();
    }

    [Fact]
    public void Json_validate_accepts_valid_and_rejects_comments_and_trailing_commas()
    {
        JsonTools.Validate("[1,2,3]").Success.Should().BeTrue();
        JsonTools.Validate("[1,2,]").Success.Should().BeFalse();
        JsonTools.Validate("// c\n[1]").Success.Should().BeFalse();
    }

    [Fact]
    public void Failed_rewrite_leaves_output_unchanged()
    {
        var result = JsonTools.Minify("{oops");

        result.Success.Should().BeFalse();
        result.Output.Should().Be("{oops");
    }
}
