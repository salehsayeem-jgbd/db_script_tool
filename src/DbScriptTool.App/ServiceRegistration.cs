using DbScriptTool.App.Services;
using DbScriptTool.App.ViewModels;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Services;
using DbScriptTool.Infrastructure.Sql;
using DbScriptTool.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace DbScriptTool.App;

/// <summary>Composition root registrations (kept out of App.xaml.cs so the file stays small).</summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddDbScriptTool(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(TimeProvider.System);

        // Core + Infrastructure
        services.AddSingleton<IConnectionContext, ConnectionContext>();
        services.AddSingleton<IDatabaseGateway, SqlServerGateway>();
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IConnectionStore, DpapiConnectionStore>();
        services.AddSingleton<IObjectScriptService, ObjectScriptService>();
        services.AddSingleton<ISqlFormatter, SqlFormatterService>();
        services.AddSingleton<ISqlAnalyzer, SqlAnalyzer>();
        services.AddSingleton<ExportService>();

        // WPF-UI services
        services.AddSingleton<Wpf.Ui.ISnackbarService, Wpf.Ui.SnackbarService>();
        services.AddSingleton<Wpf.Ui.IContentDialogService, Wpf.Ui.ContentDialogService>();

        // App services
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<INavigationService>(sp => new NavigationService(route => route switch
        {
            Route.Login => sp.GetRequiredService<LoginViewModel>(),
            Route.Search => sp.GetRequiredService<SearchViewModel>(),
            Route.Explorer => sp.GetRequiredService<ExplorerViewModel>(),
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, null),
        }));
        services.AddSingleton<ISessionService, SessionService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<INotificationService, SnackbarNotificationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IErrorReporter, ErrorReporter>();
        services.AddSingleton<IWindowService, WindowService>();

        // View models and windows
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<LoginViewModel>();
        services.AddSingleton<SearchViewModel>();
        services.AddTransient<ExplorerViewModel>();
        services.AddTransient<ScriptViewModel>();
        services.AddTransient<DevUtilitiesViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
