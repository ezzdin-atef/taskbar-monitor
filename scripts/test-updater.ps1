#requires -Version 7
# Updates an installed and a portable copy for real, from a pretend release server on this PC.
# Meant for the GitHub pipeline: it stops at once if the app is already installed or running.
# The test builds look for updates 3 seconds after starting instead of 30, to keep this short.
$ErrorActionPreference = 'Stop'
$id = 'TaskbarMonitor'
$folder = Join-Path $env:LOCALAPPDATA "Programs\$id"
$settings = "HKCU:\Software\$id"
$work = Join-Path ([IO.Path]::GetTempPath()) "$id-UpdaterTest"
$port = 48731
$releases = "http://localhost:$port/releases"
$old = '0.0.1'; $new = '0.0.2'
$clock = [Diagnostics.Stopwatch]::StartNew()

function Assert([bool]$Condition, [string]$What) {
    if (-not $Condition) { throw "FAILED: $What" }
    Write-Host "ok: $What ($([int]$clock.Elapsed.TotalSeconds) s)"
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds = 30) {
    for ($i = 0; $i -lt $Seconds * 2; $i++) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Get-App { Get-Process $id, "$id-Portable*" -ErrorAction SilentlyContinue }
function Test-Running([string]$Path, [string]$Version) {
    # The old portable copy keeps running under the same path until it exits, so only one process may be left.
    $app = @(Get-App)
    $app.Count -eq 1 -and $app[0].Path -eq $Path -and (Get-Item $Path).VersionInfo.ProductVersion -eq $Version
}
function Close-App {
    $signal = $null
    if ([Threading.EventWaitHandle]::TryOpenExisting("Local\$id.Exit", [ref]$signal)) { $null = $signal.Set(); $signal.Dispose() }
    Assert (Wait-Until { -not (Get-App) } 10) 'app was closed'
}
# The app deletes this file whenever its update timer fires, which shows that it had its chance to check.
function Wait-UpdateTimer([string]$Path) {
    Assert (Wait-Until { -not (Test-Path "$Path.old") }) 'update timer fired'
    Start-Sleep 3
}
function Reset-UpdateState {
    Remove-ItemProperty $settings LastUpdateCheck, UpdateAttempt -ErrorAction SilentlyContinue
}

# Publishes the checksums the way the release pipeline does.
function Publish-Sums([string]$Text, [string]$Key = 'good') {
    Set-Content $sums $Text
    $env:UPDATE_SIGNING_KEY = Get-Content "$work\$Key.pem" -Raw
    try { & "$PSScriptRoot\sign-update.ps1" $sums -PublicKey "$work\$Key.xml" }
    finally { $env:UPDATE_SIGNING_KEY = $null }
}

if ((Test-Path $folder) -or (Get-App)) { throw 'Taskbar Monitor is already installed or running here. Nothing was changed.' }

# Keep whatever settings an earlier copy left behind.
$backup = Join-Path ([IO.Path]::GetTempPath()) "$id-settings.reg"
$hadSettings = Test-Path $settings
if ($hadSettings) { reg export "HKCU\Software\$id" $backup /y | Out-Null }
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$startup = (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).$id
$server = $null

try {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
    # Throwaway keys, so this never needs the real one.
    foreach ($name in 'good', 'wrong') {
        & "$PSScriptRoot\new-update-key.ps1" -PrivateKey "$work\$name.pem" -PublicKey "$work\$name.xml"
    }
    $build = @{ Setup = $true; Releases = $releases; FirstCheckSeconds = 3; UpdateKey = "$work\good.xml" }
    & "$PSScriptRoot\build.ps1" @build -Version $old -OutDir "$work\old"
    & "$PSScriptRoot\build.ps1" @build -Version $new -OutDir "$work\new"
    $sums = Join-Path $work 'new\SHA256SUMS.txt'
    $goodSums = (Get-ChildItem "$work\new\*.exe" | ForEach-Object {
        "$((Get-FileHash $_).Hash.ToLower())  $($_.Name)" }) -join "`n"

    # Answers like GitHub: releases/latest redirects to the newest tag, and downloads redirect too.
    $server = Start-ThreadJob -ArgumentList $port, $new, "$work\new" {
        param($port, $new, $files)
        $listener = [Net.HttpListener]::new()
        $listener.Prefixes.Add("http://localhost:$port/")
        $listener.Start()
        try {
            while ($true) {
                $pending = $listener.GetContextAsync()
                while (-not $pending.Wait(200)) { }
                $context = $pending.Result
                $response = $context.Response
                $path = $context.Request.Url.AbsolutePath
                "$($context.Request.HttpMethod) $path"
                if ($path -eq '/releases/latest') { $response.Redirect("/releases/tag/v$new") }
                elseif ($path -like "/releases/download/v$new/*") { $response.Redirect("/files/$(Split-Path $path -Leaf)") }
                elseif ($path -like '/files/*') {
                    $bytes = [IO.File]::ReadAllBytes((Join-Path $files (Split-Path $path -Leaf)))
                    $response.OutputStream.Write($bytes, 0, $bytes.Length)
                }
                elseif ($path -ne "/releases/tag/v$new") { $response.StatusCode = 404 }
                $response.Close()
            }
        }
        finally { $listener.Close() }
    }

    Write-Host '--- A download that does not match its checksum is refused'
    Reset-UpdateState
    Publish-Sums ($goodSums -replace '(?m)^\w{8}', '00000000')
    $setup = Start-Process "$work\old\$id-Setup-$old.exe" '/silent' -PassThru
    $null = $setup.Handle
    Assert ($setup.WaitForExit(30000) -and $setup.ExitCode -eq 0) "version $old was installed"
    $app = "$folder\$id.exe"
    Assert (Wait-Until { (Receive-Job $server -Keep) -contains "GET /files/$id-Setup-$new.exe" }) 'app found and downloaded the update by itself'
    Start-Sleep 5
    Assert (Test-Running $app $old) 'app did not install it and is still running'
    Close-App

    Write-Host '--- An update signed with another key is refused'
    Reset-UpdateState
    Publish-Sums $goodSums 'wrong'
    $before = @(Receive-Job $server -Keep).Count
    Start-Process $app
    Assert (Wait-Until { @(Receive-Job $server -Keep | Select-Object -Skip $before) -contains 'GET /files/SHA256SUMS.txt.sig' }) 'app fetched the signature'
    Start-Sleep 5
    Assert (@(Receive-Job $server -Keep | Select-Object -Skip $before) -notcontains "GET /files/$id-Setup-$new.exe") 'app did not download the update'
    Assert (Test-Running $app $old) 'app is still the old version'
    Close-App

    Write-Host '--- With automatic updates off, the app stays offline'
    Reset-UpdateState
    Set-ItemProperty $settings AutoUpdate 0
    $requests = @(Receive-Job $server -Keep).Count
    Set-Content "$app.old" ''
    Start-Process $app
    Wait-UpdateTimer $app
    Assert (@(Receive-Job $server -Keep).Count -eq $requests) 'app made no requests'
    Assert (Test-Running $app $old) 'app is still the old version'
    Close-App
    Set-ItemProperty $settings AutoUpdate 1

    Write-Host '--- Installed copy'
    Reset-UpdateState
    Publish-Sums $goodSums
    Start-Process $app
    Assert (Wait-Until { Test-Running $app $new }) "app updated itself to $new and is running"
    $entry = Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$id"
    Assert ($entry.DisplayVersion -eq $new) 'Installed apps lists the new version'
    Assert (Wait-Until { -not (Get-ItemProperty $settings).UpdateAttempt } 10) 'new version noticed that the update worked'
    $uninstall = Start-Process "$folder\Uninstall.exe" '/uninstall /silent' -PassThru
    $null = $uninstall.Handle
    Assert ($uninstall.WaitForExit(30000) -and $uninstall.ExitCode -eq 0) 'uninstalled'
    Assert (Wait-Until { -not (Test-Path $folder) } 15) 'program folder was removed'

    Write-Host '--- Portable copy'
    Reset-UpdateState
    $portable = "$work\portable\$id-Portable-$old.exe"
    $null = New-Item -ItemType Directory "$work\portable"
    Copy-Item "$work\old\$id-Portable-$old.exe" $portable
    $first = Start-Process $portable -PassThru
    Assert (Wait-Until { $first.HasExited -and (Test-Running $portable $new) }) "app updated itself to $new and is running"
    Assert (Wait-Until { -not (Test-Path "$portable.old") }) 'old exe was removed'
    Close-App

    Write-Host '--- An update that fails to install is not tried again by itself'
    Copy-Item "$work\old\$id-Portable-$old.exe" $portable -Force
    Reset-UpdateState
    Set-ItemProperty $settings UpdateAttempt $new
    Set-Content "$portable.old" ''
    $first = Start-Process $portable -PassThru
    Wait-UpdateTimer $portable
    Assert ((-not $first.HasExited) -and (Test-Running $portable $old)) 'app kept running without restarting'
    Assert ($null -ne (Get-ItemProperty $settings).LastUpdateCheck) 'app did check for updates'
    Close-App
    Write-Host 'All updater checks passed.'
}
finally {
    if ($server) {
        Write-Host "Requests: $((Receive-Job $server -Keep -ErrorAction Continue) -join ', ')"
        Remove-Job $server -Force
    }
    if (Get-App) { try { Close-App } catch { Write-Warning $_ } }
    if (Test-Path "$folder\Uninstall.exe") {
        (Start-Process "$folder\Uninstall.exe" '/uninstall /silent' -PassThru).WaitForExit(30000) | Out-Null
    }
    Remove-Item $settings -Recurse -ErrorAction SilentlyContinue
    if ($hadSettings) { reg import $backup 2>&1 | Out-Null; Remove-Item $backup }
    if ($startup) { Set-ItemProperty $runKey $id $startup }
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
