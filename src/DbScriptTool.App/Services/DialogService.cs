using System.Diagnostics;
using System.IO;
using System.Windows;
using DbScriptTool.App.ViewModels;
using DbScriptTool.App.Views;
using Microsoft.Win32;
using Wpf.Ui;
using Wpf.Ui.Controls;
using Wpf.Ui.Extensions;

namespace DbScriptTool.App.Services;

public sealed class DialogService(IContentDialogService dialogs) : IDialogService, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    public Task ShowErrorAsync(ErrorDialogViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        return ShowAsync(new SimpleContentDialogCreateOptions
        {
            Title = dialog.Title,
            Content = new ErrorDialogContent { DataContext = dialog },
            CloseButtonText = "Close",
        });
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText)
    {
        var result = await ShowAsync(new SimpleContentDialogCreateOptions
        {
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            CloseButtonText = "Cancel",
        }).ConfigureAwait(true);
        return result == ContentDialogResult.Primary;
    }

    public string? PickFolder(string? initialFolder)
    {
        var dialog = new OpenFolderDialog { Title = "Choose export folder", Multiselect = false };
        if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
        {
            dialog.InitialDirectory = initialFolder;
        }

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }

    public void OpenFolder(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (Directory.Exists(path))
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }

    private async Task<ContentDialogResult> ShowAsync(SimpleContentDialogCreateOptions options)
    {
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            return await dialogs.ShowSimpleDialogAsync(options).ConfigureAwait(true);
        }
        finally
        {
            _gate.Release();
        }
    }
}
