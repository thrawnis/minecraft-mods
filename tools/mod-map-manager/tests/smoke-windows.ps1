# Operates the finished .exe on Windows like a person would: first start, one install, then checks what happened.
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$User, [string]$Catalog, [string]$Shots = "shots")
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
if (-not $env:CI) { throw "This changes the Minecraft folder of whoever runs it, so it only runs on a build machine." }
$mc = "$env:APPDATA\.minecraft"; $data = "$env:LOCALAPPDATA\ModMapManager"
New-Item -ItemType Directory -Force $mc, $data, $Shots | Out-Null
'{"profiles":{},"settings":{},"version":3}' | Set-Content "$mc\launcher_profiles.json"
if ($Catalog) { Copy-Item $Catalog "$data\catalog.json" }

# A pretend launcher in the Start menu, for the Play button.
$played = "$env:TEMP\played.txt"; Remove-Item $played -ErrorAction SilentlyContinue
"@echo played> `"$played`"" | Set-Content "$env:TEMP\pretend-launcher.cmd"
$link = (New-Object -ComObject WScript.Shell).CreateShortcut("$([Environment]::GetFolderPath('Programs'))\Minecraft Launcher.lnk")
$link.TargetPath = "$env:TEMP\pretend-launcher.cmd"; $link.Save()

function Shot($name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path (Resolve-Path $Shots) "$name.png"))
}
function Find($type, $name, $seconds = 60) {
    $c = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), $type
    for ($i = 0; $i -lt $seconds * 4; $i++) {
        $proc.Refresh()
        if ($proc.HasExited) { throw "The app stopped by itself (exit code $($proc.ExitCode))." }
        if ($proc.MainWindowHandle -ne 0) {
            # Windows returns an error when the window is redrawn during the search: look again until the time is up.
            try {
                $window = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
                foreach ($e in $window.FindAll("Descendants", $c)) { if ((-not $name -or $e.Current.Name -like $name) -and -not $e.Current.IsOffscreen) { return $e } }
            }
            catch { $last = $_.Exception.Message; Write-Host "Looking again for '$name': $last" }
        }
        Start-Sleep -Milliseconds 250
    }
    Shot "failed"; throw "Not found on screen: $name $last"
}
function Click($name) { (Find ([System.Windows.Automation.ControlType]::Button) $name).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }

$proc = Start-Process $Exe -PassThru
try {
    (Find ([System.Windows.Automation.ControlType]::Edit) $null).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($User)
    Shot "1-welcome"
    Click "Start"
    Find ([System.Windows.Automation.ControlType]::Button) "Install" | Out-Null
    Shot "2-get"
    Click "Install"
    Find ([System.Windows.Automation.ControlType]::Button) "Installed" | Out-Null
    Shot "3-installed"
    $mods = Get-ChildItem "$mc\mods\*.jar"; $mods | ForEach-Object { Write-Host "Installed $($_.Name)" }
    if ($mods.Count -ne 2) { throw "Expected the mod and Fabric API." }
    if (-not (Get-ChildItem "$mc\versions\fabric-loader-*\*.json")) { throw "Fabric wasn't set up." }
    if (-not (Get-Content "$mc\launcher_profiles.json" -Raw | Select-String "fabric-loader")) { throw "The launcher has no Fabric entry." }

    Click "Play"
    for ($i = 0; $i -lt 80 -and -not (Test-Path $played); $i++) { Start-Sleep -Milliseconds 250 }
    Shot "4-play"
    if (-not (Test-Path $played)) { throw "Play didn't open the launcher." }

    $run = (Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run").ModMapManager
    if ($run -ne "`"$((Resolve-Path $Exe).Path)`" --background") { throw "Wrong start-up entry: $run" }

    $second = Start-Process $Exe -PassThru
    if (-not $second.WaitForExit(20000)) { $second.Kill(); throw "A second copy opened." }

    # Updating itself means renaming the running program.
    Rename-Item $Exe "moved.tmp"; Rename-Item (Join-Path (Split-Path $Exe) "moved.tmp") (Split-Path $Exe -Leaf)

    $proc.CloseMainWindow() | Out-Null
    if (-not $proc.WaitForExit(20000)) { throw "The app didn't close." }
    if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log"; throw "The app logged errors." }
    Write-Host "All good."
}
finally {
    if (-not $proc.HasExited) { $proc.Kill() }
    if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" }
    Remove-Item $link.FullName -ErrorAction SilentlyContinue
    Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" ModMapManager -ErrorAction SilentlyContinue
}
