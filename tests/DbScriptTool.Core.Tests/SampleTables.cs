using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Tests;

internal static class SampleTables
{
    public static TableMetadata Customer() => new(
        "dbo",
        "Customer",
        [
            new TableColumn(1, "Id", "int", false, true, true),
            new TableColumn(2, "Name", "nvarchar(100)", false, false, false),
            new TableColumn(3, "CreatedAt", "datetime2(7)", false, false, false, "(sysutcdatetime())"),
            new TableColumn(4, "NameUpper", "nvarchar(100)", true, false, false, null, "(upper([Name]))"),
        ],
        new PrimaryKeyInfo("PK_Customer", ["Id"]),
        []);

    public static TableMetadata Order() => new(
        "dbo",
        "Order",
        [
            new TableColumn(1, "Id", "int", false, true, true),
            new TableColumn(2, "CustomerId", "int", false, false, false),
            new TableColumn(3, "Total", "decimal(18,2)", false, false, false),
        ],
        new PrimaryKeyInfo("PK_Order", ["Id"]),
        [new ForeignKeyInfo("FK_Order_Customer", ["CustomerId"], "dbo", "Customer", ["Id"])]);

    public static TableMetadata NoKey() => new(
        "log",
        "Entry",
        [
            new TableColumn(1, "Message", "nvarchar(max)", true, false, false),
            new TableColumn(2, "Level", "tinyint", false, false, false, "((0))"),
        ],
        null,
        []);

    public static TableMetadata CompositeKeyWithOddNames() => new(
        "my]schema",
        "Link]Table",
        [
            new TableColumn(1, "Left Id", "int", false, false, true),
            new TableColumn(2, "Right]Id", "int", false, false, true),
            new TableColumn(3, "Note", "nvarchar(50)", true, false, false),
        ],
        new PrimaryKeyInfo("PK_Link", ["Left Id", "Right]Id"]),
        [
            new ForeignKeyInfo("FK_Link_A", ["Left Id", "Right]Id"], "my]schema", "Other", ["A", "B"]),
        ]);

    public static TableMetadata OnlyIdentity() => new(
        "dbo",
        "Counter",
        [new TableColumn(1, "Id", "int", false, true, true)],
        new PrimaryKeyInfo("PK_Counter", ["Id"]),
        []);
}
