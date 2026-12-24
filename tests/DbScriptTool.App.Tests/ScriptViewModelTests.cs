using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class ScriptViewModelTests
{
    private static readonly DbObject Proc = new("GetAll", "dbo", DbObjectType.Procedure);
    private static readonly DbObject Customer = new("Customer", "dbo", DbObjectType.Table);

    private readonly IDatabaseGateway _gateway = Substitute.For<IDatabaseGateway>();
    private readonly ISqlFormatter _formatter = Substitute.For<ISqlFormatter>();
    private readonly ISqlAnalyzer _analyzer = Substitute.For<ISqlAnalyzer>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly FakeTimeProvider _time = new();

    public ScriptViewModelTests()
    {
        _settings.Current.Returns(new AppSettings());
        _analyzer.Analyze(Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, bool>?>())
            .Returns(new AnalysisReport([], "ok"));
    }

    private ScriptViewModel Create() => new(_gateway, _formatter, _analyzer, _settings, _clipboard, _time);

    [Fact]
    public async Task Procedure_loads_definition_and_runs_analysis()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>()).Returns("SELECT * FROM t");
        _analyzer.Analyze("SELECT * FROM t", Arg.Any<IReadOnlyDictionary<string, bool>?>())
            .Returns(new AnalysisReport([new AnalysisIssue("SELECT_STAR", IssueSeverity.Warning, "Star", "d", 1)], "1 issue"));
        var vm = Create();

        await vm.InitializeAsync(Proc);

        vm.State.Should().Be(ScriptState.Ready);
        vm.ScriptText.Should().Be("SELECT * FROM t");
        vm.Issues.Should().HaveCount(1);
        vm.HasIssues.Should().BeTrue();
        vm.ShowModuleScript.Should().BeTrue();
    }

    [Fact]
    public async Task Clean_script_reports_no_issues_message()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>()).Returns("SELECT 1");
        var vm = Create();

        await vm.InitializeAsync(Proc);

        vm.AnalysisSummary.Should().Be("No performance issues detected!");
        vm.HasIssues.Should().BeFalse();
    }

    [Fact]
    public async Task Missing_definition_is_unavailable()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>()).Returns((string?)null);
        var vm = Create();

        await vm.InitializeAsync(Proc);

        vm.State.Should().Be(ScriptState.Unavailable);
        vm.IsUnavailable.Should().BeTrue();
        vm.FormatCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Load_failure_sets_error_and_retry_recovers()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string?>(new InvalidOperationException("boom")), Task.FromResult<string?>("SELECT 1"));
        var vm = Create();

        await vm.InitializeAsync(Proc);
        vm.IsError.Should().BeTrue();
        vm.ErrorMessage.Should().Be("boom");

        await vm.LoadCommand.ExecuteAsync(null);
        vm.State.Should().Be(ScriptState.Ready);
    }

    [Fact]
    public async Task Table_builds_ddl_and_crud_from_one_metadata_call()
    {
        var columns = new[] { new TableColumn(1, "Id", "int", false, true, true), new TableColumn(2, "Name", "nvarchar(50)", false, false, false) };
        _gateway.GetTableMetadataAsync("dbo", "Customer", Arg.Any<CancellationToken>())
            .Returns(new TableMetadata("dbo", "Customer", columns, new PrimaryKeyInfo("PK_Customer", ["Id"]), []));
        var vm = Create();

        await vm.InitializeAsync(Customer);

        vm.ShowTableScript.Should().BeTrue();
        vm.DdlText.Should().Contain("CREATE TABLE");
        vm.SelectText.Should().Contain("SELECT");
        vm.DeleteText.Should().Contain("DELETE");
        await _gateway.Received(1).GetTableMetadataAsync("dbo", "Customer", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Format_replaces_text_and_failure_keeps_it()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>()).Returns("select 1");
        var vm = Create();
        await vm.InitializeAsync(Proc);

        _formatter.Format("select 1").Returns(new FormatResult("SELECT 1", []));
        vm.FormatCommand.Execute(null);
        vm.ScriptText.Should().Be("SELECT 1");

        _formatter.Format("SELECT 1").Returns(new FormatResult("SELECT 1", ["syntax"]));
        vm.FormatCommand.Execute(null);
        vm.ScriptText.Should().Be("SELECT 1");
        vm.FormatNote.Should().Contain("syntax");
    }

    [Fact]
    public async Task Copy_sets_status_and_clears_after_two_seconds()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>()).Returns("SELECT 1");
        _clipboard.TrySetText("SELECT 1").Returns(true);
        var vm = Create();
        await vm.InitializeAsync(Proc);

        var copy = vm.CopyCommand.ExecuteAsync(null);
        vm.CopyStatus.Should().Be("Copied!");
        _time.Advance(TimeSpan.FromSeconds(2));
        await copy;

        vm.CopyStatus.Should().BeEmpty();
    }

    [Fact]
    public async Task GoToIssue_raises_line_and_close_raises_event()
    {
        _gateway.GetModuleDefinitionAsync("dbo", "GetAll", Arg.Any<CancellationToken>()).Returns("SELECT 1");
        var vm = Create();
        await vm.InitializeAsync(Proc);
        int? line = null;
        var closed = false;
        vm.LineRequested += (_, l) => line = l;
        vm.CloseRequested += (_, _) => closed = true;

        vm.GoToIssueCommand.Execute(new AnalysisIssue("X", IssueSeverity.Suggestion, "t", "d", 7));
        vm.CloseCommand.Execute(null);

        line.Should().Be(7);
        closed.Should().BeTrue();
    }
}
