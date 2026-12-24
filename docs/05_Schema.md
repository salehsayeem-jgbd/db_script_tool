# 05 — Data Schema

The app owns **no relational database**. Two data domains exist:
- **A. Target SQL Server metadata** (read-only; the "schema" the app reads).
- **B. Local persistence** (two files in `%LOCALAPPDATA%\DbScriptTool\`).

Because there is no server-side app DB: **Row-Level Security / app auth = N/A**. Access control is delegated entirely
to the SQL Server login the user supplies; see §4.

## A. Target SQL Server — catalog views read (read-only)
| Purpose | Source | Columns used | Notes / indexes (server-side, not ours) |
|---------|--------|--------------|-----------------------------------------|
| List DBs | `sys.databases` | `name`, `state_desc='ONLINE'` | Needs `VIEW ANY DATABASE` |
| Objects: tables | `sys.tables` ⨝ `sys.schemas` | `name`, `schema_id`, `object_id` | PK `object_id` |
| Objects: procs | `sys.procedures` ⨝ `sys.schemas` | same | |
| Objects: functions | `sys.objects` WHERE `type IN ('FN','IF','TF')` | | |
| Objects: views | `sys.views` ⨝ `sys.schemas` | | |
| Module text | `sys.sql_modules` ⨝ `sys.objects` | `definition` (NULL if encrypted / no `VIEW DEFINITION`) | Search uses `definition LIKE` — full scan; hence cancel + timing |
| Columns | `sys.columns` ⨝ `sys.types` | `column_id,name,max_length,precision,scale,is_nullable,is_identity,default_object_id` | |
| Defaults | `sys.default_constraints` | `definition` | |
| Primary key | `sys.key_constraints`(type='PK') ⨝ `sys.index_columns` | `name`, ordered columns | `STRING_AGG … WITHIN GROUP (ORDER BY key_ordinal)` |
| Foreign keys | `sys.foreign_keys` ⨝ `sys.foreign_key_columns` | name, cols, ref schema/table/cols | |
Query text lives only in `Infrastructure/Sql/SqlQueries.cs`. All parameterized (`@name`, `@schema`, `@query`).

## B. Local Persistence

### B1. `settings.json` (plain JSON, non-secret)
```
AppSettings {
  schemaVersion: int            // =1
  theme: "System" | "Light" | "Dark"
  lastDatabase: string?         // db name only
  commandTimeoutSeconds: int    // 5..300, default 30
  connectTimeoutSeconds: int    // 1..60,  default 10
  readOnlyIntent: bool          // default true
  mainWindow: { width, height, left, top, maximized }
  exportFolder: string?         // last used
  analyzerRules: { [ruleId]: bool }   // all true by default
}
```
### B2. `connections.dat` (DPAPI-encrypted JSON, CurrentUser scope)
```
ConnectionStore {
  schemaVersion: int            // =1
  lastConnectionId: Guid?       // for auto-login
  items: ConnectionProfile[]    // max 50, MRU order
}
ConnectionProfile {
  id: Guid            PK
  connectionString: string      // secret
  displayName: string           // derived: "server/db (auth)", never contains password
  isPinned: bool
  lastUsedUtc: DateTime
}
```
Constraints: `id` unique; `connectionString` unique (case-insensitive, trimmed); count ≤ 50 where pinned items never
evicted (if all 50 are pinned, adding new one fails with message "Unpin a connection first.").
Write atomically (temp file + `File.Replace`). Corrupt/undecryptable file → rename to `.bad`, start empty, log warning.

## C. In-memory Domain Model (Core)
| Type | Fields |
|------|--------|
| `DbObject` | `Name`, `Schema`, `Type: DbObjectType` (Table/View/Procedure/Function) |
| `SearchResult` | `Objects: IReadOnlyList<DbObject>`, `Elapsed: TimeSpan`, `IsSlow => Elapsed > 1s` |
| `TableColumn` | `Name`, `DataType` (fully formatted e.g. `nvarchar(50)`, `decimal(18,2)`), `IsNullable`, `IsIdentity`, `IsPrimaryKey`, `DefaultDefinition?`, `Ordinal` |
| `ForeignKeyInfo` | `Name`, `Columns[]`, `RefSchema`, `RefTable`, `RefColumns[]` |
| `CrudScripts` | `Select`, `Insert`, `Update`, `Delete` |
| `AnalysisIssue` | `RuleId`, `Severity (Critical/Warning/Suggestion)`, `Title`, `Description`, `Line?` |
| `ExportItem` / `ExportResult` | object ref; `Succeeded`, `Failed[(object, message)]`, `Folder` |

## D. Index / Lookup Strategy (in memory)
Explorer holds `List<DbObject>` + `ICollectionView` filter (case-insensitive substring on Name, type set). Binary
search not needed; target ≤ 100 k objects.

## E. Auth Flow (no RLS)
1. User supplies connection string (SQL auth, Integrated, or `Authentication=Active Directory Interactive`).
2. `TestConnection` opens + closes a connection (10 s timeout). On success → `ConnectionProfile` saved (DPAPI).
3. Entra interactive prompt needs a parent window handle → `IWindowService` supplies `MainWindow` HWND.
4. Authorization = whatever the login can read. If `VIEW DEFINITION` is missing, definitions come back NULL → UI shows
   "Definition unavailable" (never an unhandled exception).
5. Logout = drop `IConnectionContext` state; stored history unchanged.
6. Recommended (documented to the user in the Login screen help): use a **read-only** login
   (`db_datareader` + `VIEW DEFINITION`); app additionally sets `ApplicationIntent=ReadOnly`.
