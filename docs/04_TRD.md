# 04 — Technical Requirements Document (TRD)

## 1. Locked Tech Stack (do NOT change versions without updating this file)
| Concern | Choice | Version |
|---------|--------|---------|
| SDK | .NET SDK | **11.0.101** (pin in `global.json`, `rollForward: latestPatch`) |
| Target framework | `net11.0-windows` (`UseWPF=true`), x64 | .NET **11** (runtime 11.0.1 installed) |
| Language | C# | **15** (default for net11), `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true` |
| UI framework | WPF + **WPF-UI (Fluent 2 / Windows 11 style)** | `WPF-UI` **4.3.0** |
| Pattern | MVVM | CommunityToolkit.Mvvm **8.4.2** |
| DI / config / logging abstractions | Microsoft.Extensions.DependencyInjection / Hosting / Logging | **11.0.1** |
| SQL Server access | Microsoft.Data.SqlClient | **8.0.0** |
| Code editor control | AvalonEdit | **6.3.1.120** |
| SQL parsing (formatter + analyzer) | Microsoft.SqlServer.TransactSql.ScriptDom | **180.154.0** |
| Secret protection | System.Security.Cryptography.ProtectedData (DPAPI) | **11.0.1** |
| Logging | Serilog **4.4.2**, Serilog.Extensions.Logging **11.0.1**, Serilog.Sinks.File **8.0.0** | |
| Tests | xunit.v3 **4.0.4**, xunit.runner.visualstudio **4.0.2**, Microsoft.NET.Test.Sdk **18.13.0**, NSubstitute **6.2.0**, FluentAssertions **8.12.1**, coverlet.collector **10.1.1** (golden-file tests use an in-repo helper; Verify is NOT used — v33 requires a sponsorship licence declaration) | Moq not used |
| Analyzers | Microsoft.CodeAnalysis.NetAnalyzers **11.0.101** | |
| Integration-test DB | SQL Server LocalDB or Testcontainers.MsSql **4.17.0** (container `mcr.microsoft.com/mssql/server:2025-latest`; fall back to `2022-latest`) | tests tagged `Category=Integration` |
| Packaging | `dotnet publish -c Release -r win-x64 --self-contained false` (+ optional single-file) | |
Versions verified against nuget.org on 2026-12-23 (all latest stable). WPF-UI and SqlClient ship net10 assets, which
load on net11; if any restore/build issue appears, STOP and report rather than downgrading silently.
UI note: WPF-UI is the ONLY third-party UI package (Fluent controls, `FluentWindow` with Mica backdrop, `NavigationView`,
`ContentDialog`, `Snackbar`, `SystemThemeWatcher`). Do not add others.
Central package management: `Directory.Packages.props` holds ALL versions; csproj files carry none.

> Legacy note: the legacy tool referenced DLLs from `dst_extract/`. The new project MUST use NuGet packages only.

## 2. Solution / Folder Structure
```
Db Script tool/
├─ CLAUDE.md  .cursorrules  global.json  Directory.Build.props  Directory.Packages.props  .editorconfig
├─ DbScriptTool.sln
├─ docs/                      01_PRD … 06_Plan.md
├─ src/
│  ├─ DbScriptTool.Core/             (net11.0; NO WPF, NO SqlClient)
│  │   ├─ Models/        DbObject, DbObjectType, TableColumn, KeyInfo, ForeignKeyInfo, CrudScripts,
│  │   │                 AnalysisIssue, IssueSeverity, SearchResult, ConnectionProfile
│  │   ├─ Abstractions/  IDatabaseGateway, IConnectionStore, ISettingsStore, IScriptGenerator,
│  │   │                 ISqlFormatter, ISqlAnalyzer, IClock, IFileExporter
│  │   └─ Services/      CrudGenerator, TableDdlBuilder, SqlAnalyzer, SqlFormatterService,
│  │                     ConnectionStringMasker, ExportService
│  ├─ DbScriptTool.Infrastructure/   (net11.0-windows; SqlClient + Extensions.Azure 8.0.0, DPAPI, file IO)
│  │   ├─ Sql/           SqlServerGateway (+ SQL text constants in SqlQueries.cs)
│  │   ├─ Storage/       DpapiConnectionStore, JsonSettingsStore
│  │   └─ Logging/       SerilogSetup
│  ├─ DbScriptTool.App/              (net11.0-windows, WPF)
│  │   ├─ App.xaml(.cs)  Composition root (Host builder)
│  │   ├─ Themes/        Light.xaml, Dark.xaml, Controls.xaml, Typography.xaml, Highlighting/*.xshd
│  │   ├─ ViewModels/    Login, Search, Explorer, Script, DevUtilities, ErrorDialog, Main
│  │   ├─ Views/         *.xaml matching view models; Windows/ for S4, S5, S6
│  │   ├─ Services/      NavigationService, WindowService, ThemeService, ClipboardService, DialogService
│  │   └─ Converters/ Behaviors/
│  └─ (no other projects)
└─ tests/
   ├─ DbScriptTool.Core.Tests/
   ├─ DbScriptTool.Infrastructure.Tests/   (unit + Integration category)
   └─ DbScriptTool.App.Tests/              (ViewModel tests, no UI automation in MVP)
```
Dependency rule: `App → Infrastructure → Core`; `App → Core`. Core references nothing project-internal. Views contain
no logic beyond view concerns; ViewModels never reference `System.Windows.*` (use service interfaces).

## 3. Architecture Rules
1. MVVM with source generators (`[ObservableProperty]`, `[RelayCommand]` async commands with `CancellationToken`).
2. All DB and file IO is async with `CancellationToken`; no `.Result`/`.Wait()`; UI-thread never blocked.
3. One `SqlConnection` per operation (pooled); no static mutable connection state (legacy `DatabaseService` was static — do not replicate). Active connection lives in `IConnectionContext` (scoped singleton) holding `ConnectionProfile` + current DB.
4. SQL text is **parameterized**; identifiers (schema/name) are only ever passed as parameters or wrapped with `QUOTENAME`/`[ ]` after escaping `]` → `]]`. Never concatenate user input into SQL.
5. Search `LIKE` pattern: escape `%`, `_`, `[` in user input with `ESCAPE '\'`.
6. Large results: stream with `SqlDataReader` (`SequentialAccess`), map to records; Explorer grid uses UI virtualization.
7. Command timeout 30 s default (setting), connect timeout 10 s.
8. Errors: Infrastructure throws `DbToolException(UserMessage, inner)`; ViewModels catch and call `IErrorReporter`. Never `catch {}` silently.
9. Exact object-type mapping: TABLE(`sys.tables`), VIEW(`sys.views`), PROCEDURE(`sys.procedures`), FUNCTION(`sys.objects` type in FN, IF, TF). Search covers module text for PROCEDURE/FUNCTION/VIEW and name for TABLE.
10. Read-only enforcement: connection string forced `ApplicationIntent=ReadOnly` when the user opts in (setting); code contains **no** `INSERT/UPDATE/DELETE/ALTER/CREATE/DROP/EXEC` executed against target DB (guard test scans `SqlQueries.cs`).

## 4. Third-Party APIs / External Services
**None.** The only outbound connection is to the user-specified SQL Server (TCP 1433 or as configured; Entra ID
interactive auth uses Microsoft identity endpoints through SqlClient's built-in `Active Directory Interactive`).
No telemetry, no update checks, no web calls.

## 5. Security Constraints
- Connection strings are stored only in `%LOCALAPPDATA%\DbScriptTool\connections.dat`, encrypted with DPAPI
  (`DataProtectionScope.CurrentUser`) + JSON; migration from the legacy plaintext `auth.json` is NOT performed (user re-enters).
- Passwords/`Pwd` values are masked in UI (`Password=****`), logs, error messages, clipboard-copied errors.
- Logs: `%LOCALAPPDATA%\DbScriptTool\logs\app-.log`, daily rolling, 7 files retained, no connection strings, no object bodies.
- `TrustServerCertificate` defaults to **false**; warn banner if the user's string sets it true.
- Exported file names sanitized (`Path.GetInvalidFileNameChars`), path traversal impossible (reject `..`, rooted names).
- No secrets in repo; `.gitignore` covers `bin/ obj/ *.user *.dat logs/`.
- Clipboard writes only on explicit user action.
- Dependency hygiene: `dotnet list package --vulnerable --include-transitive` must be clean before each phase completes.

## 6. Local Persistence Files (see 05_Schema.md)
`settings.json` (theme, window sizes, last database, timeouts), `connections.dat` (DPAPI blob of history list).

## 7. Build / Test Commands (authoritative)
```
dotnet restore
dotnet build -c Release -warnaserror
dotnet test --filter-not-trait "Category=Integration"
dotnet test --filter-trait "Category=Integration"      # requires LocalDB or Docker
dotnet run --project src/DbScriptTool.App
dotnet publish src/DbScriptTool.App -c Release -r win-x64 --self-contained false
```

## 8. Quality Gates
Analyzers: `Microsoft.CodeAnalysis.NetAnalyzers` (AnalysisMode=Recommended), `.editorconfig` enforced in build.
Coverage ≥ 80 % on Core + Infrastructure (coverlet). No file > 400 lines; no method > 50 lines.
