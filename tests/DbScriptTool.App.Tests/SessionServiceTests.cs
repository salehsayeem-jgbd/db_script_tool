using DbScriptTool.App.Services;
using DbScriptTool.Core;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace DbScriptTool.App.Tests;

public sealed class SessionServiceTests
{
    private readonly IDatabaseGateway _gateway = Substitute.For<IDatabaseGateway>();
    private readonly IConnectionContext _context = Substitute.For<IConnectionContext>();
    private readonly IConnectionStore _store = Substitute.For<IConnectionStore>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();

    public SessionServiceTests() => _settings.Current.Returns(new AppSettings());

    private SessionService Create() => new(_gateway, _context, _store, _settings);

    [Fact]
    public async Task Connect_rejects_empty_string_without_touching_the_gateway()
    {
        var result = await Create().ConnectAsync("  ", TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        await _gateway.DidNotReceiveWithAnyArgs().TestConnectionAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Connect_failure_does_not_set_context()
    {
        _gateway.TestConnectionAsync(Arg.Any<string>(), Arg.Any<ConnectionOptions>(), Arg.Any<CancellationToken>())
            .Returns(new ConnectionTestResult(false, "nope"));

        var result = await Create().ConnectAsync("Server=x", TestContext.Current.CancellationToken);

        result.Should().Be(new SessionResult(false, "nope"));
        _context.DidNotReceiveWithAnyArgs().SetConnection(default!);
    }

    [Fact]
    public async Task Connect_success_sets_context_remembers_and_raises_Changed()
    {
        _gateway.TestConnectionAsync(Arg.Any<string>(), Arg.Any<ConnectionOptions>(), Arg.Any<CancellationToken>())
            .Returns(new ConnectionTestResult(true, "ok"));
        var sut = Create();
        var raised = 0;
        sut.Changed += (_, _) => raised++;

        var result = await sut.ConnectAsync(" Server=x ", TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        _context.Received(1).SetConnection("Server=x");
        await _store.Received(1).RememberAsync("Server=x", Arg.Any<CancellationToken>());
        raised.Should().Be(1);
    }

    [Fact]
    public async Task AutoConnect_returns_null_without_last_connection()
    {
        _store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new ConnectionStoreData());

        (await Create().TryAutoConnectAsync(TestContext.Current.CancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task Logout_clears_context_and_last_connection()
    {
        var sut = Create();
        var raised = 0;
        sut.Changed += (_, _) => raised++;

        await sut.LogoutAsync(TestContext.Current.CancellationToken);

        _context.Received(1).Clear();
        await _store.Received(1).ClearLastAsync(Arg.Any<CancellationToken>());
        raised.Should().Be(1);
    }
}
