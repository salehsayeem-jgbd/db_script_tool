using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;

namespace DbScriptTool.App.ViewModels;

public enum ScriptState
{
    Loading,
    Ready,
    Unavailable,
    Error,
}

/// <summary>S4 Script Viewer: loads one object's script (tables: DDL + CRUD), formats it and shows analysis issues.</summary>
public sealed partial class ScriptViewModel(
    IDatabaseGateway gateway,
    ISqlFormatter formatter,
    ISqlAnalyzer analyzer,
    ISettingsService settings,
    IClipboardService clipboard,
    TimeProvider time) : ObservableObject, IDisposable
{
    private CancellationTokenSource? _copyReset;

    public void Dispose() => _copyReset?.Dispose();

    [ObservableProperty]
    private DbObject? _target;

    [ObservableProperty]
    private ScriptState _state = ScriptState.Loading;

    [ObservableProperty]
    private string _scriptText = string.Empty;

    [ObservableProperty]
    private string _ddlText = string.Empty;

    [ObservableProperty]
    private string _selectText = string.Empty;

    [ObservableProperty]
    private string _insertText = string.Empty;

    [ObservableProperty]
    private string _updateText = string.Empty;

    [ObservableProperty]
    private string _deleteText = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _formatNote = string.Empty;

    [ObservableProperty]
    private string _copyStatus = string.Empty;

    [ObservableProperty]
    private string _analysisSummary = string.Empty;

    [ObservableProperty]
    private AnalysisIssue? _selectedIssue;

    public event EventHandler? CloseRequested;

    /// <summary>Raised with a 1-based line number when an analysis issue should be revealed in the editor.</summary>
    public event EventHandler<int>? LineRequested;

    public ObservableCollection<AnalysisIssue> Issues { get; } = [];

    public bool IsTable => Target?.Type == DbObjectType.Table;

    public string Title => Target is null ? "Script" : $"{Target.FullName} ({Target.Type})";

    public bool CanFormat => State == ScriptState.Ready && !IsTable;

    public bool HasIssues => Issues.Count > 0;

    public bool IsLoading => State == ScriptState.Loading;

    public bool IsUnavailable => State == ScriptState.Unavailable;

    public bool IsError => State == ScriptState.Error;

    public bool ShowModuleScript => State == ScriptState.Ready && !IsTable;

    public bool ShowTableScript => State == ScriptState.Ready && IsTable;

    public Task InitializeAsync(DbObject target)
    {
        Target = target;
        return LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (Target is null)
        {
            return;
        }

        State = ScriptState.Loading;
        ErrorMessage = string.Empty;
        try
        {
            if (IsTable)
            {
                var table = await gateway.GetTableMetadataAsync(Target.Schema, Target.Name, cancellationToken);
                var crud = CrudGenerator.Generate(table);
                DdlText = TableDdlBuilder.Build(table);
                SelectText = crud.Select;
                InsertText = crud.Insert;
                UpdateText = crud.Update;
                DeleteText = crud.Delete;
                State = ScriptState.Ready;
                RunAnalysis();
                return;
            }

            var definition = await gateway.GetModuleDefinitionAsync(Target.Schema, Target.Name, cancellationToken);
            if (string.IsNullOrWhiteSpace(definition))
            {
                State = ScriptState.Unavailable;
                return;
            }

            ScriptText = definition;
            State = ScriptState.Ready;
            RunAnalysis();
        }
        catch (OperationCanceledException)
        {
            State = ScriptState.Error;
            ErrorMessage = "Loading was cancelled.";
        }
        catch (Exception ex)
        {
            State = ScriptState.Error;
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanFormat))]
    private void Format()
    {
        var result = formatter.Format(ScriptText);
        if (!result.Succeeded)
        {
            FormatNote = $"Could not format: {result.Errors[0]}";
            return;
        }

        ScriptText = result.Text;
        FormatNote = result.Note ?? "Formatted.";
        RunAnalysis();
    }

    [RelayCommand]
    private void ReAnalyze() => RunAnalysis();

    [RelayCommand]
    private void GoToIssue(AnalysisIssue? issue)
    {
        if (issue?.Line is int line)
        {
            LineRequested?.Invoke(this, line);
        }
    }

    [RelayCommand]
    private async Task CopyAsync(string? section)
    {
        var text = section switch
        {
            "ddl" => DdlText,
            "select" => SelectText,
            "insert" => InsertText,
            "update" => UpdateText,
            "delete" => DeleteText,
            _ => ScriptText,
        };

        CopyStatus = clipboard.TrySetText(text) ? "Copied!" : "Could not access the clipboard.";
        await ClearCopyStatusLaterAsync();
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    partial void OnStateChanged(ScriptState value) => NotifyStateDependents();

    partial void OnTargetChanged(DbObject? value)
    {
        OnPropertyChanged(nameof(IsTable));
        OnPropertyChanged(nameof(Title));
        NotifyStateDependents();
    }

    private void NotifyStateDependents()
    {
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsUnavailable));
        OnPropertyChanged(nameof(IsError));
        OnPropertyChanged(nameof(ShowModuleScript));
        OnPropertyChanged(nameof(ShowTableScript));
        OnPropertyChanged(nameof(CanFormat));
        FormatCommand.NotifyCanExecuteChanged();
    }

    private void RunAnalysis()
    {
        Issues.Clear();
        var sql = IsTable ? string.Empty : ScriptText;
        if (string.IsNullOrWhiteSpace(sql))
        {
            AnalysisSummary = "No performance issues detected!";
            OnPropertyChanged(nameof(HasIssues));
            return;
        }

        var report = analyzer.Analyze(sql, settings.Current.AnalyzerRules.Count == 0 ? null : settings.Current.AnalyzerRules);
        foreach (var issue in report.Issues)
        {
            Issues.Add(issue);
        }

        AnalysisSummary = report.Issues.Count == 0 ? "No performance issues detected!" : report.Summary;
        OnPropertyChanged(nameof(HasIssues));
    }

    private async Task ClearCopyStatusLaterAsync()
    {
        await (_copyReset?.CancelAsync() ?? Task.CompletedTask);
        var cts = _copyReset = new CancellationTokenSource();
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), time, cts.Token);
            CopyStatus = string.Empty;
        }
        catch (OperationCanceledException)
        {
            // A newer copy restarted the timer.
        }
    }
}
