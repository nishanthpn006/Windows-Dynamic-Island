<#
.SYNOPSIS
  Launches a built island and reports whether it stays up: exit code, the island's log and Windows crash events.
.DESCRIPTION
  Passes only if the process is still running after -Seconds and its log says the island window was shown.
  Uses a throw-away data folder, changes no settings, and closes only the process it started.
  Exit code 0 = pass, 1 = fail. Evidence is written to -OutDir.
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [int]$Seconds = 30,
    [string]$OutDir = (Join-Path $env:TEMP 'island-smoke')
)
$ErrorActionPreference = 'Stop'
# A second copy exits at once with code 0, which would say nothing about this build.
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'An island is already running.' }
New-Item $OutDir -ItemType Directory -Force | Out-Null
$data = Join-Path $OutDir 'data'
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
$started = Get-Date
$p = Start-Process $Exe -ArgumentList '--data-dir', "`"$data`"" -PassThru
$null = $p.Handle  # without this, ExitCode is empty after the process ends
$exited = $p.WaitForExit($Seconds * 1000)
$log = Join-Path $data 'logs\island.log'
$shown = (Test-Path $log) -and [bool](Select-String $log -Pattern 'shown hwnd=' -Quiet)
if ($exited) { $code = '0x{0:X8}' -f $p.ExitCode }
else { $code = 'still running'; $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(8000)) { $p.Kill() } }

Start-Sleep -Seconds 5  # crash events are written a moment after the crash
$events = @(Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Id = 1000, 1001, 1026; StartTime = $started } -ErrorAction SilentlyContinue |
    Where-Object { $_.Message -match 'Island' })
$pass = -not $exited -and $shown
$report = @(
    "result: $(if ($pass) { 'PASS' } else { 'FAIL' })"
    "exit code: $code"
    "island window shown: $shown"
    "Windows: $([Environment]::OSVersion.Version)  $((Get-CimInstance Win32_OperatingSystem).Caption)"
    "session id: $((Get-Process -Id $PID).SessionId)  interactive: $([Environment]::UserInteractive)"
    "crash events: $($events.Count)"
    $events | ForEach-Object { "--- $($_.TimeCreated.ToString('s')) id=$($_.Id) $($_.ProviderName)"; $_.Message }
    '--- island.log'
    if (Test-Path $log) { Get-Content $log } else { '(none)' }
)
$report | Set-Content (Join-Path $OutDir 'smoke-report.txt') -Encoding utf8
$report
if (-not $pass) { exit 1 }
