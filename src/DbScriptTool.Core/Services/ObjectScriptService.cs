using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;

namespace DbScriptTool.Core.Services;

public sealed class ObjectScriptService(IDatabaseGateway gateway) : IObjectScriptService
{
    public async Task<string?> GetScriptAsync(DbObject dbObject, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbObject);

        if (dbObject.Type == DbObjectType.Table)
        {
            var table = await gateway.GetTableMetadataAsync(dbObject.Schema, dbObject.Name, cancellationToken).ConfigureAwait(false);
            return TableDdlBuilder.Build(table);
        }

        return await gateway.GetModuleDefinitionAsync(dbObject.Schema, dbObject.Name, cancellationToken).ConfigureAwait(false);
    }
}
