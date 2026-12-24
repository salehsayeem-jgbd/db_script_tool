using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;

namespace DbScriptTool.App.ViewModels;

/// <summary>S6: message (selectable), Copy Error, Close. Details (never a stack trace) are behind an expander.</summary>
public sealed partial class ErrorDialogViewModel(string title, string message, string? details, IClipboardService clipboard) : ObservableObject
{
    [ObservableProperty]
    private string _copyStatus = string.Empty;

    public string Title { get; } = title;

    public string Message { get; } = message;

    public string? Details { get; } = details;

    public bool HasDetails => !string.IsNullOrWhiteSpace(Details);

    [RelayCommand]
    private void CopyError()
    {
        var text = HasDetails ? $"{Title}{Environment.NewLine}{Message}{Environment.NewLine}{Details}" : $"{Title}{Environment.NewLine}{Message}";
        CopyStatus = clipboard.TrySetText(text) ? "Copied!" : "Could not access the clipboard.";
    }
}
