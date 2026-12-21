<#
.SYNOPSIS
  Checks media and notification behaviour of the built island on the real desktop.
.DESCRIPTION
  Publishes real Windows media sessions with scripts/media-test-player and feeds made-up notifications
  through --test-notifications. Stop any music first, and leave the keyboard and mouse alone.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [string]$Player = (Join-Path $PSScriptRoot 'media-test-player\bin\Release\net10.0-windows10.0.26100.0\Player.exe'),
    [string]$OutDir = (Join-Path $env:TEMP 'island-media')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class M {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  public static uint Owner(int x, int y) { uint p; GetWindowThreadProcessId(WindowFromPoint(new POINT { X = x, Y = y }), out p); return p; }
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
}
'@
[M]::SetProcessDPIAware() | Out-Null

$script:failures = 0
function Assert-That($name, [bool]$ok, $detail = '') {
    if (-not $ok) { $script:failures++ }
    '{0}  {1} {2}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $name, $detail
}
function Wait-For([scriptblock]$test, $ms = 5000) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $ms) { if (& $test) { return $true }; Start-Sleep -Milliseconds 100 }
    [bool](& $test)
}
function Get-Element($id) {
    $by = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id
    $script:root.FindFirst([Windows.Automation.TreeScope]::Descendants, $by)
}
function Get-Name($id) { $e = Get-Element $id; if ($e) { $e.Current.Name } else { '' } }
function Get-Float { [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Island notification')) }
function Float-Element($id) { $w = Get-Float; if ($w) { $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id)) } }
function Float-Name($id) { $e = Float-Element $id; if ($e) { $e.Current.Name } else { '' } }
function Float-Shown { $w = Get-Float; [bool]($w -and -not $w.Current.IsOffscreen -and $w.Current.BoundingRectangle.Width -gt 0) }
function Invoke-Element($id) { (Get-Element $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Send-Keys([byte[]]$keys) {
    foreach ($k in $keys) { [M]::keybd_event($k, 0, 0, [IntPtr]::Zero) }
    [array]::Reverse($keys)
    foreach ($k in $keys) { [M]::keybd_event($k, 0, 2, [IntPtr]::Zero) }
}
function Get-Log { if (Test-Path $log) { Get-Content $log -Raw } else { '' } }
function Get-Count($pattern) { ([regex]::Matches((Get-Log), $pattern)).Count }
function Get-Expanded { $m = [regex]::Matches((Get-Log), ' expanded=(\w+)'); if ($m.Count) { $m[$m.Count - 1].Groups[1].Value -eq 'True' } else { $false } }
function Save-Shot($name) {
    Start-Sleep -Milliseconds 700
    $r = New-Object M+RECT; [M]::GetWindowRect($script:hwnd, [ref]$r) | Out-Null
    $bmp = New-Object Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $OutDir "$name.png")); $g.Dispose(); $bmp.Dispose()
}
function Start-Player($id, $art) {
    $file = Join-Path $OutDir "$id.log"; Remove-Item $file -ErrorAction SilentlyContinue
    $info = New-Object Diagnostics.ProcessStartInfo $Player, $(if ($art) { "$id `"$art`"" } else { $id })
    $info.UseShellExecute = $false; $info.RedirectStandardInput = $true; $info.RedirectStandardOutput = $true; $info.CreateNoWindow = $true
    $info.EnvironmentVariables['PLAYER_LOG'] = $file
    $p = [Diagnostics.Process]::Start($info)
    $script:players += $p
    if (-not (Wait-For { (Test-Path $file) -and (Get-Content $file -Raw) -match 'ready' } 15000)) { throw "player $id did not start" }
    $p.StandardInput.WriteLine() # absorbs the byte-order mark PowerShell 5.1 puts on the first line
    [pscustomobject]@{ Process = $p; Log = $file }
}
function Send-Player($p, $line) { $p.Process.StandardInput.WriteLine($line); $p.Process.StandardInput.Flush() }
function Get-Heard($p, $pattern) { ([regex]::Matches((Get-Content $p.Log -Raw), $pattern)).Count }
function Stop-Player($p) { Send-Player $p 'quit'; if (-not $p.Process.WaitForExit(3000)) { $p.Process.Kill() } }
function Add-Note($line) {
    $file = Join-Path $data 'test-notifications.txt'
    foreach ($try in 1..40) { try { [IO.File]::AppendAllText($file, "$line`n"); return } catch { Start-Sleep -Milliseconds 50 } }
    throw "could not write $file"
}
function Measure-Cpu($seconds) {
    $app.Refresh(); $before = $app.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds $seconds
    $app.Refresh(); [int]($app.TotalProcessorTime.TotalMilliseconds - $before)
}
function Start-Island($settings) {
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $data | Out-Null
    $settings | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json') -Encoding utf8
    $script:app = Start-Process $Exe -ArgumentList '--data-dir', "`"$data`"", '--test-notifications' -PassThru
    if (-not (Wait-For { (Get-Log) -match 'shown hwnd=(\d+)' } 15000)) { throw 'island did not start' }
    $script:hwnd = [IntPtr][long]([regex]::Match((Get-Log), 'shown hwnd=(\d+)').Groups[1].Value)
    $script:root = [Windows.Automation.AutomationElement]::FromHandle($script:hwnd)
    Start-Sleep -Milliseconds 800
}
function Stop-Island {
    if ($app -and -not $app.HasExited) { $app.Kill(); $app.WaitForExit() }
}
function Open-Island { if (-not (Get-Expanded)) { Send-Keys 0x11, 0x12, 0x49; Wait-For { Get-Expanded } | Out-Null }; Start-Sleep -Milliseconds 500 }
function Close-Island { if (Get-Expanded) { Send-Keys 0x11, 0x12, 0x49; Wait-For { -not (Get-Expanded) } | Out-Null }; Start-Sleep -Milliseconds 500 }

if (-not (Test-Path $Exe)) { throw "Build first: $Exe not found" }
if (-not (Test-Path $Player)) { throw 'Build first: dotnet build scripts/media-test-player -c Release' }
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'Quit the running island first.' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$data = Join-Path $OutDir 'data'
$log = Join-Path $data 'logs\island.log'
$art = Join-Path $OutDir 'art.png'
$bmp = New-Object Drawing.Bitmap 300, 300
$g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::OrangeRed); $g.FillEllipse([Drawing.Brushes]::Gold, 60, 60, 180, 180)
$bmp.Save($art); $g.Dispose(); $bmp.Dispose()
$screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$script:players = @()
$app = $null
try {
    [M]::SetCursorPos([int]($screen.Width / 2), [int]($screen.Height * 0.75)) | Out-Null

    '--- no media'
    Start-Island @{ NotificationSeconds = 3 }
    Open-Island
    Assert-That 'idle content without media' ([bool](Get-Element 'QuitButton')) 
    Close-Island

    '--- one session'
    $a = Start-Player 'TestPlayerA' $art
    Assert-That 'session detected with artwork' (Wait-For { (Get-Log) -match 'media source=TestPlayerA state=Playing artwork=True' }) 
    Assert-That 'auto expand is off by default' (-not (Get-Expanded))
    Save-Shot 'collapsed-playing'
    Assert-That 'playing media leaves the closed island invisible' ([M]::Owner([int]($screen.Width / 2), 30) -ne $app.Id)
    $cpu = Measure-Cpu 10
    Assert-That 'collapsed and playing is light' ($cpu -lt 1000) "(${cpu} ms CPU in 10 s)"
    Open-Island
    Assert-That 'title shown' ((Get-Name 'TitleText') -like 'TestPlayerA track 1*')
    Assert-That 'artist shown' ((Get-Name 'ArtistText') -eq 'Artist 1')
    $first = Get-Name 'ElapsedText'; Start-Sleep -Milliseconds 2200
    Assert-That 'progress advances' ((Get-Name 'ElapsedText') -ne $first) "($first -> $(Get-Name 'ElapsedText'))"
    Assert-That 'button offers Pause' ((Get-Name 'PlayPause') -eq 'Pause')
    Save-Shot 'expanded-playing'

    '--- controls'
    Invoke-Element 'PlayPause'
    Assert-That 'pause reaches the player' (Wait-For { (Get-Heard $a 'button Pause') -eq 1 })
    Assert-That 'UI follows the paused state' (Wait-For { (Get-Name 'PlayPause') -eq 'Play' })
    $first = Get-Name 'ElapsedText'; Start-Sleep -Milliseconds 1500
    Assert-That 'progress holds while paused' ((Get-Name 'ElapsedText') -eq $first)
    Invoke-Element 'PlayPause'
    Assert-That 'play reaches the player' (Wait-For { (Get-Heard $a 'button Play\b') -eq 1 })
    Assert-That 'UI follows the playing state' (Wait-For { (Get-Name 'PlayPause') -eq 'Pause' })
    Invoke-Element 'Next'
    Assert-That 'next changes the track' (Wait-For { (Get-Name 'TitleText') -like '*track 2 *' })
    Invoke-Element 'Previous'
    Assert-That 'previous changes it back' (Wait-For { (Get-Name 'TitleText') -like '*track 1 *' })
    (Get-Element 'Seek').GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).SetValue(120)
    Assert-That 'seek reaches the player' (Wait-For { (Get-Heard $a 'seek 1(19|20|21)\b') -ge 1 })
    Assert-That 'UI shows the new position' (Wait-For { (Get-Name 'ElapsedText') -like '2:0*' })
    foreach ($i in 1..8) { Invoke-Element 'Next' }
    Start-Sleep -Seconds 2
    $heard = Get-Heard $a 'button Next'
    Assert-That 'rapid presses are delivered without errors' ($heard -ge 2 -and -not $app.HasExited) "($heard Next received)"
    Assert-That 'UI matches the player after the burst' ((Get-Name 'TitleText') -like "*track $(1 + $heard - 1) *")

    '--- missing data'
    # Windows announces nothing for metadata that is only cleared, so change the state along with it.
    Send-Player $a 'blank'; Send-Player $a 'pause'
    Assert-That 'missing title has a fallback' (Wait-For { (Get-Name 'TitleText') -eq 'Unknown title' })
    Save-Shot 'expanded-blank'
    Send-Player $a 'track 7'; Send-Player $a 'play'
    Wait-For { (Get-Name 'TitleText') -like '*track 7 *' } | Out-Null

    '--- notifications over media'
    Close-Island
    $opened = Get-Count ' expanded=True'
    Add-Note 'add|1|Mail|Hello there|This is the body of a made-up notification.'
    Assert-That 'a notification floats with app and title' (Wait-For { (Float-Name 'AppText') -eq 'Mail' -and (Float-Name 'TitleText') -eq 'Hello there' })
    Assert-That 'and does not open the island' ((Get-Count ' expanded=True') -eq $opened)
    Assert-That 'it dismisses itself' (Wait-For { -not (Float-Shown) } 8000)
    Open-Island
    Assert-That 'media is back' ((Get-Name 'TitleText') -like '*track 7 *')
    Close-Island

    foreach ($i in 2..9) { Add-Note "add|$i|App$i|Title $i|Body" }
    Assert-That 'a burst shows one pill' (Wait-For { (Float-Name 'AppText') -eq 'App2' })
    (Float-Element 'Dismiss').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Assert-That 'dismiss shows the newest waiting ones in order' (Wait-For { (Float-Name 'AppText') -eq 'App5' }) "($(Float-Name 'AppText'))"
    foreach ($i in 5..9) { if (Float-Element 'Dismiss') { (Float-Element 'Dismiss').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 250 } }
    Assert-That 'after the last one the pill goes' (Wait-For { -not (Float-Shown) })
    Add-Note 'add|20||'
    Assert-That 'missing details have fallbacks' (Wait-For { (Float-Name 'AppText') -eq 'Notification' -and (Float-Name 'TitleText') -eq 'Notification' })
    Add-Note 'remove|20'
    Assert-That 'removal elsewhere removes the pill' (Wait-For { -not (Float-Shown) })
    Assert-That 'no notification text in the log' ((Get-Log) -notmatch 'Hello there|made-up|Title 2')

    '--- several applications'
    Send-Player $a 'pause'
    $b = Start-Player 'TestPlayerB' $null
    Assert-That 'the playing app is followed' (Wait-For { (Get-Log) -match 'media source=TestPlayerB state=Playing' })
    Open-Island
    Assert-That 'its track is shown' (Wait-For { (Get-Name 'TitleText') -like 'TestPlayerB*' })
    Save-Shot 'expanded-no-art'
    Stop-Player $b
    Assert-That 'closing it returns to the other' (Wait-For { (Get-Name 'TitleText') -like 'TestPlayerA*' })
    Stop-Player $a
    Assert-That 'closing the last one returns to idle' (Wait-For { Get-Element 'QuitButton' })
    Close-Island

    $cpu = Measure-Cpu 10
    Assert-That 'idle is quiet' ($cpu -lt 100) "(${cpu} ms CPU in 10 s)"
    $app.Refresh()
    "info  private memory $([int]($app.PrivateMemorySize64 / 1MB)) MB"
    Invoke-Element 'QuitButton'
    Assert-That 'quit exits cleanly' ($app.WaitForExit(5000) -and $app.ExitCode -eq 0)
    Assert-That 'no errors logged' ((Get-Log) -notmatch ' (Error|Warning|Critical) ')
    Copy-Item $log (Join-Path $OutDir 'first-run.log') -Force

    '--- settings'
    $a = Start-Player 'TestPlayerA' $art
    Start-Island @{ MediaEnabled = $false; NotificationsEnabled = $false }
    Add-Note 'add|1|Mail|t|b'
    Start-Sleep -Seconds 2
    Assert-That 'media off reads nothing' ((Get-Log) -notmatch 'media source=')
    Assert-That 'notifications off never opens' (-not (Get-Expanded))
    Stop-Island
    Start-Island @{ MediaAutoExpand = $true; MediaDisplay = 'PlayingOnly' }
    Assert-That 'auto expand opens for the track' (Wait-For { (Get-Log) -match ' expanded=True' })
    Assert-That 'and closes again' (Wait-For { -not (Get-Expanded) } 7000)
    Send-Player $a 'pause'
    Open-Island
    Assert-That 'paused media hidden when set to playing only' (Wait-For { Get-Element 'QuitButton' })
    Close-Island
    $before = Get-Count ' expanded=True'
    Add-Note 'add|1|Mail|Compact|b'
    Start-Sleep -Seconds 1
    Assert-That 'notifications do not open the island' ((Get-Count ' expanded=True') -eq $before)
    Stop-Island
    Start-Island @{ NotificationPreviews = $false }
    Add-Note 'add|1|Mail|Secret|Very secret'
    Assert-That 'previews off hides title and text' (Wait-For { (Float-Name 'TitleText') -eq 'New notification' -and (Float-Name 'BodyText') -eq '' })
}
finally {
    Stop-Island
    foreach ($p in $script:players) { if (-not $p.HasExited) { $p.Kill() } }
}
"--- $script:failures failed. Screenshots in $OutDir"
exit $script:failures
