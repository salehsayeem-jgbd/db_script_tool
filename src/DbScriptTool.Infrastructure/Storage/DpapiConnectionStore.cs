using System.Security.Cryptography;
using System.Runtime.Versioning;
using System.Text.Json;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using Microsoft.Extensions.Logging;

namespace DbScriptTool.Infrastructure.Storage;

/// <summary>Saved connections, encrypted with DPAPI (current user). Never writes a plaintext connection string.</summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiConnectionStore(
    string? path = null,
    TimeProvider? timeProvider = null,
    ILogger<DpapiConnectionStore>? logger = null) : IConnectionStore, IDisposable
{
    private static readonly byte[] Entropy = "DbScriptTool.connections.v1"u8.ToArray();

    private readonly string _path = path ?? Path.Combine(AtomicFile.DefaultDirectory, "connections.dat");
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    public Task<ConnectionStoreData> LoadAsync(CancellationToken cancellationToken = default) =>
        WithLockAsync(() => Task.FromResult(Read()), cancellationToken);

    public async Task<ConnectionProfile> RememberAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        ConnectionProfile? profile = null;
        await MutateAsync(
            data =>
            {
                var (updated, p) = ConnectionHistory.Remember(data, connectionString, _time.GetUtcNow().UtcDateTime);
                profile = p;
                return updated;
            },
            cancellationToken).ConfigureAwait(false);
        return profile!;
    }

    public Task SetPinnedAsync(Guid id, bool pinned, CancellationToken cancellationToken = default) =>
        MutateAsync(d => ConnectionHistory.SetPinned(d, id, pinned), cancellationToken);

    public Task RemoveAsync(Guid id, CancellationToken cancellationToken = default) =>
        MutateAsync(d => ConnectionHistory.Remove(d, id), cancellationToken);

    public Task ClearLastAsync(CancellationToken cancellationToken = default) =>
        MutateAsync(d => d with { LastConnectionId = null }, cancellationToken);

    private async Task MutateAsync(Func<ConnectionStoreData, ConnectionStoreData> change, CancellationToken cancellationToken) =>
        await WithLockAsync(
            async () =>
            {
                var updated = change(Read());
                var json = JsonSerializer.SerializeToUtf8Bytes(updated, AtomicFile.Json);
                var protectedBytes = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
                await AtomicFile.WriteAsync(_path, protectedBytes, cancellationToken).ConfigureAwait(false);
                return updated;
            },
            cancellationToken).ConfigureAwait(false);

    private async Task<T> WithLockAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await action().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private ConnectionStoreData Read()
    {
        if (!File.Exists(_path))
        {
            return new ConnectionStoreData();
        }

        try
        {
            var protectedBytes = File.ReadAllBytes(_path);
            var json = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<ConnectionStoreData>(json, AtomicFile.Json) ?? new ConnectionStoreData();
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or NotSupportedException)
        {
            logger?.LogWarning(ex, "connections.dat unreadable; quarantined as .bad and starting empty");
            try
            {
                AtomicFile.Quarantine(_path);
            }
            catch (IOException)
            {
                // best effort: a locked file must not prevent startup
            }

            return new ConnectionStoreData();
        }
    }
}

