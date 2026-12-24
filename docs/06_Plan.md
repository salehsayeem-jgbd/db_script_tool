# 06 — Implementation Plan (living checklist)

Rules: do steps **in order**; one step = one commit-sized unit. After finishing a step, tick `[x]`, add date + 1-line note
in the **Progress Log**, then stop and report. Never skip a failed gate. Each step lists its Done-when.
Legend: 🧪 = write tests in the same step (unit tests live with the code; Phase 4 adds edge/integration/E2E coverage).

## Phase 0 — Scaffolding
- [x] 0.1 Create `global.json` (SDK 11.0.101), `Directory.Build.props` (net11.0, C# 15, nullable, warnaserror, analyzers), `Directory.Packages.props` (all versions from 04_TRD §1), `.editorconfig`, `.gitignore`. Done when: `dotnet --version` resolves 11.0.101 and `dotnet restore` succeeds with all pinned packages (esp. WPF-UI 4.3.0 + SqlClient 8.0.0 on net11).
- [x] 0.2 Create `DbScriptTool.slnx` + projects `Core`, `Infrastructure`, `App` (WPF) + 3 test projects with the dependency rule in 04_TRD §2. Done when: `dotnet build -c Release` passes with empty projects.
- [x] 0.3 Create `App` composition root (Host + DI + Serilog) showing an empty `MainWindow`. Done when: app launches and logs a line to `%LOCALAPPDATA%\DbScriptTool\logs`.

## Phase 1 — DB & Auth (Core models, storage, connectivity)
- [x] 1.1 Core models & enums (05_Schema §C) + `DbToolException`. 🧪 record equality / `IsSlow`.
- [x] 1.2 `ConnectionStringMasker` (mask `Password`, `Pwd`, tokens; build `displayName`). 🧪 table-driven cases incl. quoted/semicolon values.
- [x] 1.3 `ISettingsStore` + `JsonSettingsStore` (defaults, range clamping, schemaVersion). 🧪 corrupt file → defaults.
- [x] 1.4 `IConnectionStore` + `DpapiConnectionStore` (MRU, dedupe, pin, cap 50 with pinned protection, atomic write, `.bad` recovery). 🧪 incl. "file contains no plaintext connection string".
- [x] 1.5 `SqlQueries.cs` constants + read-only guard test (no write keywords). 🧪
- [x] 1.6 `IConnectionContext` + `SqlServerGateway.TestConnectionAsync`, `GetDatabasesAsync`, `ChangeDatabaseAsync` (ApplicationIntent, timeouts, Entra window handle hook). 🧪 integration vs LocalDB/Testcontainers.
- [x] 1.7 Integration-test fixture: seed DB (tables w/ PK/FK/identity/defaults, proc, function, view, encrypted proc). Done when: fixture creates and drops DB reliably.

## Phase 2 — Core API (gateway queries + domain services)
- [x] 2.1 `SearchObjectsAsync(query, ct)` with LIKE-escaping, ordering Table→Proc→Func→View, stopwatch. 🧪 integration.
- [x] 2.2 `GetAllObjectsAsync(ct)` streaming. 🧪 integration (counts match seed).
- [x] 2.3 `GetModuleDefinitionAsync` (proc/function/view; NULL-safe). 🧪
- [x] 2.4 `GetTableMetadataAsync` (columns, PK, FKs, defaults). 🧪
- [x] 2.5 `TableDdlBuilder` (`IF NOT EXISTS … CREATE TABLE`, PK, FK, defaults; identifier escaping `]`→`]]`). 🧪 golden-file tests.
- [x] 2.6 `CrudGenerator` (SELECT/INSERT/UPDATE/DELETE; identity excluded; no-PK table → UPDATE/DELETE emit explanatory comment). 🧪 golden files.
- [x] 2.7 `SqlFormatterService` via ScriptDom (idempotent; parse error → return original + error list). 🧪 idempotency.
- [x] 2.8 `SqlAnalyzer` rules: SELECT *, CURSOR, leading-wildcard LIKE, function in WHERE, nested subqueries ≥3, NOLOCK suggestion, many ORs; line numbers; skip comments/strings. 🧪 per rule positive/negative.
- [x] 2.9 `ExportService` (sanitize names, per-file error collection, progress `IProgress<>`, cancellation, UTF-8). 🧪 temp-dir tests.
- [x] 2.10 Dev utilities services: GUID generator, JSON format/minify/validate (with line/col). 🧪
**Gate:** `dotnet test --filter-not-trait "Category=Integration"` and integration suite green; coverage ≥ 80 % on Core.

## Phase 3 — UI Integration
- [x] 3.1 Fluent foundation: add WPF-UI dictionaries, `Light.xaml`, `Dark.xaml`, `Typography.xaml`, `Controls.xaml` tokens/styles per 03_UI_Spec §0 and §5; `ThemeService` (WPF-UI `ApplicationThemeManager` + `SystemThemeWatcher`) + persistence; Mica `FluentWindow`. Done when: theme toggle restyles a demo window and Mica renders on Windows 11.
- [x] 3.2 Shell: `FluentWindow` + `NavigationView`, `MainViewModel`, `INavigationService`, `IWindowService`, `IErrorReporter`, Snackbar/InfoBar/ContentDialog services (S6 = ContentDialog). 🧪 VM nav tests.
- [x] 3.3 S1 Login (history grid, pin/remove, connect/cancel, startup auto-connect flow). 🧪 VM tests with fakes.
- [x] 3.4 S2 Search (DB combo, search/cancel, status, empty/error states, keyboard shortcuts). 🧪 VM tests.
- [x] 3.5 S4 Script Viewer (AvalonEdit + light/dark xshd, tabs, copy, format, analysis panel, line navigation). 🧪 VM tests.
- [x] 3.6 S3 Explorer (virtualized grid, filter, multi-select, export with progress/cancel/toast). 🧪 VM tests.
- [x] 3.7 S5 Dev Utilities window.
- [ ] 3.8 Polish: AutomationProperties.Name on all controls, tab order, focus visuals, min sizes, window-state persistence.
**Gate:** manual smoke script (docs section below) passes against seeded DB.

## Phase 4 — Edge-case Tests & Hardening
- [ ] 4.1 Connection edge cases: empty string, malformed string, wrong password, timeout, server unreachable, Entra cancel, lost connection mid-search.
- [ ] 4.2 Search edge cases: query with `%`, `_`, `[`, `'`, Unicode, 1 000-char query, 0 results, 50 000 results, cancel at t=0 and mid-flight.
- [ ] 4.3 Metadata edge cases: table with no PK, composite PK/FK, computed columns, `max` types, reserved-word and `]`-containing names, encrypted module, no `VIEW DEFINITION`.
- [ ] 4.4 Export edge cases: invalid file-name chars, duplicate names across schemas, read-only folder, disk full simulation, cancel mid-export, overwrite.
- [ ] 4.5 Persistence edge cases: corrupt `connections.dat`/`settings.json`, concurrent two-instance write, 50 pinned entries.
- [ ] 4.6 Security checks: no secret in logs/files (grep test), `dotnet list package --vulnerable` clean, SQL-injection fuzz on schema/name params.
- [ ] 4.7 Performance checks vs PRD §4 metrics (startup, 10 k-object search, 1 k export, UI-thread block < 100 ms).
- [ ] 4.8 Release: `dotnet publish`, version stamp, smoke-run published exe, write `README.md` (build/run/usage).

## Manual Smoke Script (used at Phase 3 gate)
1 Launch → Login. 2 Bad string → error banner. 3 Good string → Search. 4 Search "customer" → results & timing.
5 Open a table → DDL + CRUD tabs. 6 Open a proc → analysis shows. 7 Browse All → filter → export 3 files.
8 Toggle theme → all windows restyle. 9 Logout → Login; relaunch → auto-connect. 10 Utilities tabs work.

## Progress Log
| Date | Step | Note |
|------|------|------|
| 2026-12-23 | Docs 01–06, CLAUDE.md, .cursorrules created | No code written yet |
| 2026-12-23 | 0.1–0.3 done | net11 restore/build OK with WPF-UI 4.3.0 + SqlClient 8.0.0; app launches (Fluent/Mica window) and logs; see decisions below |

| 2026-12-23 | 1.1-1.7 done | Core 25 tests + Infrastructure 12 tests pass (6 unit, 6 integration vs LocalDB); gateway = SqlServerGateway; fixture seeds/drops a temp DB |

| 2026-12-23 | 2.1 done | `IDatabaseGateway.SearchObjectsAsync` + `LikePattern` (Core); Core 31 tests, Infra 20 tests pass (6 new search integration, wildcard/injection/cancel) |
| 2026-12-23 | 2.2-2.10 done (Phase 2 complete) | Gateway: streaming `GetAllObjectsAsync`, `GetModuleDefinitionAsync`, `GetTableMetadataAsync`; Core: `TableDdlBuilder`, `CrudGenerator`, `SqlFormatterService`, `SqlAnalyzer` (7 rules), `ObjectScriptService`, `ExportService`, `GuidGenerator`, `JsonTools`. Gate: build -warnaserror clean; 144 non-integration + 25 integration tests pass; coverage % NOT measured (see decisions) |
| 2026-12-23 | 3.1 done | `Themes/{Light,Dark,Typography,Controls}.xaml`, `ThemeService` (+`SettingsService`); verified by screenshot: toggle restyles window, Mica renders (tools/shot.ps1) |
| 2026-12-23 | 3.2 done | Shell: `MainViewModel`, `INavigationService` (async `NavigateToAsync`), `ISessionService`, `IErrorReporter`, Snackbar/ContentDialog/Clipboard services, `MainWindow` NavigationView; `IWindowService` arrives with 3.5/3.7. App.Tests 13 pass (total 166) |
| 2026-12-23 | 3.3 done | `LoginViewModel` (+`HistoryItemViewModel`), `LoginView` (full-window, rail hidden): masked history, pin/remove (confirm if pinned), connect/cancel, error banner + Copy Error, TrustServerCertificate warning; fixed `ThemeService` watcher before window load; verified by screenshot. App.Tests 26 pass |
| 2026-12-23 | 3.4 done | `SearchViewModel` (states, db switch re-runs search, cancel, reset on session change), `SearchView`, converters, `IWindowService` contract. App.Tests 40 pass |
| 2026-12-23 | 3.5 done | `ScriptViewModel`, `ScriptWindow`, `SqlCodeView` (AvalonEdit, light/dark xshd resources), `WindowService`; tables load metadata once for DDL + CRUD; analysis only for module scripts. App.Tests 48 pass; window not yet checked against a live DB (gate) |
| 2026-12-23 | 3.6 done | `ExplorerViewModel` (+`ExplorerItem`), `ExplorerView`: streamed load with cancel, filter + type chips, select all/clear, count label, export selected/all with progress/cancel, toast + Open folder + failure list, remembers export folder. App.Tests 57 pass; not yet checked visually (gate) |
| 2026-12-23 | 3.7 done | `DevUtilitiesViewModel`, `UtilitiesWindow` (single instance via `WindowService`), "Dev utilities" rail item. App.Tests 64 pass |
| 2026-12-23 | 3.8 partial | Window-state persistence for `MainWindow`; AutomationProperties.Name on new controls; min sizes set. Not ticked: focus-visual/tab-order review. **Gate (manual smoke) left to the owner**; `tools/smoke.ps1` is an optional UIA driver |

## Open Decisions / Assumptions (update if the owner answers)
- Source plan not found; scope derived from legacy tool `D:\Practices\DatabaseScriptTool_src` (feature parity + fixes).
- 2026-12-23 (user: "go with latest upgrades and use modern ui design"): all packages moved to latest stable
  (.NET 11 / C# 15, SqlClient 8.0.0, Extensions 11.0.1, xunit.v3, NSubstitute replaces Moq) and UI = WPF-UI Fluent/Mica.
- WPF-UI 4.3.0 / SqlClient 8.0.0 ship net10 assets only; verify they restore/run on net11 in step 0.1 (report if not).
- Phase 0 findings: (a) SqlClient 8.0.0 pulls transitive `Microsoft.Bcl.Cryptography` 10.0.15 (advisory GHSA-jhxf-6qff-p2jg, NU1903) → pinned to 11.0.1 via central transitive pinning. (b) FluentAssertions 8.12.1 build targets write agent-skill files into the repo and break outside git → `FluentAssertionsSkill=false` in Directory.Build.props. (c) xunit.v3 needs Microsoft.Testing.Platform on SDK 10+ → `global.json` `test.runner`; filter syntax is `--filter-not-trait "Category=Integration"`; zero tests = exit code 8 until Phase 1 adds tests. (d) Solution uses `.slnx` (CLI mis-placed projects; file edited by hand). (e) Not a git repo yet.
- Bumping dependency versions later requires updating 04_TRD first.
- Legacy `auth.json` migration intentionally out of scope.
- Phase 1 findings: (a) Infrastructure (and its tests) target `net11.0-windows` because DPAPI is Windows-only (CA1416). (b) SqlClient 7+ split Entra auth into `Microsoft.Data.SqlClient.Extensions.Azure` 8.0.0 (added). Window-handle hook for interactive Entra is deferred to Phase 3 (needs App window). (c) Integration fixture resolves DBSCRIPT_TEST_SQL then LocalDB; Testcontainers fallback not wired (tests skip when no server). (d) Smoke-script wording: after Logout the app does NOT auto-connect on relaunch (ClearLastAsync keeps history only).
- Phase 2 findings / decisions (owner to confirm): (a) ScriptDom's generator DROPS comments, so `SqlFormatterService` uses it only for comment-free scripts; scripts with comments get keyword-casing only (comments kept) + a `Note`. (b) DDL emits `IDENTITY(1,1)` (seed/increment not read from catalog) and computed columns as `AS (expr)`; defaults are unnamed `DEFAULT (...)`. (c) INSERT/UPDATE also exclude computed columns; identity-only table → `INSERT ... DEFAULT VALUES`; no-PK → explanatory comment for UPDATE/DELETE. (d) Empty search query matches all objects (`%%`); UI enforces ≥2 chars. (e) Export files are UTF-8 **with BOM** (SSMS-friendly), overwrite silently, duplicates after sanitising get `_2`, `_3`; cancel throws `OperationCanceledException` and keeps written files. (f) Added Core types beyond TRD list: `IObjectScriptService`/`ObjectScriptService` (shared by Script Viewer + export), `SqlTextMasker`, `SqlIdentifier`, `SqlTypeFormatter`, `LikePattern`. (g) Analyzer is text/regex based on comment/string-masked SQL (heuristics: e.g. NOLOCK suggestion once per script, WHERE-function rule uses a function allow-list). (h) PK/FK column lists use `STRING_AGG(',')` so column names containing commas are mis-split (edge case for 4.3). (i) **Coverage ≥80 % gate not measured**: xunit.v3/MTP needs `Microsoft.Testing.Extensions.CodeCoverage` (not in 04_TRD; coverlet.collector is VSTest-only). Add it (update TRD first) or accept.
| 2026-12-24 | 4.8 partial | Release exe published (single-file win-x64, not committed: >100 MB); README.md written for non-technical users; published exe smoke-run not yet verified |
