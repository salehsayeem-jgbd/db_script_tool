namespace DbScriptTool.App.Services;

/// <param name="viewModelFactory">Creates (or looks up) the page view model for a route; supplied by the composition root.</param>
public sealed class NavigationService(Func<Route, object> viewModelFactory) : INavigationService
{
    public Route? Current { get; private set; }

    public event EventHandler<NavigationEventArgs>? Navigated;

    public async Task NavigateToAsync(Route route, object? parameter = null)
    {
        var viewModel = viewModelFactory(route);

        Current = route;
        Navigated?.Invoke(this, new NavigationEventArgs(route, viewModel));

        if (viewModel is INavigationAware aware)
        {
            await aware.OnNavigatedToAsync(parameter).ConfigureAwait(true);
        }
    }
}
