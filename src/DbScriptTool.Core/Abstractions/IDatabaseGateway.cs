namespace DbScriptTool.Core.Abstractions;

using DbScriptTool.Core.Models;

public sealed record ConnectionTestResult(bool Success, string Message, string? ServerVersion = null);

public interface IDatabaseGateway
{
    /// <summary>Tests a connection string without changing the active connection. Never throws for connection failures.</summary>
    Task<ConnectionTestResult> TestConnectionAsync(
        string connectionString,
        ConnectionOptions? options = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default);

    /// <summary>Searches object names (tables) and names/definitions (procedures, functions, views) in the active database.</summary>
    Task<SearchResult> SearchObjectsAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>Streams every table, procedure, function and view of the active database.</summary>
    IAsyncEnumerable<DbObject> GetAllObjectsAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the module text, or null when the module is missing, encrypted or the login lacks VIEW DEFINITION.</summary>
    Task<string?> GetModuleDefinitionAsync(string schema, string name, CancellationToken cancellationToken = default);

    /// <summary>Reads columns, primary key and foreign keys. Throws <see cref="DbToolException"/> when the table does not exist.</summary>
    Task<TableMetadata> GetTableMetadataAsync(string schema, string name, CancellationToken cancellationToken = default);

    /// <summary>Validates the database is reachable, then makes it the active database.</summary>
    Task ChangeDatabaseAsync(string databaseName, CancellationToken cancellationToken = default);
}
