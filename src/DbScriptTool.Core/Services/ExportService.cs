using System.Text;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

public sealed record ExportProgress(int Completed, int Total, string CurrentObject);

public sealed record ExportFailure(DbObject Item, string Message);

public sealed record ExportResult(int Succeeded, IReadOnlyList<ExportFailure> Failed, string Folder);

public sealed class ExportService(IObjectScriptService scripts)
{
    private const int MaxBaseNameLength = 200;
    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    /// <summary>
    /// Writes one {schema}.{name}.sql file per object (overwriting existing files). Per-object failures are collected;
    /// cancellation throws <see cref="OperationCanceledException"/> and keeps the files already written.
    /// </summary>
    public async Task<ExportResult> ExportAsync(
        IReadOnlyList<DbObject> objects,
        string folder,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new DbToolException($"Cannot use export folder '{folder}': {ex.Message}", ex);
        }

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failures = new List<ExportFailure>();
        var succeeded = 0;

        for (var i = 0; i < objects.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = objects[i];
            try
            {
                await WriteOneAsync(item, Path.Combine(folder, UniqueFileName(item, usedNames)), cancellationToken).ConfigureAwait(false);
                succeeded++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DbToolException)
            {
                failures.Add(new ExportFailure(item, ex.Message));
            }

            progress?.Report(new ExportProgress(i + 1, objects.Count, item.FullName));
        }

        return new ExportResult(succeeded, failures, folder);
    }

    /// <summary>Builds "{schema}.{name}.sql" with invalid file-name characters replaced, so it can never escape the folder.</summary>
    public static string BuildFileName(DbObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var invalid = Path.GetInvalidFileNameChars();
        var baseName = string.Concat($"{item.Schema}.{item.Name}".Select(c => Array.IndexOf(invalid, c) >= 0 || c is '/' or '\\' ? '_' : c));
        if (baseName.Length > MaxBaseNameLength)
        {
            baseName = baseName[..MaxBaseNameLength];
        }

        return baseName + ".sql";
    }

    private static string UniqueFileName(DbObject item, HashSet<string> used)
    {
        var name = BuildFileName(item);
        var stem = name[..^4];
        for (var n = 2; !used.Add(name); n++)
        {
            name = $"{stem}_{n}.sql";
        }

        return name;
    }

    private async Task WriteOneAsync(DbObject item, string path, CancellationToken ct)
    {
        var script = await scripts.GetScriptAsync(item, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(script))
        {
            throw new DbToolException("Definition unavailable (encrypted or no permission).");
        }

        await File.WriteAllTextAsync(path, script, Utf8WithBom, ct).ConfigureAwait(false);
    }
}
