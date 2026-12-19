<#
.SYNOPSIS
  Gives the built island a package identity, which Windows requires before it announces notifications.
.DESCRIPTION
  Changes two things, and asks for administrator rights only for the first:
    1. Adds a self-signed certificate (CN=WindowsDynamicIsland) to this PC's Trusted People. Its private key
       is deleted as soon as the package is signed, so nothing else can be signed with it.
    2. Registers a package, for you only, that points at the build folder. No app files are copied.
  Run again after moving the build folder. -Remove undoes both. -PackOnly only builds the unsigned
  package and changes nothing on the machine.
#>
param(
    [string]$AppDir = (Join-Path $PSScriptRoot '..\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64'),
    [switch]$Remove,
    [switch]$PackOnly
)
$ErrorActionPreference = 'Stop'
$name = 'WindowsDynamicIsland'
$subject = "CN=$name"

# Windows only accepts the signer of a package from the machine-wide store, so these two
# steps, and nothing else, ask for administrator rights.
function Invoke-CertUtil($arguments) {
    Start-Process certutil.exe -ArgumentList $arguments -Verb RunAs -Wait -WindowStyle Hidden
}
function Get-Trust { Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Subject -eq $subject }
function Remove-Trust {
    foreach ($trusted in Get-Trust) { Invoke-CertUtil "-delstore TrustedPeople $($trusted.Thumbprint)" }
}

if ($Remove) {
    Get-AppxPackage -Name $name | Remove-AppxPackage
    Remove-Trust
    "Removed the package and its certificate."
    return
}

$AppDir = (Resolve-Path $AppDir).Path
if (-not (Test-Path (Join-Path $AppDir 'Island.App.exe'))) { throw "Build first: no Island.App.exe in $AppDir" }

$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
function Find-Tool($tool) {
    $found = Get-ChildItem "$packages\microsoft.windows.sdk.buildtools\*\bin\*\x64\$tool" -ErrorAction SilentlyContinue |
        Sort-Object FullName | Select-Object -Last 1
    if (-not $found) { throw "$tool not found under $packages; build the solution first." }
    $found.FullName
}

# The manifest's pictures are looked up in the build folder.
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force (Join-Path $AppDir 'Assets') | Out-Null
$logo = New-Object Drawing.Bitmap 150, 150
$g = [Drawing.Graphics]::FromImage($logo); $g.Clear([Drawing.Color]::Black); $g.Dispose()
$logo.Save((Join-Path $AppDir 'Assets\Logo.png')); $logo.Dispose()

$work = Join-Path $env:TEMP 'island-identity'
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$work\content" | Out-Null
Copy-Item (Join-Path $PSScriptRoot '..\packaging\AppxManifest.xml') "$work\content"
$msix = Join-Path $work "$name.msix"
& (Find-Tool 'makeappx.exe') pack /o /d "$work\content" /nv /p $msix | Out-Null
if ($LASTEXITCODE) { throw "makeappx failed ($LASTEXITCODE)" }
if ($PackOnly) { "Packed $msix (unsigned; nothing registered)."; return }

Remove-Trust
$cert = New-SelfSignedCertificate -Type Custom -Subject $subject -KeyUsage DigitalSignature `
    -KeyExportPolicy NonExportable -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(3) `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
try {
    & (Find-Tool 'signtool.exe') sign /fd SHA256 /sha1 $cert.Thumbprint $msix | Out-Null
    if ($LASTEXITCODE) { throw "signtool failed ($LASTEXITCODE)" }
    $public = Join-Path $work "$name.cer"
    Export-Certificate -Cert $cert -FilePath $public | Out-Null
    Invoke-CertUtil "-addstore TrustedPeople `"$public`""
    if ((Get-Trust).Thumbprint -ne $cert.Thumbprint) { Remove-Trust; throw 'The certificate in Trusted People is not the one just made.' }
}
finally {
    Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
}

try {
    Get-AppxPackage -Name $name | Remove-AppxPackage
    Add-AppxPackage -Path $msix -ExternalLocation $AppDir
}
catch {
    Remove-Trust # leave nothing trusted if the package did not install
    throw
}
"Registered. Start $AppDir\Island.App.exe; Windows will ask before it can read notifications."
