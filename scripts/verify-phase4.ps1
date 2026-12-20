<#
.SYNOPSIS
  Checks the Phase 4 widgets of the built island on the real desktop.
.DESCRIPTION
  Drives the mouse, so leave it alone. Needs a 1920x1080 primary display and no other island running.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [string]$OutDir = (Join-Path $env:TEMP 'island-phase4')
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $OutDir | Out-Null
$exe = (Resolve-Path $Exe).Path
$out = $OutDir
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
}
'@
[void][W]::SetProcessDPIAware()
function Start-Island($name, $settings) {
    $script:data = Join-Path $env:TEMP $name
    Remove-Item $script:data -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $script:data | Out-Null
    if ($settings) { $settings | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $script:data 'settings.json') -Encoding utf8 }
    $script:app = Start-Process $exe -ArgumentList '--data-dir', "`"$script:data`"" -PassThru
    $log = Join-Path $script:data 'logs\island.log'
    foreach ($i in 1..100) { Start-Sleep -Milliseconds 100; if ((Test-Path $log) -and (Get-Content $log -Raw) -match 'shown hwnd=(\d+)') { $script:hwnd = [IntPtr][long]$Matches[1]; break } }
}
function Get-Log { Get-Content (Join-Path $script:data 'logs\island.log') }
function Test-OnTop { ([W]::GetWindowLong($script:hwnd, -20) -band 8) -ne 0 }
# Automation ids of the island's text, and the values of named ones.
function Get-Ui($id) {
    $root = [Windows.Automation.AutomationElement]::RootElement
    $mine = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $script:app.Id
    $by = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id
    foreach ($w in $root.FindAll('Children', $mine)) { $e = $w.FindFirst('Descendants', $by); if ($e) { return $e } }
}
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class M {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
}
'@
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'An island is already running.' }

function Wait($ms) { Start-Sleep -Milliseconds $ms }
function Open-Island { [M]::SetCursorPos(960, 26) | Out-Null; foreach ($i in 1..6) { [M]::mouse_event(1, $(if ($i % 2) { 3 } else { -3 }), 0, 0, [IntPtr]::Zero); Wait 40 }; Wait 900 }
function Click($x, $y) { [M]::SetCursorPos($x, $y) | Out-Null; [M]::mouse_event(1, 1, 0, 0, [IntPtr]::Zero); Wait 250; [M]::mouse_event(2,0,0,0,[IntPtr]::Zero); [M]::mouse_event(4,0,0,0,[IntPtr]::Zero); Wait 700 }
function Find-All($prop, $value) {
    $root = [Windows.Automation.AutomationElement]::RootElement
    $mine = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $script:app.Id
    $by = New-Object Windows.Automation.PropertyCondition $prop, $value
    foreach ($w in $root.FindAll('Children', $mine)) { $w.FindAll('Descendants', $by) }
}
function Rows { @(Find-All ([Windows.Automation.AutomationElement]::ControlTypeProperty) ([Windows.Automation.ControlType]::ListItem)) }
function Click-On($e) { $r = $e.Current.BoundingRectangle; Click ([int]($r.X + $r.Width / 2)) ([int]($r.Y + $r.Height / 2)) }
function Click-Id($id) { $e = Get-Ui $id; if (-not $e) { throw "no element $id" }; Click-On $e }
function Snap($name) {
    $b = New-Object Drawing.Bitmap 600, 480
    $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(660, 0, 0, 0, $b.Size); $g.Dispose()
    $b.Save((Join-Path $out "$name.png")); $b.Dispose()
}
$script:failures = 0
function Check($name, $ok, $detail = '') { if (-not $ok) { $script:failures++ }; '{0}  {1} {2}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $name, $detail }


function Texts { @(Find-All ([Windows.Automation.AutomationElement]::ControlTypeProperty) ([Windows.Automation.ControlType]::Text) | ForEach-Object { $_.Current.Name }) }
function Open-Widgets { Open-Island; Click-Id 'WidgetsTab'; Wait 3500 }

'--- System readings'
[M]::SetCursorPos(200, 800) | Out-Null
Start-Island 'island-widgets' @{ Version = 1; MediaEnabled = $false; NotificationsEnabled = $false; Widgets = @{ Items = @(
    @{ Kind = 'Date' }, @{ Kind = 'Clock' }, @{ Kind = 'Battery' }, @{ Kind = 'Cpu' },
    @{ Kind = 'Memory'; Expanded = $true }, @{ Kind = 'Gpu'; Expanded = $true }, @{ Kind = 'Network' }) } }
try {
    Wait 1500
    Check 'the idle pill shows the time' ([bool]((Texts) -match '^\d{1,2}:\d{2}')) ((Texts) -join ' ')
    Check 'nothing sampled while closed' (-not ((Get-Log) -match 'widgets sampling=True'))
    Open-Widgets
    $texts = Texts
    Snap 'widgets'
    "      seen: $($texts -join ' | ')"
    $os = Get-CimInstance Win32_OperatingSystem
    $total = '{0:0.0} GB' -f ($os.TotalVisibleMemorySize / 1MB)
    Add-Type -AssemblyName System.Windows.Forms
    $battery = [Windows.Forms.SystemInformation]::PowerStatus
    $level = '{0}%' -f [int]($battery.BatteryLifePercent * 100)
    Check 'battery matches Windows' (($texts -join '|') -match "Battery\|$level\|") $level
    Check 'network shows speeds' ([bool]($texts -match '/s  ↑ ')) ($texts -match '/s')
    Check 'CPU shows a percentage' (($texts -join '|') -match 'CPU\|\d+%')
    Check 'memory total matches Windows' ([bool]($texts -match [regex]::Escape($total))) $total
    foreach ($gpu in Get-CimInstance Win32_VideoController) { Check "lists $($gpu.Name)" ([bool]($texts -match [regex]::Escape($gpu.Name))) }
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 2000
    Check 'sampling stops when closed' ((Get-Log | Select-String 'widgets sampling=' | Select-Object -Last 1) -match 'False')
    Check 'no errors logged' (-not ((Get-Log) -match '\[(Error|Critical)\]|Unhandled|readings failed'))
}
finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue; Wait 800 }


'--- Configuration and weather'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class T {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
}
'@
$saved = { (Get-Content (Join-Path $data 'settings.json') -Raw | ConvertFrom-Json).Widgets }
$items = @(
    @{ Kind = 'Weather'; Enabled = $true; Expanded = $true },
    @{ Kind = 'Clock'; Enabled = $true },
    @{ Kind = 'Network'; Enabled = $true; Expanded = $true },
    @{ Kind = 'Battery'; Enabled = $false }, @{ Kind = 'Date'; Enabled = $false }, @{ Kind = 'Gpu'; Enabled = $false })
[M]::SetCursorPos(200, 800) | Out-Null
Start-Island 'island-widgets2' @{ Version = 1; MediaEnabled = $false; NotificationsEnabled = $false; Widgets = @{
    Items = $items; MonitoringEnabled = $false; ClockFormat = 'Hours12'; Seconds = $true; ClockInPill = $false; SpeedUnit = 'Megabytes'
    Place = @{ Name = 'Oslo'; Country = 'Norway'; Latitude = 59.91; Longitude = 10.75 } } }
try {
    Wait 1500
    Check 'no time on the pill when turned off' (-not ((Texts) -match '^\d{1,2}:\d{2}'))
    Open-Widgets; Wait 3000
    $texts = @(Texts); Snap 'widgets-configured'
    $all = $texts -join '|'
    "      seen: $all"
    Check 'chosen order' ($all -match 'Weather.*\|\d{1,2}:\d\d[^|]*\|.*NET\|')
    Check 'disabled and monitored widgets are gone' (-not ($all -match '\|(CPU|RAM|Battery)\||GeForce|Radeon'))
    Check '12-hour time with seconds' ([bool]($texts -match '^\d{1,2}:\d{2}:\d{2} (AM|PM|am|pm)$'))
    Check 'speeds in MB/s' ($all -match 'MB/s')
    Check 'weather shows a temperature and its source' ($all -match '-?\d+.[CF]\|' -and $all -match 'Open-Meteo')
    Check 'weather is cached' (Test-Path (Join-Path $data 'weather.json'))
    Check 'city is not logged' (-not ((Get-Log) -match 'Oslo|59\.91'))
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 1500

    [T]::PostMessage([T]::FindWindow('STATIC', 'IslandTray'), 0x8001, [IntPtr]::Zero, [IntPtr]0x400) | Out-Null; Wait 2500
    $toggle = (Get-Ui 'ClockInPill').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
    $toggle.Toggle(); Wait 1200
    Check 'the pill clock setting is saved' ((& $saved).ClockInPill -eq $true)
    Check 'the order is kept by the settings window' ((& $saved).Items[0].Kind -eq 'Weather')
    $down = @(Find-All ([Windows.Automation.AutomationElement]::NameProperty) 'Move down Weather')[0]
    $down.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Wait 1200
    Check 'a widget moves down' ((& $saved).Items[1].Kind -eq 'Weather') ((& $saved).Items.Kind -join ',')
    $restore = Get-Ui 'RestoreWidgets'
    $restore.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Wait 1200
    Check 'restore returns to the default widgets' ($null -eq (& $saved).Items)
    (Get-Ui 'City').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Bergen')
    (Get-Ui 'Find').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Wait 4000
    Check 'a city search offers matches' ([bool](Get-Ui 'Places'))
    Check 'no errors logged' (-not ((Get-Log) -match '\[(Error|Critical)\]|Unhandled|readings failed| Error '))
}
finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue; Wait 800 }

'--- A damaged settings file'
Start-Island 'island-widgets3' $null
Stop-Process -Id $app.Id; Wait 800
Set-Content (Join-Path $data 'settings.json') '{ "Version": 1, "Widgets": { nonsense' -Encoding utf8
Remove-Item (Join-Path $data 'logs') -Recurse -Force
$script:app = Start-Process $exe -ArgumentList '--data-dir', "`"$data`"" -PassThru; Wait 4000
Check 'starts with defaults and keeps the damaged file' (-not $app.HasExited -and (Test-Path (Join-Path $data 'settings.json.bad')))
Stop-Process -Id $app.Id -ErrorAction SilentlyContinue

"$script:failures failed"
exit $script:failures
