using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using DbScriptTool.Infrastructure.Sql;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Infrastructure.Tests;

[Collection(SqlServerTestGroup.Name)]
[Trait("Category", "Integration")]
public sealed class SearchObjectsTests(SqlServerFixture fixture)
{
    private SqlServerGateway Connected()
    {
        Assert.SkipUnless(fixture.Available, "No SQL Server available (set DBSCRIPT_TEST_SQL or install LocalDB).");
        var context = new ConnectionContext();
        context.SetConnection(fixture.ServerConnectionString, fixture.DatabaseName);
        return new SqlServerGateway(context);
    }

    [Fact]
    public async Task Search_orders_Table_Procedure_Function_View_and_reports_elapsed()
    {
        var result = await Connected().SearchObjectsAsync("customer", TestContext.Current.CancellationToken);

        result.Objects.Select(o => o.Type).Should().BeInAscendingOrder(
            Comparer<DbObjectType>.Create((a, b) => Rank(a).CompareTo(Rank(b))));
        result.Objects.Should().Contain(o => o.Name == "Customer" && o.Type == DbObjectType.Table);
        result.Objects.Should().Contain(o => o.Name == "usp_GetCustomer" && o.Type == DbObjectType.Procedure);
        result.Objects.Should().Contain(o => o.Name == "vCustomerNames" && o.Type == DbObjectType.View);
        result.Elapsed.Should().BeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public async Task Search_matches_module_body_text()
    {
        var result = await Connected().SearchObjectsAsync("RETURN @x", TestContext.Current.CancellationToken);

        result.Objects.Should().ContainSingle(o => o.Name == "fn_Double" && o.Type == DbObjectType.Function);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("Custome_")]
    [InlineData("[")]
    [InlineData("'; DROP TABLE x;--")]
    public async Task Search_treats_wildcards_and_quotes_literally(string query)
    {
        var result = await Connected().SearchObjectsAsync(query, TestContext.Current.CancellationToken);

        result.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_encrypted_proc_is_found_by_name_only()
    {
        var result = await Connected().SearchObjectsAsync("usp_Secret", TestContext.Current.CancellationToken);

        result.Objects.Should().ContainSingle(o => o.Name == "usp_Secret");
    }

    [Fact]
    public async Task Search_honours_cancellation()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => Connected().SearchObjectsAsync("customer", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static int Rank(DbObjectType t) => t switch
    {
        DbObjectType.Table => 1,
        DbObjectType.Procedure => 2,
        DbObjectType.Function => 3,
        _ => 4,
    };
}
