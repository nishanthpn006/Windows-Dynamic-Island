<#
.SYNOPSIS
  Builds the self-contained x64 app and zips it with a SHA-256 checksum. Local only: nothing is signed,
  uploaded or published.
.DESCRIPTION
  Output goes to -OutDir, including the intermediate build, so the normal bin and obj folders are
  left alone. The zip holds the app and the Windows App Runtime, so nothing has to be
  installed first. Windows notifications still need a signed identity package (see docs/RELEASE.md).
#>
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\artifacts'),
    [string]$Version = '1.0.0-rc.1'
)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$stage = Join-Path $OutDir 'WindowsDynamicIsland'
Remove-Item $OutDir -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish (Join-Path $root 'src\Island.App\Island.App.csproj') -c Release -r win-x64 -p:Platform=x64 -p:ReleasePackage=true --artifacts-path (Join-Path $OutDir 'build') -o $stage --nologo
if ($LASTEXITCODE) { throw 'publish failed' }
Copy-Item (Join-Path $root 'docs\INSTALL.md') $stage
$zip = Join-Path $OutDir "WindowsDynamicIsland-$Version-win-x64.zip"
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
"$hash  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $OutDir 'SHA256SUMS.txt')
"{0}  {1:N0} MB" -f $hash, ((Get-Item $zip).Length / 1MB)
