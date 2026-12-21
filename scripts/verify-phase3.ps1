<#
.SYNOPSIS
  Checks the Phase 3 features of the built island on the real desktop: clipboard, file shelf,
  quick controls, tabs and notification cards.
.DESCRIPTION
  Takes about three minutes and drives the mouse and keyboard, so leave them alone. Needs a
  1920x1080 primary display and no other island running. It changes the clipboard, volume and
  brightness and puts them back, and opens Windows Settings once, which you can close afterwards.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe'),
    [string]$OutDir = (Join-Path $env:TEMP 'island-phase3')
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
    if ($settings) { $settings | ConvertTo-Json | Set-Content (Join-Path $script:data 'settings.json') -Encoding utf8 }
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


'--- Clipboard'
& {
$cb = [Windows.Forms.Clipboard]
$savedImage = if ($cb::ContainsImage()) { $cb::GetImage() }
$savedText = if ($cb::ContainsText()) { $cb::GetText() }

try {
    [M]::SetCursorPos(200, 800) | Out-Null
    Start-Island 'island-clip' @{ Version = 1; ClipboardEnabled = $true; MediaEnabled = $false; NotificationsEnabled = $false }
    Wait 1500
    foreach ($t in 'phase3 alpha', 'phase3 beta', 'phase3 alpha') { $cb::SetText($t); Wait 700 }
    $bmp = New-Object Drawing.Bitmap 160, 90
    $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::OrangeRed); $g.Dispose()
    $cb::SetImage($bmp); Wait 900
    $cb::SetText('4111 1111 1111 1111'); Wait 500
    $private = New-Object Windows.Forms.DataObject
    $private.SetData([Windows.Forms.DataFormats]::UnicodeText, 'phase3 hidden')
    $private.SetData('ExcludeClipboardContentFromMonitorProcessing', (New-Object IO.MemoryStream (,[byte[]](0,0,0,0))))
    $cb::SetDataObject($private, $true); Wait 700

    $files = @(Get-ChildItem (Join-Path $data 'clipboard') -Filter *.clip)
    Check 'two texts and one image stored' ($files.Count -eq 3) $files.Count
    $raw = ($files | ForEach-Object { [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($_.FullName)) }) -join ''
    Check 'stored files are not plain text' ($raw -notmatch 'phase3|PNG')
    Check 'content not in the log' (-not ((Get-Log) -match 'phase3|4111'))

    # open with the pointer, then pin with a click on the empty top edge
    Open-Island
    Click-Id 'ClipboardTab'; Wait 700
    $rows = Rows
    Check 'three rows listed' ($rows.Count -eq 3) (($rows | ForEach-Object { $_.Current.Name }) -join ' | ')
    Snap 'clip-list'

    $beta = $rows | Where-Object { $_.Current.Name -like 'phase3 beta*' }
    $r = $beta.Current.BoundingRectangle; Click ([int]($r.X + 80)) ([int]($r.Y + $r.Height / 2)); Wait 900
    Check 'clicking an entry copies it' ($cb::GetText() -eq 'phase3 beta') $cb::GetText()
    Check 'it moved to the top' ((Rows)[0].Current.Name -like 'phase3 beta*')

    $image = Rows | Where-Object { $_.Current.Name -like 'Image*' }
    $r = $image.Current.BoundingRectangle; Click ([int]($r.X + 80)) ([int]($r.Y + $r.Height / 2)); Wait 1200
    Check 'clicking the image copies an image' ($cb::ContainsImage() -and $cb::GetImage().Width -eq 160)
    Check 'still three entries' ((Rows).Count -eq 3) (Rows).Count

    Click-Id 'Search'; Wait 400
    [Windows.Forms.SendKeys]::SendWait('alp'); Wait 700
    Check 'search filters' ((Rows).Count -eq 1) (Rows).Count
    Snap 'clip-search'
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 1500
    Check 'stays open while typing with the pointer away' ([bool](Get-Ui 'Search')) 
    Check 'last state is not collapsed' ((Get-Log | Select-String 'expanded=' | Select-Object -Last 1) -match 'True')
    [Windows.Forms.SendKeys]::SendWait('{ESC}'); Wait 800
    Check 'escape closes' ((Get-Log | Select-String 'expanded=' | Select-Object -Last 1) -match 'False')
    Check 'still on top' (Test-OnTop)

    Stop-Process -Id $app.Id; Wait 1000
    $script:app = Start-Process $exe -ArgumentList '--data-dir', "`"$data`"" -PassThru; Wait 2500
    $script:hwnd = [IntPtr][long]([regex]::Matches((Get-Log | Out-String), 'shown hwnd=(\d+)') | Select-Object -Last 1).Groups[1].Value
    Open-Island
    Click-Id 'ClipboardTab'; Wait 800
    Check 'history survives a restart' ((Rows).Count -eq 3) (Rows).Count
    Snap 'clip-restart'
    Get-Log | Select-String 'ERROR|WARN|clipboard' | Select-Object -Last 8
}
finally {
    if ($script:app -and -not $app.HasExited) { Stop-Process -Id $app.Id }
    if ($savedImage) { $cb::SetImage($savedImage) } elseif ($savedText) { $cb::SetText($savedText) } else { $cb::Clear() }
    Remove-Item (Join-Path $env:TEMP 'island-clip') -Recurse -Force -ErrorAction SilentlyContinue
}
}

'--- File shelf'
& {
$dragSource = Join-Path $env:TEMP 'island-drag-source.ps1'
Set-Content $dragSource -Encoding utf8 @'
param([string[]]$Files, [string]$Result)
Add-Type -AssemblyName System.Windows.Forms
$Files = $Files -split '\|'
Add-Type -Name Dpi -Namespace T -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();'
[void][T.Dpi]::SetProcessDPIAware()
$form = New-Object Windows.Forms.Form
$form.Text = 'drag source'; $form.StartPosition = 'Manual'; $form.Location = New-Object Drawing.Point 100, 500
$form.Size = New-Object Drawing.Size 320, 250; $form.TopMost = $true; $form.BackColor = 'Teal'
$form.Add_Shown({ $form.WindowState = 'Normal'; $form.Activate(); Set-Content "$Result.shown" "$($form.WindowState) $($form.Bounds)" })
$form.Add_MouseDown({
    Set-Content "$Result.down" 1
    $data = New-Object Windows.Forms.DataObject
    $data.SetData([Windows.Forms.DataFormats]::FileDrop, [string[]]$Files)
    $effect = $form.DoDragDrop($data, ([Windows.Forms.DragDropEffects]'Copy, Link, Move'))
    Set-Content $Result "$effect"
    $form.Close()
})
[void]$form.ShowDialog()
'@
$work = Join-Path $env:TEMP 'island-shelf-files'
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $work | Out-Null
$marker = Join-Path $work 'opened.marker'
Set-Content "$work\run-me.cmd" "@echo opened> `"$marker`""
Set-Content "$work\notes.txt" 'hello'
Set-Content "$work\picked.zip" 'not really a zip'
$bmp = New-Object Drawing.Bitmap 200, 120; $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::SeaGreen); $g.Dispose(); $bmp.Save("$work\photo.png")
$before = Get-ChildItem $work -File | ForEach-Object { '{0} {1} {2}' -f $_.Name, (Get-FileHash $_.FullName).Hash, $_.LastWriteTimeUtc.Ticks }
function Names { (Rows | ForEach-Object { $_.Current.Name }) -join ' | ' }
$source = $null
try {
    [M]::SetCursorPos(200, 800) | Out-Null
    Start-Island 'island-shelf' @{ Version = 1; MediaEnabled = $false; NotificationsEnabled = $false }
    Wait 1500
    $result = Join-Path $work '..\island-drag.txt'
    Remove-Item $result -ErrorAction SilentlyContinue
    $list = "$work\run-me.cmd|$work\notes.txt|$work\photo.png|$work"
    $source = Start-Process powershell.exe -PassThru -ArgumentList '-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-File', "`"$dragSource`"", '-Files', "`"$list`"", '-Result', "`"$result`""
    Wait 3500
    Check 'test source window is showing' (Test-Path "$result.shown")
    [M]::SetCursorPos(250, 620) | Out-Null; Wait 300
    [M]::mouse_event(2,0,0,0,[IntPtr]::Zero); Wait 400
    Check 'test source received the press' (Test-Path "$result.down")
    foreach ($i in 1..20) { [M]::SetCursorPos([int](250 + (960 - 250) * $i / 20), [int](620 + (28 - 620) * $i / 20)) | Out-Null; [M]::mouse_event(1,1,0,0,[IntPtr]::Zero); Wait 40 }
    foreach ($i in 1..8) { [M]::mouse_event(1,$(if ($i % 2) { 3 } else { -3 }),0,0,[IntPtr]::Zero); Wait 100 }
    Check 'dragging over the closed island opens it' ((Get-Log | Select-String 'expanded=' | Select-Object -Last 1) -match 'True')
    Get-Log | Select-String 'drag |state=|expanded' | Select-Object -Last 8
    [M]::SetCursorPos(960, 150) | Out-Null; [M]::mouse_event(1,2,0,0,[IntPtr]::Zero); Wait 800
    Snap 'shelf-dragging'
    [M]::mouse_event(4,0,0,0,[IntPtr]::Zero); Wait 1500
    $effect = if (Test-Path $result) { Get-Content $result }
    Check 'drop accepted as link, never move' ($effect -eq 'Link') "$effect"
    Check 'three files added, the folder ignored' ((Rows).Count -eq 3) (Names)
    Snap 'shelf-list'

    # a drag cancelled over the island must not leave it held open
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 1200
    Remove-Item "$result*" -ErrorAction SilentlyContinue
    $source = Start-Process powershell.exe -PassThru -ArgumentList '-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-File', "`"$dragSource`"", '-Files', "`"$list`"", '-Result', "`"$result`""
    Wait 3500
    [M]::SetCursorPos(250, 620) | Out-Null; Wait 300
    [M]::mouse_event(2,0,0,0,[IntPtr]::Zero); Wait 400
    foreach ($i in 1..20) { [M]::SetCursorPos([int](250 + (960 - 250) * $i / 20), [int](620 + (28 - 620) * $i / 20)) | Out-Null; [M]::mouse_event(1,1,0,0,[IntPtr]::Zero); Wait 40 }
    foreach ($i in 1..8) { [M]::mouse_event(1,$(if ($i % 2) { 3 } else { -3 }),0,0,[IntPtr]::Zero); Wait 100 }
    [M]::keybd_event(0x1B,0,0,[IntPtr]::Zero); [M]::keybd_event(0x1B,0,2,[IntPtr]::Zero); Wait 500
    [M]::mouse_event(4,0,0,0,[IntPtr]::Zero); Wait 500
    Check 'the drag was cancelled' ((Test-Path $result) -and (Get-Content $result) -eq 'None')
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 1500
    Check 'and the island closes afterwards' ((Get-Log | Select-String 'expanded=' | Select-Object -Last 1) -match 'False')
    Open-Island; Click-Id 'FilesTab'; Wait 800

    Click-Id 'AddFiles'; Wait 2500
    [Windows.Forms.SendKeys]::SendWait("$work\picked.zip{ENTER}"); Wait 2000
    Check 'file picker adds a file' ((Rows).Count -eq 4) (Names)
    Check 'island stays open after the picker' ([bool](Get-Ui 'AddFiles'))

    $row = Rows | Where-Object { $_.Current.Name -like 'run-me.cmd*' }
    $r = $row.Current.BoundingRectangle; Click ([int]($r.X + 100)) ([int]($r.Y + $r.Height / 2)); Wait 2000
    Check 'clicking a file opens it' (Test-Path $marker)
    Remove-Item $marker -ErrorAction SilentlyContinue

    Check 'paths not in the log' (-not ((Get-Log) -match 'island-shelf-files'))
    Stop-Process -Id $app.Id; Wait 1000
    Rename-Item "$work\notes.txt" 'renamed.txt'
    $script:app = Start-Process $exe -ArgumentList '--data-dir', "`"$data`"" -PassThru; Wait 2500
    Open-Island; Click-Id 'FilesTab'; Wait 1500
    Check 'shelf survives a restart' ((Rows).Count -eq 4) (Names)
    Check 'renamed file is marked' ([bool](Rows | Where-Object { $_.Current.Name -like 'notes.txt, Not found*' }))
    Snap 'shelf-restart'
    Rename-Item "$work\renamed.txt" 'notes.txt'
    $after = Get-ChildItem $work -File | ForEach-Object { '{0} {1} {2}' -f $_.Name, (Get-FileHash $_.FullName).Hash, $_.LastWriteTimeUtc.Ticks }
    Check 'original files are untouched' (($before -join ';') -eq ($after -join ';'))
    Get-Log | Select-String 'ERROR|WARN' | Select-Object -Last 8
}
finally {
    [M]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    if ($source -and -not $source.HasExited) { Stop-Process -Id $source.Id }
    if ($script:app -and -not $app.HasExited) { Stop-Process -Id $app.Id }
    Remove-Item $work, $dragSource, (Join-Path $env:TEMP 'island-shelf'), (Join-Path $env:TEMP 'island-drag.txt*') -Recurse -Force -ErrorAction SilentlyContinue
}
}

'--- Quick controls'
& {
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Vol {
  [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
  [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IEnum { void A(int f, int m, out IntPtr p); void Default(int f, int r, out IDevice d); }
  [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IDevice { void Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
  [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IVol { void A(); void B(); void C(); void D(); void Set(float v, ref Guid c); void E(); void Get(out float v);
    void F(); void G(); void H(); void I(); void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
  static IVol Open() { IDevice d; ((IEnum)new Enumerator()).Default(0, 1, out d); var id = typeof(IVol).GUID; object o; d.Activate(ref id, 23, IntPtr.Zero, out o); return (IVol)o; }
  public static int Level { get { float v; Open().Get(out v); return (int)Math.Round(v * 100); } set { var g = Guid.Empty; Open().Set(value / 100f, ref g); } }
  public static bool Muted { get { bool m; Open().GetMute(out m); return m; } set { var g = Guid.Empty; Open().SetMute(value, ref g); } }
}
'@
function Bright { try { (Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightness -ErrorAction Stop | Select-Object -First 1).CurrentBrightness } catch { $null } }
function Text-Of($name) { [bool](Find-All ([Windows.Automation.AutomationElement]::NameProperty) $name) }
function Range($name) { (Find-All ([Windows.Automation.AutomationElement]::NameProperty) $name | Select-Object -First 1).GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern) }
$level = [Vol]::Level; $muted = [Vol]::Muted; $bright = Bright
"start: volume=$level muted=$muted brightness=$bright"
$settingsWasOpen = [bool](Get-Process SystemSettings -ErrorAction SilentlyContinue)
try {
    [M]::SetCursorPos(200, 800) | Out-Null
    Start-Island 'island-controls' @{ Version = 1; MediaEnabled = $false; NotificationsEnabled = $false }
    Wait 1500; Open-Island; Click-Id 'ControlsTab'; Wait 1500
    Check 'volume shown' (Text-Of "$level%") "$level%"
    (Range 'Volume').SetValue(23); Wait 700
    Check 'slider sets the system volume' ([Vol]::Level -eq 23) ([Vol]::Level)
    [Vol]::Level = 41; Wait 800
    Check 'outside changes show live' ((Range 'Volume').Current.Value -eq 41) ((Range 'Volume').Current.Value)
    Click-Id 'Mute'; Wait 500
    Check 'mute button toggles mute' ([Vol]::Muted -ne $muted) ([Vol]::Muted)
    Click-Id 'Mute'; Wait 500
    Check 'and back' ([Vol]::Muted -eq $muted)
    if ($null -ne $bright) {
        $target = if ($bright -ge 50) { $bright - 20 } else { $bright + 20 }
        Check 'brightness shown' ((Range 'Brightness').Current.Value -eq $bright) ((Range 'Brightness').Current.Value)
        (Range 'Brightness').SetValue($target); Wait 1500
        Check 'slider sets brightness' ([math]::Abs((Bright) - $target) -le 2) "$(Bright) wanted $target"
    } else {
        "brightness: WMI reports no adjustable panel; slider enabled=$((Find-All ([Windows.Automation.AutomationElement]::NameProperty) 'Brightness' | Select-Object -First 1).Current.IsEnabled)"
    }
    Snap 'controls'
    if (-not $settingsWasOpen) {
        $e = Find-All ([Windows.Automation.AutomationElement]::NameProperty) 'Open Night light' | Select-Object -First 1
        Click-On $e; Wait 3000
        Check 'shortcut opens Windows Settings' ([bool](Get-Process SystemSettings -ErrorAction SilentlyContinue))
        'Windows Settings was left open.'
    } else { 'Settings already open; shortcut launch not tested' }
    Get-Log | Select-String 'ERROR|WARN' | Select-Object -Last 8
}
finally {
    [Vol]::Level = $level; [Vol]::Muted = $muted
    if ($null -ne $bright) { try { Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightnessMethods | Invoke-CimMethod -MethodName WmiSetBrightness -Arguments @{ Brightness = [byte]$bright; Timeout = [uint32]0 } | Out-Null } catch { 'could not restore brightness' } }
    "end: volume=$([Vol]::Level) muted=$([Vol]::Muted) brightness=$(Bright)"
    if ($script:app -and -not $app.HasExited) { Stop-Process -Id $app.Id }
    Remove-Item (Join-Path $env:TEMP 'island-controls') -Recurse -Force -ErrorAction SilentlyContinue
}
}

'--- Tabs and notification cards'
& {
function Key($vk, [switch]$ctrl) { if ($ctrl) { [M]::keybd_event(0x11,0,0,[IntPtr]::Zero) }; [M]::keybd_event($vk,0,0,[IntPtr]::Zero); [M]::keybd_event($vk,0,2,[IntPtr]::Zero); if ($ctrl) { [M]::keybd_event(0x11,0,2,[IntPtr]::Zero) }; Wait 700 }
function Has($id) { [bool](Get-Ui $id) }
function Last($pattern) { (Get-Log | Select-String $pattern | Select-Object -Last 1) }
function Height { $r = New-Object Drawing.Rectangle; (Get-Ui 'NotificationsTab') | Out-Null }
try {
    [M]::SetCursorPos(200, 800) | Out-Null
    Start-Island 'island-tabs' @{ Version = 1; MediaEnabled = $false; NotificationsEnabled = $true; NotificationSeconds = 4 }
    $script:app | Stop-Process; Wait 800
    $script:app = Start-Process $exe -ArgumentList '--data-dir', "`"$data`"", '--test-notifications' -PassThru; Wait 2500
    [M]::keybd_event(0x11,0,0,[IntPtr]::Zero); [M]::keybd_event(0x12,0,0,[IntPtr]::Zero); Key 0x49; [M]::keybd_event(0x12,0,2,[IntPtr]::Zero); [M]::keybd_event(0x11,0,2,[IntPtr]::Zero); Wait 900
    Check 'keyboard opens on Home' (Has 'QuitButton')
    Key 0x09 -ctrl
    Check 'Ctrl+Tab moves to Websites' (Has 'AddSite')
    Key 0x09 -ctrl
    Check 'and on to Notifications' (Has 'NoNotifications')
    Snap 'tabs-notifications'
    Key 0x09 -ctrl
    Check 'and on to Communication' (Has 'NoNotifications')
    Key 0x09 -ctrl
    Check 'and on to Files' (Has 'AddFiles')
    Key 0x09 -ctrl
    Check 'and on to Clipboard' (Has 'Search')
    Key 0x27
    Check 'right arrow reaches Widgets' (Has 'Scroller')
    Key 0x27
    Check 'and on to Controls' (Has 'Volume')
    Snap 'tabs-controls'
    Key 0x27
    Check 'and on to Shortcuts' (Has 'Snip')
    Key 0x27
    Check 'and on to Audio' (Has 'SoundSettings')
    Key 0x27
    Check 'and wraps to Home' (Has 'QuitButton')
    Key 0x25
    Check 'left arrow goes back' (Has 'SoundSettings')
    Key 0x25
    Key 0x25
    Check 'and further back' (Has 'Volume')
    Key 0x1B
    Check 'Escape closes' ((Last 'expanded=') -match 'False')
    Open-Island
    Check 'hover returns to the last tab' (Has 'Volume')
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 1200
    Check 'leaving closes' ((Last 'expanded=') -match 'False')
    function Toast($id, $title) { Add-Content (Join-Path $data 'test-notifications.txt') "add|$id|Tester|$title|body" }
    function Card { [bool](Find-All ([Windows.Automation.AutomationElement]::NameProperty) 'Dismiss notification') }
    Toast 1 'first'; Wait 1500
    Check 'a new notification floats as a pill of its own' (Card)
    Check 'and the island stays closed' ((Last 'expanded=') -match 'False')
    Wait 4500
    Check 'and the pill goes away by itself' (-not (Card))
    Check 'the island is still closed afterwards' ((Last 'expanded=') -match 'False')
    Open-Island; Toast 2 'second'; Wait 900
    Check 'a notification closes an open island and floats' ((Card) -and ((Last 'expanded=') -match 'False'))
    Click-On (Find-All ([Windows.Automation.AutomationElement]::NameProperty) 'Dismiss notification' | Select-Object -First 1); Wait 600
    Check 'dismissing the pill leaves the island closed' (-not (Card) -and ((Last 'expanded=') -match 'False'))
    Open-Island; Click-Id 'ClipboardTab'; Wait 500; Toast 3 'third'; Wait 900
    Check 'a notification during use still closes it and floats' ((Card) -and ((Last 'expanded=') -match 'False'))
    Check 'notification text is not in the log' (-not ((Get-Log) -match 'Tester'))
    [M]::SetCursorPos(200, 800) | Out-Null; Wait 5000
    Get-Log | Select-String 'ERROR|WARN|animation to 1' | Select-Object -Last 5
}
finally {
    if ($script:app -and -not $app.HasExited) { Stop-Process -Id $app.Id }
}
    Remove-Item (Join-Path $env:TEMP 'island-tabs') -Recurse -Force -ErrorAction SilentlyContinue
}

'--- Remaining buttons'
& {
    Add-Type -Name Post -Namespace T -MemberDefinition '[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);'
    $cb = [Windows.Forms.Clipboard]
    $savedImage = if ($cb::ContainsImage()) { $cb::GetImage() }
    $savedText = if ($cb::ContainsText()) { $cb::GetText() }
    function Named($n) { Find-All ([Windows.Automation.AutomationElement]::NameProperty) $n | Select-Object -First 1 }
    function Saved { Get-Content (Join-Path $data 'settings.json') -Raw | ConvertFrom-Json }
    $file = Join-Path $env:TEMP 'island-buttons.txt'; Set-Content $file 'x'
    try {
        [M]::SetCursorPos(200, 800) | Out-Null
        Start-Island 'island-buttons' @{ Version = 1; MediaEnabled = $false; NotificationsEnabled = $false }
        Wait 1500
        [T.Post]::PostMessage([T.Post]::FindWindow('STATIC', 'IslandTray'), 0x8001, [IntPtr]::Zero, [IntPtr]0x400) | Out-Null; Wait 2500
        (Get-Ui 'Nav_Clipboard').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Wait 700
        Check 'settings window opens with clipboard off' ((Get-Ui 'ClipboardEnabled').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'Off')
        Open-Island; Click-Id 'ClipboardTab'; Wait 500; Click-Id 'TurnOn'; Wait 1500
        Check 'Turn on is saved' ((Saved).ClipboardEnabled)
        Check 'the open settings window follows' ((Get-Ui 'ClipboardEnabled').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On')
        (Get-Ui 'Nav_Controls').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Wait 700
        (Get-Ui 'ShowVolume').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Wait 700
        Check 'a later change there keeps it on' ((Saved).ClipboardEnabled -and -not (Saved).ShowVolume)
        $window = [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Island settings'))
        $window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close(); Wait 1000

        foreach ($t in 'keep one', 'keep two') { $cb::SetText($t); Wait 800 }
        [M]::SetCursorPos(200, 800) | Out-Null; Wait 1000; Open-Island; Click-Id 'ClipboardTab'; Wait 700
        Click-On (Named 'Pin entry'); Wait 700
        Check 'pin button pins' ([bool](Named 'Unpin entry'))
        Click-On (Named 'Delete entry'); Wait 700
        Check 'delete button removes one' ((Rows).Count -eq 1) (Rows).Count
        Click-Id 'ClearAll'; Wait 500
        Check 'clear all asks first' ((Rows).Count -eq 1)
        Click-Id 'ClearAll'; Wait 900
        Check 'then clears everything' ((Rows).Count -eq 0 -and @(Get-ChildItem (Join-Path $data 'clipboard') -Filter *.clip).Count -eq 0)

        Click-Id 'FilesTab'; Wait 500
        Click-Id 'AddFiles'; Wait 2500; [Windows.Forms.SendKeys]::SendWait("$file{ENTER}"); Wait 2000
        Click-On (Named 'Remove from shelf'); Wait 900
        Check 'remove takes it off the shelf' ((Rows).Count -eq 0 -and (Test-Path $file))
        Click-Id 'AddFiles'; Wait 2500; [Windows.Forms.SendKeys]::SendWait("$file{ENTER}"); Wait 2000
        Click-Id 'ClearShelf'; Wait 500; Click-Id 'ClearShelf'; Wait 900
        Check 'clear empties the shelf and keeps the file' ((Rows).Count -eq 0 -and (Test-Path $file))
    }
    finally {
        if ($script:app -and -not $app.HasExited) { Stop-Process -Id $app.Id }
        if ($savedImage) { $cb::SetImage($savedImage) } elseif ($savedText) { $cb::SetText($savedText) } else { $cb::Clear() }
        Remove-Item $file, (Join-Path $env:TEMP 'island-buttons') -Recurse -Force -ErrorAction SilentlyContinue
    }
}

"--- $script:failures failed. Screenshots in $OutDir"
exit $script:failures
