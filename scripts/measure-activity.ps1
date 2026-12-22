<#
.SYNOPSIS
  Samples the island's CPU, memory, handles and threads over time while it does real work.
.DESCRIPTION
  Complements measure-performance.ps1. Scenarios: music (test player playing, Home tab, which holds the music player, open), lyrics
  (same, with the lyrics view open; asks LRCLIB over the network), widgets (Widgets tab open with every
  reading on, weather included), combined (music playing in the background while the Widgets tab is
  open), soak (island collapsed, music playing, a track change every 5 minutes).
  The island shows one tab at a time, so "combined" cannot show music and widgets together.
  Uses Windows' own process counters only. Every number is measured; the slope is a least-squares fit
  over the samples, so it is a trend, not a leak verdict.
  Quit any running island first. Except for soak, this moves the mouse and clicks: leave the mouse alone.
  Soak does not need the mouse after launch, but the PC must stay awake and unlocked.
.EXAMPLE
  .\measure-activity.ps1 -Scenarios music,lyrics,widgets,combined -Minutes 5
  .\measure-activity.ps1 -Scenarios soak -Minutes 120 -IntervalSeconds 60
#>
param(
    [string[]]$Scenarios = @('music', 'lyrics', 'widgets', 'combined'),
    [int]$Minutes = 5,
    [int]$IntervalSeconds = 10,
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [string]$Player = (Join-Path $PSScriptRoot 'media-test-player\bin\Release\net10.0-windows10.0.26100.0\Player.exe'),
    [string]$OutFile = (Join-Path $env:TEMP ("island-activity-{0:yyyyMMdd-HHmmss}.csv" -f (Get-Date)))
)
$ErrorActionPreference = 'Stop'
$Scenarios = @($Scenarios -split ',')
foreach ($s in $Scenarios) { if ($s -notin 'music', 'lyrics', 'widgets', 'combined', 'soak') { throw "Unknown scenario '$s'." } }
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'Quit the running island first.' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class M {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
}
'@
[void][M]::SetProcessDPIAware()
function Click($x, $y) { [M]::SetCursorPos($x, $y) | Out-Null; [M]::mouse_event(1, 1, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 250; [M]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [M]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 700 }
function Open-Island { [M]::SetCursorPos(960, 26) | Out-Null; foreach ($i in 1..6) { [M]::mouse_event(1, $(if ($i % 2) { 3 } else { -3 }), 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40 }; Start-Sleep -Milliseconds 900 }
function Get-Ui($id) {
    $mine = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $script:app.Id
    $by = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id
    foreach ($w in [Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $mine)) { $e = $w.FindFirst('Descendants', $by); if ($e) { return $e } }
}
function Click-Id($id) {
    $e = $null; foreach ($i in 1..20) { $e = Get-Ui $id; if ($e) { break }; Start-Sleep -Milliseconds 500 }
    if (-not $e) { throw "no element $id" }
    $r = $e.Current.BoundingRectangle; Click ([int]($r.X + $r.Width / 2)) ([int]($r.Y + $r.Height / 2))
}
function Snap {
    $script:app.Refresh()
    [pscustomobject]@{ Cpu = $script:app.TotalProcessorTime.TotalMilliseconds; Private = $script:app.PrivateMemorySize64 / 1MB
        Working = $script:app.WorkingSet64 / 1MB; Handles = $script:app.HandleCount; Threads = $script:app.Threads.Count }
}
function Slope($x, $y) {
    $n = $x.Count; $mx = ($x | Measure-Object -Average).Average; $my = ($y | Measure-Object -Average).Average
    $num = 0; $den = 0; for ($i = 0; $i -lt $n; $i++) { $num += ($x[$i] - $mx) * ($y[$i] - $my); $den += ($x[$i] - $mx) * ($x[$i] - $mx) }
    if ($den -eq 0) { 0 } else { $num / $den }
}
$widgets = @(@{ Kind = 'Date' }, @{ Kind = 'Clock' }, @{ Kind = 'Battery' }, @{ Kind = 'Cpu' }, @{ Kind = 'Memory'; Expanded = $true },
    @{ Kind = 'Gpu'; Expanded = $true }, @{ Kind = 'Network' }, @{ Kind = 'Weather'; Expanded = $true })
$rows = @(); $summary = @()
foreach ($scenario in $Scenarios) {
    $data = Join-Path $env:TEMP "island-activity-$scenario"
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue; New-Item $data -ItemType Directory | Out-Null
    @{ Version = 1; Widgets = @{ Items = $widgets; Seconds = $true } } | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $data 'settings.json') -Encoding utf8
    $psi = New-Object Diagnostics.ProcessStartInfo $Player; $psi.RedirectStandardInput = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $pl = $null
    $script:app = Start-Process $Exe -ArgumentList '--data-dir', "`"$data`"" -PassThru
    try {
        Start-Sleep -Seconds 15
        $pl = [Diagnostics.Process]::Start($psi); Start-Sleep -Seconds 3
        $track = 0
        $pl.StandardInput.WriteLine('song 354|Queen|Bohemian Rhapsody'); $pl.StandardInput.WriteLine('play'); Start-Sleep -Seconds 3
        if ($scenario -ne 'soak') {
            Open-Island
            Click-Id $(if ($scenario -in 'widgets', 'combined') { 'WidgetsTab' } else { 'HomeTab' })
            if ($scenario -eq 'lyrics') { Click-Id 'LyricsButton' }
            Start-Sleep -Seconds 5
        } else { [M]::SetCursorPos(200, 800) | Out-Null }
        $start = Get-Date; $prev = Snap; $prevAt = $start; $nextChange = $start.AddMinutes(5)
        $t = @(); $mem = @(); $wk = @(); $hd = @(); $th = @(); $cpu = @(); $crash = $false
        while (((Get-Date) - $start).TotalMinutes -lt $Minutes) {
            Start-Sleep -Seconds $IntervalSeconds
            if ($script:app.HasExited) { $crash = $true; break }
            $now = Get-Date; $s = Snap; $dt = ($now - $prevAt).TotalSeconds
            $pct = 100 * ($s.Cpu - $prev.Cpu) / ($dt * 1000) / [Environment]::ProcessorCount
            $elapsed = ($now - $start).TotalMinutes
            $rows += [pscustomobject]@{ Scenario = $scenario; Minute = [math]::Round($elapsed, 2); CpuPercentOfMachine = [math]::Round($pct, 3)
                PrivateMB = [math]::Round($s.Private, 1); WorkingMB = [math]::Round($s.Working, 1); Handles = $s.Handles; Threads = $s.Threads }
            $rows | Export-Csv $OutFile -NoTypeInformation  # every sample, so an interrupted run keeps its data
            $t += $elapsed; $mem += $s.Private; $wk += $s.Working; $hd += $s.Handles; $th += $s.Threads; $cpu += $pct
            $prev = $s; $prevAt = $now
            if ($scenario -eq 'soak' -and $now -ge $nextChange) {
                $track++; $pl.StandardInput.WriteLine("song 240|Soak Artist $track|Soak Track $track"); $nextChange = $now.AddMinutes(5)
            }
        }
        $summary += [pscustomobject]@{ Scenario = $scenario; Samples = $t.Count; Minutes = [math]::Round($(if ($t.Count) { $t[-1] } else { 0 }), 1)
            CpuMean = [math]::Round(($cpu | Measure-Object -Average).Average, 3); CpuMax = [math]::Round(($cpu | Measure-Object -Maximum).Maximum, 3)
            PrivateFirst = [math]::Round($mem[0], 1); PrivateLast = [math]::Round($mem[-1], 1); PrivateMax = [math]::Round(($mem | Measure-Object -Maximum).Maximum, 1)
            PrivateSlopeMBperHour = [math]::Round(60 * (Slope $t $mem), 2); WorkingLast = [math]::Round($wk[-1], 1)
            HandlesFirst = $hd[0]; HandlesLast = $hd[-1]; ThreadsFirst = $th[0]; ThreadsLast = $th[-1]; Crashed = $crash }
    } finally {
        if ($pl -and -not $pl.HasExited) { try { $pl.StandardInput.WriteLine('quit') } catch {}; Start-Sleep 1; if (-not $pl.HasExited) { $pl.Kill() } }
        if (-not $script:app.HasExited) { $script:app.CloseMainWindow() | Out-Null; if (-not $script:app.WaitForExit(8000)) { $script:app.Kill() } }
        Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
    }
}
$summary | Format-Table -AutoSize
"Samples: $OutFile"
