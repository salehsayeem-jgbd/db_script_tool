using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DbScriptTool.App.Services;
using DbScriptTool.Core;
using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Services;

namespace DbScriptTool.App.ViewModels;

/// <summary>S1: connection string entry, saved-connection history, connect/cancel (AppFlow §3).</summary>
public sealed partial class LoginViewModel(
    ISessionService session,
    IConnectionStore store,
    INavigationService navigation,
    IDialogService dialogs,
    INotificationService notifications,
    IClipboardService clipboard,
    IErrorReporter errors) : ObservableObject, INavigationAware
{
    public const string EmptyInputMessage = "Connection string cannot be empty.";

    // The textbox shows a masked string after a history row is picked; the real value is kept here and used while the text is unchanged.
    private string? _filledMasked;
    private string? _filledActual;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCertificateWarning))]
    private string _connectionText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    private string _copyStatus = string.Empty;

    [ObservableProperty]
    private HistoryItemViewModel? _selectedItem;

    public ObservableCollection<HistoryItemViewModel> History { get; } = [];

    public bool HasHistory => History.Count > 0;

    public bool IsHistoryEmpty => History.Count == 0;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool ShowCertificateWarning => ConnectionStringMasker.TrustsServerCertificate(ResolveConnectionString());

    public async Task OnNavigatedToAsync(object? parameter)
    {
        ErrorMessage = parameter as string;
        CopyStatus = string.Empty;
        await LoadHistoryAsync().ConfigureAwait(true);
    }

    partial void OnSelectedItemChanged(HistoryItemViewModel? value) => SelectItem(value);

    partial void OnConnectionTextChanged(string value)
    {
        if (_filledMasked is not null && value != _filledMasked)
        {
            _filledMasked = null;
            _filledActual = null;
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        CopyStatus = string.Empty;
        var text = ResolveConnectionString();
        if (string.IsNullOrWhiteSpace(text))
        {
            ErrorMessage = EmptyInputMessage;
            return;
        }

        ErrorMessage = null;
        try
        {
            var result = await session.ConnectAsync(text, cancellationToken).ConfigureAwait(true);
            if (!result.Success)
            {
                ErrorMessage = result.Message;
                return;
            }

            if (!string.IsNullOrEmpty(result.Message))
            {
                notifications.Show(NotificationKind.Warning, "Connected", result.Message);
            }

            await navigation.NavigateToAsync(Route.Search).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Connection cancelled.";
        }
        catch (Exception ex)
        {
            ErrorMessage = "Unexpected error while connecting.";
            await errors.ReportAsync(ex).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void SelectItem(HistoryItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        _filledActual = item.ConnectionString;
        _filledMasked = item.MaskedConnectionString;
        ConnectionText = item.MaskedConnectionString;
        ErrorMessage = null;
    }

    [RelayCommand]
    private async Task ConnectItemAsync(HistoryItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        SelectItem(item);
        await ConnectCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task TogglePinAsync(HistoryItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            await store.SetPinnedAsync(item.Id, !item.IsPinned).ConfigureAwait(true);
            await LoadHistoryAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await errors.ReportAsync(ex).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task RemoveAsync(HistoryItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        if (item.IsPinned && !await dialogs.ConfirmAsync("Remove pinned connection", $"'{item.DisplayName}' is pinned. Remove it anyway?", "Remove").ConfigureAwait(true))
        {
            return;
        }

        try
        {
            await store.RemoveAsync(item.Id).ConfigureAwait(true);
            await LoadHistoryAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await errors.ReportAsync(ex).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void CopyError()
    {
        if (HasError)
        {
            CopyStatus = clipboard.TrySetText(ErrorMessage!) ? "Copied!" : "Could not access the clipboard.";
        }
    }

    private string ResolveConnectionString() =>
        _filledActual is not null && ConnectionText == _filledMasked ? _filledActual : ConnectionText;

    private async Task LoadHistoryAsync()
    {
        try
        {
            var data = await store.LoadAsync().ConfigureAwait(true);
            History.Clear();
            foreach (var profile in data.Items.OrderByDescending(p => p.IsPinned).ThenByDescending(p => p.LastUsedUtc))
            {
                History.Add(new HistoryItemViewModel(profile));
            }
        }
        catch (DbToolException ex)
        {
            await errors.ReportAsync(ex).ConfigureAwait(true);
        }

        OnPropertyChanged(nameof(HasHistory));
        OnPropertyChanged(nameof(IsHistoryEmpty));
    }
}
