using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Services;

namespace DbScriptTool.App.ViewModels;

/// <summary>S5 Dev Utilities: GUID generator, JSON formatter/validator and SQL formatter.</summary>
public sealed partial class DevUtilitiesViewModel(ISqlFormatter formatter, IClipboardService clipboard) : ObservableObject
{
    [ObservableProperty]
    private int _guidCount = 1;

    [ObservableProperty]
    private bool _guidUppercase;

    [ObservableProperty]
    private bool _guidBraces;

    [ObservableProperty]
    private string _guidOutput = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FormatJsonCommand), nameof(MinifyJsonCommand), nameof(ValidateJsonCommand))]
    private string _jsonInput = string.Empty;

    [ObservableProperty]
    private string _jsonOutput = string.Empty;

    [ObservableProperty]
    private string _jsonMessage = string.Empty;

    [ObservableProperty]
    private bool _jsonIsError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FormatSqlCommand))]
    private string _sqlInput = string.Empty;

    [ObservableProperty]
    private string _sqlOutput = string.Empty;

    [ObservableProperty]
    private string _sqlMessage = string.Empty;

    [ObservableProperty]
    private string _copyStatus = string.Empty;

    public event EventHandler? CloseRequested;

    [RelayCommand]
    private void GenerateGuids()
    {
        var count = Math.Clamp(GuidCount, GuidGenerator.MinCount, GuidGenerator.MaxCount);
        GuidCount = count;
        GuidOutput = string.Join(Environment.NewLine, GuidGenerator.Generate(count, GuidUppercase, GuidBraces));
    }

    [RelayCommand(CanExecute = nameof(HasJson))]
    private void FormatJson() => ApplyJson(JsonTools.Format(JsonInput), "Formatted.");

    [RelayCommand(CanExecute = nameof(HasJson))]
    private void MinifyJson() => ApplyJson(JsonTools.Minify(JsonInput), "Minified.");

    [RelayCommand(CanExecute = nameof(HasJson))]
    private void ValidateJson()
    {
        var result = JsonTools.Validate(JsonInput);
        SetJsonMessage(result, "Valid JSON.");
    }

    [RelayCommand(CanExecute = nameof(HasSql))]
    private void FormatSql()
    {
        var result = formatter.Format(SqlInput);
        if (result.Succeeded)
        {
            SqlOutput = result.Text;
            SqlMessage = result.Note ?? string.Empty;
        }
        else
        {
            SqlMessage = result.Errors[0];
        }
    }

    [RelayCommand]
    private void Copy(string? target)
    {
        var text = target switch
        {
            "guid" => GuidOutput,
            "json" => JsonOutput,
            _ => SqlOutput,
        };

        CopyStatus = string.IsNullOrEmpty(text)
            ? "Nothing to copy."
            : clipboard.TrySetText(text) ? "Copied!" : "Could not access the clipboard.";
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private bool HasJson() => !string.IsNullOrWhiteSpace(JsonInput);

    private bool HasSql() => !string.IsNullOrWhiteSpace(SqlInput);

    private void ApplyJson(JsonResult result, string okMessage)
    {
        if (result.Success)
        {
            JsonOutput = result.Output;
        }

        SetJsonMessage(result, okMessage);
    }

    private void SetJsonMessage(JsonResult result, string okMessage)
    {
        JsonIsError = !result.Success;
        JsonMessage = result.Success
            ? okMessage
            : result.Line is int line ? $"{result.Error} (line {line}, column {result.Column})" : result.Error ?? "Invalid JSON.";
    }
}
