# Installs, updates and uninstalls for real, checking each step. Meant for the GitHub pipeline:
# it stops at once if the app is already installed or running, so it cannot disturb a real copy.
param(
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$Portable,
    [string]$Id = 'TaskbarMonitor',
    [string]$DisplayName = 'Taskbar Monitor'
)
$ErrorActionPreference = 'Stop'
$Setup = (Resolve-Path $Setup).Path
$Portable = (Resolve-Path $Portable).Path
$folder = Join-Path $env:LOCALAPPDATA "Programs\$Id"
$app = Join-Path $folder "$Id.exe"
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$Id"
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) "$DisplayName.lnk"

function Assert([bool]$Condition, [string]$What) {
    if (-not $Condition) { throw "FAILED: $What" }
    Write-Host "ok: $What"
}

# Not Start-Process -Wait: that would also wait for the app the installer starts.
function Invoke-Setup([string]$Exe, [string]$Arguments) {
    $process = Start-Process $Exe $Arguments -PassThru
    $null = $process.Handle # keeps ExitCode readable after exit
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw "FAILED: $Arguments did not finish in 30 seconds" }
    return $process.ExitCode
}

function Wait-Until([scriptblock]$Condition) {
    for ($i = 0; $i -lt 50; $i++) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 200
    }
    return $false
}

if ((Test-Path $folder) -or (Get-Process $Id, "$Id-Portable*" -ErrorAction SilentlyContinue)) {
    throw "$DisplayName is already installed or running here. Nothing was changed."
}

Write-Host '--- Install while the portable version is running'
$portableApp = Start-Process $Portable -PassThru
Start-Sleep 2
Assert (-not $portableApp.HasExited) 'portable version is running'
Assert ((Invoke-Setup $Setup '/silent') -eq 0) 'installer succeeded'
Assert $portableApp.HasExited 'portable version was closed'
Assert (Test-Path $app) 'app was copied'
Assert (Test-Path $shortcut) 'Start menu shortcut was created'
$entry = Get-ItemProperty $uninstallKey
Assert ($entry.DisplayVersion -eq (Get-Item $app).VersionInfo.ProductVersion) "listed in Installed apps as $($entry.DisplayVersion)"
Start-Sleep 3
$first = Get-Process $Id -ErrorAction SilentlyContinue
Assert ($first -and $first.Path -eq $app) 'app is running and did not crash'

Write-Host '--- Update while running'
Assert ((Invoke-Setup $Setup '/silent') -eq 0) 'installer succeeded'
Assert $first.HasExited 'old copy was closed'
Assert (Wait-Until { Get-Process $Id -ErrorAction SilentlyContinue }) 'new copy was started'
Start-Sleep 1

Write-Host '--- Uninstall while running'
Assert ((Invoke-Setup (Join-Path $folder 'Uninstall.exe') '/uninstall /silent') -eq 0) 'uninstaller succeeded'
Assert (-not (Get-Process $Id -ErrorAction SilentlyContinue)) 'app was closed'
Assert (-not (Test-Path $uninstallKey)) 'removed from Installed apps'
Assert (-not (Test-Path $shortcut)) 'Start menu shortcut was removed'
Assert (Wait-Until { -not (Test-Path $folder) }) 'program folder was removed'
Write-Host 'All installer checks passed.'
