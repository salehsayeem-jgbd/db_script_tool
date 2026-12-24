using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using FluentAssertions;
using NSubstitute;
using System.IO;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class ExplorerViewModelTests : IDisposable
{
    private static readonly DbObject[] Objects =
    [
        new("Customer", "dbo", DbObjectType.Table),
        new("Orders", "sales", DbObjectType.Table),
        new("GetAll", "dbo", DbObjectType.Procedure),
        new("vCustomer", "dbo", DbObjectType.View),
    ];

    private readonly IDatabaseGateway _gateway = Substitute.For<IDatabaseGateway>();
    private readonly IObjectScriptService _scripts = Substitute.For<IObjectScriptService>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IWindowService _windows = Substitute.For<IWindowService>();
    private readonly INavigationService _nav = Substitute.For<INavigationService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly INotificationService _notes = Substitute.For<INotificationService>();
    private readonly IErrorReporter _errors = Substitute.For<IErrorReporter>();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dbtool-explorer-" + Guid.NewGuid().ToString("N"));

    public ExplorerViewModelTests()
    {
        _settings.Current.Returns(new AppSettings());
        _gateway.GetAllObjectsAsync(Arg.Any<CancellationToken>()).Returns(_ => Stream(Objects));
        _scripts.GetScriptAsync(Arg.Any<DbObject>(), Arg.Any<CancellationToken>()).Returns("SELECT 1");
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static async IAsyncEnumerable<DbObject> Stream(IEnumerable<DbObject> items)
    {
        foreach (var item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }

    private ExplorerViewModel Create() =>
        new(_gateway, new ExportService(_scripts), _settings, _windows, _nav, _dialogs, _notes, _errors);

    private async Task<ExplorerViewModel> LoadedAsync()
    {
        var vm = Create();
        await vm.OnNavigatedToAsync(null);
        return vm;
    }

    [Fact]
    public async Task Load_populates_list_and_count_label()
    {
        var vm = await LoadedAsync();

        vm.State.Should().Be(ExplorerState.Loaded);
        vm.Filtered.Should().HaveCount(4);
        vm.CountLabel.Should().Be("4 objects, 0 selected");
    }

    [Fact]
    public async Task Empty_database_shows_empty_state()
    {
        _gateway.GetAllObjectsAsync(Arg.Any<CancellationToken>()).Returns(_ => Stream([]));

        var vm = await LoadedAsync();

        vm.IsEmptyDatabase.Should().BeTrue();
        vm.CanExport.Should().BeFalse();
    }

    [Fact]
    public async Task Load_failure_is_reported()
    {
        _gateway.GetAllObjectsAsync(Arg.Any<CancellationToken>()).Returns(_ => Throwing());

        var vm = await LoadedAsync();

        vm.State.Should().Be(ExplorerState.Error);
        await _errors.Received(1).ReportAsync(Arg.Any<Exception>(), Arg.Any<string?>());
    }

    private static async IAsyncEnumerable<DbObject> Throwing()
    {
        await Task.Yield();
        throw new InvalidOperationException("db down");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    [Fact]
    public async Task Filter_matches_name_or_schema_and_type_chips_hide_types()
    {
        var vm = await LoadedAsync();

        vm.FilterText = "customer";
        vm.Filtered.Should().HaveCount(2);

        vm.ShowViews = false;
        vm.Filtered.Should().ContainSingle().Which.Name.Should().Be("Customer");

        vm.FilterText = "zzz";
        vm.NoFilterMatch.Should().BeTrue();
    }

    [Fact]
    public async Task Selection_count_follows_checkboxes_select_all_and_clear()
    {
        var vm = await LoadedAsync();

        vm.Filtered[0].IsSelected = true;
        vm.SelectedCount.Should().Be(1);
        vm.DownloadSelectedCommand.CanExecute(null).Should().BeTrue();

        vm.FilterText = "dbo";
        vm.SelectAllCommand.Execute(null);
        vm.SelectedCount.Should().Be(3);

        vm.ClearCommand.Execute(null);
        vm.SelectedCount.Should().Be(0);
        vm.DownloadSelectedCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Download_selected_writes_files_and_reports_success()
    {
        _dialogs.PickFolder(Arg.Any<string?>()).Returns(_folder);
        var vm = await LoadedAsync();
        vm.Filtered[0].IsSelected = true;
        vm.Filtered[2].IsSelected = true;

        await vm.DownloadSelectedCommand.ExecuteAsync(null);

        Directory.GetFiles(_folder).Should().HaveCount(2);
        vm.ExportSummary.Should().Contain("Exported 2 files");
        vm.ExportCompleted.Should().Be(2);
        vm.IsExporting.Should().BeFalse();
        _notes.Received(1).Show(NotificationKind.Success, Arg.Any<string>(), Arg.Any<string>());
        await _settings.Received(1).UpdateAsync(Arg.Any<Func<AppSettings, AppSettings>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Download_all_lists_failures_without_stopping()
    {
        _dialogs.PickFolder(Arg.Any<string?>()).Returns(_folder);
        _scripts.GetScriptAsync(Objects[1], Arg.Any<CancellationToken>()).Returns((string?)null);
        var vm = await LoadedAsync();

        await vm.DownloadAllCommand.ExecuteAsync(null);

        vm.ExportSummary.Should().Be("3 succeeded, 1 failed");
        vm.ExportFailures.Should().ContainSingle().Which.Should().Contain("sales.Orders");
        _notes.Received(1).Show(NotificationKind.Warning, Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Cancelled_folder_picker_exports_nothing()
    {
        _dialogs.PickFolder(Arg.Any<string?>()).Returns((string?)null);
        var vm = await LoadedAsync();

        await vm.DownloadAllCommand.ExecuteAsync(null);

        vm.HasExportResult.Should().BeFalse();
        await _scripts.DidNotReceive().GetScriptAsync(Arg.Any<DbObject>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task View_back_and_open_folder_delegate_to_services()
    {
        _dialogs.PickFolder(Arg.Any<string?>()).Returns(_folder);
        var vm = await LoadedAsync();

        vm.ViewCommand.Execute(vm.Filtered[0]);
        await vm.BackCommand.ExecuteAsync(null);
        await vm.DownloadAllCommand.ExecuteAsync(null);
        vm.OpenFolderCommand.Execute(null);

        _windows.Received(1).ShowScript(Arg.Is<ScriptRequest>(r => r.Target == Objects[0]));
        await _nav.Received(1).NavigateToAsync(Route.Search, Arg.Any<object?>());
        _dialogs.Received(1).OpenFolder(_folder);
    }
}
