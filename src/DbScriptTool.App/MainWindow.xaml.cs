using System.Windows;
using System.Windows.Controls;
using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Controls;
using ThemeService = DbScriptTool.App.Services.ThemeService;
using IThemeService = DbScriptTool.App.Services.IThemeService;

namespace DbScriptTool.App;

public partial class MainWindow : FluentWindow
{
    public MainWindow(
        MainViewModel viewModel,
        IThemeService theme,
        ISnackbarService snackbar,
        IContentDialogService dialogs,
        ISettingsService settings)
    {
        DataContext = viewModel;
        InitializeComponent();
        RestoreWindowState(settings.Current.MainWindow);
        Closing += (_, _) => SaveWindowState(settings);

        snackbar.SetSnackbarPresenter(SnackbarPresenter);
        dialogs.SetDialogHost(RootContentDialog);
        if (theme is ThemeService concrete)
        {
            concrete.AttachWindow(this);
        }

        // Pages are chosen by view-model type (DataTemplates in Resources); the NavigationView only provides the rail.
        var host = new ContentControl { Focusable = false };
        host.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding(nameof(MainViewModel.ShellPage)));
        Loaded += async (_, _) =>
        {
            RootNavigation.ApplyTemplate();
            RootNavigation.ReplaceContent(host, viewModel);
            await viewModel.StartCommand.ExecuteAsync(null);
        };
    }

    private void RestoreWindowState(Core.Models.WindowState? state)
    {
        if (state is null)
        {
            return;
        }

        Width = Math.Max(MinWidth, state.Width);
        Height = Math.Max(MinHeight, state.Height);
        var onScreen = state.Left is double left && state.Top is double top
            && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40
            && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40
            && left + Width > SystemParameters.VirtualScreenLeft + 40
            && top >= SystemParameters.VirtualScreenTop;
        if (onScreen)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = state.Left!.Value;
            Top = state.Top!.Value;
        }

        if (state.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void SaveWindowState(ISettingsService settings)
    {
        var maximized = WindowState == WindowState.Maximized;
        var bounds = maximized ? RestoreBounds : new Rect(Left, Top, Width, Height);
        var state = new Core.Models.WindowState(bounds.Width, bounds.Height, bounds.Left, bounds.Top, maximized);
        _ = settings.UpdateAsync(s => s with { MainWindow = state });
    }
}
