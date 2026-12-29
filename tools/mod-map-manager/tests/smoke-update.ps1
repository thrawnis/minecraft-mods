# Starts an old version on Windows and checks that it replaces itself with the published one and starts again.
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$Catalog)
$ErrorActionPreference = "Stop"
if (-not $env:CI) { throw "This changes the app's settings, so it only runs on a build machine." }
$data = "$env:LOCALAPPDATA\ModMapManager"
if (-not (Get-Content $Catalog -Raw | Select-String "ModMapManager-")) { Write-Host "No version has been published yet; nothing to update to."; exit 0 }
New-Item -ItemType Directory -Force $data | Out-Null
Copy-Item $Catalog "$data\catalog.json"
Remove-Item "$data\errors.log" -ErrorAction SilentlyContinue
$Exe = (Resolve-Path $Exe).Path
Write-Host "Before: $((Get-Item $Exe).VersionInfo.FileVersion)"
$old = Start-Process $Exe -PassThru
$new = $null
try {
    if (-not $old.WaitForExit(180000)) { throw "The old version is still running." }
    for ($i = 0; $i -lt 120 -and -not ($new -and $new.MainWindowHandle -ne 0); $i++) {
        Start-Sleep -Milliseconds 500
        $new = Get-Process ModMapManager -ErrorAction SilentlyContinue | Where-Object Id -ne $old.Id | Select-Object -First 1
    }
    if (-not ($new -and $new.MainWindowHandle -ne 0)) { throw "The new version didn't open." }
    $version = (Get-Item $Exe).VersionInfo.FileVersion
    Write-Host "After: $version"
    if ($version -like "0.0.1*") { throw "The app didn't replace itself." }
    if ($new.Path -ne $Exe) { throw "Something else was started: $($new.Path)" }
    Start-Sleep -Seconds 5
    $new.Refresh(); if ($new.HasExited) { throw "The new version stopped by itself." }
    if (Test-Path "$data\errors.log") { throw "The app logged errors." }
    Write-Host "All good."
}
finally {
    foreach ($p in $old, $new) { if ($p -and -not $p.HasExited) { $p.Kill() } }
    if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" }
    Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" ModMapManager -ErrorAction SilentlyContinue
}
