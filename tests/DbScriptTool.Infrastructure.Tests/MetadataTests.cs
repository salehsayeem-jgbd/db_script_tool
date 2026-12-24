using DbScriptTool.Core;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using DbScriptTool.Infrastructure.Sql;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Infrastructure.Tests;

[Collection(SqlServerTestGroup.Name)]
[Trait("Category", "Integration")]
public sealed class MetadataTests(SqlServerFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SqlServerGateway Connected()
    {
        Assert.SkipUnless(fixture.Available, "No SQL Server available (set DBSCRIPT_TEST_SQL or install LocalDB).");
        var context = new ConnectionContext();
        context.SetConnection(fixture.ServerConnectionString, fixture.DatabaseName);
        return new SqlServerGateway(context);
    }

    [Fact]
    public async Task GetAllObjects_streams_exactly_the_seeded_objects()
    {
        var all = new List<DbObject>();
        await foreach (var o in Connected().GetAllObjectsAsync(Ct))
        {
            all.Add(o);
        }

        all.Count(o => o.Type == DbObjectType.Table).Should().Be(2);
        all.Count(o => o.Type == DbObjectType.View).Should().Be(1);
        all.Count(o => o.Type == DbObjectType.Procedure).Should().Be(2);
        all.Count(o => o.Type == DbObjectType.Function).Should().Be(1);
        all.Should().OnlyContain(o => o.Schema == "dbo");
    }

    [Fact]
    public async Task GetAllObjects_honours_cancellation()
    {
        var gateway = Connected();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = async () =>
        {
            await foreach (var _ in gateway.GetAllObjectsAsync(cts.Token))
            {
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("usp_GetCustomer", "SELECT *")]
    [InlineData("vCustomerNames", "FROM dbo.Customer")]
    [InlineData("fn_Double", "RETURN @x * 2")]
    public async Task GetModuleDefinition_returns_text(string name, string expectedFragment)
    {
        var text = await Connected().GetModuleDefinitionAsync("dbo", name, Ct);

        text.Should().Contain(expectedFragment);
    }

    [Theory]
    [InlineData("usp_Secret")]
    [InlineData("does_not_exist")]
    [InlineData("x'; DROP TABLE dbo.Customer;--")]
    public async Task GetModuleDefinition_is_null_for_encrypted_missing_or_hostile_names(string name)
    {
        (await Connected().GetModuleDefinitionAsync("dbo", name, Ct)).Should().BeNull();
    }

    [Fact]
    public async Task GetTableMetadata_reads_columns_pk_defaults_and_computed()
    {
        var table = await Connected().GetTableMetadataAsync("dbo", "Customer", Ct);

        table.Columns.Select(c => c.Name).Should().Equal("Id", "Name", "CreatedAt", "NameUpper");
        table.PrimaryKey.Should().NotBeNull();
        table.PrimaryKey!.Name.Should().Be("PK_Customer");
        table.PrimaryKey.Columns.Should().Equal("Id");

        var id = table.Columns[0];
        id.IsIdentity.Should().BeTrue();
        id.IsPrimaryKey.Should().BeTrue();
        id.DataType.Should().Be("int");

        table.Columns[1].DataType.Should().Be("nvarchar(100)");
        table.Columns[1].IsNullable.Should().BeFalse();
        table.Columns[2].DataType.Should().Be("datetime2(7)");
        table.Columns[2].DefaultDefinition.Should().Contain("sysutcdatetime", Exactly.Once());
        table.Columns[3].ComputedDefinition.Should().NotBeNull();
        table.ForeignKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTableMetadata_reads_foreign_keys_and_decimal_types()
    {
        var table = await Connected().GetTableMetadataAsync("dbo", "Order", Ct);

        table.Columns.Single(c => c.Name == "Total").DataType.Should().Be("decimal(18,2)");
        var fk = table.ForeignKeys.Should().ContainSingle().Subject;
        fk.Name.Should().Be("FK_Order_Customer");
        fk.Columns.Should().Equal("CustomerId");
        (fk.RefSchema, fk.RefTable).Should().Be(("dbo", "Customer"));
        fk.RefColumns.Should().Equal("Id");
    }

    [Fact]
    public async Task GetTableMetadata_unknown_table_throws()
    {
        var act = () => Connected().GetTableMetadataAsync("dbo", "Nope", Ct);

        await act.Should().ThrowAsync<DbToolException>();
    }
}
