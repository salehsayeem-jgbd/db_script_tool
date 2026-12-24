using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

/// <summary>Pure MRU/pin/cap rules for saved connections. Persistence is handled elsewhere.</summary>
public static class ConnectionHistory
{
    public static (ConnectionStoreData Data, ConnectionProfile Profile) Remember(
        ConnectionStoreData data,
        string connectionString,
        DateTime nowUtc,
        Func<Guid>? idFactory = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        var trimmed = connectionString?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DbToolException("Connection string cannot be empty.");
        }

        var items = data.Items.ToList();
        var existing = items.Find(p => p.ConnectionString.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            items.Remove(existing);
        }
        else if (items.Count >= ConnectionStoreData.MaxItems)
        {
            var evict = items.FindLastIndex(p => !p.IsPinned);
            if (evict < 0)
            {
                throw new DbToolException("Unpin a connection first.");
            }

            items.RemoveAt(evict);
        }

        var profile = new ConnectionProfile
        {
            Id = existing?.Id ?? (idFactory ?? Guid.NewGuid)(),
            ConnectionString = trimmed,
            DisplayName = ConnectionStringMasker.BuildDisplayName(trimmed),
            IsPinned = existing?.IsPinned ?? false,
            LastUsedUtc = nowUtc,
        };
        items.Insert(0, profile);

        return (data with { Items = items, LastConnectionId = profile.Id }, profile);
    }

    public static ConnectionStoreData SetPinned(ConnectionStoreData data, Guid id, bool pinned)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data with
        {
            Items = data.Items.Select(p => p.Id == id ? p with { IsPinned = pinned } : p).ToList(),
        };
    }

    public static ConnectionStoreData Remove(ConnectionStoreData data, Guid id)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data with
        {
            Items = data.Items.Where(p => p.Id != id).ToList(),
            LastConnectionId = data.LastConnectionId == id ? null : data.LastConnectionId,
        };
    }
}
