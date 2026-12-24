using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Abstractions;

public interface ISettingsStore
{
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public interface IConnectionStore
{
    Task<ConnectionStoreData> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds or refreshes a connection (MRU), marks it as the last used and returns it.</summary>
    Task<ConnectionProfile> RememberAsync(string connectionString, CancellationToken cancellationToken = default);

    Task SetPinnedAsync(Guid id, bool pinned, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Forgets the auto-connect target (used by Logout); history is kept.</summary>
    Task ClearLastAsync(CancellationToken cancellationToken = default);
}
