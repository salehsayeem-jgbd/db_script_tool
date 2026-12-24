using DbScriptTool.Core.Models;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public class ModelTests
{
    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, false)]
    [InlineData(1001, true)]
    public void SearchResult_IsSlow_only_above_one_second(int ms, bool expected) =>
        new SearchResult([], TimeSpan.FromMilliseconds(ms)).IsSlow.Should().Be(expected);

    [Fact]
    public void AppSettings_Normalize_clamps_timeouts()
    {
        var s = new AppSettings { CommandTimeoutSeconds = 1000, ConnectTimeoutSeconds = 0 }.Normalize();

        s.CommandTimeoutSeconds.Should().Be(300);
        s.ConnectTimeoutSeconds.Should().Be(1);
    }

    [Fact]
    public void AppSettings_defaults_match_schema_doc()
    {
        var s = new AppSettings();

        s.CommandTimeoutSeconds.Should().Be(30);
        s.ConnectTimeoutSeconds.Should().Be(10);
        s.ReadOnlyIntent.Should().BeTrue();
        s.Theme.Should().Be(ThemePreference.System);
    }
}
