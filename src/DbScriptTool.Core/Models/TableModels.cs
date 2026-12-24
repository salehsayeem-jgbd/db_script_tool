namespace DbScriptTool.Core.Models;

public sealed record TableColumn(
    int Ordinal,
    string Name,
    string DataType,
    bool IsNullable,
    bool IsIdentity,
    bool IsPrimaryKey,
    string? DefaultDefinition = null,
    string? ComputedDefinition = null);

public sealed record ForeignKeyInfo(
    string Name,
    IReadOnlyList<string> Columns,
    string RefSchema,
    string RefTable,
    IReadOnlyList<string> RefColumns);

public sealed record PrimaryKeyInfo(string Name, IReadOnlyList<string> Columns);

public sealed record TableMetadata(
    string Schema,
    string Name,
    IReadOnlyList<TableColumn> Columns,
    PrimaryKeyInfo? PrimaryKey,
    IReadOnlyList<ForeignKeyInfo> ForeignKeys);

public sealed record CrudScripts(string Select, string Insert, string Update, string Delete);
