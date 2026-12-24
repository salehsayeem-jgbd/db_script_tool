namespace DbScriptTool.Core.Services;

public static class SqlIdentifier
{
    /// <summary>Bracket-quotes an identifier, escaping ] as ]].</summary>
    public static string Quote(string name) => "[" + name.Replace("]", "]]", StringComparison.Ordinal) + "]";

    public static string QuoteQualified(string schema, string name) => Quote(schema) + "." + Quote(name);

    /// <summary>Single-quoted N'' literal with embedded quotes doubled.</summary>
    public static string Literal(string value) => "N'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>Turns a column name into a valid T-SQL parameter name (@Name).</summary>
    public static string Parameter(string columnName)
    {
        var chars = columnName.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        return "@" + new string(chars);
    }
}
