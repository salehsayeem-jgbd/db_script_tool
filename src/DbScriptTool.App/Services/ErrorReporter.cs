using DbScriptTool.App.ViewModels;
using DbScriptTool.Core;
using DbScriptTool.Core.Services;
using Microsoft.Extensions.Logging;

namespace DbScriptTool.App.Services;

public sealed partial class ErrorReporter(IDialogService dialogs, IClipboardService clipboard, ILogger<ErrorReporter> logger) : IErrorReporter
{
    private const string DefaultTitle = "Something went wrong";
    private const string GenericMessage = "An unexpected error occurred. You can copy the error and report it.";

    public Task ReportAsync(Exception exception, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var masked = ConnectionStringMasker.MaskSecrets(exception.Message);
        LogError(exception.GetType().Name, masked, exception.StackTrace);

        return exception is DbToolException
            ? ShowAsync(title, masked, null)
            : ShowAsync(title, GenericMessage, $"{exception.GetType().Name}: {masked}");
    }

    public Task ReportAsync(string message, string? title = null, string? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var maskedMessage = ConnectionStringMasker.MaskSecrets(message);
        var maskedDetails = details is null ? null : ConnectionStringMasker.MaskSecrets(details);
        LogError("Message", maskedMessage, null);
        return ShowAsync(title, maskedMessage, maskedDetails);
    }

    private Task ShowAsync(string? title, string message, string? details) =>
        dialogs.ShowErrorAsync(new ErrorDialogViewModel(title ?? DefaultTitle, message, details, clipboard));

    [LoggerMessage(Level = LogLevel.Error, Message = "Reported error {Kind}: {Message} {StackTrace}")]
    private partial void LogError(string kind, string message, string? stackTrace);
}
