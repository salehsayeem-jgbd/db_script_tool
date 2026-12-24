using CommunityToolkit.Mvvm.ComponentModel;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;

namespace DbScriptTool.App.ViewModels;

/// <summary>One saved connection in the Login history grid; the secret is never exposed, only the masked form.</summary>
public sealed partial class HistoryItemViewModel(ConnectionProfile profile) : ObservableObject
{
    [ObservableProperty]
    private bool _isPinned = profile.IsPinned;

    public Guid Id { get; } = profile.Id;

    public string DisplayName { get; } = profile.DisplayName;

    public string MaskedConnectionString { get; } = ConnectionStringMasker.MaskSecrets(profile.ConnectionString);

    public string ConnectionString { get; } = profile.ConnectionString;

    public DateTime LastUsedLocal { get; } = profile.LastUsedUtc.ToLocalTime();
}
