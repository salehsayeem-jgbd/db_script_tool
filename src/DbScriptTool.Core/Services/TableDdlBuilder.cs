using System.Text;
using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

public static class TableDdlBuilder
{
    /// <summary>Builds an idempotent CREATE TABLE script (guarded by IF NOT EXISTS). Lines end with \n.</summary>
    public static string Build(TableMetadata table)
    {
        ArgumentNullException.ThrowIfNull(table);

        var qualified = SqlIdentifier.QuoteQualified(table.Schema, table.Name);
        var lines = new List<string>();
        lines.AddRange(table.Columns.OrderBy(c => c.Ordinal).Select(ColumnLine));
        if (table.PrimaryKey is { } pk)
        {
            lines.Add($"CONSTRAINT {SqlIdentifier.Quote(pk.Name)} PRIMARY KEY ({QuoteList(pk.Columns)})");
        }

        lines.AddRange(table.ForeignKeys.Select(fk =>
            $"CONSTRAINT {SqlIdentifier.Quote(fk.Name)} FOREIGN KEY ({QuoteList(fk.Columns)}) " +
            $"REFERENCES {SqlIdentifier.QuoteQualified(fk.RefSchema, fk.RefTable)} ({QuoteList(fk.RefColumns)})"));

        var sb = new StringBuilder();
        sb.Append("IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = ")
          .Append(SqlIdentifier.Literal(table.Name)).Append(" AND s.name = ").Append(SqlIdentifier.Literal(table.Schema)).Append(")\n");
        sb.Append("BEGIN\n");
        sb.Append("    CREATE TABLE ").Append(qualified).Append(" (\n");
        sb.Append(string.Join(",\n", lines.Select(l => "        " + l))).Append('\n');
        sb.Append("    );\n");
        sb.Append("END\n");
        sb.Append("GO\n");
        return sb.ToString();
    }

    private static string ColumnLine(TableColumn c)
    {
        var sb = new StringBuilder(SqlIdentifier.Quote(c.Name));
        if (c.ComputedDefinition is not null)
        {
            return sb.Append(" AS ").Append(c.ComputedDefinition).ToString();
        }

        sb.Append(' ').Append(c.DataType);
        if (c.IsIdentity)
        {
            sb.Append(" IDENTITY(1,1)");
        }

        sb.Append(c.IsNullable ? " NULL" : " NOT NULL");
        if (c.DefaultDefinition is not null)
        {
            sb.Append(" DEFAULT ").Append(c.DefaultDefinition);
        }

        return sb.ToString();
    }

    private static string QuoteList(IEnumerable<string> names) => string.Join(", ", names.Select(SqlIdentifier.Quote));
}
