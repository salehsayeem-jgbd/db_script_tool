using DbScriptTool.Core.Abstractions;

namespace DbScriptTool.Core.Services;

public sealed class ConnectionContext : IConnectionContext
{
    private readonly Lock _gate = new();
    private string? _connectionString;
    private string? _database;
    private ConnectionOptions _options = new();

    public bool IsConnected
    {
        get { lock (_gate) { return _connectionString is not null; } }
    }

    public string? ConnectionString
    {
        get { lock (_gate) { return _connectionString; } }
    }

    public string? Database
    {
        get { lock (_gate) { return _database; } }
    }

    public ConnectionOptions Options
    {
        get { lock (_gate) { return _options; } }
        set { lock (_gate) { _options = value ?? new ConnectionOptions(); } }
    }

    public void SetConnection(string connectionString, string? database = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        lock (_gate)
        {
            _connectionString = connectionString;
            _database = database;
        }
    }

    public void SetDatabase(string database)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(database);
        lock (_gate)
        {
            _database = database;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _connectionString = null;
            _database = null;
        }
    }
}
