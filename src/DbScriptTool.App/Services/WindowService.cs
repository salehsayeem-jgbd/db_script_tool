using System.Windows;
using DbScriptTool.App.ViewModels;
using DbScriptTool.App.Views;
using Microsoft.Extensions.DependencyInjection;

namespace DbScriptTool.App.Services;

public sealed class WindowService(IServiceProvider services) : IWindowService
{
    private UtilitiesWindow? _utilities;
    public void ShowScript(ScriptRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var vm = services.GetRequiredService<ScriptViewModel>();
        var window = new ScriptWindow(vm) { Owner = Application.Current.MainWindow };
        window.Show();
        _ = vm.InitializeAsync(request.Target);
    }

    public void ShowUtilities()
    {
        if (_utilities is { IsLoaded: true })
        {
            _utilities.Activate();
            return;
        }

        var window = new UtilitiesWindow(services.GetRequiredService<DevUtilitiesViewModel>()) { Owner = Application.Current.MainWindow };
        window.Closed += (_, _) => _utilities = null;
        _utilities = window;
        window.Show();
    }
}
