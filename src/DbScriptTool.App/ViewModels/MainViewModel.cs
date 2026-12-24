using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;

namespace DbScriptTool.App.ViewModels;

/// <summary>Shell state: which page is shown, navigation-rail commands, startup auto-connect, Logout and theme.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly ISessionService _session;
    private readonly IThemeService _theme;
    private readonly IErrorReporter _errors;
    private readonly IWindowService _windows;

    public MainViewModel(INavigationService navigation, ISessionService session, IThemeService theme, IErrorReporter errors, IWindowService windows)
    {
        _navigation = navigation;
        _session = session;
        _theme = theme;
        _errors = errors;
        _windows = windows;
        _navigation.Navigated += OnNavigated;
    }

    [RelayCommand]
    private void ShowUtilities() => _windows.ShowUtilities();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearchActive), nameof(IsExplorerActive))]
    private Route? _currentRoute;

    [ObservableProperty]
    private bool _isShellVisible;

    [ObservableProperty]
    private object? _currentPage;

    /// <summary>The page shown inside the navigation shell (null on Login).</summary>
    [ObservableProperty]
    private object? _shellPage;

    /// <summary>The page shown full-window without the navigation rail (Login).</summary>
    [ObservableProperty]
    private object? _loginPage;

    public bool IsSearchActive => CurrentRoute == Route.Search;

    public bool IsExplorerActive => CurrentRoute == Route.Explorer;

    /// <summary>Startup flow (AppFlow §2): auto-connect to the last connection, else show Login (with the reason when it failed).</summary>
    [RelayCommand]
    private async Task StartAsync()
    {
        try
        {
            var result = await _session.TryAutoConnectAsync().ConfigureAwait(true);
            if (result is { Success: true })
            {
                await _navigation.NavigateToAsync(Route.Search).ConfigureAwait(true);
                return;
            }

            await _navigation.NavigateToAsync(Route.Login, result?.Message).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _errors.ReportAsync(ex).ConfigureAwait(true);
            await _navigation.NavigateToAsync(Route.Login).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private Task ShowSearchAsync() => GuardedNavigateAsync(Route.Search);

    [RelayCommand]
    private Task ShowExplorerAsync() => GuardedNavigateAsync(Route.Explorer);

    [RelayCommand]
    private async Task ToggleThemeAsync()
    {
        try
        {
            await _theme.ToggleAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await _errors.ReportAsync(ex).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (!_session.IsConnected)
        {
            return;
        }

        try
        {
            await _session.LogoutAsync().ConfigureAwait(true);
            await _navigation.NavigateToAsync(Route.Login).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await _errors.ReportAsync(ex).ConfigureAwait(true);
        }
    }

    private async Task GuardedNavigateAsync(Route route)
    {
        if (!_session.IsConnected || _navigation.Current == route)
        {
            return;
        }

        try
        {
            await _navigation.NavigateToAsync(route).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await _errors.ReportAsync(ex).ConfigureAwait(true);
        }
    }

    private void OnNavigated(object? sender, NavigationEventArgs e)
    {
        CurrentRoute = e.Route;
        CurrentPage = e.ViewModel;
        IsShellVisible = e.Route != Route.Login;
        ShellPage = IsShellVisible ? e.ViewModel : null;
        LoginPage = IsShellVisible ? null : e.ViewModel;
    }
}
