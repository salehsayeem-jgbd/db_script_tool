# CLAUDE.md — DB Script Tool (WPF, .NET 11, Fluent UI)

## Mandatory workflow (every task, no exceptions)
1. **Before doing anything, read all six files in `docs/`, in order:**
   `01_PRD.md` → `02_AppFlow.md` → `03_UI_Spec.md` → `04_TRD.md` → `05_Schema.md` → `06_Plan.md`.
2. Work ONLY on the next unchecked step in `docs/06_Plan.md` (or the step the user names). Do not jump ahead.
3. Obey `01_PRD.md §5 Non-Goals` — never add out-of-scope features (query execution, writes to target DB, telemetry, etc.).
4. Use only the stack/versions in `04_TRD.md`. If a change is needed, update `04_TRD.md` first and tell the user.
5. If docs conflict or are ambiguous, STOP and ask; don't guess. When a decision is made, record it in the relevant doc.
6. **After EVERY completed step, update `docs/06_Plan.md`:** tick `[x]`, add a Progress Log row (date, step id, 1-line note),
   and tick/adjust any Open Decisions. Do this before reporting completion.
7. A step is complete only when its tests pass: `dotnet build -c Release -warnaserror` and
   `dotnet test --filter-not-trait "Category=Integration"` (plus integration tests when the step says so).

## Architecture rules (summary of 04_TRD)
- Projects: `Core` (pure) ← `Infrastructure` ← `App` (WPF). ViewModels never reference `System.Windows.*`.
- MVVM via CommunityToolkit.Mvvm; DI via Microsoft.Extensions.*; no static mutable state.
- All IO async + `CancellationToken`; never block the UI thread.
- Target DB is **read-only**. SQL is parameterized; escape identifiers; no write statements in code.
- UI is modern Windows 11 Fluent via WPF-UI (`FluentWindow`, Mica, `NavigationView`, Snackbar/InfoBar/ContentDialog) — see `03_UI_Spec.md §0`. No `MessageBox`, no WinForms-style grids/emoji.
- Colors/fonts/spacing only from theme resource keys in `03_UI_Spec.md` — no hardcoded values in XAML.
- Never log or display passwords/connection strings unmasked. Connection history is DPAPI-encrypted.
- Don't copy legacy code from `D:\Practices\DatabaseScriptTool_src`; use it only as behavior reference.

## Code style
C# 15, nullable on, warnings are errors, file-scoped namespaces, `sealed` by default, no file > 400 lines,
no method > 50 lines. Comment only non-obvious code. Add/adjust tests with every behavior change.

## Commands
`dotnet restore` · `dotnet build -c Release -warnaserror` · `dotnet test --filter-not-trait "Category=Integration"` ·
`dotnet test --filter-trait "Category=Integration"` · `dotnet run --project src/DbScriptTool.App`
(xunit.v3 runs on Microsoft.Testing.Platform; `global.json` opts in. Exit code 8 = zero tests ran.)

## Reporting
End each step with: what changed (files), test results, the plan item ticked, and anything unverified.
