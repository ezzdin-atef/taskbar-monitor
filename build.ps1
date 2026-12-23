# Builds TaskbarMonitor.exe with the C# compiler that ships with Windows (C# 5, no SDK needed).
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $PSScriptRoot 'TaskbarMonitor.exe'

& $csc /nologo /target:winexe /optimize+ /warn:4 "/out:$out" `
    "/win32manifest:$PSScriptRoot\src\app.manifest" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    "$PSScriptRoot\src\*.cs"

if ($LASTEXITCODE -ne 0) { throw 'Build failed. If the exe is in use, exit Taskbar Monitor first.' }
Write-Host "Built $out"
