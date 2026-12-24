namespace DbScriptTool.Core.Models;

public sealed record ConnectionProfile
{
    public required Guid Id { get; init; }

    public required string ConnectionString { get; init; }

    public required string DisplayName { get; init; }

    public bool IsPinned { get; init; }

    public DateTime LastUsedUtc { get; init; }
}

public sealed record ConnectionStoreData
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxItems = 50;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public Guid? LastConnectionId { get; init; }

    public IReadOnlyList<ConnectionProfile> Items { get; init; } = [];
}
