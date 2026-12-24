using System.Data;
using System.Diagnostics;
using DbScriptTool.Core;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using Microsoft.Data.SqlClient;

namespace DbScriptTool.Infrastructure.Sql;

public sealed partial class SqlServerGateway(IConnectionContext context) : IDatabaseGateway
{
    public async Task<ConnectionTestResult> TestConnectionAsync(
        string connectionString,
        ConnectionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return new ConnectionTestResult(false, "Connection string cannot be empty.");
        }

        try
        {
            var effective = BuildConnectionString(connectionString, null, options ?? context.Options);
            await using var connection = new SqlConnection(effective);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return new ConnectionTestResult(true, "Connected.", connection.ServerVersion);
        }
        catch (ArgumentException ex)
        {
            return new ConnectionTestResult(false, "Invalid connection string: " + ConnectionStringMasker.MaskSecrets(ex.Message));
        }
        catch (SqlException ex)
        {
            return new ConnectionTestResult(false, ConnectionStringMasker.MaskSecrets(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return new ConnectionTestResult(false, ConnectionStringMasker.MaskSecrets(ex.Message));
        }
    }

    public async Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(database: null, cancellationToken).ConfigureAwait(false);
        await using var command = CreateCommand(connection, SqlQueries.Databases);

        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    public async Task<SearchResult> SearchObjectsAsync(string query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var stopwatch = Stopwatch.StartNew();
        await using var connection = await OpenAsync(database: null, cancellationToken).ConfigureAwait(false);
        await using var command = CreateCommand(connection, SqlQueries.SearchObjects);
        command.Parameters.Add("@pattern", SqlDbType.NVarChar, -1).Value = LikePattern.Contains(query.Trim());

        var objects = new List<DbObject>();
        try
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                objects.Add(new DbObject(reader.GetString(0), reader.GetString(1), ParseType(reader.GetString(2))));
            }
        }
        catch (SqlException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DbToolException(ConnectionStringMasker.MaskSecrets(ex.Message), ex);
        }

        stopwatch.Stop();
        return new SearchResult(objects, stopwatch.Elapsed);
    }

    private static DbObjectType ParseType(string typeName) => typeName switch
    {
        "TABLE" => DbObjectType.Table,
        "PROCEDURE" => DbObjectType.Procedure,
        "FUNCTION" => DbObjectType.Function,
        "VIEW" => DbObjectType.View,
        _ => throw new DbToolException($"Unknown object type '{typeName}'."),
    };

    public async Task ChangeDatabaseAsync(string databaseName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);

        await using (await OpenAsync(databaseName, cancellationToken).ConfigureAwait(false))
        {
            // opening proves the database exists and is accessible
        }

        context.SetDatabase(databaseName);
    }

    /// <summary>Opens a pooled connection to the active server (and active/overridden database).</summary>
    internal async Task<SqlConnection> OpenAsync(string? database, CancellationToken cancellationToken)
    {
        var baseString = context.ConnectionString
            ?? throw new DbToolException("Not connected. Connect to a server first.");

        var connection = new SqlConnection(BuildConnectionString(baseString, database ?? context.Database, context.Options));
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch (SqlException ex)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw new DbToolException(ConnectionStringMasker.MaskSecrets(ex.Message), ex);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    internal SqlCommand CreateCommand(SqlConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = context.Options.CommandTimeoutSeconds;
        return command;
    }

    public static string BuildConnectionString(string connectionString, string? database, ConnectionOptions options)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            ConnectTimeout = options.ConnectTimeoutSeconds,
        };

        if (options.ReadOnlyIntent)
        {
            builder.ApplicationIntent = ApplicationIntent.ReadOnly;
        }

        if (!string.IsNullOrWhiteSpace(database))
        {
            builder.InitialCatalog = database;
        }

        return builder.ConnectionString;
    }
}
