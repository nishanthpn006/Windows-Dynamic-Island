<#
.SYNOPSIS
  Checks the Settings window on the real desktop: each page opens, each change is saved, survives a
  restart and changes what the island does.
.DESCRIPTION
  Takes about three minutes. It moves the mouse pointer, types a shortcut and uses the clipboard (put
  back afterwards), so leave the PC alone while it runs. The island uses a temporary data folder.
  "Launch when Windows starts" is switched on and off again. Build scripts\media-test-player first.
  No audio device is switched.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [string]$Player = (Join-Path $PSScriptRoot 'media-test-player\bin\Release\net10.0-windows10.0.26100.0\Player.exe'),
    [string]$OutDir = (Join-Path $env:TEMP 'island-settings')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class S {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern int GetWindowRgnBox(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
}
'@
[void][S]::SetProcessDPIAware()
if (Get-Process Island.App -ErrorAction SilentlyContinue) { throw 'An island is already running.' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$data = Join-Path $OutDir 'data'
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $data | Out-Null
$centre = [int]([S]::GetSystemMetrics(0) / 2)

$script:failures = 0
function Check($name, $ok, $detail = '') { if (-not $ok) { $script:failures++ }; '{0}  {1} {2}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $name, $detail }
function Wait($ms) { Start-Sleep -Milliseconds $ms }
function Point($x, $y) { [void][S]::SetCursorPos($x, $y); foreach ($i in 1..4) { [S]::mouse_event(1, $(if ($i % 2) { 2 } else { -2 }), 0, 0, [IntPtr]::Zero); Wait 30 } }
function Away { Point 200 800 }
function Get-Log { Get-Content (Join-Path $data 'logs\island.log') -Raw }
function Saved { Get-Content (Join-Path $data 'settings.json') -Raw | ConvertFrom-Json }

function Start-Island($settings) {
    if ($settings) { $settings | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $data 'settings.json') -Encoding utf8 }
    Remove-Item (Join-Path $data 'logs') -Recurse -Force -ErrorAction SilentlyContinue
    $script:app = Start-Process $Exe -ArgumentList '--data-dir', "`"$data`"", '--test-notifications' -PassThru
    $script:hwnd = $null
    foreach ($i in 1..150) { Wait 100; if ((Test-Path (Join-Path $data 'logs\island.log')) -and (Get-Log) -match 'shown hwnd=(\d+)') { $script:hwnd = [IntPtr][long]$Matches[1]; break } }
    if (-not $script:hwnd) { throw 'the island did not start' }
    Wait 1000
}
function Stop-Island { if ($script:app -and -not $app.HasExited) { Stop-Process -Id $app.Id; $app.WaitForExit(5000) | Out-Null }; Wait 500 }

# The island's window is clipped to what is drawn, so the size of that region is the size of the island.
function Region { $r = New-Object S+RECT; [void][S]::GetWindowRgnBox($script:hwnd, [ref]$r); $r }
function Region-Width { $r = Region; $r.R - $r.L }
function Is-Open { (Region-Width) -gt 400 }

function Condition($prop, $value) { New-Object Windows.Automation.PropertyCondition ($prop, $value) }
function Windows-Of { [Windows.Automation.AutomationElement]::RootElement.FindAll('Children', (Condition ([Windows.Automation.AutomationElement]::ProcessIdProperty) $script:app.Id)) }
function Get-Ui($id) { foreach ($w in Windows-Of) { $e = $w.FindFirst('Descendants', (Condition ([Windows.Automation.AutomationElement]::AutomationIdProperty) $id)); if ($e) { return $e } } }
function Named($name) { foreach ($w in Windows-Of) { $e = $w.FindFirst('Descendants', (Condition ([Windows.Automation.AutomationElement]::NameProperty) $name)); if ($e) { return $e } } }
function Need($id) { foreach ($i in 1..20) { $e = Get-Ui $id; if ($e) { return $e }; Wait 100 }; throw "no element $id" }
function Click-On($e) { $r = $e.Current.BoundingRectangle; Point ([int]($r.X + $r.Width / 2)) ([int]($r.Y + $r.Height / 2)); [S]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [S]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Wait 700 }
function Page($name) { (Need "Nav_$name").GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Wait 700 }
function Toggle($id) { (Need $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Wait 500 }
function Is-On($id) { (Need $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' }
function Slide($id, $value) { (Need $id).GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).SetValue($value); Wait 500 }
function Level($id) { (Need $id).GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).Current.Value }
function Press($e) { $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Wait 700 }
function Type-In($id, $text) { (Need $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($text); Wait 300 }
function Choose($id, $item) {
    $box = Need $id
    $box.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Wait 700
    $choice = Named $item
    $choice.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Wait 300
    $box.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse(); Wait 700
}

function Open-Settings {
    [void][S]::PostMessage([S]::FindWindow('STATIC', 'IslandTray'), 0x8001, [IntPtr]::Zero, [IntPtr]0x400)
    foreach ($i in 1..50) { Wait 100; $script:window = Windows-Of | Where-Object { $_.Current.Name -eq 'Island settings' } | Select-Object -First 1; if ($script:window) { break } }
    if (-not $script:window) { throw 'settings did not open' }
    Wait 800
}
function Close-Settings { $script:window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close(); Wait 800 }
function Shot($name) {
    $r = $script:window.Current.BoundingRectangle
    $b = New-Object Drawing.Bitmap ([int]$r.Width), ([int]$r.Height)
    $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $b.Size); $g.Dispose()
    $b.Save((Join-Path $OutDir "$name.png")); $b.Dispose()
}
function Snap-Island($name) {
    $b = New-Object Drawing.Bitmap 800, 420
    $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($centre - 400, 0, 0, 0, $b.Size); $g.Dispose()
    $b.Save((Join-Path $OutDir "$name.png")); $b.Dispose()
}
function Hotkey($letter) {
    $keys = [byte[]](0x11, 0x12, [byte][char]$letter)
    foreach ($k in $keys) { [S]::keybd_event($k, 0, 0, [IntPtr]::Zero) }
    foreach ($k in $keys) { [S]::keybd_event($k, 0, 2, [IntPtr]::Zero) }
    Wait 900
}
function Hover-Top { Point $centre 26; Wait 900 }
function Close-Island { Away; Wait 2500 }
function Notify($id, $app) { Add-Content (Join-Path $data 'test-notifications.txt') "add|$id|$app|Title $id|Body" -Encoding utf8; Wait 1500 }

$savedText = if ([Windows.Forms.Clipboard]::ContainsText()) { [Windows.Forms.Clipboard]::GetText() }
$savedImage = if ([Windows.Forms.Clipboard]::ContainsImage()) { [Windows.Forms.Clipboard]::GetImage() }
$players = @()
try {
    Away
    '--- the window'
    Start-Island @{ Version = 1; MediaEnabled = $false; LeaveDelayMilliseconds = 900 }
    Open-Settings
    $pages = 'General', 'Appearance', 'Behaviour', 'Position', 'Music', 'Notifications', 'Controls', 'WidgetsPage', 'Clipboard', 'Shelf', 'Websites', 'Communication', 'Shortcuts', 'Audio', 'Privacy', 'Advanced'
    foreach ($p in $pages) { Page $p; Shot "page-$p" }
    Check 'every category opens' ((-not $app.HasExited) -and -not ((Get-Log) -match '\[(Error|Critical)\]|Unhandled'))

    $search = Need 'Search'
    $box = $search.FindFirst('Descendants', (Condition ([Windows.Automation.AutomationElement]::ControlTypeProperty) ([Windows.Automation.ControlType]::Edit)))
    Click-On $box
    [Windows.Forms.SendKeys]::SendWait('hide delay'); Wait 900
    [Windows.Forms.SendKeys]::SendWait('{ENTER}'); Wait 1200
    Shot 'search'
    Check 'search goes to the setting' ([bool](Get-Ui 'LeaveDelay'))

    '--- saving'
    Page 'Appearance'; Toggle 'ReduceMotion'
    Check 'a change is saved at once' ((Saved).ReduceMotion)
    Check 'saving keeps a hide delay it did not change' ((Saved).LeaveDelayMilliseconds -eq 900) (Saved).LeaveDelayMilliseconds
    Slide 'IslandSize' 120; Slide 'CornerRadius' 14; Slide 'AnimationSpeed' 150; Slide 'Opacity_' 80
    Check 'appearance is saved' ((Saved).SizePercent -eq 120 -and (Saved).CornerRadius -eq 14 -and (Saved).AnimationSpeedPercent -eq 150 -and (Saved).OpacityPercent -eq 80)
    Page 'Behaviour'; Slide 'LeaveDelay' 2000
    Page 'Shortcuts'; Choose 'Hotkey' 'J'
    Check 'shortcut letter is saved' ((Saved).HotkeyLetter -eq 'J') (Saved).HotkeyLetter

    '--- applying'
    Close-Settings; Close-Island
    Hotkey 'I'
    Check 'the old shortcut no longer opens it' (-not (Is-Open))
    Hotkey 'J'
    $scale = 1.25; $wide = (460 * 1.2 + 16) * $scale
    Check 'the new one does, at the chosen size' ([math]::Abs((Region-Width) - $wide) -le 3) "($(Region-Width) of $wide)"
    Snap-Island 'large-round14'
    Hotkey 'J'; Wait 1500

    Hover-Top; Away; Wait 900
    Check 'a long hide delay keeps it open' (Is-Open)
    Wait 2500
    Check 'and then it closes' (-not (Is-Open))

    '--- restart'
    Stop-Island; Start-Island $null
    Open-Settings
    Page 'Appearance'
    Check 'appearance survives a restart' ((Level 'IslandSize') -eq 120 -and (Level 'CornerRadius') -eq 14 -and (Is-On 'ReduceMotion'))
    Page 'Behaviour'
    Check 'behaviour survives a restart' ((Level 'LeaveDelay') -eq 2000)

    Slide 'LeaveDelay' 0; Slide 'HoverArea' 200
    Page 'Appearance'; Slide 'IslandSize' 100
    Close-Settings; Away; Wait 1500
    Point ($centre + 190) 100; Wait 900
    Check 'a larger hover area opens it from further away' (Is-Open)
    Away; Wait 900
    Check 'no delay closes it at once' (-not (Is-Open))
    Open-Settings; Page 'Behaviour'; Slide 'HoverArea' 100; Close-Settings; Away; Wait 1500
    Point ($centre + 190) 100; Wait 900
    Check 'the normal area does not reach that far' (-not (Is-Open))

    Open-Settings; Page 'Behaviour'; Toggle 'HoverToOpen'; Close-Settings; Close-Island
    Hover-Top
    Check 'with hover off the pointer does not open it' (-not (Is-Open))
    Hotkey 'J'
    Check 'the shortcut still does' (Is-Open)
    Hotkey 'J'
    Open-Settings; Page 'Behaviour'; Toggle 'HoverToOpen'

    '--- notifications'
    Page 'Notifications'; Type-In 'NotificationAppName' 'Spotify'; Press (Need 'NotificationAppAdd')
    Page 'Communication'; Toggle 'CommunicationEnabled'
    Close-Settings; Close-Island
    Notify 1 'Spotify'
    Check 'an app left out shows nothing' (-not (Is-Open))
    Notify 2 'WhatsApp'
    Check 'messaging apps are silent when communication is off' (-not (Is-Open))
    Notify 3 'Calendar'
    Check 'others still arrive' ([bool](Get-Ui 'Dismiss'))
    Wait 7000

    '--- quick controls'
    Open-Settings; Page 'Controls'
    Toggle 'Show_airplane'; Toggle 'ShowPowerModes'
    Press (Named 'Move Mute up')
    Check 'order and hidden buttons are saved' ((Saved).HiddenShortcuts -contains 'airplane' -and (Saved).ControlOrder.IndexOf('mute') -lt (Saved).ControlOrder.IndexOf('dnd'))
    Close-Settings; Away; Wait 1000
    Hover-Top; Click-On (Need 'ControlsTab'); Wait 700
    $mute = Named 'Mute'; $dnd = Get-Ui 'Tile_dnd'
    Snap-Island 'controls'
    Check 'the island hides that button' (-not (Get-Ui 'Tile_airplane'))
    Check 'and the power mode row' (-not (Get-Ui 'Mode_Balanced'))
    Close-Island

    '--- websites and shelf'
    Open-Settings; Page 'Websites'
    Type-In 'SiteAddress' 'example.com'; Press (Need 'AddSite')
    Check 'a website can be added' ((Get-Content (Join-Path $data 'pins.json') -Raw) -match 'example\.com')
    Slide 'MaxSites' 1; Type-In 'SiteAddress' 'example.org'; Press (Need 'AddSite')
    Check 'the limit is kept' (-not ((Get-Content (Join-Path $data 'pins.json') -Raw) -match 'example\.org'))
    Press (Named 'OK')
    Press (Named 'Remove Example')
    Check 'and removed' (-not ((Get-Content (Join-Path $data 'pins.json') -Raw) -match 'example\.com'))

    '--- clipboard'
    Page 'Clipboard'; Toggle 'ClipboardEnabled'
    Type-In 'ClipboardAppName' 'powershell'; Press (Need 'ClipboardAppAdd')
    $entries = { @(Get-ChildItem (Join-Path $data 'clipboard') -Filter *.clip -ErrorAction SilentlyContinue).Count }
    Wait 500; [Windows.Forms.Clipboard]::SetText('settings check one'); Wait 1500
    Check 'a copy from a program left out is not kept' ((& $entries) -eq 0)
    Press (Named 'Remove powershell')
    [Windows.Forms.Clipboard]::SetText('settings check two'); Wait 1500
    Check 'and is kept once the program is allowed' ((& $entries) -eq 1) (& $entries)
    Press (Need 'ClearClipboard'); Press (Named 'Cancel')
    Check 'erasing asks first' ((& $entries) -eq 1)
    Press (Need 'ClearClipboard'); Press (Named 'Erase')
    Check 'then erases' ((& $entries) -eq 0)

    '--- general'
    Page 'General'
    Toggle 'Startup'
    $run = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).WindowsDynamicIsland
    Check 'launch at startup is registered' ((Is-On 'Startup') -and $run -like '*Island.App.exe*') $run
    Toggle 'Startup'
    $run = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).WindowsDynamicIsland
    Check 'and unregistered' ((-not (Is-On 'Startup')) -and -not $run)
    Press (Need 'Restore'); Press (Named 'Cancel')
    Check 'restoring defaults asks first' ((Saved).HotkeyLetter -eq 'J')
    Press (Need 'Restore'); Press (Named 'Restore')
    Check 'then restores' ((Saved).HotkeyLetter -eq 'I' -and (Saved).CornerRadius -eq 28)
    Page 'Audio'
    Check 'audio devices are listed' ((Need 'Output').Current.IsEnabled)
    Shot 'audio'
    Close-Settings

    '--- music'
    Stop-Island; Away
    Start-Island @{ Version = 1; NotificationsEnabled = $false }
    $info = New-Object Diagnostics.ProcessStartInfo $Player, 'SettingsPlayer'
    $info.UseShellExecute = $false; $info.RedirectStandardInput = $true; $info.RedirectStandardOutput = $true; $info.CreateNoWindow = $true
    $player1 = [Diagnostics.Process]::Start($info); $players += $player1
    Wait 3000
    $player1.StandardInput.WriteLine()
    $player1.StandardInput.WriteLine('song 213|Test Artist|Settings check'); $player1.StandardInput.Flush(); Wait 2500
    Hover-Top
    Check 'music shows its parts by default' ([bool](Get-Ui 'LyricsButton') -and [bool](Get-Ui 'PlayPause'))
    Close-Island
    Open-Settings; Page 'Music'; Toggle 'LyricsEnabled'; Toggle 'ShowPlaybackControls'; Toggle 'ShowArtwork'; Toggle 'ShowProgress'; Close-Settings; Away; Wait 1000
    Hover-Top
    Snap-Island 'music-bare'
    Check 'hidden parts of the player are gone' (-not (Get-Ui 'LyricsButton') -and -not (Get-Ui 'PlayPause') -and -not (Get-Ui 'Seek'))
    Close-Island
    Check 'no errors logged' (-not ((Get-Log) -match '\[(Error|Critical)\]|Unhandled'))
}
catch { $script:failures++; "FAIL  stopped: $_ at line $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    Stop-Island
    foreach ($p in $players) { if (-not $p.HasExited) { $p.Kill() } }
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name WindowsDynamicIsland -ErrorAction SilentlyContinue
    if ($savedImage) { [Windows.Forms.Clipboard]::SetImage($savedImage) } elseif ($savedText) { [Windows.Forms.Clipboard]::SetText($savedText) } else { [Windows.Forms.Clipboard]::Clear() }
}
"--- $script:failures failed. Screenshots in $OutDir"
exit $script:failures
