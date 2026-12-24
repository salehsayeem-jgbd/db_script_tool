namespace DbScriptTool.App.Services;

public enum NotificationKind
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>Transient toast messages (auto-hide after 4 s).</summary>
public interface INotificationService
{
    void Show(NotificationKind kind, string title, string message);
}

public interface IClipboardService
{
    /// <summary>Writes text to the clipboard; false when the clipboard stays locked by another process.</summary>
    bool TrySetText(string text);
}

/// <summary>Modal dialogs and OS pickers, kept behind an interface so view models never touch WPF.</summary>
public interface IDialogService
{
    Task ShowErrorAsync(ViewModels.ErrorDialogViewModel dialog);

    Task<bool> ConfirmAsync(string title, string message, string confirmText);

    /// <summary>Returns the chosen folder, or null when cancelled.</summary>
    string? PickFolder(string? initialFolder);

    void OpenFolder(string path);
}

public interface IErrorReporter
{
    /// <summary>Logs the exception and shows the error dialog (S6). Secrets are masked in both.</summary>
    Task ReportAsync(Exception exception, string? title = null);

    Task ReportAsync(string message, string? title = null, string? details = null);
}
