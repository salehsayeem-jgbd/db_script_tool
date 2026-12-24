using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using DbScriptTool.App.Services;
using DbScriptTool.Infrastructure.Logging;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DbScriptTool.App;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = Host.CreateDefaultBuilder()
            .ConfigureLogging(l => l.ClearProviders())
            .ConfigureServices(services =>
            {
                services.AddSingleton<ILoggerFactory>(_ => SerilogSetup.CreateLoggerFactory());
                services.AddDbScriptTool();
            })
            .Build();

        await _host.StartAsync();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        await _host.Services.GetRequiredService<IThemeService>().InitializeAsync();

        var logger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();
        logger.LogInformation("DB Script Tool started");

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        RegisterEntraInteractiveProvider(mainWindow);
        mainWindow.Show();
    }

    // WAM-based Entra interactive sign-in needs an application-owned parent window handle.
    private static void RegisterEntraInteractiveProvider(Window owner)
    {
        var provider = new ActiveDirectoryAuthenticationProvider();
        provider.SetParentActivityOrWindowFunc(() =>
            owner.Dispatcher.Invoke(() => (object)new WindowInteropHelper(owner).EnsureHandle()));
        SqlAuthenticationProvider.SetProvider(SqlAuthenticationMethod.ActiveDirectoryInteractive, provider);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        base.OnExit(e);
    }

    // Any unhandled UI-thread exception is reported through the error dialog (S6); the app stays alive.
    private async void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (_host is not null)
        {
            await _host.Services.GetRequiredService<IErrorReporter>().ReportAsync(e.Exception);
        }
    }
}
