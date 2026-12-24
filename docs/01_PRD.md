# 01 — Product Requirements Document (PRD)

Product: **DB Script Tool (WPF)** — a modern WPF rewrite of the existing WinForms `DatabaseScriptTool`
(reference source: `D:\Practices\DatabaseScriptTool_src`, behavior reference only; do not copy its code style).

## 1. Core Problem
Developers and DBAs working on SQL Server / Azure SQL repeatedly need to (a) find a table, procedure,
function or view by name or by text inside its body, (b) get its DDL/definition script, (c) generate CRUD
templates for a table, and (d) sanity-check a script for common performance smells. SSMS does this slowly
(Object Explorer, "Script as…", Find in Files across DBs is not possible). Existing tool is WinForms, has
plaintext stored connection strings, no cancellation, no tests, and blocks the UI during queries.

## 2. Target Persona
**"Sayeem", backend/DB developer** at a product company. Works with several SQL Server databases (dev, QA,
staging read-only). Wants: connect in seconds, search, copy script, move on. Uses Windows 10/11, keyboard-first,
often dark theme. Not a DBA; will not run the tool against production for writes (tool is read-only).

## 3. MVP User Stories
| ID | As a developer I want to… | Acceptance criteria |
|----|---------------------------|---------------------|
| US-01 | connect using a connection string, Windows auth, or Entra ID interactive auth | Valid string connects ≤ 10 s; failure shows readable message + Copy Error |
| US-02 | pick a connection from history, pin favorites, remove entries | History max 50; pinned items never evicted; most-recent first |
| US-03 | reconnect automatically on launch with my last connection | If last connection test fails → show Login screen with error, no crash |
| US-04 | switch database on the same server | Database dropdown lists ONLINE DBs only; switching re-runs current search |
| US-05 | search objects by name or by text in module body (proc/function) and table name | Results show Name, Schema, Type; ordered Table → Procedure → Function → View; elapsed ms displayed; >1000 ms flagged "slow" |
| US-06 | cancel a running search/load | Cancel button works within 1 s; no partial result shown as final |
| US-07 | open an object and see its script | Proc/Function/View → `sys.sql_modules.definition`; Table → generated DDL (columns, PK, FKs, defaults) |
| US-08 | for a table, get generated SELECT / INSERT / UPDATE / DELETE templates | Identity columns excluded from INSERT; UPDATE/DELETE keyed by PK; bracket-quoted names; parameters `@Col` |
| US-09 | copy any script/section to clipboard in one click | "Copied!" confirmation ≤ 2 s |
| US-10 | format SQL (keyword casing, line breaks) | Idempotent: formatting twice yields same text |
| US-11 | analyze a script for performance issues | Rules: SELECT *, CURSOR, leading-wildcard LIKE, function on column in WHERE, nested subqueries ≥ 3, missing NOLOCK hint (suggestion), many ORs; each result has severity (Critical/Warning/Suggestion) + line number; summary line |
| US-12 | browse ALL objects in a grid, filter by name/type, multi-select | Virtualized grid handles ≥ 50 000 rows smoothly |
| US-13 | export selected/all objects as `.sql` files to a folder | File name `{schema}.{name}.sql`, UTF-8; progress bar; cancellable; per-file errors collected, not fatal |
| US-14 | use dev utilities: GUID generator, JSON format/minify/validate, SQL format | GUID count 1–1000, uppercase and braces options |
| US-15 | toggle Light/Dark theme, remembered between runs | Switch applies instantly to all open windows |

## 4. Success Metrics
- Cold start to Search screen ≤ 2 s (with saved connection, excluding network).
- Search over a DB with 10 000 objects returns ≤ 3 s on LAN SQL Server; UI never freezes (> 100 ms main-thread block = bug).
- Export of 1 000 objects ≤ 60 s.
- Zero unhandled exceptions in a 30-minute scripted smoke session.
- ≥ 80 % unit-test line coverage on `Core` + `Infrastructure` projects; all MVP stories have ≥ 1 automated test.
- Connection strings never stored in plaintext (verified by test reading the history file).

## 5. Out of Scope (Non-Goals) — STRICT
The agent MUST NOT build any of the following:
1. Executing arbitrary user SQL, query editor, results grid, or ANY write/DDL against the target database. Tool is **read-only**.
2. Non-SQL-Server engines (PostgreSQL, MySQL, Oracle, SQLite as target).
3. Schema diff/compare, data compare, migrations, or deployment.
4. Cloud sync, user accounts, telemetry, auto-update, licensing, or any network call other than the user's SQL Server.
5. ER diagrams, query plans, or execution-plan analysis (analyzer is static text/regex/ScriptDom only).
6. Plugin system, scripting API, or CLI mode.
7. Localization (English only for MVP), accessibility audit beyond keyboard navigation + AutomationProperties.Name.
8. macOS/Linux support (WPF = Windows only).
9. Storing or logging passwords/connection strings in logs or crash reports.
10. Table-data export (rows). Only object *definitions* are exported.
