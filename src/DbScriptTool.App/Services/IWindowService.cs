using DbScriptTool.Core.Models;

namespace DbScriptTool.App.Services;

public sealed record ScriptRequest(DbObject Target);

/// <summary>Opens secondary windows (S4 Script Viewer, S5 Dev Utilities) so view models never create WPF windows.</summary>
public interface IWindowService
{
    void ShowScript(ScriptRequest request);

    void ShowUtilities();
}
