# 03 — UI Specification (Design System)

## 0. Design Direction — Modern Windows 11 Fluent
The app must look native to Windows 11: **WPF-UI 4.3.0** (Fluent 2) controls, `ui:FluentWindow` with **Mica** backdrop
and custom title bar (`ui:TitleBar`), rounded corners, generous whitespace, soft layered surfaces, subtle motion.
- **Shell**: left `ui:NavigationView` (compact, icon rail that expands): Search, Explorer, Utilities, (bottom) Theme, Logout.
  Login is a full-window centered card (max 520 px) on Mica, no nav pane.
- **Search**: large centered "hero" `ui:AutoSuggestBox`-style search field (height 44, radius 8) that docks to the top
  after the first search; results as a card-style list/grid with type icon + colored type chip, not a raw spreadsheet.
- **Feedback**: `ui:Snackbar` for toasts, `ui:InfoBar` for banners, `ui:ContentDialog` for confirmations/errors
  (replaces the S6 modal window), `ui:ProgressRing` / skeleton shimmer for loading. No `MessageBox`.
- **Motion**: 150–200 ms ease-out fades/slides for page transitions and list-item appearance; respect
  `SystemParameters.ClientAreaAnimation` (no animation when OS animations are off).
- **Theme**: follows Windows (System) by default via `SystemThemeWatcher`; user override Light/Dark persisted.
- **Code view**: AvalonEdit inside a rounded card, Cascadia Code font, themed line numbers, subtle current-line highlight.
- Accent: user's Windows accent color is honored (`ApplicationAccentColorManager`); fallback `Color.Accent` below.

Implemented with WPF-UI's `ThemesDictionary`/`ControlsDictionary` plus an app dictionary under
`src/DbScriptTool.App/Themes/` that defines the tokens below. **Never hardcode colors, sizes
or fonts in views** — use `DynamicResource` keys (WPF-UI keys where they exist, else our tokens). Semantic colors
carry over from the legacy tool.

## 1. Color Tokens
| Token (resource key) | Light | Dark |
|----------------------|-------|------|
| `Color.Bg.Window` | `#F3F3F3` | `#1E1E1E` |
| `Color.Bg.Surface` (cards, grids) | `#FFFFFF` | `#252526` |
| `Color.Bg.Toolbar` | `#EEEEEE` | `#252526` |
| `Color.Bg.Input` | `#FFFFFF` | `#3C3C3C` |
| `Color.Bg.Hover` | `#E5F1FB` | `#2A2D2E` |
| `Color.Bg.Selected` | `#007ACC` | `#094771` |
| `Color.Fg.Primary` | `#333333` | `#D4D4D4` |
| `Color.Fg.Secondary` | `#666666` | `#9D9D9D` |
| `Color.Fg.OnAccent` | `#FFFFFF` | `#FFFFFF` |
| `Color.Border` | `#CCCCCC` | `#333333` |
| `Color.Border.Focus` | `#007ACC` | `#3794FF` |
| `Color.Accent` | `#007ACC` | `#007ACC` |
| `Color.Accent.Hover` | `#1A8AD4` | `#1A8AD4` |
| `Color.Accent.Pressed` | `#005A9E` | `#005A9E` |
| `Color.Success` | `#28A745` | `#28A745` |
| `Color.Warning` | `#FFA500` | `#FFA500` |
| `Color.Critical` | `#DC3545` | `#DC3545` |
| `Color.Info` | `#007ACC` | `#3794FF` |
| `Color.Disabled.Fg` | `#A0A0A0` | `#6B6B6B` |
| `Color.Disabled.Bg` | `#E0E0E0` | `#3A3A3A` |
Every `Color.*` has a matching `Brush.*`. Contrast: body text ≥ 4.5:1 on its background in both themes.

## 2. Typography
Font family: `Segoe UI Variable` with fallback `Segoe UI` (UI), `Cascadia Code, Cascadia Mono, Consolas` (code/editor, ligatures off).
| Style key | Size | Weight | Use |
|-----------|------|--------|-----|
| `Text.Display` | 20 px | SemiBold | Screen titles |
| `Text.Heading` | 16 px | SemiBold | Section headers |
| `Text.Body` | 13 px | Regular | Default |
| `Text.Caption` | 11 px | Regular | Status bar, hints, footer |
| `Text.Button` | 13 px | SemiBold | Buttons |
| `Text.Code` | 13 px | Regular (mono) | Editors, connection strings |

## 3. Spacing, Shape, Elevation
- Base unit **4 px**. Scale keys: `Space.1=4, 2=8, 3=12, 4=16, 5=24, 6=32`.
- Window padding 16; control gap 8; section gap 16; DataGrid row height 28 (compact) ; hit target ≥ 28 px high.
- Corner radius: controls 4, cards/dialogs 8. Border 1 px `Color.Border`.
- Shadow: only on dialogs/toasts (blur 12, opacity .25). No shadows elsewhere.
- Min window: Main 960×600; Script Viewer 900×600; default Main 1100×700. Layout must be resizable (Grid, no fixed x/y).

## 4. Theme Rules
- `ThemeService.Apply(AppTheme)` calls WPF-UI `ApplicationThemeManager.Apply(...)` and swaps our merged dictionary
  `Themes/Light.xaml` ⇄ `Themes/Dark.xaml` (identical keys). Views use `DynamicResource` only.
- Default = OS theme (`SystemThemeWatcher.Watch(window)`), then user choice persisted in `settings.json`.
- Dark title bar + Mica come from `FluentWindow` (`WindowBackdropType="Mica"`); on Windows 10 fallback to solid `Color.Bg.Window`.
- AvalonEdit highlighting definitions: separate Light/Dark `.xshd`; swap with theme.
- Status colors are theme-independent (see Success/Warning/Critical).

## 4b. Icons
Use WPF-UI `ui:SymbolIcon` (Fluent System Icons) as the primary source; fall back to Segoe Fluent Icons glyphs via
`Text.Icon` style. No emoji in UI. Legacy glyph mapping (Segoe Fluent):
Table=`\uE80A`, Procedure=`\uE943`, Function=`\uE8EF`, View=`\uE7B3`, Copy=`\uE8C8`, Search=`\uE721`,
Theme=`\uE790`, Pin=`\uE718`, Remove=`\uE711`).

## 5. Component States
All interactive controls define: **Normal, Hover, Pressed, Focused (2 px `Border.Focus` ring, keyboard only), Disabled**.

| Component | Normal | Hover | Pressed | Disabled |
|-----------|--------|-------|---------|----------|
| Primary Button | Bg Accent, Fg OnAccent | Accent.Hover | Accent.Pressed | Disabled.Bg / Disabled.Fg |
| Secondary Button | Bg Surface, 1 px Border, Fg Primary | Bg.Hover | Bg.Selected @ 20 % | Disabled.* |
| Danger Button | Bg Critical, Fg white | 10 % lighter | 10 % darker | Disabled.* |
| TextBox | Bg.Input, Border | Border = Fg.Secondary | — | Disabled.*; Error → Border Critical + caption below |
| ComboBox | as TextBox + chevron | same | open = Border.Focus | Disabled.* |
| DataGrid row | Surface (alt rows 3 % tint) | Bg.Hover | Selected: Bg.Selected, Fg white | — |
| Tab | Fg Secondary | Fg Primary | Active: Fg Primary + 2 px Accent underline | — |
| Toast | Surface + shadow, left 4 px stripe (Success/Warning/Critical), auto-hide 4 s | pause timer | — | — |
| ProgressBar | track Border, fill Accent; indeterminate when total unknown | | | |
| Banner (inline) | tinted bg of severity @ 12 %, 1 px severity border, icon + text + optional action | | | |
| Empty state | Centered icon (48 px, Fg.Secondary) + `Text.Heading` + `Text.Caption` hint | | | |

Analysis severity badges: Critical `Color.Critical`, Warning `Color.Warning`, Suggestion `Color.Info`.

## 6. Layout Notes per Screen
- Search/Explorer: toolbar row (auto height) → body (`*`) → status bar (24 px). Toolbar wraps via `WrapPanel` < 1000 px.
- Script Viewer: `GridSplitter` between editor (`*`) and analysis panel (default 220 px, collapsible).
- Footer text (Caption): "Developed by Sayeem" only; do not include email addresses in source or UI.
