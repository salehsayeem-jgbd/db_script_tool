namespace DbScriptTool.Infrastructure.Sql;

/// <summary>
/// ALL SQL text sent to the target server. Read-only catalog queries only; every value is a parameter.
/// A guard test rejects write/DDL/EXEC keywords in this class.
/// </summary>
public static class SqlQueries
{
    public const string Databases =
        "SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' ORDER BY name";

    /// <summary>@pattern is a pre-escaped LIKE pattern (e.g. %foo%) using backslash as the escape character.</summary>
    public const string SearchObjects = """
        WITH AllObjects AS (
            SELECT t.name AS name, s.name AS schema_name, 'TABLE' AS type_name
            FROM sys.tables t
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            WHERE t.name LIKE @pattern ESCAPE '\'

            UNION ALL

            SELECT p.name, s.name, 'PROCEDURE'
            FROM sys.procedures p
            JOIN sys.schemas s ON p.schema_id = s.schema_id
            LEFT JOIN sys.sql_modules m ON p.object_id = m.object_id
            WHERE p.name LIKE @pattern ESCAPE '\' OR m.definition LIKE @pattern ESCAPE '\'

            UNION ALL

            SELECT f.name, s.name, 'FUNCTION'
            FROM sys.objects f
            JOIN sys.schemas s ON f.schema_id = s.schema_id
            LEFT JOIN sys.sql_modules m ON f.object_id = m.object_id
            WHERE f.type IN ('FN', 'IF', 'TF')
              AND (f.name LIKE @pattern ESCAPE '\' OR m.definition LIKE @pattern ESCAPE '\')

            UNION ALL

            SELECT v.name, s.name, 'VIEW'
            FROM sys.views v
            JOIN sys.schemas s ON v.schema_id = s.schema_id
            LEFT JOIN sys.sql_modules m ON v.object_id = m.object_id
            WHERE v.name LIKE @pattern ESCAPE '\' OR m.definition LIKE @pattern ESCAPE '\'
        )
        SELECT name, schema_name, type_name
        FROM AllObjects
        ORDER BY CASE type_name WHEN 'TABLE' THEN 1 WHEN 'PROCEDURE' THEN 2 WHEN 'FUNCTION' THEN 3 ELSE 4 END,
                 schema_name, name
        """;

    public const string AllObjects = """
        SELECT t.name AS name, s.name AS schema_name, 'TABLE' AS type_name
        FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id
        UNION ALL
        SELECT p.name, s.name, 'PROCEDURE'
        FROM sys.procedures p JOIN sys.schemas s ON p.schema_id = s.schema_id
        UNION ALL
        SELECT f.name, s.name, 'FUNCTION'
        FROM sys.objects f JOIN sys.schemas s ON f.schema_id = s.schema_id
        WHERE f.type IN ('FN', 'IF', 'TF')
        UNION ALL
        SELECT v.name, s.name, 'VIEW'
        FROM sys.views v JOIN sys.schemas s ON v.schema_id = s.schema_id
        ORDER BY type_name, schema_name, name
        """;

    /// <summary>Returns NULL definition when the module is encrypted or the login lacks VIEW DEFINITION.</summary>
    public const string ModuleDefinition = """
        SELECT m.definition
        FROM sys.sql_modules m
        JOIN sys.objects o ON m.object_id = o.object_id
        JOIN sys.schemas s ON o.schema_id = s.schema_id
        WHERE o.name = @name AND s.name = @schema AND o.type IN ('P', 'V', 'FN', 'IF', 'TF')
        """;

    public const string Columns = """
        SELECT c.column_id, c.name AS column_name, t.name AS type_name,
               c.max_length, c.precision, c.scale, c.is_nullable, c.is_identity, c.is_computed,
               ISNULL(dc.definition, '') AS default_value,
               cc.definition AS computed_definition
        FROM sys.columns c
        JOIN sys.types t ON c.user_type_id = t.user_type_id
        JOIN sys.tables tb ON c.object_id = tb.object_id
        JOIN sys.schemas s ON tb.schema_id = s.schema_id
        LEFT JOIN sys.default_constraints dc ON c.default_object_id = dc.object_id
        LEFT JOIN sys.computed_columns cc ON c.object_id = cc.object_id AND c.column_id = cc.column_id
        WHERE tb.name = @name AND s.name = @schema
        ORDER BY c.column_id
        """;

    public const string PrimaryKey = """
        SELECT kc.name AS constraint_name,
               STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS columns
        FROM sys.key_constraints kc
        JOIN sys.index_columns ic ON kc.parent_object_id = ic.object_id AND kc.unique_index_id = ic.index_id
        JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
        JOIN sys.tables t ON kc.parent_object_id = t.object_id
        JOIN sys.schemas s ON t.schema_id = s.schema_id
        WHERE kc.type = 'PK' AND t.name = @name AND s.name = @schema
        GROUP BY kc.name
        """;

    public const string ForeignKeys = """
        SELECT fk.name AS constraint_name,
               STRING_AGG(c1.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS columns,
               OBJECT_SCHEMA_NAME(fk.referenced_object_id) AS ref_schema,
               OBJECT_NAME(fk.referenced_object_id) AS ref_table,
               STRING_AGG(c2.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS ref_columns
        FROM sys.foreign_keys fk
        JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
        JOIN sys.columns c1 ON fkc.parent_object_id = c1.object_id AND fkc.parent_column_id = c1.column_id
        JOIN sys.columns c2 ON fkc.referenced_object_id = c2.object_id AND fkc.referenced_column_id = c2.column_id
        JOIN sys.tables t ON fk.parent_object_id = t.object_id
        JOIN sys.schemas s ON t.schema_id = s.schema_id
        WHERE t.name = @name AND s.name = @schema
        GROUP BY fk.name, fk.referenced_object_id
        ORDER BY fk.name
        """;
}
