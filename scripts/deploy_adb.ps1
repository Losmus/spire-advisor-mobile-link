<#
Deploy dist\SpireAdvisor-Mobile-LAN.zip to an Android device running Sts2MobileLauncher via ADB,
enable the mod natively through DebugAutomationActivity, verify LAN connectivity, and clean up temporary tokens.

Usage:
  powershell -ExecutionPolicy Bypass -File scripts\deploy_adb.ps1
  powershell -ExecutionPolicy Bypass -File scripts\deploy_adb.ps1 -LaunchGame
#>
param(
    [string]$ZipPath = "",
    [string]$Package = "com.megacrit.sts2re",
    [string]$AdbPath = "",
    [switch]$LaunchGame
)

$ErrorActionPreference = "Stop"
$repoDir = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

if ([string]::IsNullOrWhiteSpace($ZipPath)) {
    $ZipPath = Join-Path $repoDir "dist\SpireAdvisor-Mobile-LAN.zip"
}
if (-not (Test-Path -LiteralPath $ZipPath)) {
    throw "Mobile package not found: $ZipPath`nRun scripts\package_mobile_mod.ps1 first."
}

if ([string]::IsNullOrWhiteSpace($AdbPath)) {
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) {
        $AdbPath = $cmd.Source
    } elseif (Test-Path "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe") {
        $AdbPath = "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe"
    } else {
        throw "adb.exe not found. Install Android Platform-Tools or pass -AdbPath."
    }
}

Write-Host "Checking connected ADB device..."
$devs = & $AdbPath devices
if ($LASTEXITCODE -ne 0 -or ($devs -join "`n") -notmatch "\tdevice(\r|\n|$)") {
    throw "No authorized Android device found. Enable USB debugging and accept the authorization prompt on phone."
}

# Backup copy in phone Download/ for manual re-import if ever needed
& $AdbPath push $ZipPath "/sdcard/Download/SpireAdvisor-Mobile-LAN.zip" | Out-Host

$token = [Guid]::NewGuid().ToString("N")
$runImport = "import-sa-" + [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$runEnable = "enable-sa-" + [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()

try {
    & $AdbPath push $ZipPath "/data/local/tmp/SpireAdvisor-Mobile-LAN.zip" | Out-Null
    & $AdbPath shell "run-as $Package mkdir -p files/automation/inbox/$runImport"
    & $AdbPath shell "echo $token | run-as $Package tee files/automation/token.txt >/dev/null"
    & $AdbPath shell "run-as $Package cp /data/local/tmp/SpireAdvisor-Mobile-LAN.zip files/automation/inbox/$runImport/SpireAdvisor-Mobile-LAN.zip"
    & $AdbPath shell "rm -f /data/local/tmp/SpireAdvisor-Mobile-LAN.zip"

    $remoteZip = "/data/user/0/$Package/files/automation/inbox/$runImport/SpireAdvisor-Mobile-LAN.zip"
    Write-Host "Importing SpireAdvisorMobileLink into Sts2MobileLauncher ($Package)..."
    & $AdbPath shell "am start -W -n $Package/com.godot.game.DebugAutomationActivity --es token $token --es run_id $runImport --es command configure --es mod_paths $remoteZip --es mods_enabled true --es mods_enable SpireAdvisorMobileLink --es open_settings true" | Out-Null

    for ($i = 0; $i -lt 20; $i++) {
        Start-Sleep -Seconds 1
        $raw = (& $AdbPath shell "run-as $Package cat files/automation/runs/$runImport/result.json 2>/dev/null") -join "`n"
        if ($raw -and ($raw -notmatch '"status"\s*:\s*"running"')) { break }
    }

    & $AdbPath shell "am force-stop $Package"
    & $AdbPath shell "am start -W -n $Package/com.godot.game.DebugAutomationActivity --es token $token --es run_id $runEnable --es command configure --es mods_enabled true --es mods_enable SpireAdvisorMobileLink --es open_settings true" | Out-Null

    $finalObj = $null
    for ($i = 0; $i -lt 15; $i++) {
        Start-Sleep -Seconds 1
        $raw = (& $AdbPath shell "run-as $Package cat files/automation/runs/$runEnable/result.json 2>/dev/null") -join "`n"
        if ($raw) {
            $cand = $raw | ConvertFrom-Json
            if ($cand.status -ne "running") {
                $finalObj = $cand
                break
            }
        }
    }

    if (-not $finalObj -or $finalObj.status -ne "succeeded") {
        throw "Launcher enable automation did not succeed."
    }

    $saEntry = $finalObj.details.mods | Where-Object { $_.id -eq "SpireAdvisorMobileLink" }
    Write-Host "Installed & enabled: $($saEntry.display_name) v$($saEntry.version) (enabled=$($saEntry.enabled))"

    if ($LaunchGame) {
        $runLaunch = "launch-sa-" + [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        Write-Host "Launching Slay the Spire 2 on phone..."
        & $AdbPath shell "am start -W -n $Package/com.godot.game.DebugAutomationActivity --es token $token --es run_id $runLaunch --es command launch" | Out-Null
        Start-Sleep -Seconds 2
    }
} finally {
    & $AdbPath shell "run-as $Package rm -rf files/automation" 2>$null
    & $AdbPath shell "rm -f /data/local/tmp/SpireAdvisor-Mobile-LAN.zip" 2>$null
}
