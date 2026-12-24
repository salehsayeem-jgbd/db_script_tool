using System.Windows;
using DbScriptTool.Core.Models;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DbScriptTool.App.Services;

public interface IThemeService
{
    ThemePreference Preference { get; }

    bool IsDark { get; }

    event EventHandler? ThemeChanged;

    /// <summary>Loads the persisted preference and applies it. Call once before the first window is shown.</summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task SetPreferenceAsync(ThemePreference preference, CancellationToken cancellationToken = default);

    /// <summary>Switches between Light and Dark, based on what is currently shown.</summary>
    Task ToggleAsync(CancellationToken cancellationToken = default);
}

/// <summary>WPF-UI theme manager plus our Light/Dark token dictionary swap (03_UI_Spec §4).</summary>
public sealed class ThemeService(ISettingsService settings) : IThemeService
{
    private const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private Window? _watched;
    private bool _hooked;

    public ThemePreference Preference { get; private set; } = ThemePreference.System;

    public bool IsDark => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;

    public event EventHandler? ThemeChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var loaded = await settings.LoadAsync(cancellationToken).ConfigureAwait(true);
        Hook();
        Preference = loaded.Theme;
        Apply();
    }

    public async Task SetPreferenceAsync(ThemePreference preference, CancellationToken cancellationToken = default)
    {
        Preference = preference;
        Apply();
        await settings.UpdateAsync(s => s with { Theme = preference }, cancellationToken).ConfigureAwait(true);
    }

    public Task ToggleAsync(CancellationToken cancellationToken = default) =>
        SetPreferenceAsync(IsDark ? ThemePreference.Light : ThemePreference.Dark, cancellationToken);

    /// <summary>Follows OS theme changes for this window while the preference is System.</summary>
    public void AttachWindow(Window window)
    {
        _watched = window;
        if (window.IsLoaded)
        {
            UpdateWatcher();
        }
        else
        {
            window.Loaded += (_, _) => UpdateWatcher();
        }
    }

    private static ApplicationTheme ReadSystemTheme() =>
        Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 1) is 0 ? ApplicationTheme.Dark : ApplicationTheme.Light;

    private void Hook()
    {
        if (_hooked)
        {
            return;
        }

        _hooked = true;
        ApplicationThemeManager.Changed += (theme, _) =>
        {
            SwapDictionary(theme);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    private void Apply()
    {
        var theme = Preference switch
        {
            ThemePreference.Light => ApplicationTheme.Light,
            ThemePreference.Dark => ApplicationTheme.Dark,
            _ => ReadSystemTheme(),
        };

        ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: true);
        SwapDictionary(theme);
        UpdateWatcher();
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateWatcher()
    {
        if (_watched is not { IsLoaded: true })
        {
            return;
        }

        if (Preference == ThemePreference.System)
        {
            SystemThemeWatcher.Watch(_watched, WindowBackdropType.Mica, updateAccents: true);
        }
        else
        {
            SystemThemeWatcher.UnWatch(_watched);
        }
    }

    private static void SwapDictionary(ApplicationTheme theme)
    {
        var name = theme == ApplicationTheme.Dark ? "Dark" : "Light";
        var merged = Application.Current.Resources.MergedDictionaries;

        var index = -1;
        for (var i = 0; i < merged.Count; i++)
        {
            var source = merged[i].Source?.OriginalString;
            if (source is not null
                && !source.Contains("Wpf.Ui", StringComparison.OrdinalIgnoreCase)
                && (source.EndsWith("/Light.xaml", StringComparison.OrdinalIgnoreCase)
                    || source.EndsWith("/Dark.xaml", StringComparison.OrdinalIgnoreCase)))
            {
                index = i;
                break;
            }
        }

        var replacement = new ResourceDictionary { Source = new Uri($"pack://application:,,,/DbScriptTool.App;component/Themes/{name}.xaml", UriKind.Absolute) };
        if (index >= 0)
        {
            merged[index] = replacement;
        }
        else
        {
            merged.Add(replacement);
        }
    }
}
