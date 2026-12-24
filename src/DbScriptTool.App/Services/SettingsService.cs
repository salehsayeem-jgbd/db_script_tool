using System.IO;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using Microsoft.Extensions.Logging;

namespace DbScriptTool.App.Services;

/// <summary>Cached, serialized access to <c>settings.json</c>; every update is applied in memory and persisted.</summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task UpdateAsync(Func<AppSettings, AppSettings> change, CancellationToken cancellationToken = default);
}

public sealed partial class SettingsService(ISettingsStore store, ILogger<SettingsService> logger) : ISettingsService, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private AppSettings _current = new();

    public AppSettings Current => _current;

    public void Dispose() => _gate.Dispose();

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _current = (await store.LoadAsync(cancellationToken).ConfigureAwait(false)).Normalize();
            return _current;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateAsync(Func<AppSettings, AppSettings> change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _current = change(_current).Normalize();
            await store.SaveAsync(_current, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailed(ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save settings.json; keeping the change in memory only.")]
    private partial void LogSaveFailed(Exception exception);
}
