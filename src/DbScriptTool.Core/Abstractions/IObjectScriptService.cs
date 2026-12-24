using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Abstractions;

public interface IObjectScriptService
{
    /// <summary>Table → generated DDL; procedure/function/view → stored definition. Null when the definition is unavailable.</summary>
    Task<string?> GetScriptAsync(DbObject dbObject, CancellationToken cancellationToken = default);
}
