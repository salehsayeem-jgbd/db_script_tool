# 02 — App Flow (Screens, State Machine, Navigation)

Single-shell app: one `ui:FluentWindow` (`MainWindow`) with a left `ui:NavigationView` (Search, Explorer, Utilities;
Theme + Logout in footer) hosting the current page; Login hides the nav pane (see 03_UI_Spec §0). S6 is rendered as a
`ui:ContentDialog`, not a window. Pages are resolved by ViewModel (DataTemplates). Secondary windows are used only for **Script Viewer** (multiple allowed) and **Dev Utilities**.

## 1. Screen Inventory
| Id | Screen | Type | VM |
|----|--------|------|----|
| S0 | Startup/Splash (no UI; logic in `App.OnStartup`) | — | — |
| S1 | Login / Connect | Shell page | `LoginViewModel` |
| S2 | Search | Shell page (home) | `SearchViewModel` |
| S3 | Explorer (Browse All + Export) | Shell page | `ExplorerViewModel` |
| S4 | Script Viewer | Separate window | `ScriptViewModel` |
| S5 | Dev Utilities | Separate window (single instance) | `DevUtilitiesViewModel` |
| S6 | Error dialog | Modal | `ErrorDialogViewModel` |

## 2. Top-level State Machine
```
[App Start]
   │ load settings + history
   ▼
 Has last connection? ── no ──► S1 Login
   │ yes                         ▲
   ▼                             │ (fail / Logout)
 TestConnection (async, cancellable, 10 s)
   ├─ success ──► S2 Search
   └─ fail ─────► S1 Login (+ inline error banner with reason)

S2 ──[Browse All]──► S3 ──[Back]──► S2
S2/S3 ──[open object]──► S4 (new window, non-blocking)
S2 ──[Utilities]──► S5 (focus existing if open)
S2/S3 ──[Logout]──► clear active connection (history kept) ──► S1
Any ──[unhandled error]──► S6 (Copy Error / Close) — app stays alive
```

## 3. Screen Specs

### S1 Login
Controls: connection-string `TextBox` (multi-line, password-masking of `Password=` value on display), **Connect**
button (default/Enter), history `DataGrid` (columns: Connection [masked], Pin toggle, Remove), status line.
| State | Behavior |
|-------|----------|
| Idle | Connect enabled if text non-empty |
| Connecting | Connect disabled, text "Connecting…", indeterminate progress, **Cancel** shown |
| Success | Save to history (dedupe, move to top, keep pin), navigate S2 |
| Failure | Status shows sanitized SQL error; Connect re-enabled; **Copy Error** link |
| Empty history | Placeholder "No saved connections yet." |
| Empty input + Connect | Inline "Connection string cannot be empty." (no network call) |
Actions: click history row → fills textbox; double-click → connect; 📌 toggles pin; ✕ removes (confirm if pinned).
History cap 50; pinned never evicted.

### S2 Search (home)
Top bar: Database `ComboBox`, search `TextBox` (Enter = search), **Search**, **Cancel** (visible while running),
**Browse All**, **Utilities**, **Theme**, **Logout**. Status bar: result count, elapsed ms, "⚠ slow" if > 1000 ms.
Body: results `DataGrid` (Name, Schema, Type with icon).
| State | Behavior |
|-------|----------|
| Initial | DB list loading skeleton "Loading…"; grid empty with hint "Type a name or text from a procedure body" |
| Loading DBs fail | Banner "Could not list databases" + Retry; current DB (from connection) still usable |
| Searching | Search disabled, Cancel enabled, progress bar; stale results cleared |
| Results | Grid filled; first row selected |
| Empty results | Centered "No objects match '{query}'." |
| Cancelled | Status "Search cancelled."; grid cleared |
| Error | Status "Search failed." + S6 offered via **Details** link |
| Query < 2 chars | Search disabled |
Actions: double-click / Enter on row → S4 for that object (spinner on row while loading). Changing DB clears results,
re-runs search if query non-empty.

### S3 Explorer
Toolbar: filter box, type filter chips (Table/Procedure/Function/View), **Select All**, **Clear**, **Refresh**,
**Download Selected**, **Download All**, **Back**. Grid: ✓ checkbox, Type, Schema, Name, **View** button.
| State | Behavior |
|-------|----------|
| Loading | Overlay "Loading objects…" + Cancel |
| Loaded | Count label "N objects, M selected" |
| Empty DB | "This database has no user objects." |
| Filter no match | "No objects match the filter." |
| Exporting | Folder picker → progress bar "k / N", Cancel; grid disabled |
| Export done | Toast "Exported N files to {folder}" + **Open folder**; if errors: "N succeeded, E failed" + Details list |
| Export no selection | Download Selected disabled |
Existing file → overwrite silently (documented), name sanitized for invalid path chars.

### S4 Script Viewer (window)
Layout (tabs for tables; single pane for others):
- Tab **Script/DDL** (read-only AvalonEdit with T-SQL highlighting) + Copy, **Format SQL**.
- Tab **CRUD** (tables only): SELECT / INSERT / UPDATE / DELETE sub-sections each with Copy.
- Bottom **Performance Analysis** panel: list (icon, title, line) + detail pane + summary; **Re-Analyze**.
| State | Behavior |
|-------|----------|
| Loading | Spinner, editor disabled |
| Loaded | Auto-run analysis |
| Encrypted/empty module | Banner "Definition unavailable (encrypted or no permission)." |
| No issues | "✅ No performance issues detected!" |
| Load error | Banner with message + Retry |
Click an analysis item → editor scrolls/selects its line. Esc closes window.

### S5 Dev Utilities
Tabs: **GUID** (count, uppercase, braces, Generate, Copy All) · **JSON** (input/output, Format, Minify, Validate with
line/col error, Copy) · **SQL Format** (input/output, Format, Copy). Empty input → buttons disabled; invalid JSON →
red inline message, output unchanged.

### S6 Error dialog
Message (selectable), **Copy Error**, **Close** (default). Never shows stack trace unless "Show details" expanded.

## 4. Navigation Routes (enum `Route`)
`Login`, `Search`, `Explorer` → handled by `INavigationService.NavigateTo(Route)`; windows via
`IWindowService.ShowScript(ScriptRequest)`, `ShowUtilities()`, `ShowError(message,title)`.
No back-stack beyond Explorer→Search.

## 5. Global Behaviors
- Every async command: `CancellationToken`, `IsBusy`, error → `IErrorReporter` (no swallowed exceptions).
- Keyboard: `Ctrl+F` focus search, `Ctrl+L` Logout, `Ctrl+T` theme, `F5` refresh, `Esc` cancel/close.
- Theme persisted in settings; applied via ResourceDictionary swap (see 03_UI_Spec).
- Connection lost mid-session → operation fails with message "Connection lost. Reconnect?" → button returns to S1.
