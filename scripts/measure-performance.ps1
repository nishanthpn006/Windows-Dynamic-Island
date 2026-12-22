<#
.SYNOPSIS
  Measures the built island's startup, idle and expanded cost, and what 100 open/close cycles leave behind.
.DESCRIPTION
  Uses only Windows' own process counters. Every figure is measured on this machine and nothing is
  estimated, except "startup", which is the time until the process's CPU use settles (it has no
  window to wait for while idle).
  Quit any running island first: only one can run, and this script starts its own with a throw-away
  data folder. It sends Ctrl+Alt+I to open and close the island, so leave the keyboard alone.
  Results are written to -OutFile as CSV and a mean and standard deviation per scenario is printed.
.EXAMPLE
  .\measure-performance.ps1 -Runs 3 -Seconds 60
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [int]$Runs = 5,
    [int]$Seconds = 60,
    [int]$Cycles = 100,
    [string]$OutFile = (Join-Path $env:TEMP ("island-perf-{0:yyyyMMdd-HHmmss}.csv" -f (Get-Date)))
)
$ErrorActionPreference = 'Stop'
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'Quit the running island first.' }
Add-Type @'
using System.Runtime.InteropServices;
public static class Keys { [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, int f, int e); }
'@
function Toggle {
    foreach ($k in 0x11, 0x12, 0x49) { [Keys]::keybd_event($k, 0, 0, 0) }
    foreach ($k in 0x49, 0x12, 0x11) { [Keys]::keybd_event($k, 0, 2, 0) }
}
function Snap($p) {
    $p.Refresh()
    [pscustomobject]@{ Cpu = $p.TotalProcessorTime.TotalMilliseconds; Private = $p.PrivateMemorySize64 / 1MB
        Working = $p.WorkingSet64 / 1MB; Handles = $p.HandleCount; Threads = $p.Threads.Count }
}
$rows = @()
function Add-Row($scenario, $run, $value, $unit) {
    $script:rows += [pscustomobject]@{ Scenario = $scenario; Run = $run; Value = [math]::Round($value, 2); Unit = $unit }
}
# Samples a process for $Seconds after any settling, returning CPU ms used and the last memory readings.
function Sample($p, $name, $run) {
    $a = Snap $p; Start-Sleep -Seconds $Seconds; $b = Snap $p
    Add-Row "$name cpu" $run ($b.Cpu - $a.Cpu) "ms per ${Seconds}s"
    Add-Row "$name private" $run $b.Private 'MB'
    Add-Row "$name working set" $run $b.Working 'MB'
    Add-Row "$name handles" $run $b.Handles 'count'
    Add-Row "$name threads" $run $b.Threads 'count'
}
for ($run = 1; $run -le $Runs; $run++) {
    $data = Join-Path $env:TEMP "island-perf-data-$run"
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
    $started = Get-Date
    $p = Start-Process $Exe -ArgumentList '--data-dir', $data -PassThru
    try {
        # Startup: until three 250 ms readings in a row use under 15 ms of CPU.
        $quiet = 0; $last = (Snap $p).Cpu
        while ($quiet -lt 3 -and ((Get-Date) - $started).TotalSeconds -lt 60) {
            Start-Sleep -Milliseconds 250; $now = (Snap $p).Cpu
            if ($now - $last -lt 15) { $quiet++ } else { $quiet = 0 }; $last = $now
        }
        Add-Row 'startup to settled' $run (((Get-Date) - $started).TotalMilliseconds) 'ms'
        Sample $p 'idle (collapsed)' $run
        Toggle; Start-Sleep -Seconds 2
        Sample $p 'expanded (Home)' $run
        Toggle; Start-Sleep -Seconds 1
        $before = Snap $p
        for ($i = 0; $i -lt $Cycles; $i++) { Toggle; Start-Sleep -Milliseconds 700; Toggle; Start-Sleep -Milliseconds 700 }
        Start-Sleep -Seconds 3; $after = Snap $p
        Add-Row "after $Cycles cycles: private growth" $run ($after.Private - $before.Private) 'MB'
        Add-Row "after $Cycles cycles: handle growth" $run ($after.Handles - $before.Handles) 'count'
        Add-Row "after $Cycles cycles: thread growth" $run ($after.Threads - $before.Threads) 'count'
    } finally {
        if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(5000)) { $p.Kill() } }
        Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
    }
}
$rows | Export-Csv $OutFile -NoTypeInformation
$rows | Group-Object Scenario | ForEach-Object {
    $v = $_.Group.Value
    $mean = ($v | Measure-Object -Average).Average
    $sd = if ($v.Count -gt 1) { [math]::Sqrt((($v | ForEach-Object { ($_ - $mean) * ($_ - $mean) } | Measure-Object -Sum).Sum) / ($v.Count - 1)) } else { 0 }
    [pscustomobject]@{ Scenario = $_.Name; Mean = [math]::Round($mean, 2); StdDev = [math]::Round($sd, 2)
        Min = ($v | Measure-Object -Minimum).Minimum; Max = ($v | Measure-Object -Maximum).Maximum; Unit = $_.Group[0].Unit }
} | Format-Table -AutoSize
"Raw rows: $OutFile"
