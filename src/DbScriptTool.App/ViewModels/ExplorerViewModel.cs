using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;

namespace DbScriptTool.App.ViewModels;

public enum ExplorerState
{
    Loading,
    Loaded,
    Empty,
    Error,
}

/// <summary>S3 Explorer: browse every object of the database, filter, multi-select and export scripts to a folder.</summary>
public sealed partial class ExplorerViewModel(
    IDatabaseGateway gateway,
    ExportService exporter,
    ISettingsService settings,
    IWindowService windows,
    INavigationService navigation,
    IDialogService dialogs,
    INotificationService notifications,
    IErrorReporter errors) : ObservableObject, INavigationAware
{
    private readonly List<ExplorerItem> _all = [];
    private Action? _cancelExport;

    [ObservableProperty]
    private ExplorerState _state = ExplorerState.Loading;

    [ObservableProperty]
    private IReadOnlyList<ExplorerItem> _filtered = [];

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private bool _showTables = true;

    [ObservableProperty]
    private bool _showProcedures = true;

    [ObservableProperty]
    private bool _showFunctions = true;

    [ObservableProperty]
    private bool _showViews = true;

    [ObservableProperty]
    private int _selectedCount;

    [ObservableProperty]
    private bool _isExporting;

    [ObservableProperty]
    private int _exportCompleted;

    [ObservableProperty]
    private int _exportTotal;

    [ObservableProperty]
    private string _exportSummary = string.Empty;

    [ObservableProperty]
    private string? _exportFolder;

    [ObservableProperty]
    private string _loadNote = string.Empty;

    public ObservableCollection<string> ExportFailures { get; } = [];

    public int TotalCount => _all.Count;

    public string CountLabel => $"{_all.Count} objects, {SelectedCount} selected";

    public string ExportProgressLabel => $"{ExportCompleted} / {ExportTotal}";

    public bool IsLoading => State == ExplorerState.Loading;

    public bool IsEmptyDatabase => State == ExplorerState.Empty;

    public bool NoFilterMatch => State == ExplorerState.Loaded && Filtered.Count == 0;

    public bool HasExportResult => !string.IsNullOrEmpty(ExportSummary);

    public bool CanExport => !IsExporting && State == ExplorerState.Loaded;

    public Task OnNavigatedToAsync(object? parameter) => LoadAsync();

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        foreach (var item in _all)
        {
            item.PropertyChanged -= OnItemChanged;
        }

        _all.Clear();
        SelectedCount = 0;
        LoadNote = string.Empty;
        ClearExportResult();
        State = ExplorerState.Loading;
        ApplyFilter();
        try
        {
            await foreach (var dbObject in gateway.GetAllObjectsAsync(cancellationToken).WithCancellation(cancellationToken))
            {
                var item = new ExplorerItem(dbObject);
                item.PropertyChanged += OnItemChanged;
                _all.Add(item);
            }
        }
        catch (OperationCanceledException)
        {
            LoadNote = $"Loading cancelled; showing {_all.Count} objects.";
        }
        catch (Exception ex)
        {
            State = ExplorerState.Error;
            await errors.ReportAsync(ex, "Could not load objects");
            return;
        }

        State = _all.Count == 0 ? ExplorerState.Empty : ExplorerState.Loaded;
        ApplyFilter();
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var item in Filtered)
        {
            item.IsSelected = true;
        }
    }

    [RelayCommand]
    private void Clear()
    {
        foreach (var item in _all)
        {
            item.IsSelected = false;
        }
    }

    [RelayCommand]
    private void View(ExplorerItem? item)
    {
        if (item is not null)
        {
            windows.ShowScript(new ScriptRequest(item.Target));
        }
    }

    [RelayCommand]
    private Task BackAsync() => navigation.NavigateToAsync(Route.Search);

    [RelayCommand(CanExecute = nameof(CanExportSelected))]
    private Task DownloadSelectedAsync() =>
        ExportAsync(_all.Where(i => i.IsSelected).Select(i => i.Target).ToList());

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task DownloadAllAsync() => ExportAsync(_all.Select(i => i.Target).ToList());

    [RelayCommand]
    private void CancelExport() => _cancelExport?.Invoke();

    [RelayCommand]
    private void OpenFolder()
    {
        if (ExportFolder is not null)
        {
            dialogs.OpenFolder(ExportFolder);
        }
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    partial void OnShowTablesChanged(bool value) => ApplyFilter();

    partial void OnShowProceduresChanged(bool value) => ApplyFilter();

    partial void OnShowFunctionsChanged(bool value) => ApplyFilter();

    partial void OnShowViewsChanged(bool value) => ApplyFilter();

    partial void OnStateChanged(ExplorerState value) => NotifyDerived();

    partial void OnSelectedCountChanged(int value)
    {
        OnPropertyChanged(nameof(CountLabel));
        DownloadSelectedCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsExportingChanged(bool value) => NotifyDerived();

    partial void OnExportCompletedChanged(int value) => OnPropertyChanged(nameof(ExportProgressLabel));

    partial void OnExportTotalChanged(int value) => OnPropertyChanged(nameof(ExportProgressLabel));

    partial void OnExportSummaryChanged(string value) => OnPropertyChanged(nameof(HasExportResult));

    private bool CanExportSelected() => CanExport && SelectedCount > 0;

    private async Task ExportAsync(List<DbObject> objects)
    {
        var folder = dialogs.PickFolder(settings.Current.ExportFolder);
        if (folder is null || objects.Count == 0)
        {
            return;
        }

        ClearExportResult();
        ExportTotal = objects.Count;
        ExportCompleted = 0;
        IsExporting = true;
        using var cts = new CancellationTokenSource();
        _cancelExport = cts.Cancel;
        try
        {
            var progress = new InlineProgress(p => ExportCompleted = p.Completed);
            var result = await exporter.ExportAsync(objects, folder, progress, cts.Token);
            await settings.UpdateAsync(s => s with { ExportFolder = folder });
            ShowExportResult(result);
        }
        catch (OperationCanceledException)
        {
            ExportSummary = $"Export cancelled after {ExportCompleted} of {ExportTotal} files.";
            ExportFolder = folder;
        }
        catch (Exception ex)
        {
            await errors.ReportAsync(ex, "Export failed");
        }
        finally
        {
            _cancelExport = null;
            IsExporting = false;
        }
    }

    private void NotifyDerived()
    {
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsEmptyDatabase));
        OnPropertyChanged(nameof(NoFilterMatch));
        OnPropertyChanged(nameof(CanExport));
        OnPropertyChanged(nameof(CountLabel));
        DownloadSelectedCommand.NotifyCanExecuteChanged();
        DownloadAllCommand.NotifyCanExecuteChanged();
    }

    private void ApplyFilter()
    {
        var text = FilterText.Trim();
        Filtered = _all.Where(i => TypeVisible(i.Type)
            && (text.Length == 0
                || i.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || i.Schema.Contains(text, StringComparison.OrdinalIgnoreCase))).ToList();
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(NoFilterMatch));
    }

    private bool TypeVisible(DbObjectType type) => type switch
    {
        DbObjectType.Table => ShowTables,
        DbObjectType.Procedure => ShowProcedures,
        DbObjectType.Function => ShowFunctions,
        DbObjectType.View => ShowViews,
        _ => true,
    };

    private void OnItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExplorerItem.IsSelected))
        {
            SelectedCount = _all.Count(i => i.IsSelected);
        }
    }

    private void ClearExportResult()
    {
        ExportSummary = string.Empty;
        ExportFolder = null;
        ExportFailures.Clear();
    }

    private void ShowExportResult(ExportResult result)
    {
        ExportFolder = result.Folder;
        foreach (var failure in result.Failed)
        {
            ExportFailures.Add($"{failure.Item.FullName}: {failure.Message}");
        }

        if (result.Failed.Count == 0)
        {
            ExportSummary = $"Exported {result.Succeeded} files to {result.Folder}";
            notifications.Show(NotificationKind.Success, "Export complete", ExportSummary);
        }
        else
        {
            ExportSummary = $"{result.Succeeded} succeeded, {result.Failed.Count} failed";
            notifications.Show(NotificationKind.Warning, "Export finished with errors", ExportSummary);
        }
    }

    private sealed class InlineProgress(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }
}
