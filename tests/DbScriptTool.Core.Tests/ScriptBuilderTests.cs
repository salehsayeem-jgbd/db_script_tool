using DbScriptTool.Core.Services;
using Xunit;

namespace DbScriptTool.Core.Tests;

public sealed class TableDdlBuilderTests
{
    [Fact]
    public void Customer_with_identity_default_and_computed() =>
        Golden.Verify(TableDdlBuilder.Build(SampleTables.Customer()), "ddl_customer.sql");

    [Fact]
    public void Order_with_foreign_key() =>
        Golden.Verify(TableDdlBuilder.Build(SampleTables.Order()), "ddl_order.sql");

    [Fact]
    public void Table_without_primary_key() =>
        Golden.Verify(TableDdlBuilder.Build(SampleTables.NoKey()), "ddl_nokey.sql");

    [Fact]
    public void Composite_keys_and_bracket_escaping() =>
        Golden.Verify(TableDdlBuilder.Build(SampleTables.CompositeKeyWithOddNames()), "ddl_composite.sql");
}

public sealed class CrudGeneratorTests
{
    [Fact]
    public void Customer_excludes_identity_and_computed_from_insert_and_update()
    {
        var s = CrudGenerator.Generate(SampleTables.Customer());
        Golden.Verify(string.Join("\n", s.Select, s.Insert, s.Update, s.Delete), "crud_customer.sql");
    }

    [Fact]
    public void Table_without_primary_key_emits_explanatory_comments()
    {
        var s = CrudGenerator.Generate(SampleTables.NoKey());
        Golden.Verify(string.Join("\n", s.Select, s.Insert, s.Update, s.Delete), "crud_nokey.sql");
    }

    [Fact]
    public void Composite_key_and_odd_names_produce_valid_parameters()
    {
        var s = CrudGenerator.Generate(SampleTables.CompositeKeyWithOddNames());
        Golden.Verify(string.Join("\n", s.Select, s.Insert, s.Update, s.Delete), "crud_composite.sql");
    }

    [Fact]
    public void Identity_only_table_uses_default_values_and_skips_update()
    {
        var s = CrudGenerator.Generate(SampleTables.OnlyIdentity());
        Golden.Verify(string.Join("\n", s.Select, s.Insert, s.Update, s.Delete), "crud_identity_only.sql");
    }
}
