# Redraws assets\app.ico, assets\setup.ico and assets\logo.png with the chosen design.
# Every design is pictured in assets\icon-options.png.
param(
    [Parameter(Mandatory)]
    [ValidateSet('pulse', 'levels', 'speed', 'chip', 'monitor', 'taskbar', 'bars', 'gauge')]
    [string]$Design
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$obj = Join-Path $root 'obj'
$assets = Join-Path $root 'assets'
New-Item -ItemType Directory -Force $obj, $assets | Out-Null

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:exe "/out:$obj\IconMaker.exe" /r:System.Drawing.dll "$PSScriptRoot\IconMaker.cs"
if ($LASTEXITCODE -ne 0) { throw 'Could not compile IconMaker.' }
& "$obj\IconMaker.exe" $Design $assets
if ($LASTEXITCODE -ne 0) { throw 'Could not draw the icons.' }
& "$obj\IconMaker.exe" --preview "$assets\icon-options.png"
Write-Host "Wrote the '$Design' icons to $assets"
