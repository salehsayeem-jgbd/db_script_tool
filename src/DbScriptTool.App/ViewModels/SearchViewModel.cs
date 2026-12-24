using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;

namespace DbScriptTool.App.ViewModels;

public enum SearchState
{
    Initial,
    Searching,
    Results,
    Empty,
    Cancelled,
    Error,
}

/// <summary>S2: database picker, object search with cancel, status/timing and open-object (AppFlow §3 S2).</summary>
public sealed partial class SearchViewModel : ObservableObject, INavigationAware
{
    public const int MinQueryLength = 2;

    private readonly IDatabaseGateway _gateway;
    private readonly IConnectionContext _context;
    private readonly IWindowService _windows;
    private readonly INavigationService _navigation;
    private readonly IErrorReporter _errors;

    private readonly ExportService _exporter;
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogs;
    private readonly INotificationService _notifications;
    private Action? _cancelDownload;

    private bool _suppressDatabaseChange;
    private bool _needsReload = true;
    private Exception? _lastError;

    public SearchViewModel(
        IDatabaseGateway gateway,
        IConnectionContext context,
        ISessionService session,
        IWindowService windows,
        INavigationService navigation,
        IErrorReporter errors,
        ExportService exporter,
        ISettingsService settings,
        IDialogService dialogs,
        INotificationService notifications)
    {
        _exporter = exporter;
        _settings = settings;
        _dialogs = dialogs;
        _notifications = notifications;
        _gateway = gateway;
        _context = context;
        _windows = windows;
        _navigation = navigation;
        _errors = errors;
        session.Changed += (_, _) => Reset();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    private string _query = string.Empty;

    [ObservableProperty]
    private string? _selectedDatabase;

    [ObservableProperty]
    private bool _isLoadingDatabases;

    [ObservableProperty]
    private bool _databasesFailed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInitial), nameof(IsSearching), nameof(ShowGrid), nameof(IsEmpty), nameof(HasError), nameof(IsDocked))]
    private SearchState _state = SearchState.Initial;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private string _emptyMessage = string.Empty;

    [ObservableProperty]
    private bool _isSlow;

    [ObservableProperty]
    private bool _isDownloading;

    [ObservableProperty]
    private IReadOnlyList<DbObject> _results = [];

    [ObservableProperty]
    private DbObject? _selectedResult;

    public ObservableCollection<string> Databases { get; } = [];

    public bool IsInitial => State == SearchState.Initial;

    public bool IsSearching => State == SearchState.Searching;

    public bool ShowGrid => State == SearchState.Results;

    public bool IsEmpty => State == SearchState.Empty;

    public bool HasError => State == SearchState.Error;

    /// <summary>The hero search box docks to the top after the first search.</summary>
    public bool IsDocked => State != SearchState.Initial;

    public async Task OnNavigatedToAsync(object? parameter)
    {
        if (_needsReload)
        {
            await LoadDatabasesAsync().ConfigureAwait(true);
        }
    }

    private bool CanSearch() => Query.Trim().Length >= MinQueryLength;

    [RelayCommand(CanExecute = nameof(CanSearch), IncludeCancelCommand = true)]
    private async Task SearchAsync(CancellationToken cancellationToken)
    {
        var query = Query.Trim();
        Results = [];
        SelectedResult = null;
        IsSlow = false;
        _lastError = null;
        State = SearchState.Searching;
        StatusText = "Searching…";

        try
        {
            var result = await _gateway.SearchObjectsAsync(query, cancellationToken).ConfigureAwait(true);
            Results = result.Objects;
            IsSlow = result.IsSlow;
            SelectedResult = result.Objects.Count > 0 ? result.Objects[0] : null;
            EmptyMessage = $"No objects match '{query}'.";
            State = result.Objects.Count == 0 ? SearchState.Empty : SearchState.Results;
            StatusText = $"{result.Objects.Count} result(s) in {result.Elapsed.TotalMilliseconds:0} ms";
        }
        catch (OperationCanceledException)
        {
            State = SearchState.Cancelled;
            StatusText = "Search cancelled.";
        }
        catch (Exception ex)
        {
            _lastError = ex;
            State = SearchState.Error;
            StatusText = "Search failed.";
        }
    }

    [RelayCommand]
    private Task ShowErrorDetailsAsync() =>
        _lastError is null ? Task.CompletedTask : _errors.ReportAsync(_lastError, "Search failed");

    [RelayCommand]
    private void Open(DbObject? target)
    {
        target ??= SelectedResult;
        if (target is not null)
        {
            _windows.ShowScript(new ScriptRequest(target));
        }
    }

    private IReadOnlyList<DbObject> _selection = [];

    public string DownloadLabel => _selection.Count > 1 ? $"Download ({_selection.Count})" : "Download";

    public void UpdateSelection(IReadOnlyList<DbObject> selected)
    {
        _selection = selected;
        OnPropertyChanged(nameof(DownloadLabel));
        DownloadCommand.NotifyCanExecuteChanged();
    }

    private bool CanDownload() => ShowGrid && !IsDownloading && _selection.Count > 0;

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private async Task DownloadAsync()
    {
        var objects = _selection.ToList();
        var folder = _dialogs.PickFolder(_settings.Current.ExportFolder);
        if (folder is null || objects.Count == 0)
        {
            return;
        }

        var previousStatus = StatusText;
        IsDownloading = true;
        using var cts = new CancellationTokenSource();
        _cancelDownload = cts.Cancel;
        try
        {
            var progress = new InlineProgress(p => StatusText = $"Downloading {p.Completed} / {objects.Count}…");
            var result = await _exporter.ExportAsync(objects, folder, progress, cts.Token).ConfigureAwait(true);
            await _settings.UpdateAsync(s => s with { ExportFolder = folder }).ConfigureAwait(true);
            if (result.Failed.Count == 0)
            {
                StatusText = $"Downloaded {result.Succeeded} files to {result.Folder}";
                _notifications.Show(NotificationKind.Success, "Download complete", StatusText);
            }
            else
            {
                StatusText = $"{result.Succeeded} downloaded, {result.Failed.Count} failed";
                var details = string.Join(Environment.NewLine, result.Failed.Select(f => $"{f.Item.FullName}: {f.Message}"));
                _notifications.Show(NotificationKind.Warning, "Download finished with errors", $"{StatusText}{Environment.NewLine}{details}");
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = "Download cancelled.";
        }
        catch (Exception ex)
        {
            StatusText = previousStatus;
            await _errors.ReportAsync(ex, "Download failed").ConfigureAwait(true);
        }
        finally
        {
            _cancelDownload = null;
            IsDownloading = false;
        }
    }

    [RelayCommand]
    private void CancelDownload() => _cancelDownload?.Invoke();

    partial void OnIsDownloadingChanged(bool value) => DownloadCommand.NotifyCanExecuteChanged();

    partial void OnResultsChanged(IReadOnlyList<DbObject> value) => UpdateSelection([]);

    partial void OnStateChanged(SearchState value) => DownloadCommand.NotifyCanExecuteChanged();

    private sealed class InlineProgress(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }

    [RelayCommand]
    private Task BrowseAllAsync() => _navigation.NavigateToAsync(Route.Explorer);

    [RelayCommand]
    private async Task RetryDatabasesAsync() => await LoadDatabasesAsync().ConfigureAwait(true);

    partial void OnSelectedDatabaseChanged(string? value)
    {
        if (!_suppressDatabaseChange && !string.IsNullOrEmpty(value))
        {
            ChangeDatabaseCommand.Execute(value);
        }
    }

    [RelayCommand]
    private async Task ChangeDatabaseAsync(string database)
    {
        await StopSearchAsync().ConfigureAwait(true);
        try
        {
            await _gateway.ChangeDatabaseAsync(database).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            SetSelectedDatabaseSilently(CurrentDatabase());
            await _errors.ReportAsync(ex, "Could not switch database").ConfigureAwait(true);
            return;
        }

        Results = [];
        SelectedResult = null;
        State = SearchState.Initial;
        StatusText = string.Empty;
        if (CanSearch())
        {
            await SearchCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    private async Task LoadDatabasesAsync()
    {
        IsLoadingDatabases = true;
        DatabasesFailed = false;
        var current = CurrentDatabase();
        try
        {
            var names = await _gateway.GetDatabasesAsync().ConfigureAwait(true);
            FillDatabases(names, current);
            _needsReload = false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The connection's own database stays usable (AppFlow S2: loading DBs fail).
            DatabasesFailed = true;
            FillDatabases(current is null ? [] : [current], current);
        }
        finally
        {
            IsLoadingDatabases = false;
        }
    }

    private void FillDatabases(IReadOnlyList<string> names, string? current)
    {
        _suppressDatabaseChange = true;
        try
        {
            Databases.Clear();
            foreach (var name in names)
            {
                Databases.Add(name);
            }

            SelectedDatabase = current is not null && names.Contains(current, StringComparer.OrdinalIgnoreCase)
                ? names.First(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase))
                : names.Count > 0 ? names[0] : null;
        }
        finally
        {
            _suppressDatabaseChange = false;
        }
    }

    private void SetSelectedDatabaseSilently(string? name)
    {
        _suppressDatabaseChange = true;
        SelectedDatabase = name;
        _suppressDatabaseChange = false;
    }

    private string? CurrentDatabase() =>
        _context.Database ?? ConnectionStringMasker.GetDatabase(_context.ConnectionString);

    private async Task StopSearchAsync()
    {
        if (!SearchCommand.IsRunning)
        {
            return;
        }

        SearchCancelCommand.Execute(null);
        try
        {
            await (SearchCommand.ExecutionTask ?? Task.CompletedTask).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // Expected: the search was just cancelled.
        }
    }

    private void Reset()
    {
        SearchCancelCommand.Execute(null);
        Query = string.Empty;
        Results = [];
        SelectedResult = null;
        State = SearchState.Initial;
        StatusText = string.Empty;
        DatabasesFailed = false;
        Databases.Clear();
        SetSelectedDatabaseSilently(null);
        _needsReload = true;
    }
}
