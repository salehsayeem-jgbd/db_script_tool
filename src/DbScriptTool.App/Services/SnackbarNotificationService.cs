using System.Windows;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace DbScriptTool.App.Services;

public sealed class SnackbarNotificationService(ISnackbarService snackbar) : INotificationService
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(4);

    public void Show(NotificationKind kind, string title, string message)
    {
        var (appearance, symbol) = kind switch
        {
            NotificationKind.Success => (ControlAppearance.Success, SymbolRegular.CheckmarkCircle24),
            NotificationKind.Warning => (ControlAppearance.Caution, SymbolRegular.Warning24),
            NotificationKind.Error => (ControlAppearance.Danger, SymbolRegular.ErrorCircle24),
            _ => (ControlAppearance.Info, SymbolRegular.Info24),
        };

        var dispatcher = Application.Current.Dispatcher;
        dispatcher.Invoke(() => snackbar.Show(title, message, appearance, new SymbolIcon(symbol), Duration));
    }
}
