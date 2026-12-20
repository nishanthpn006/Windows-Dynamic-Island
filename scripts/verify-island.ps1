<#
.SYNOPSIS
  Runs the built island and checks it on the real desktop.
.DESCRIPTION
  Stop any music first: between restoring the defaults and switching media off again, it can replace
  what the script expects to click.
  Takes about two minutes. It moves the mouse pointer and shows a magenta test window at the top of
  the primary display, so do not use the mouse while it runs. Screenshots are limited to the
  island's own window area and saved in -OutDir.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [string]$OutDir = (Join-Path $env:TEMP 'island-verify'),
    [int]$FastExits = 10,
    [ValidateSet('Pill', 'Notch')][string]$Mode = 'Pill',
    [ValidateSet('Black', 'Graphite')][string]$Theme = 'Black',
    [switch]$ReduceMotion,
    [int]$HorizontalOffset = 0,
    [string]$MonitorId = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class U {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string n);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint p, out RECT r, uint w);
}
'@
[U]::SetProcessDPIAware() | Out-Null

$script:failures = 0
function Assert-That($name, [bool]$ok, $detail = '') {
    if (-not $ok) { $script:failures++ }
    '{0}  {1} {2}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $name, $detail
}
function Wait-Pumping($ms) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15 }
}
function Get-WorkArea { $r = New-Object U+RECT; [U]::SystemParametersInfo(0x30, 0, [ref]$r, 0) | Out-Null; "$($r.L),$($r.T),$($r.R),$($r.B)" }
function Get-Log { if (Test-Path $log) { Get-Content $log -Raw } else { '' } }
function Get-Count($pattern) { ([regex]::Matches((Get-Log), $pattern)).Count }
function Move-Pointer($x, $y) {
    [U]::SetCursorPos($x, $y) | Out-Null
    foreach ($i in 1..6) { [U]::mouse_event(1, $(if ($i % 2) { 3 } else { -3 }), 0, 0, [IntPtr]::Zero); Wait-Pumping 30 }
}
function Send-Keys([byte[]]$keys) {
    foreach ($k in $keys) { [U]::keybd_event($k, 0, 0, [IntPtr]::Zero) }
    [array]::Reverse($keys)
    foreach ($k in $keys) { [U]::keybd_event($k, 0, 2, [IntPtr]::Zero) }
}
function Invoke-Click { [U]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [U]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero) }
function Get-LastState { $m = [regex]::Matches((Get-Log), 'state=(\w+)'); if ($m.Count) { $m[$m.Count - 1].Groups[1].Value } }
function Test-OnTop { ([U]::GetWindowLong($h, -20) -band 8) -ne 0 }
function Get-Owner($x, $y) {
    $pt = New-Object U+POINT; $pt.X = $x; $pt.Y = $y
    $owner = 0; [U]::GetWindowThreadProcessId([U]::WindowFromPoint($pt), [ref]$owner) | Out-Null
    $owner
}

if (-not (Test-Path $Exe)) { throw "Build first: $Exe not found" }
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'Quit the running island first.' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$data = Join-Path $OutDir 'data'
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
$log = Join-Path $data 'logs\island.log'
New-Item -ItemType Directory -Force $data | Out-Null
# Media and notifications are covered by verify-media.ps1; off here so nothing real changes what these checks see.
$settings = @{ Mode = $Mode; Theme = $Theme; ReduceMotion = [bool]$ReduceMotion; HorizontalOffset = $HorizontalOffset; MediaEnabled = $false; NotificationsEnabled = $false }
if ($MonitorId) { $settings.MonitorId = $MonitorId }
$settings | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json') -Encoding utf8
$fill = if ($Theme -eq 'Graphite') { '28,28,30' } else { '0,0,0' }
# The black theme shades from #080808 to #050505, so a near match is asked for.
function Test-Fill($rgb) { $want = $fill -split ','; $i = 0; -not ($rgb -split ',' | Where-Object { [math]::Abs([int]$_ - [int]$want[$i++]) -gt 9 }) }
$gap = if ($Mode -eq 'Notch') { 0 } else { 8 }
"--- mode=$Mode theme=$Theme reduceMotion=$ReduceMotion"
$appArgs = @('--data-dir', "`"$data`"")

$screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$old = New-Object U+POINT; [U]::GetCursorPos([ref]$old) | Out-Null
$away = @([int]($screen.Width / 2), [int]($screen.Height / 2))
$back = New-Object Windows.Forms.Form
$back.FormBorderStyle = 'None'; $back.StartPosition = 'Manual'; $back.ShowInTaskbar = $false; $back.TopMost = $true
$back.BackColor = [Drawing.Color]::Magenta
$back.Bounds = New-Object Drawing.Rectangle ([int](($screen.Width - 900) / 2)), 0, 900, 360
$app = $null
try {
    [U]::SetCursorPos($away[0], $away[1]) | Out-Null
    $workArea = Get-WorkArea
    $back.Show(); Wait-Pumping 500
    $focus = [U]::GetForegroundWindow()
    $app = Start-Process $Exe -ArgumentList $appArgs -PassThru
    $null = $app.Handle   # keeps the exit code readable

    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt 20000 -and (Get-Log) -notmatch 'shown hwnd=') { Wait-Pumping 100 }
    Assert-That 'starts and logs its window' ((Get-Log) -match 'shown hwnd=(\d+)') "($($sw.ElapsedMilliseconds) ms)"
    $h = [IntPtr][long]$Matches[1]
    Wait-Pumping 2000

    $scale = [U]::GetDpiForWindow($h) / 96.0
    $r = New-Object U+RECT; [U]::GetWindowRect($h, [ref]$r) | Out-Null
    $cx = [int](($r.L + $r.R) / 2)
    function Px($dip) { [int][math]::Round($dip * $scale) }
    Assert-That 'placed at the top, offset from centre as set' (($r.T -eq 0) -and [math]::Abs($cx - $screen.Width / 2 - $HorizontalOffset * $scale) -le 1) "($($r.L),$($r.T) at scale $scale)"
    Assert-That 'did not take focus' ([U]::GetForegroundWindow() -ne $h)
    Assert-That 'is topmost after starting' (Test-OnTop)

    $bmp = New-Object Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $g.Dispose()
    $bmp.Save((Join-Path $OutDir 'collapsed.png'))
    $mid = [int]($bmp.Width / 2)
    function Get-Rgb($x, $y) { $c = $bmp.GetPixel($x, $y); "$($c.R),$($c.G),$($c.B)" }
    Assert-That 'settings were loaded' ((Get-Log) -match "settings mode=$Mode theme=$Theme")
    $drawn = @(foreach ($x in -90, -45, 0, 45, 90) { foreach ($y in 1, 10, 26, 40) {
                if ((Get-Rgb ($mid + (Px $x)) (Px $y)) -ne '255,0,255') { "$x,$y" } } })
    Assert-That 'the idle island is completely invisible' ($drawn.Count -eq 0) "($($drawn -join ' '))"
    $bmp.Dispose()
    Assert-That 'and clicks pass through where it waits' ((Get-Owner $cx (Px 26)) -ne $app.Id)

    Move-Pointer $cx 1; Wait-Pumping 900
    Assert-That 'the screen edge opens it' ((Get-LastState) -eq 'Expanded') "($(Get-LastState))"
    $bmp = New-Object Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $g.Dispose()
    $bmp.Save((Join-Path $OutDir 'expanded.png'))
    Assert-That 'the open island has the theme colour' (Test-Fill (Get-Rgb ($mid - (Px 200)) (Px ($gap + 100)))) "($(Get-Rgb ($mid - (Px 200)) (Px ($gap + 100))))"
    if ($Mode -eq 'Notch') {
        $seam = @(-200, -120, 0, 120, 200 | Where-Object { -not (Test-Fill (Get-Rgb ($mid + (Px $_)) 0)) })
        Assert-That 'notch touches the top edge with no seam' ($seam.Count -eq 0)
        Assert-That 'top corner is square' (Test-Fill (Get-Rgb ($mid - (Px 226)) (Px 1)))
    } else {
        Assert-That 'gap above the island is transparent' ((Get-Rgb $mid (Px 3)) -eq '255,0,255')
        Assert-That 'top corner is rounded' ((Get-Rgb ($mid - (Px 229)) (Px 9)) -eq '255,0,255')
    }
    Assert-That 'bottom corner is rounded' ((Get-Rgb ($mid - (Px 229)) (Px ($gap + 195))) -eq '255,0,255')
    $bmp.Dispose()
    Assert-That 'open island receives the pointer' ((Get-Owner $cx (Px 26)) -eq $app.Id)
    Assert-That 'beside the island passes through' ((Get-Owner ($r.L + 4) (Px 26)) -ne $app.Id)
    Assert-That 'below the island passes through' ((Get-Owner $cx (Px ($gap + 215))) -ne $app.Id)
    [U]::SetCursorPos($away[0], $away[1]) | Out-Null; Wait-Pumping 1200
    Assert-That 'it disappears again' ((Get-Owner $cx (Px 26)) -ne $app.Id -and (Get-LastState) -eq 'Collapsed')

    $expandedOk = 0; $collapsedOk = 0
    foreach ($i in 1..$FastExits) {
        $opened = Get-Count 'expanded=True'; $closed = Get-Count 'expanded=False'
        Move-Pointer $cx (Px 26); Wait-Pumping 600
        if ((Get-Count 'expanded=True') -gt $opened) { $expandedOk++ }
        [U]::SetCursorPos($away[0], $away[1]) | Out-Null   # one jump, no movement afterwards
        Wait-Pumping 1200
        if ((Get-Count 'expanded=False') -gt $closed) { $collapsedOk++ }
    }
    Assert-That 'hover expands every time' ($expandedOk -eq $FastExits) "($expandedOk/$FastExits)"
    Assert-That 'a single fast jump away collapses every time' ($collapsedOk -eq $FastExits) "($collapsedOk/$FastExits)"

    $gaps = [regex]::Matches((Get-Log), 'animation to 1: .*longest gap ([\d.]+) ms')
    $first = if ($gaps.Count) { [double]$gaps[0].Groups[1].Value } else { 999 }
    Assert-That 'first opening has no frame gap over 33 ms' ($first -le 33) "($first ms)"

    Move-Pointer $cx (Px 26); Wait-Pumping 900
    Move-Pointer $cx (Px (52 + $gap)); Invoke-Click; Wait-Pumping 300
    [U]::SetCursorPos($away[0], $away[1]) | Out-Null; Wait-Pumping 1200
    Assert-That 'a click pins the island open' ((Get-LastState) -eq 'Pinned') "($(Get-LastState))"
    Move-Pointer $cx (Px (52 + $gap)); Invoke-Click; Wait-Pumping 300
    [U]::SetCursorPos($away[0], $away[1]) | Out-Null; Wait-Pumping 1200
    Assert-That 'a second click unpins and it closes' ((Get-LastState) -eq 'Collapsed') "($(Get-LastState))"

    # Focus returns to this window below; left topmost it would then cover the island.
    $back.TopMost = $false; Wait-Pumping 300
    $keyboardFrom = [U]::GetForegroundWindow()
    Send-Keys 0x11, 0x12, 0x49; Wait-Pumping 900
    Assert-That 'Ctrl+Alt+I opens and takes the keyboard' ((Get-LastState) -eq 'Pinned' -and [U]::GetForegroundWindow() -eq $h)
    Send-Keys 0x09; Wait-Pumping 200
    Send-Keys 0x1B; Wait-Pumping 900
    Assert-That 'Esc closes and returns the keyboard' ((Get-LastState) -eq 'Collapsed' -and [U]::GetForegroundWindow() -eq $keyboardFrom)
    Send-Keys 0x11, 0x12, 0x49; Wait-Pumping 900
    Send-Keys 0x11, 0x12, 0x49; Wait-Pumping 900
    Assert-That 'Ctrl+Alt+I closes again' ((Get-LastState) -eq 'Collapsed' -and [U]::GetForegroundWindow() -eq $keyboardFrom)
    Assert-That 'does not take focus again on hover' ([U]::GetForegroundWindow() -ne $h)

    Move-Pointer $cx (Px 26); Wait-Pumping 1100
    Assert-That 'hover still works after keyboard use' ((Get-LastState) -in 'Expanded', 'ClosePending') "($(Get-LastState))"
    [U]::SetCursorPos($away[0], $away[1]) | Out-Null; Wait-Pumping 1200

    # Stand-ins for a resolution change and a resume; bursts must be handled once.
    foreach ($case in @(@('display change', 0x7E, 32), @('resume', 0x218, 0x12))) {
        $placed = Get-Count 'positioned '
        foreach ($i in 1..3) { [U]::PostMessage($h, $case[1], [IntPtr]$case[2], [IntPtr]::Zero) | Out-Null }
        Wait-Pumping 800
        Assert-That "repositions once after a $($case[0])" ((Get-Count 'positioned ') -eq $placed + 1) "($((Get-Count 'positioned ') - $placed))"
    }

    # A borderless window over the whole monitor hides the island; a maximised ordinary one does not.
    foreach ($case in @(@('None', $true), @('Sizable', $false))) {
        $other = New-Object Windows.Forms.Form
        $other.FormBorderStyle = $case[0]; $other.StartPosition = 'Manual'; $other.Bounds = $screen
        if ($case[0] -eq 'Sizable') { $other.WindowState = 'Maximized' }
        $other.Show(); Wait-Pumping 300
        Move-Pointer $away[0] $away[1]; Invoke-Click; Wait-Pumping 800
        $visible = [U]::IsWindowVisible($h)
        $name = if ($case[1]) { 'hides over a fullscreen window' } else { 'stays over a maximised window' }
        Assert-That $name ($visible -ne $case[1]) "(visible=$visible)"
        if (-not $case[1]) {
            Move-Pointer $cx (Px 26); Wait-Pumping 600
            Assert-That 'is drawn above the maximised window' ((Get-Owner $cx (Px 26)) -eq $app.Id)
            [U]::SetCursorPos($away[0], $away[1]) | Out-Null; Wait-Pumping 1200
        }
        $other.Close(); Wait-Pumping 800
        Assert-That "is visible after closing it" ([U]::IsWindowVisible($h))
        Assert-That 'and still topmost' (Test-OnTop)
    }

    # Switching between ordinary windows, each taking the foreground in turn.
    $others = foreach ($i in 1..3) { $w = New-Object Windows.Forms.Form; $w.StartPosition = 'Manual'; $w.Bounds = New-Object Drawing.Rectangle 0, 0, $screen.Width, ([int]($screen.Height / 2)); $w.Show(); $w }
    Send-Keys 0x11, 0x12, 0x49; Wait-Pumping 900   # pinned open, so there is something to cover
    $covered = 0
    foreach ($i in 1..9) {
        $others[$i % 3].Activate(); Wait-Pumping 250
        if (-not (Test-OnTop) -or (Get-Owner $cx (Px 26)) -ne $app.Id) { $covered++ }
    }
    foreach ($w in $others) { $w.Close() }
    Wait-Pumping 500
    Assert-That 'stays above windows as they are switched' ($covered -eq 0) "($covered/9 covered)"
    Send-Keys 0x11, 0x12, 0x49; Wait-Pumping 900
    # Whatever clears the topmost flag, switching windows must bring the island back.
    [U]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x13) | Out-Null
    $demoted = -not (Test-OnTop)
    $next = New-Object Windows.Forms.Form; $next.Show(); $next.Activate(); Wait-Pumping 800
    Assert-That 'takes its place back after losing it' ($demoted -and (Test-OnTop))
    $next.Close(); Wait-Pumping 500

    # The tray: these post what the shell would send for the icon.
    Assert-That 'adds its tray icon' ((Get-Log) -match 'tray icon added=True')
    $tray = [U]::FindWindow('STATIC', 'IslandTray')
    $added = Get-Count 'tray icon added=True'
    [U]::PostMessage($tray, [U]::RegisterWindowMessage('TaskbarCreated'), [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Wait-Pumping 800
    Assert-That 'adds it again after an Explorer restart message' ((Get-Count 'tray icon added=True') -eq $added + 1)

    foreach ($i in 1..2) { [U]::PostMessage($tray, 0x8001, [IntPtr]::Zero, [IntPtr]0x400) | Out-Null; Wait-Pumping 1500 }
    Assert-That 'opens one settings window' ((Get-Count 'settings opened') -eq 1)
    $mine = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $app.Id
    $name = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Island settings'
    $window = [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children', (New-Object Windows.Automation.AndCondition $mine, $name))
    Assert-That 'finds the settings window' ([bool]$window)
    function Find-Control($id) {
        $by = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id
        $window.FindFirst('Descendants', $by)
    }
    # Settings has a page per category; a control is only there while its page is open.
    $pageOf = @{ Mode = 'General'; Restore = 'General'; Theme = 'Appearance'; ReduceMotion = 'Appearance'; Monitor = 'Position'
        HorizontalOffset = 'Position'; VerticalOffset = 'Position'; HideInFullscreen = 'Position'; MediaEnabled = 'Music'; NotificationsEnabled = 'Notifications' }
    function Open-Page($name) { (Find-Control "Nav_$name").GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Wait-Pumping 600 }
    $unreachable = @('Mode', 'Theme', 'Monitor', 'HorizontalOffset', 'VerticalOffset', 'HideInFullscreen', 'ReduceMotion', 'Restore' | Where-Object {
        Open-Page $pageOf[$_]
        $c = Find-Control $_
        -not $c -or -not ($c.Current.IsKeyboardFocusable -or $c.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::IsKeyboardFocusableProperty), $true)))
    })
    Assert-That 'every setting is reachable by keyboard' ($unreachable.Count -eq 0) "($($unreachable -join ', '))"
    function Read-Saved { Get-Content (Join-Path $data 'settings.json') -Raw | ConvertFrom-Json }
    Open-Page 'Appearance'
    $was = (Read-Saved).ReduceMotion
    (Find-Control 'ReduceMotion').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Wait-Pumping 800
    Assert-That 'a change is saved at once' ((Read-Saved).ReduceMotion -ne $was)
    Open-Page 'Position'
    $moved = New-Object U+RECT
    (Find-Control 'HorizontalOffset').FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), 'InputBox')).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('40')
    Open-Page 'General'
    (Find-Control 'Restore').SetFocus(); Wait-Pumping 800
    [U]::GetWindowRect($h, [ref]$moved) | Out-Null
    Assert-That 'and applied at once' ([math]::Abs($moved.L - $r.L - (40 - $HorizontalOffset) * $scale) -le 1) "($($r.L) -> $($moved.L))"
    (Find-Control 'Restore').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Wait-Pumping 800
    $confirm = $window.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Restore'))
    $confirm.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Wait-Pumping 800
    Assert-That 'restore defaults works' ((Read-Saved).HorizontalOffset -eq 0 -and (Read-Saved).Mode -eq 'Pill')
    # Defaults switch both back on; a real track or toast would move the Quit button.
    foreach ($id in 'MediaEnabled', 'NotificationsEnabled') { Open-Page $pageOf[$id]; (Find-Control $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Wait-Pumping 500 }
    $window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close(); Wait-Pumping 1000
    Assert-That 'closing settings leaves the island running' ((Get-Count 'settings closed') -eq 1 -and -not $app.HasExited -and [U]::IsWindowVisible($h))
    Assert-That 'is topmost after the settings window' (Test-OnTop)
    # Restore defaults re-centred the island in pill mode.
    [U]::GetWindowRect($h, [ref]$r) | Out-Null
    $cx = [int](($r.L + $r.R) / 2); $gap = 8

    $second = Start-Process $Exe -ArgumentList $appArgs -PassThru
    $exited = $second.WaitForExit(15000)
    Assert-That 'a second copy exits by itself' ($exited -and -not $app.HasExited)
    if (-not $exited) { Stop-Process -Id $second.Id }

    Wait-Pumping 3000
    $app.Refresh(); $before = $app.TotalProcessorTime.TotalMilliseconds
    Start-Sleep 30
    $app.Refresh(); $idle = $app.TotalProcessorTime.TotalMilliseconds - $before
    Assert-That 'idle CPU under 50 ms in 30 s' ($idle -lt 50) "($([math]::Round($idle, 1)) ms)"
    $private = (Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($app.Id)").WorkingSetPrivate / 1MB
    "INFO  memory: $([math]::Round($private, 1)) MB private working set, $([math]::Round($app.WorkingSet64 / 1MB, 1)) MB working set"
    Assert-That 'taskbar work area unchanged' ((Get-WorkArea) -eq $workArea) "($workArea)"

    Move-Pointer $cx (Px 26); Wait-Pumping 900
    Move-Pointer $cx (Px (147 + $gap)); Wait-Pumping 200
    [U]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [U]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    # Keep pumping: closing can wait on this script's own test window.
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while (-not $app.HasExited -and $sw.ElapsedMilliseconds -lt 20000) { Wait-Pumping 100 }
    $gone = $app.HasExited
    Assert-That 'Quit closes the app without crashing' ($gone -and $app.ExitCode -eq 0) $(if ($gone) { '(exit code 0x{0:X})' -f $app.ExitCode } else { '(still running)' })
}
finally {
    if ($app -and -not $app.HasExited) { Stop-Process -Id $app.Id }
    $back.Close()
    [U]::SetCursorPos($old.X, $old.Y) | Out-Null
}
'--- animations'
(Get-Log) -split "`r?`n" | Where-Object { $_ -match 'animation to' } | ForEach-Object { $_ -replace '^.*IslandWindow: ', '' } | Select-Object -First 6
'--- errors in log'
@((Get-Log) -split "`r?`n" | Where-Object { $_ -match ' (Error|Critical) ' }).Count
"RESULT: $script:failures failed. Screenshots and log: $OutDir"
exit $script:failures
