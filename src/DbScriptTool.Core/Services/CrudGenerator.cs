using System.Text;
using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

public static class CrudGenerator
{
    public static CrudScripts Generate(TableMetadata table)
    {
        ArgumentNullException.ThrowIfNull(table);

        var qualified = SqlIdentifier.QuoteQualified(table.Schema, table.Name);
        var all = table.Columns.OrderBy(c => c.Ordinal).ToList();
        var writable = all.Where(c => !c.IsIdentity && c.ComputedDefinition is null).ToList();
        var keys = all.Where(c => c.IsPrimaryKey).ToList();

        return new CrudScripts(
            Select: BuildSelect(qualified, all),
            Insert: BuildInsert(qualified, writable),
            Update: BuildUpdate(table, qualified, writable, keys),
            Delete: BuildDelete(table, qualified, keys));
    }

    private static string BuildSelect(string qualified, List<TableColumn> columns) =>
        $"SELECT {string.Join(",\n       ", columns.Select(c => SqlIdentifier.Quote(c.Name)))}\nFROM {qualified};\n";

    private static string BuildInsert(string qualified, List<TableColumn> writable)
    {
        if (writable.Count == 0)
        {
            return $"INSERT INTO {qualified}\nDEFAULT VALUES;\n";
        }

        var names = string.Join(", ", writable.Select(c => SqlIdentifier.Quote(c.Name)));
        var values = string.Join(", ", writable.Select(c => SqlIdentifier.Parameter(c.Name)));
        return $"INSERT INTO {qualified} ({names})\nVALUES ({values});\n";
    }

    private static string BuildUpdate(TableMetadata table, string qualified, List<TableColumn> writable, List<TableColumn> keys)
    {
        if (keys.Count == 0)
        {
            return NoKeyComment("UPDATE", table);
        }

        var settable = writable.Where(c => !c.IsPrimaryKey).ToList();
        if (settable.Count == 0)
        {
            return $"-- UPDATE not generated: {qualified} has no non-key writable columns.\n";
        }

        var sb = new StringBuilder($"UPDATE {qualified}\nSET ");
        sb.Append(string.Join(",\n    ", settable.Select(c => $"{SqlIdentifier.Quote(c.Name)} = {SqlIdentifier.Parameter(c.Name)}")));
        return sb.Append('\n').Append(WhereClause(keys)).ToString();
    }

    private static string BuildDelete(TableMetadata table, string qualified, List<TableColumn> keys) =>
        keys.Count == 0
            ? NoKeyComment("DELETE", table)
            : $"DELETE FROM {qualified}\n{WhereClause(keys)}";

    private static string WhereClause(List<TableColumn> keys) =>
        "WHERE " + string.Join("\n  AND ", keys.Select(c => $"{SqlIdentifier.Quote(c.Name)} = {SqlIdentifier.Parameter(c.Name)}")) + ";\n";

    private static string NoKeyComment(string verb, TableMetadata table) =>
        $"-- {verb} not generated: {SqlIdentifier.QuoteQualified(table.Schema, table.Name)} has no primary key to identify a row.\n";
}
