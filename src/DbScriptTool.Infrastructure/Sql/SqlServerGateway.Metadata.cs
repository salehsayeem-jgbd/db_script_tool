using System.Data;
using System.Runtime.CompilerServices;
using DbScriptTool.Core;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using Microsoft.Data.SqlClient;

namespace DbScriptTool.Infrastructure.Sql;

public sealed partial class SqlServerGateway
{
    public async IAsyncEnumerable<DbObject> GetAllObjectsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(database: null, cancellationToken).ConfigureAwait(false);
        await using var command = CreateCommand(connection, SqlQueries.AllObjects);
        await using var reader = await ExecuteReaderAsync(command, CommandBehavior.SequentialAccess, cancellationToken).ConfigureAwait(false);

        while (await ReadAsync(reader, cancellationToken).ConfigureAwait(false))
        {
            yield return new DbObject(reader.GetString(0), reader.GetString(1), ParseType(reader.GetString(2)));
        }
    }

    public async Task<string?> GetModuleDefinitionAsync(string schema, string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var connection = await OpenAsync(database: null, cancellationToken).ConfigureAwait(false);
        await using var command = CreateNamedCommand(connection, SqlQueries.ModuleDefinition, schema, name);
        await using var reader = await ExecuteReaderAsync(command, CommandBehavior.SingleRow, cancellationToken).ConfigureAwait(false);

        if (!await ReadAsync(reader, cancellationToken).ConfigureAwait(false) || await reader.IsDBNullAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return reader.GetString(0);
    }

    public async Task<TableMetadata> GetTableMetadataAsync(string schema, string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var connection = await OpenAsync(database: null, cancellationToken).ConfigureAwait(false);

        var primaryKey = await ReadPrimaryKeyAsync(connection, schema, name, cancellationToken).ConfigureAwait(false);
        var columns = await ReadColumnsAsync(connection, schema, name, primaryKey, cancellationToken).ConfigureAwait(false);
        if (columns.Count == 0)
        {
            throw new DbToolException($"Table {SqlIdentifier.QuoteQualified(schema, name)} was not found.");
        }

        var foreignKeys = await ReadForeignKeysAsync(connection, schema, name, cancellationToken).ConfigureAwait(false);
        return new TableMetadata(schema, name, columns, primaryKey, foreignKeys);
    }

    private async Task<PrimaryKeyInfo?> ReadPrimaryKeyAsync(SqlConnection connection, string schema, string name, CancellationToken ct)
    {
        await using var command = CreateNamedCommand(connection, SqlQueries.PrimaryKey, schema, name);
        await using var reader = await ExecuteReaderAsync(command, CommandBehavior.SingleRow, ct).ConfigureAwait(false);
        return await ReadAsync(reader, ct).ConfigureAwait(false)
            ? new PrimaryKeyInfo(reader.GetString(0), SplitList(reader.GetString(1)))
            : null;
    }

    private async Task<List<TableColumn>> ReadColumnsAsync(
        SqlConnection connection, string schema, string name, PrimaryKeyInfo? primaryKey, CancellationToken ct)
    {
        var keyColumns = new HashSet<string>(primaryKey?.Columns ?? [], StringComparer.OrdinalIgnoreCase);
        var columns = new List<TableColumn>();

        await using var command = CreateNamedCommand(connection, SqlQueries.Columns, schema, name);
        await using var reader = await ExecuteReaderAsync(command, CommandBehavior.Default, ct).ConfigureAwait(false);
        while (await ReadAsync(reader, ct).ConfigureAwait(false))
        {
            var columnName = reader.GetString(1);
            var defaultValue = reader.GetString(9);
            columns.Add(new TableColumn(
                Ordinal: reader.GetInt32(0),
                Name: columnName,
                DataType: SqlTypeFormatter.Format(
                    reader.GetString(2),
                    Convert.ToInt32(reader.GetValue(3), System.Globalization.CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetValue(4), System.Globalization.CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetValue(5), System.Globalization.CultureInfo.InvariantCulture)),
                IsNullable: reader.GetBoolean(6),
                IsIdentity: reader.GetBoolean(7),
                IsPrimaryKey: keyColumns.Contains(columnName),
                DefaultDefinition: defaultValue.Length == 0 ? null : defaultValue,
                ComputedDefinition: reader.GetBoolean(8) && !reader.IsDBNull(10) ? reader.GetString(10) : null));
        }

        return columns;
    }

    private async Task<List<ForeignKeyInfo>> ReadForeignKeysAsync(SqlConnection connection, string schema, string name, CancellationToken ct)
    {
        var keys = new List<ForeignKeyInfo>();
        await using var command = CreateNamedCommand(connection, SqlQueries.ForeignKeys, schema, name);
        await using var reader = await ExecuteReaderAsync(command, CommandBehavior.Default, ct).ConfigureAwait(false);
        while (await ReadAsync(reader, ct).ConfigureAwait(false))
        {
            keys.Add(new ForeignKeyInfo(
                reader.GetString(0),
                SplitList(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                SplitList(reader.GetString(4))));
        }

        return keys;
    }

    private SqlCommand CreateNamedCommand(SqlConnection connection, string sql, string schema, string name)
    {
        var command = CreateCommand(connection, sql);
        command.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = schema;
        command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = name;
        return command;
    }

    private static string[] SplitList(string csv) => csv.Split(',');

    private static async Task<SqlDataReader> ExecuteReaderAsync(SqlCommand command, CommandBehavior behavior, CancellationToken ct)
    {
        try
        {
            return await command.ExecuteReaderAsync(behavior, ct).ConfigureAwait(false);
        }
        catch (SqlException ex) when (!ct.IsCancellationRequested)
        {
            throw new DbToolException(ConnectionStringMasker.MaskSecrets(ex.Message), ex);
        }
    }

    private static async Task<bool> ReadAsync(SqlDataReader reader, CancellationToken ct)
    {
        try
        {
            return await reader.ReadAsync(ct).ConfigureAwait(false);
        }
        catch (SqlException ex) when (!ct.IsCancellationRequested)
        {
            throw new DbToolException(ConnectionStringMasker.MaskSecrets(ex.Message), ex);
        }
    }
}
