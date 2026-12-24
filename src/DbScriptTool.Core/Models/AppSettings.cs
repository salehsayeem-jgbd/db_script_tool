namespace DbScriptTool.Core.Models;

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

public sealed record WindowState(double Width, double Height, double? Left, double? Top, bool Maximized);

public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public ThemePreference Theme { get; init; } = ThemePreference.System;

    public string? LastDatabase { get; init; }

    public int CommandTimeoutSeconds { get; init; } = 30;

    public int ConnectTimeoutSeconds { get; init; } = 10;

    public bool ReadOnlyIntent { get; init; } = true;

    public WindowState? MainWindow { get; init; }

    public string? ExportFolder { get; init; }

    public IReadOnlyDictionary<string, bool> AnalyzerRules { get; init; } = new Dictionary<string, bool>();

    /// <summary>Returns a copy with out-of-range values clamped to their documented ranges.</summary>
    public AppSettings Normalize() => this with
    {
        SchemaVersion = CurrentSchemaVersion,
        CommandTimeoutSeconds = Math.Clamp(CommandTimeoutSeconds, 5, 300),
        ConnectTimeoutSeconds = Math.Clamp(ConnectTimeoutSeconds, 1, 60),
        AnalyzerRules = AnalyzerRules ?? new Dictionary<string, bool>(),
    };
}
