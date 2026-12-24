namespace DbScriptTool.App.Services;

public enum Route
{
    Login,
    Search,
    Explorer,
}

/// <summary>Implemented by page view models that load data when they are shown.</summary>
public interface INavigationAware
{
    Task OnNavigatedToAsync(object? parameter);
}

public sealed class NavigationEventArgs(Route route, object viewModel) : EventArgs
{
    public Route Route { get; } = route;

    public object ViewModel { get; } = viewModel;
}

public interface INavigationService
{
    Route? Current { get; }

    event EventHandler<NavigationEventArgs>? Navigated;

    /// <summary>Shows the page for <paramref name="route"/>, then lets its view model load. The only back-path is Explorer → Search.</summary>
    Task NavigateToAsync(Route route, object? parameter = null);
}
