# DB Script Tool

A simple Windows app that helps you **find things inside a SQL Server database and copy their scripts**, without opening SQL Server Management Studio (SSMS).

> **Safe to use:** the tool is **read-only**. It never changes, deletes or adds anything in your database. It only looks and copies.

---

## What can it do?

| Feature | In plain words |
|---|---|
| **Search** | Type a name (or a word that appears inside a procedure or function) and see every matching table, procedure, function and view. |
| **View script** | Open any result to see its full script (the "recipe" that builds it). |
| **Copy** | Copy a script with one click and paste it anywhere. |
| **CRUD templates** | For a table, get ready-made SELECT / INSERT / UPDATE / DELETE scripts. |
| **Explorer** | Browse *all* objects in one list, filter them, and tick the ones you want. |
| **Export** | Save the selected objects as `.sql` files in a folder you choose. |
| **Script check** | Points out common performance problems in a script (for example `SELECT *`). |
| **Dev utilities** | GUID generator, JSON formatter and SQL formatter. |
| **Light / Dark theme** | Switch the look any time; the app remembers your choice. |

---

## What you need

- A Windows 10 or Windows 11 computer.
- Your SQL Server details: a *connection string*, or sign-in with your Windows / Microsoft Entra account.
- **Nothing to install.** The app is one file and already contains everything it needs.

---

## Getting the app

**[⬇ Download the latest version (DbScriptTool-win-x64.zip)](https://github.com/salehsayeem-jgbd/db_script_tool/releases/latest/download/DbScriptTool-win-x64.zip)** — one click, about 80 MB.

1. Click the download link above.
2. Right-click the downloaded zip and choose **Extract All** (put it in any folder, for example `Documents\DbScriptTool`).
3. Double-click **`DbScriptTool.App.exe`** to start.

All versions are listed on the [Releases page](https://github.com/salehsayeem-jgbd/db_script_tool/releases).

> **Windows warning?** The first time, Windows may show *"Windows protected your PC"*. Click **More info**, then **Run anyway**. This appears because the app is not digitally signed.

---

## Step-by-step: your first use

### 1. Connect
1. On the first screen, paste your **connection string** (or choose Windows / Microsoft Entra sign-in).
2. Press **Connect**.
3. If it fails, you will see a readable message. Press **Copy Error** and send it to your IT or database team.

Recent connections are remembered (up to 50). **Pin** the ones you use often so they always stay on the list. Saved connections are stored in encrypted form on your computer, never as plain text, and passwords are hidden on screen.

### 2. Pick a database
Use the database dropdown to choose which database to look in. You can switch at any time and your search is re-run for you.

### 3. Search
1. Click **Search** on the left.
2. Type at least 2 letters of a name, for example `customer`, and press **Enter**.
3. The results list shows the name, schema and type (Table, Procedure, Function or View), plus how long the search took.
4. You can also search for a word that appears **inside** procedures and functions.
5. If it is taking too long, press **Cancel**.

### 4. View and copy a script
Click a result to open its script in a new window. Press **Copy**; a "Copied!" message confirms it. For tables you can switch between the table definition and the **SELECT / INSERT / UPDATE / DELETE** templates. For procedures and functions, any performance hints are shown too.

### 5. Export many objects at once
1. Open **Explorer** on the left.
2. Filter by name or type and tick the objects you want (or use **Select all**).
3. Press **Export** and choose a folder.
4. One file is created per object, named like `dbo.Customer.sql`. If a few fail, the rest still export and you get a list of what failed.

### 6. Change the theme
Use the **Theme** button at the bottom-left to switch between Light and Dark.

### 7. Log out
Use **Logout** (bottom-left) to return to the connection screen. Your saved connection list is kept.

---

## Frequently asked questions

**Will this change my database?**
No. The tool is read-only. It cannot run your own SQL or change data.

**Is my data sent anywhere?**
No. The app only talks to *your* SQL Server. There are no accounts, no tracking and no automatic updates.

**Where are my settings kept?**
Only on your own computer (connection history and theme choice).

**It says it cannot connect. What now?**
Check the server name, your network or VPN, and that your login has permission. Use **Copy Error** and share the message with your database administrator.

**Does it work on Mac or Linux?**
No. It is Windows only.

---

## For developers

- Tech: WPF on .NET 11 with WPF-UI (Windows 11 Fluent design). Projects: `src/` (App, Core, Infrastructure), `tests/`, and design docs in `docs/`.
- Run the app: `dotnet run --project src/DbScriptTool.App`
- Run tests (without database tests): `dotnet test --filter-not-trait "Category=Integration"`
- Build the single-file release exe (output goes to `publish/`):

```powershell
dotnet publish src\DbScriptTool.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```