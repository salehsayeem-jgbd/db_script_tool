using CommunityToolkit.Mvvm.ComponentModel;
using DbScriptTool.Core.Models;

namespace DbScriptTool.App.ViewModels;

/// <summary>One row of the Explorer grid: the object plus its checkbox state.</summary>
public sealed partial class ExplorerItem(DbObject target) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public DbObject Target { get; } = target;

    public string Name => Target.Name;

    public string Schema => Target.Schema;

    public DbObjectType Type => Target.Type;
}
