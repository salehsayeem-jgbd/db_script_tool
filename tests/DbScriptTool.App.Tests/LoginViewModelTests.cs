using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class LoginViewModelTests
{
    private const string Secret = "Server=.;Database=Shop;User Id=sa;Password=Sup3rS3cret";

    private readonly ISessionService _session = Substitute.For<ISessionService>();
    private readonly IConnectionStore _store = Substitute.For<IConnectionStore>();
    private readonly INavigationService _nav = Substitute.For<INavigationService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IErrorReporter _errors = Substitute.For<IErrorReporter>();

    public LoginViewModelTests() =>
        _store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new ConnectionStoreData { Items = [Profile(Secret, pinned: false)] });

    private static ConnectionProfile Profile(string cs, bool pinned) => new()
    {
        Id = Guid.NewGuid(),
        ConnectionString = cs,
        DisplayName = "Shop @ .",
        IsPinned = pinned,
        LastUsedUtc = DateTime.UtcNow,
    };

    private LoginViewModel Create() => new(_session, _store, _nav, _dialogs, _notifications, _clipboard, _errors);

    [Fact]
    public async Task Navigation_loads_history_and_shows_error_parameter()
    {
        var vm = Create();

        await vm.OnNavigatedToAsync("auto-connect failed");

        vm.History.Should().HaveCount(1);
        vm.HasHistory.Should().BeTrue();
        vm.IsHistoryEmpty.Should().BeFalse();
        vm.ErrorMessage.Should().Be("auto-connect failed");
    }

    [Fact]
    public async Task Empty_history_is_reported()
    {
        _store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new ConnectionStoreData());
        var vm = Create();

        await vm.OnNavigatedToAsync(null);

        vm.IsHistoryEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task Connect_with_empty_text_shows_inline_error_without_network_call()
    {
        var vm = Create();

        await vm.ConnectCommand.ExecuteAsync(null);

        vm.ErrorMessage.Should().Be(LoginViewModel.EmptyInputMessage);
        await _session.DidNotReceiveWithAnyArgs().ConnectAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Connect_success_navigates_to_search()
    {
        _session.ConnectAsync("Server=x", Arg.Any<CancellationToken>()).Returns(new SessionResult(true));
        var vm = Create();
        vm.ConnectionText = "Server=x";

        await vm.ConnectCommand.ExecuteAsync(null);

        await _nav.Received(1).NavigateToAsync(Route.Search, null);
        vm.HasError.Should().BeFalse();
    }

    [Fact]
    public async Task Connect_success_with_warning_shows_toast()
    {
        _session.ConnectAsync("Server=x", Arg.Any<CancellationToken>()).Returns(new SessionResult(true, "could not save"));
        var vm = Create();
        vm.ConnectionText = "Server=x";

        await vm.ConnectCommand.ExecuteAsync(null);

        _notifications.Received(1).Show(NotificationKind.Warning, Arg.Any<string>(), "could not save");
    }

    [Fact]
    public async Task Connect_failure_shows_message_and_stays_on_login()
    {
        _session.ConnectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new SessionResult(false, "Login failed"));
        var vm = Create();
        vm.ConnectionText = "Server=x";

        await vm.ConnectCommand.ExecuteAsync(null);

        vm.ErrorMessage.Should().Be("Login failed");
        await _nav.DidNotReceiveWithAnyArgs().NavigateToAsync(default);
    }

    [Fact]
    public async Task Cancel_stops_connecting_and_reports_cancelled()
    {
        _session.ConnectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            await Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());
            return new SessionResult(true);
        });
        var vm = Create();
        vm.ConnectionText = "Server=x";

        var running = vm.ConnectCommand.ExecuteAsync(null);
        vm.ConnectCancelCommand.Execute(null);
        await running;

        vm.ErrorMessage.Should().Be("Connection cancelled.");
        vm.ConnectCommand.IsRunning.Should().BeFalse();
    }

    [Fact]
    public async Task Selecting_history_masks_password_but_connects_with_the_real_string()
    {
        _session.ConnectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new SessionResult(true));
        var vm = Create();
        await vm.OnNavigatedToAsync(null);

        vm.SelectedItem = vm.History[0];
        vm.ConnectionText.Should().NotContain("Sup3rS3cret");

        await vm.ConnectCommand.ExecuteAsync(null);

        await _session.Received(1).ConnectAsync(Secret, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Editing_after_selecting_history_uses_the_typed_text()
    {
        _session.ConnectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new SessionResult(true));
        var vm = Create();
        await vm.OnNavigatedToAsync(null);
        vm.SelectedItem = vm.History[0];

        vm.ConnectionText += ";Application Name=x";
        await vm.ConnectCommand.ExecuteAsync(null);

        await _session.Received(1).ConnectAsync(Arg.Is<string>(s => s.EndsWith(";Application Name=x") && !s.Contains("Sup3rS3cret")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remove_pinned_requires_confirmation()
    {
        var pinned = Profile(Secret, pinned: true);
        _store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new ConnectionStoreData { Items = [pinned] });
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(false);
        var vm = Create();
        await vm.OnNavigatedToAsync(null);

        await vm.RemoveCommand.ExecuteAsync(vm.History[0]);
        await _store.DidNotReceiveWithAnyArgs().RemoveAsync(default, TestContext.Current.CancellationToken);

        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        await vm.RemoveCommand.ExecuteAsync(vm.History[0]);
        await _store.Received(1).RemoveAsync(pinned.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remove_unpinned_skips_confirmation_and_toggle_pin_flips()
    {
        var vm = Create();
        await vm.OnNavigatedToAsync(null);
        var item = vm.History[0];

        await vm.TogglePinCommand.ExecuteAsync(item);
        await _store.Received(1).SetPinnedAsync(item.Id, true, Arg.Any<CancellationToken>());

        await vm.RemoveCommand.ExecuteAsync(item);
        await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!, default!);
        await _store.Received(1).RemoveAsync(item.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Certificate_warning_follows_the_text()
    {
        var vm = Create();

        vm.ConnectionText = "Server=x;TrustServerCertificate=True";
        vm.ShowCertificateWarning.Should().BeTrue();

        vm.ConnectionText = "Server=x";
        vm.ShowCertificateWarning.Should().BeFalse();
    }

    [Fact]
    public async Task Copy_error_puts_message_on_clipboard()
    {
        _clipboard.TrySetText("boom").Returns(true);
        _session.ConnectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new SessionResult(false, "boom"));
        var vm = Create();
        vm.ConnectionText = "Server=x";
        await vm.ConnectCommand.ExecuteAsync(null);

        vm.CopyErrorCommand.Execute(null);

        vm.CopyStatus.Should().Be("Copied!");
    }
}
