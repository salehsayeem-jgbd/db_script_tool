using System.IO;
using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class SearchViewModelTests
{
    private static readonly DbObject Customer = new("Customer", "dbo", DbObjectType.Table);

    private static readonly string[] Both = ["master", "Shop"];
    private static readonly string[] OnlyShop = ["Shop"];

    private readonly IDatabaseGateway _gateway = Substitute.For<IDatabaseGateway>();
    private readonly IConnectionContext _context = Substitute.For<IConnectionContext>();
    private readonly ISessionService _session = Substitute.For<ISessionService>();
    private readonly IWindowService _windows = Substitute.For<IWindowService>();
    private readonly INavigationService _nav = Substitute.For<INavigationService>();
    private readonly IErrorReporter _errors = Substitute.For<IErrorReporter>();
    private readonly IObjectScriptService _scripts = Substitute.For<IObjectScriptService>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly INotificationService _notes = Substitute.For<INotificationService>();

    public SearchViewModelTests()
    {
        _settings.Current.Returns(new AppSettings());
        _scripts.GetScriptAsync(Arg.Any<DbObject>(), Arg.Any<CancellationToken>()).Returns("SELECT 1");
        _context.Database.Returns("Shop");
        _gateway.GetDatabasesAsync(Arg.Any<CancellationToken>()).Returns(Both);
    }

    private SearchViewModel Create() =>
        new(_gateway, _context, _session, _windows, _nav, _errors, new ExportService(_scripts), _settings, _dialogs, _notes);

    [Fact]
    public async Task Download_writes_only_the_selected_results()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dbtool-search-" + Guid.NewGuid().ToString("N"));
        var orders = new DbObject("Orders", "sales", DbObjectType.Table);
        var proc = new DbObject("GetAll", "dbo", DbObjectType.Procedure);
        try
        {
            _dialogs.PickFolder(Arg.Any<string?>()).Returns(folder);
            GivenResults(Customer, orders, proc);
            var vm = Create();
            vm.Query = "o";
            await vm.SearchCommand.ExecuteAsync(null);
            vm.DownloadCommand.CanExecute(null).Should().BeFalse();

            vm.UpdateSelection([Customer, proc]);
            vm.DownloadLabel.Should().Be("Download (2)");
            vm.DownloadCommand.CanExecute(null).Should().BeTrue();
            await vm.DownloadCommand.ExecuteAsync(null);

            Directory.GetFiles(folder).Select(Path.GetFileName).Should()
                .BeEquivalentTo("dbo.Customer.sql", "dbo.GetAll.sql");
            vm.StatusText.Should().Contain("Downloaded 2 files");
            vm.IsDownloading.Should().BeFalse();
            _notes.Received(1).Show(NotificationKind.Success, Arg.Any<string>(), Arg.Any<string>());
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Download_does_nothing_when_folder_picker_is_cancelled()
    {
        _dialogs.PickFolder(Arg.Any<string?>()).Returns((string?)null);
        GivenResults(Customer);
        var vm = Create();
        vm.Query = "cust";
        await vm.SearchCommand.ExecuteAsync(null);
        vm.UpdateSelection([Customer]);

        await vm.DownloadCommand.ExecuteAsync(null);

        _notes.DidNotReceiveWithAnyArgs().Show(default, default!, default!);
    }


    private void GivenResults(params DbObject[] objects) =>
        _gateway.SearchObjectsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SearchResult(objects, TimeSpan.FromMilliseconds(12)));

    [Fact]
    public async Task Navigation_loads_databases_and_selects_current()
    {
        var vm = Create();

        await vm.OnNavigatedToAsync(null);

        vm.Databases.Should().Equal("master", "Shop");
        vm.SelectedDatabase.Should().Be("Shop");
        await _gateway.DidNotReceiveWithAnyArgs().ChangeDatabaseAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Database_list_failure_keeps_current_database_and_allows_retry()
    {
        _gateway.GetDatabasesAsync(Arg.Any<CancellationToken>()).Throws(new DbToolException("no"));
        var vm = Create();

        await vm.OnNavigatedToAsync(null);

        vm.DatabasesFailed.Should().BeTrue();
        vm.Databases.Should().Equal("Shop");

        _gateway.GetDatabasesAsync(Arg.Any<CancellationToken>()).Returns(OnlyShop);
        await vm.RetryDatabasesCommand.ExecuteAsync(null);
        vm.DatabasesFailed.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" a ")]
    public void Search_is_disabled_below_two_characters(string query)
    {
        var vm = Create();
        vm.Query = query;

        vm.SearchCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Search_fills_results_selects_first_and_reports_timing()
    {
        GivenResults(Customer, new DbObject("Order", "dbo", DbObjectType.Table));
        var vm = Create();
        vm.Query = "  cu ";

        await vm.SearchCommand.ExecuteAsync(null);

        await _gateway.Received(1).SearchObjectsAsync("cu", Arg.Any<CancellationToken>());
        vm.State.Should().Be(SearchState.Results);
        vm.SelectedResult.Should().Be(Customer);
        vm.StatusText.Should().Be("2 result(s) in 12 ms");
        vm.IsDocked.Should().BeTrue();
    }

    [Fact]
    public async Task Search_flags_slow_results()
    {
        _gateway.SearchObjectsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SearchResult([Customer], TimeSpan.FromSeconds(2)));
        var vm = Create();
        vm.Query = "cu";

        await vm.SearchCommand.ExecuteAsync(null);

        vm.IsSlow.Should().BeTrue();
    }

    [Fact]
    public async Task Search_without_matches_shows_empty_message()
    {
        GivenResults();
        var vm = Create();
        vm.Query = "zz";

        await vm.SearchCommand.ExecuteAsync(null);

        vm.IsEmpty.Should().BeTrue();
        vm.EmptyMessage.Should().Be("No objects match 'zz'.");
    }

    [Fact]
    public async Task Cancel_clears_results_and_sets_status()
    {
        _gateway.SearchObjectsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            await Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());
            return new SearchResult([], TimeSpan.Zero);
        });
        var vm = Create();
        vm.Query = "cu";

        var running = vm.SearchCommand.ExecuteAsync(null);
        vm.SearchCommand.CanExecute(null).Should().BeFalse("Search is disabled while searching");
        vm.SearchCancelCommand.Execute(null);
        await running;

        vm.State.Should().Be(SearchState.Cancelled);
        vm.StatusText.Should().Be("Search cancelled.");
        vm.Results.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_failure_sets_error_state_and_details_are_reported()
    {
        var boom = new DbToolException("boom");
        _gateway.SearchObjectsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Throws(boom);
        var vm = Create();
        vm.Query = "cu";

        await vm.SearchCommand.ExecuteAsync(null);
        await vm.ShowErrorDetailsCommand.ExecuteAsync(null);

        vm.HasError.Should().BeTrue();
        vm.StatusText.Should().Be("Search failed.");
        await _errors.Received(1).ReportAsync(boom, "Search failed");
    }

    [Fact]
    public async Task Changing_database_switches_clears_and_reruns_the_query()
    {
        GivenResults(Customer);
        var vm = Create();
        await vm.OnNavigatedToAsync(null);
        vm.Query = "cu";
        await vm.SearchCommand.ExecuteAsync(null);

        vm.SelectedDatabase = "master";
        await vm.ChangeDatabaseCommand.ExecutionTask!;

        await _gateway.Received(1).ChangeDatabaseAsync("master", Arg.Any<CancellationToken>());
        await _gateway.Received(2).SearchObjectsAsync("cu", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Changing_database_without_query_only_clears_results()
    {
        var vm = Create();
        await vm.OnNavigatedToAsync(null);

        vm.SelectedDatabase = "master";
        await vm.ChangeDatabaseCommand.ExecutionTask!;

        vm.State.Should().Be(SearchState.Initial);
        await _gateway.DidNotReceiveWithAnyArgs().SearchObjectsAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Failed_database_switch_reverts_selection_and_reports()
    {
        _gateway.ChangeDatabaseAsync("master", Arg.Any<CancellationToken>()).Throws(new DbToolException("denied"));
        var vm = Create();
        await vm.OnNavigatedToAsync(null);

        vm.SelectedDatabase = "master";
        await vm.ChangeDatabaseCommand.ExecutionTask!;

        vm.SelectedDatabase.Should().Be("Shop");
        await _errors.Received(1).ReportAsync(Arg.Any<Exception>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Session_change_resets_the_page()
    {
        GivenResults(Customer);
        var vm = Create();
        await vm.OnNavigatedToAsync(null);
        vm.Query = "cu";
        await vm.SearchCommand.ExecuteAsync(null);

        _session.Changed += Raise.Event();

        vm.Query.Should().BeEmpty();
        vm.State.Should().Be(SearchState.Initial);
        vm.Databases.Should().BeEmpty();
        await vm.OnNavigatedToAsync(null);
        vm.Databases.Should().HaveCount(2);
    }

    [Fact]
    public async Task Open_uses_selected_result_and_browse_all_navigates()
    {
        GivenResults(Customer);
        var vm = Create();
        vm.Query = "cu";
        await vm.SearchCommand.ExecuteAsync(null);

        vm.OpenCommand.Execute(null);
        await vm.BrowseAllCommand.ExecuteAsync(null);

        _windows.Received(1).ShowScript(new ScriptRequest(Customer));
        await _nav.Received(1).NavigateToAsync(Route.Explorer, null);
    }
}
