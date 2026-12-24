namespace DbScriptTool.Core.Services;

public static class SqlTypeFormatter
{
    /// <summary>Formats a sys.columns/sys.types row as a T-SQL data type, e.g. nvarchar(50), decimal(18,2).</summary>
    public static string Format(string typeName, int maxLength, int precision, int scale)
    {
        var name = typeName.ToLowerInvariant();
        return name switch
        {
            "nvarchar" or "nchar" => $"{typeName}({Length(maxLength, divideBy: 2)})",
            "varchar" or "char" or "varbinary" or "binary" => $"{typeName}({Length(maxLength, divideBy: 1)})",
            "decimal" or "numeric" => $"{typeName}({precision},{scale})",
            "datetime2" or "datetimeoffset" or "time" => $"{typeName}({scale})",
            _ => SqlIdentifierIfCustom(typeName, name),
        };
    }

    private static string Length(int maxLength, int divideBy) =>
        maxLength == -1 ? "max" : (maxLength / divideBy).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string SqlIdentifierIfCustom(string typeName, string lower) =>
        SystemTypes.Contains(lower) ? typeName : SqlIdentifier.Quote(typeName);

    private static readonly HashSet<string> SystemTypes = new(StringComparer.Ordinal)
    {
        "int", "bigint", "smallint", "tinyint", "bit", "float", "real", "money", "smallmoney",
        "date", "datetime", "smalldatetime", "uniqueidentifier", "xml", "text", "ntext", "image",
        "sql_variant", "timestamp", "rowversion", "geography", "geometry", "hierarchyid", "sysname", "json", "vector",
    };
}
