namespace DbScriptTool.Core.Abstractions;

public sealed record ConnectionOptions(int CommandTimeoutSeconds = 30, int ConnectTimeoutSeconds = 10, bool ReadOnlyIntent = true);

/// <summary>Holds the active connection; there is no other connection state in the app.</summary>
public interface IConnectionContext
{
    bool IsConnected { get; }

    string? ConnectionString { get; }

    string? Database { get; }

    ConnectionOptions Options { get; set; }

    void SetConnection(string connectionString, string? database = null);

    void SetDatabase(string database);

    void Clear();
}
