using DbScriptTool.Core;
using DbScriptTool.Core.Services;
using DbScriptTool.Infrastructure.Sql;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Infrastructure.Tests;

[Collection(SqlServerTestGroup.Name)]
[Trait("Category", "Integration")]
public sealed class SqlServerGatewayTests(SqlServerFixture fixture)
{
    private void RequireServer() => Assert.SkipUnless(fixture.Available, "No SQL Server available (set DBSCRIPT_TEST_SQL or install LocalDB).");

    private SqlServerGateway Connected()
    {
        var context = new ConnectionContext();
        context.SetConnection(fixture.ServerConnectionString);
        return new SqlServerGateway(context);
    }

    [Fact]
    public async Task TestConnection_succeeds_against_server()
    {
        RequireServer();
        var result = await Connected().TestConnectionAsync(fixture.ServerConnectionString, null, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.ServerVersion.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task TestConnection_failure_does_not_throw_and_masks_password()
    {
        RequireServer();
        var result = await Connected().TestConnectionAsync(
            "Server=127.0.0.1,1;User Id=sa;Password=Sup3rSecret!;Connect Timeout=2;Encrypt=false",
            null,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().NotContain("Sup3rSecret");
    }

    [Fact]
    public async Task TestConnection_empty_string_is_rejected()
    {
        var result = await new SqlServerGateway(new ConnectionContext()).TestConnectionAsync(" ", null, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetDatabases_lists_seeded_database_and_ChangeDatabase_sets_context()
    {
        RequireServer();
        var context = new ConnectionContext();
        context.SetConnection(fixture.ServerConnectionString);
        var gateway = new SqlServerGateway(context);
        var ct = TestContext.Current.CancellationToken;

        (await gateway.GetDatabasesAsync(ct)).Should().Contain(fixture.DatabaseName);

        await gateway.ChangeDatabaseAsync(fixture.DatabaseName, ct);
        context.Database.Should().Be(fixture.DatabaseName);
    }

    [Fact]
    public async Task ChangeDatabase_unknown_database_throws_and_keeps_context()
    {
        RequireServer();
        var context = new ConnectionContext();
        context.SetConnection(fixture.ServerConnectionString, fixture.DatabaseName);
        var gateway = new SqlServerGateway(context);

        var act = () => gateway.ChangeDatabaseAsync("does_not_exist_" + Guid.NewGuid().ToString("N"), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<DbToolException>();
        context.Database.Should().Be(fixture.DatabaseName);
    }

    [Fact]
    public async Task GetDatabases_when_not_connected_throws()
    {
        var act = () => new SqlServerGateway(new ConnectionContext()).GetDatabasesAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<DbToolException>();
    }
}

