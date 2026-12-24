using DbScriptTool.Core;
using DbScriptTool.Core.Abstractions;

namespace DbScriptTool.App.Services;

/// <param name="Success">Connected and the connection is now the active one.</param>
/// <param name="Message">Failure reason, or a non-fatal warning when <paramref name="Success"/> is true.</param>
public sealed record SessionResult(bool Success, string? Message = null);

public interface ISessionService
{
    bool IsConnected { get; }

    /// <summary>Raised after a connection becomes active or is dropped (Logout).</summary>
    event EventHandler? Changed;

    Task<SessionResult> ConnectAsync(string connectionString, CancellationToken cancellationToken = default);

    /// <summary>Tries the last used connection. Null when there is none (so the Login screen is shown without an error).</summary>
    Task<SessionResult?> TryAutoConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>Drops the active connection and the auto-connect target; saved history is kept.</summary>
    Task LogoutAsync(CancellationToken cancellationToken = default);
}

public sealed class SessionService(
    IDatabaseGateway gateway,
    IConnectionContext context,
    IConnectionStore store,
    ISettingsService settings) : ISessionService
{
    public bool IsConnected => context.IsConnected;

    public event EventHandler? Changed;

    public async Task<SessionResult> ConnectAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return new SessionResult(false, "Connection string cannot be empty.");
        }

        var trimmed = connectionString.Trim();
        var current = settings.Current;
        var options = new ConnectionOptions(current.CommandTimeoutSeconds, current.ConnectTimeoutSeconds, current.ReadOnlyIntent);

        var test = await gateway.TestConnectionAsync(trimmed, options, cancellationToken).ConfigureAwait(false);
        if (!test.Success)
        {
            return new SessionResult(false, test.Message);
        }

        context.Options = options;
        context.SetConnection(trimmed);

        string? warning = null;
        try
        {
            await store.RememberAsync(trimmed, cancellationToken).ConfigureAwait(true);
        }
        catch (DbToolException ex)
        {
            warning = ex.Message;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return new SessionResult(true, warning);
    }

    public async Task<SessionResult?> TryAutoConnectAsync(CancellationToken cancellationToken = default)
    {
        var data = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        var last = data.Items.FirstOrDefault(p => p.Id == data.LastConnectionId);
        return last is null ? null : await ConnectAsync(last.ConnectionString, cancellationToken).ConfigureAwait(false);
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        context.Clear();
        await store.ClearLastAsync(cancellationToken).ConfigureAwait(true);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
