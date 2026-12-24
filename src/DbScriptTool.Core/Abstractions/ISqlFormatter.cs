namespace DbScriptTool.Core.Abstractions;

public sealed record FormatResult(string Text, IReadOnlyList<string> Errors, string? Note = null)
{
    public bool Succeeded => Errors.Count == 0;
}

public interface ISqlFormatter
{
    /// <summary>Formats T-SQL. On parse errors the original text is returned together with the error list.</summary>
    FormatResult Format(string sql);
}
