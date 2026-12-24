using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class MainViewModelTests
{
    private readonly INavigationService _nav = Substitute.For<INavigationService>();
    private readonly ISessionService _session = Substitute.For<ISessionService>();
    private readonly IThemeService _theme = Substitute.For<IThemeService>();
    private readonly IErrorReporter _errors = Substitute.For<IErrorReporter>();

    private readonly IWindowService _windows = Substitute.For<IWindowService>();

    private MainViewModel Create() => new(_nav, _session, _theme, _errors, _windows);

    [Fact]
    public void ShowUtilities_opens_utilities_window()
    {
        Create().ShowUtilitiesCommand.Execute(null);

        _windows.Received(1).ShowUtilities();
    }

    [Fact]
    public async Task Start_goes_to_search_when_auto_connect_succeeds()
    {
        _session.TryAutoConnectAsync(Arg.Any<CancellationToken>()).Returns(new SessionResult(true));

        await Create().StartCommand.ExecuteAsync(null);

        await _nav.Received(1).NavigateToAsync(Route.Search, null);
    }

    [Fact]
    public async Task Start_goes_to_login_without_message_when_no_last_connection()
    {
        _session.TryAutoConnectAsync(Arg.Any<CancellationToken>()).Returns((SessionResult?)null);

        await Create().StartCommand.ExecuteAsync(null);

        await _nav.Received(1).NavigateToAsync(Route.Login, null);
    }

    [Fact]
    public async Task Start_goes_to_login_with_reason_when_auto_connect_fails()
    {
        _session.TryAutoConnectAsync(Arg.Any<CancellationToken>()).Returns(new SessionResult(false, "boom"));

        await Create().StartCommand.ExecuteAsync(null);

        await _nav.Received(1).NavigateToAsync(Route.Login, "boom");
    }

    [Fact]
    public async Task Navigation_commands_are_ignored_when_disconnected_or_already_there()
    {
        var vm = Create();
        _session.IsConnected.Returns(false);
        await vm.ShowSearchCommand.ExecuteAsync(null);

        _session.IsConnected.Returns(true);
        _nav.Current.Returns(Route.Explorer);
        await vm.ShowExplorerCommand.ExecuteAsync(null);

        await _nav.DidNotReceiveWithAnyArgs().NavigateToAsync(default);
    }

    [Fact]
    public async Task ShowExplorer_navigates_when_connected()
    {
        _session.IsConnected.Returns(true);
        _nav.Current.Returns(Route.Search);

        await Create().ShowExplorerCommand.ExecuteAsync(null);

        await _nav.Received(1).NavigateToAsync(Route.Explorer, null);
    }

    [Fact]
    public void Navigated_updates_shell_state_and_hides_rail_on_login()
    {
        var vm = Create();
        var page = new object();

        _nav.Navigated += Raise.Event<EventHandler<NavigationEventArgs>>(_nav, new NavigationEventArgs(Route.Search, page));
        vm.IsShellVisible.Should().BeTrue();
        vm.IsSearchActive.Should().BeTrue();
        vm.IsExplorerActive.Should().BeFalse();
        vm.CurrentPage.Should().BeSameAs(page);

        _nav.Navigated += Raise.Event<EventHandler<NavigationEventArgs>>(_nav, new NavigationEventArgs(Route.Login, page));
        vm.IsShellVisible.Should().BeFalse();
    }

    [Fact]
    public async Task Logout_drops_session_and_shows_login()
    {
        _session.IsConnected.Returns(true);

        await Create().LogoutCommand.ExecuteAsync(null);

        await _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>());
        await _nav.Received(1).NavigateToAsync(Route.Login, null);
    }

    [Fact]
    public async Task Logout_does_nothing_when_not_connected()
    {
        _session.IsConnected.Returns(false);

        await Create().LogoutCommand.ExecuteAsync(null);

        await _session.DidNotReceive().LogoutAsync(Arg.Any<CancellationToken>());
    }
}
