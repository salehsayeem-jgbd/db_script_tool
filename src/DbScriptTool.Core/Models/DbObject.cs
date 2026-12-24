namespace DbScriptTool.Core.Models;

public enum DbObjectType
{
    Table,
    View,
    Procedure,
    Function,
}

public sealed record DbObject(string Name, string Schema, DbObjectType Type)
{
    public string FullName => $"{Schema}.{Name}";
}
