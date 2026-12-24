namespace DbScriptTool.Core.Models;

public sealed record SearchResult(IReadOnlyList<DbObject> Objects, TimeSpan Elapsed)
{
    public static readonly TimeSpan SlowThreshold = TimeSpan.FromSeconds(1);

    public bool IsSlow => Elapsed > SlowThreshold;
}
