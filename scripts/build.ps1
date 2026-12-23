# Builds the app with the C# compiler that ships with Windows (C# 5, no SDK needed).
#   build.ps1          TaskbarMonitor.exe in the repository root
#   build.ps1 -Setup   the app and its installer in dist\
# test-updater.ps1 uses the other options to build a pretend old and new version.
param(
    [switch]$Setup,
    [string]$Version,
    [string]$OutDir,
    [string]$Releases = 'https://github.com/ezzdin-atef/taskbar-monitor/releases', # where the app looks for updates
    [int]$FirstCheckSeconds = 30, # how long after starting it first looks
    [string]$UpdateKey # file with the public key that updates must be signed with
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $UpdateKey) { $UpdateKey = "$root\assets\update-key.xml" }
$key = (Get-Content $UpdateKey -Raw).Trim()
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not $Version) { $Version = (Get-Content "$root\VERSION" -Raw).Trim() }
$obj = Join-Path $root 'obj'
$out = if ($OutDir) { $OutDir } elseif ($Setup) { Join-Path $root 'dist' } else { $root }
New-Item -ItemType Directory -Force $obj, $out | Out-Null

# Details shown in the file properties and in Task Manager.
function Write-AssemblyInfo([string]$File, [string]$Title) {
    @"
using System.Reflection;
[assembly: AssemblyTitle("$Title")]
[assembly: AssemblyProduct("Taskbar Monitor")]
[assembly: AssemblyCompany("Ezzdin Atef")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Encoding UTF8 $File
}

$common = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:x64', '/warn:4',
    "/win32manifest:$root\src\app.manifest",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll'
)

Write-AssemblyInfo "$obj\AppInfo.cs" 'Taskbar Monitor'
Add-Content -Encoding UTF8 "$obj\AppInfo.cs" "namespace TaskbarMonitor { internal static class BuildInfo { public const string Releases = `"$Releases`"; public const int FirstCheckSeconds = $FirstCheckSeconds; public const string UpdateKey = `"$key`"; } }"
# Released on its own as the portable version. The updater expects these release file names; the installer writes it as TaskbarMonitor.exe.
$app = Join-Path $out $(if ($Setup) { "TaskbarMonitor-Portable-$Version.exe" } else { 'TaskbarMonitor.exe' })
& $csc @common "/out:$app" "/win32icon:$root\assets\app.ico" "$root\src\*.cs" "$obj\AppInfo.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed. If the exe is in use, exit Taskbar Monitor first.' }
Write-Host "Built $app ($version)"

if ($Setup) {
    Write-AssemblyInfo "$obj\SetupInfo.cs" 'Taskbar Monitor Setup'
    $installer = Join-Path $out "TaskbarMonitor-Setup-$Version.exe"
    # The installer carries the app inside it and shares the app's look.
    & $csc @common "/out:$installer" "/win32icon:$root\assets\setup.ico" /r:Microsoft.CSharp.dll `
        "/resource:$app,app.exe" "/resource:$root\assets\logo.png,logo.png" `
        "$root\setup\*.cs" "$obj\SetupInfo.cs" `
        "$root\src\Theme.cs" "$root\src\Native.cs" "$root\src\Sampler.cs" "$root\src\ExitSignal.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
    Write-Host "Built $installer ($version)"
}
