using System.Text.Json;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using Microsoft.Extensions.Logging;

namespace DbScriptTool.Infrastructure.Storage;

public sealed class JsonSettingsStore(string? path = null, ILogger<JsonSettingsStore>? logger = null) : ISettingsStore, IDisposable
{
    private readonly string _path = path ?? Path.Combine(AtomicFile.DefaultDirectory, "settings.json");
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_path))
            {
                return new AppSettings();
            }

            try
            {
                var bytes = await File.ReadAllBytesAsync(_path, cancellationToken).ConfigureAwait(false);
                var settings = JsonSerializer.Deserialize<AppSettings>(bytes, AtomicFile.Json);
                return (settings ?? new AppSettings()).Normalize();
            }
            catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
            {
                logger?.LogWarning(ex, "settings.json unreadable; using defaults");
                return new AppSettings();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(settings.Normalize(), AtomicFile.Json);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await AtomicFile.WriteAsync(_path, bytes, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}

