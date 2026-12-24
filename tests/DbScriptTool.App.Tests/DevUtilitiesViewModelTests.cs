using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class DevUtilitiesViewModelTests
{
    private readonly ISqlFormatter _formatter = Substitute.For<ISqlFormatter>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();

    private DevUtilitiesViewModel Create() => new(_formatter, _clipboard);

    [Fact]
    public void Generate_honours_count_case_and_braces_and_clamps_count()
    {
        var vm = Create();
        vm.GuidCount = 3;
        vm.GuidUppercase = true;
        vm.GuidBraces = true;

        vm.GenerateGuidsCommand.Execute(null);

        var lines = vm.GuidOutput.Split(Environment.NewLine);
        lines.Should().HaveCount(3);
        lines.Should().OnlyContain(l => l.StartsWith('{') && l.EndsWith('}') && !l.Any(char.IsLower));

        vm.GuidCount = 5000;
        vm.GenerateGuidsCommand.Execute(null);
        vm.GuidCount.Should().Be(1000);
    }

    [Fact]
    public void Json_buttons_are_disabled_until_input_exists()
    {
        var vm = Create();
        vm.FormatJsonCommand.CanExecute(null).Should().BeFalse();

        vm.JsonInput = "{}";

        vm.FormatJsonCommand.CanExecute(null).Should().BeTrue();
        vm.ValidateJsonCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public void Json_format_and_minify_write_output()
    {
        var vm = Create();
        vm.JsonInput = "{\"a\":1}";

        vm.FormatJsonCommand.Execute(null);
        vm.JsonOutput.Should().Contain("\"a\": 1");
        vm.JsonIsError.Should().BeFalse();

        vm.MinifyJsonCommand.Execute(null);
        vm.JsonOutput.Should().Be("{\"a\":1}");
    }

    [Fact]
    public void Invalid_json_shows_position_and_keeps_output()
    {
        var vm = Create();
        vm.JsonInput = "{\"a\":1}";
        vm.FormatJsonCommand.Execute(null);
        var previous = vm.JsonOutput;

        vm.JsonInput = "{\"a\":";
        vm.FormatJsonCommand.Execute(null);

        vm.JsonIsError.Should().BeTrue();
        vm.JsonMessage.Should().Contain("line");
        vm.JsonOutput.Should().Be(previous);
    }

    [Fact]
    public void Sql_format_success_and_failure()
    {
        var vm = Create();
        vm.FormatSqlCommand.CanExecute(null).Should().BeFalse();
        vm.SqlInput = "select 1";

        _formatter.Format("select 1").Returns(new FormatResult("SELECT 1", []));
        vm.FormatSqlCommand.Execute(null);
        vm.SqlOutput.Should().Be("SELECT 1");

        _formatter.Format("select 1").Returns(new FormatResult("select 1", ["bad syntax"]));
        vm.FormatSqlCommand.Execute(null);
        vm.SqlOutput.Should().Be("SELECT 1");
        vm.SqlMessage.Should().Be("bad syntax");
    }

    [Fact]
    public void Copy_reports_status_and_ignores_empty_output()
    {
        var vm = Create();
        vm.CopyCommand.Execute("guid");
        vm.CopyStatus.Should().Be("Nothing to copy.");

        vm.GenerateGuidsCommand.Execute(null);
        _clipboard.TrySetText(vm.GuidOutput).Returns(true);
        vm.CopyCommand.Execute("guid");
        vm.CopyStatus.Should().Be("Copied!");
    }
}
