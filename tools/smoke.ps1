# Dev-only: seeds LocalDB database "DbToolSmoke" and drives the app through the Phase 3 smoke script, saving screenshots.
param(
    [string]$Exe = "src\DbScriptTool.App\bin\Release\net11.0-windows\DbScriptTool.App.exe",
    [string]$Out = "$env:TEMP\dbsmoke",
    [string]$ConnectionString = "",
    [int]$ConnectWait = 5
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms, System.Data
New-Item -ItemType Directory -Force -Path $Out | Out-Null
Get-ChildItem $Out -Filter *.png | Remove-Item

$master = "Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;TrustServerCertificate=true"
$cs = "Server=(localdb)\MSSQLLocalDB;Database=DbToolSmoke;Integrated Security=true;TrustServerCertificate=true"
function Run-Sql($conn, $sql) {
    $c = New-Object System.Data.SqlClient.SqlConnection $conn; $c.Open()
    $cmd = $c.CreateCommand(); $cmd.CommandText = $sql; [void]$cmd.ExecuteNonQuery(); $c.Close()
}
if ($ConnectionString) { $cs = $ConnectionString } else {
Run-Sql $master "IF DB_ID('DbToolSmoke') IS NOT NULL BEGIN ALTER DATABASE DbToolSmoke SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE DbToolSmoke END; CREATE DATABASE DbToolSmoke"
@(
    "CREATE TABLE dbo.Customer (Id INT IDENTITY(1,1) CONSTRAINT PK_Customer PRIMARY KEY, Name NVARCHAR(100) NOT NULL)",
    "CREATE TABLE dbo.[Order] (Id INT IDENTITY(1,1) CONSTRAINT PK_Order PRIMARY KEY, CustomerId INT NOT NULL CONSTRAINT FK_Order_Customer FOREIGN KEY REFERENCES dbo.Customer(Id), Total DECIMAL(18,2) NOT NULL)",
    "CREATE VIEW dbo.vCustomerNames AS SELECT Id, Name FROM dbo.Customer",
    "CREATE PROCEDURE dbo.usp_GetCustomer @Id INT AS SELECT * FROM dbo.Customer WHERE Id = @Id",
    "CREATE FUNCTION dbo.fn_Double(@x INT) RETURNS INT AS BEGIN RETURN @x * 2 END"
) | ForEach-Object { Run-Sql $cs $_ }
}

$A = [System.Windows.Automation.AutomationElement]
function Get-Win($p) { for ($i = 0; $i -lt 20; $i++) { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { return $A::FromHandle($p.MainWindowHandle) }; Start-Sleep -Milliseconds 500 } }
function Find($root, $name) {
    $c = New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, $name)
    for ($i = 0; $i -lt 10; $i++) { $e = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c); if ($e) { return $e }; Start-Sleep -Milliseconds 400 }
}
function Shot($win, $name) {
    $r = $win.Current.BoundingRectangle
    $bmp = New-Object System.Drawing.Bitmap([int]$r.Width, [int]$r.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $Out "$name.png")); $g.Dispose(); $bmp.Dispose()
}
function Click($win, $name) {
    $e = Find $win $name
    if (-not $e) { Write-Output "NOT FOUND: $name"; return }
    $pat = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pat)) { $pat.Invoke() }
    elseif ($e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$pat)) { $pat.Toggle() }
    else { Write-Output "NOT INVOKABLE: $name" }
    Start-Sleep -Milliseconds 1500
}
function SetText($win, $name, $text) {
    $e = Find $win $name
    if (-not $e) { Write-Output "NOT FOUND: $name"; return }
    $pat = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$pat)) { $pat.SetValue($text) } else { Write-Output "NO VALUE: $name" }
    Start-Sleep -Milliseconds 500
}

$p = Start-Process -FilePath $Exe -PassThru
Start-Sleep -Seconds 5
$win = Get-Win $p
Shot $win "01-login"
SetText $win "Connection string" "Server=nonexistent-host;Database=x;Integrated Security=true;Connect Timeout=3"
Click $win "Connect"; Start-Sleep -Seconds 6
Shot $win "02-bad-connect"
SetText $win "Connection string" $cs
Click $win "Connect"; Start-Sleep -Seconds $ConnectWait
Shot $win "03-search-initial"
SetText $win "Search query" "customer"
Click $win "Search"; Start-Sleep -Seconds 2
Shot $win "04-search-results"
Click $win "Browse All"; Start-Sleep -Seconds 2
Shot $win "05-explorer"
Click $win "Select All"
Shot $win "06-explorer-selected"
Click $win "Toggle theme"
Shot $win "07-dark"
Click $win "Dev utilities"; Start-Sleep -Seconds 2
Shot $A::RootElement "08-utilities-desktop"
Stop-Process -Id $p.Id
Get-Process DbScriptTool.App -ErrorAction SilentlyContinue | Out-Null
Get-ChildItem $Out -Filter *.png | Select-Object Name
