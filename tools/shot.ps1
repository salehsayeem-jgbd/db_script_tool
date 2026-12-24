param(
    [string]$Exe = "src\DbScriptTool.App\bin\Release\net11.0-windows\DbScriptTool.App.exe",
    [string]$Out = "$env:TEMP\dbshot",
    [string[]]$Invoke = @(),
    [int]$Wait = 4
)
# Dev-only helper: launches the app, optionally invokes buttons by automation name, saves window screenshots.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$p = Start-Process -FilePath $Exe -PassThru
Start-Sleep -Seconds $Wait
$p.Refresh()
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
$win = $null; for ($i = 0; $i -lt 10 -and -not $win; $i++) { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) } else { Start-Sleep -Milliseconds 500 } }

function Save-Shot($name) {
    $r = $win.Current.BoundingRectangle
    $bmp = New-Object System.Drawing.Bitmap([int]$r.Width, [int]$r.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $Out "$name.png"))
    $g.Dispose(); $bmp.Dispose()
}

Save-Shot "0-start"
$i = 1
foreach ($n in $Invoke) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $n)
    $el = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
    if ($el) {
        $pat = $null
        if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pat)) { $pat.Invoke() }
        Start-Sleep -Seconds 2
        Save-Shot "$i-$($n -replace '\W','_')"
    } else { Write-Output "not found: $n" }
    $i++
}
Stop-Process -Id $p.Id
Get-ChildItem $Out -Filter *.png | Select-Object Name
