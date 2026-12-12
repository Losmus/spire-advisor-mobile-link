<#
Package the slim Android / LAN client ZIP for SpireAdvisor Mobile Link.
Strips the PC Python server/ directory (~730 KB output) and generates SpireAdvisor.config.json
pointed at the PC LAN inference server with auto_manage_server = false.

Usage:
  # Build from source (requires .NET 9 SDK + mod/refs/*.dll) and package dist\SpireAdvisor-Mobile-LAN.zip
  powershell -ExecutionPolicy Bypass -File scripts\package_mobile_mod.ps1 -ServerHost 192.168.1.3

  # Package using prebuilt SpireAdvisor.dll from your local PC Steam STS2 install (no .NET 9 build needed)
  powershell -ExecutionPolicy Bypass -File scripts\package_mobile_mod.ps1 -FromSteamMod -ServerHost 192.168.1.3
#>
param(
    [string]$ServerHost = "",
    [int]$ServerPort = 47811,
    [switch]$FromSteamMod,
    [string]$PrebuiltDll = "",
    [string]$RefsDir = ""
)

$ErrorActionPreference = "Stop"
$repoDir = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$proj = Join-Path $repoDir "mod\SpireAdvisor.csproj"
$manifest = Join-Path $repoDir "mod\SpireAdvisor.json"
$vocabDir = Join-Path $repoDir "vocab"
$cfgTemplate = Join-Path $repoDir "config\SpireAdvisor.config.mobile.example.json"
$distRoot = Join-Path $repoDir "dist"
$modId = "SpireAdvisorMobileLink"
$stageMod = Join-Path $distRoot $modId
$zipPath = Join-Path $distRoot "SpireAdvisor-Mobile-LAN.zip"

function Find-SteamGame {
    $candidates = @()
    foreach ($key in @("HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam")) {
        $p = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        if ($p) {
            $root = if ($p.SteamPath) { $p.SteamPath } else { $p.InstallPath }
            if ($root) {
                $candidates += (Join-Path $root "steamapps\common\Slay the Spire 2")
                $vdf = Join-Path $root "steamapps\libraryfolders.vdf"
                if (Test-Path -LiteralPath $vdf) {
                    foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                        $candidates += (Join-Path ($m.Groups[1].Value -replace '\\\\', '\') "steamapps\common\Slay the Spire 2")
                    }
                }
            }
        }
    }
    foreach ($c in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $c "SlayTheSpire2.exe")) {
            return (Resolve-Path $c).Path
        }
    }
    throw "Steam install of Slay the Spire 2 not found; pass -PrebuiltDll explicitly."
}

function Detect-LanIPv4 {
    $ip = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object {
            $_.IPAddress -notlike "127.*" -and
            $_.IPAddress -notlike "169.254.*" -and
            $_.IPAddress -notlike "198.18.*" -and
            $_.InterfaceAlias -notmatch "WSL|vEthernet|Loopback|VPN|Tun|Tap"
        } |
        Select-Object -First 1 -ExpandProperty IPAddress
    return $ip
}

if ([string]::IsNullOrWhiteSpace($ServerHost)) {
    $detected = Detect-LanIPv4
    $ServerHost = if ($detected) { $detected } else { "192.168.1.100" }
    Write-Host "Auto-detected PC LAN IP: $ServerHost"
}

$dllSource = ""
if (-not [string]::IsNullOrWhiteSpace($PrebuiltDll)) {
    if (-not (Test-Path -LiteralPath $PrebuiltDll)) {
        throw "Prebuilt DLL not found: $PrebuiltDll"
    }
    $dllSource = (Resolve-Path -LiteralPath $PrebuiltDll).Path
} elseif ($FromSteamMod) {
    $gameDir = Find-SteamGame
    $cand = Join-Path $gameDir "mods\SpireAdvisor\SpireAdvisor.dll"
    if (-not (Test-Path -LiteralPath $cand)) {
        throw "SpireAdvisor.dll not found in Steam install: $cand"
    }
    $dllSource = $cand
} else {
    $buildArgs = @("build", $proj, "-c", "Release", "-nodeReuse:false", "-p:UseSharedCompilation=false")
    if ($RefsDir) {
        $buildArgs += "-p:Sts2RefsDir=$RefsDir"
    }
    & dotnet @buildArgs | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed (exit $LASTEXITCODE). Install .NET 9 SDK + mod/refs/*.dll, or pass -FromSteamMod."
    }
    $dllSource = Join-Path $repoDir "mod\bin\Release\net9.0\$modId.dll"
}

if (Test-Path -LiteralPath $distRoot) {
    Remove-Item -LiteralPath $distRoot -Recurse -Force
}
New-Item -ItemType Directory -Force -Path (Join-Path $stageMod "vocab\v01131") | Out-Null

Copy-Item -LiteralPath $dllSource -Destination (Join-Path $stageMod "$modId.dll") -Force
Copy-Item -LiteralPath $manifest -Destination (Join-Path $stageMod "$modId.json") -Force

foreach ($vf in @("vocab.json", "catalog.json", "removal-ratings.json", "fair-localization-eng.json")) {
    Copy-Item -LiteralPath (Join-Path $vocabDir $vf) -Destination (Join-Path $stageMod "vocab\$vf") -Force
}
foreach ($vf in @("vocab.json", "catalog.json", "removal-ratings.json")) {
    Copy-Item -LiteralPath (Join-Path $vocabDir "v01131\$vf") -Destination (Join-Path $stageMod "vocab\v01131\$vf") -Force
}

$cfg = Get-Content -LiteralPath $cfgTemplate -Raw -Encoding UTF8 | ConvertFrom-Json
$cfg.server_host = $ServerHost.Trim()
$cfg.server_port = $ServerPort
$cfg.auto_manage_server = $false
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText((Join-Path $stageMod "SpireAdvisor.config.json"), ($cfg | ConvertTo-Json -Depth 10), $utf8NoBom)

$tmpArchiveStage = Join-Path $distRoot "_zip_stage"
New-Item -ItemType Directory -Force -Path $tmpArchiveStage | Out-Null
Copy-Item -LiteralPath $stageMod -Destination (Join-Path $tmpArchiveStage $modId) -Recurse -Force
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipStream = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::Create)
try {
    $zipArchive = New-Object System.IO.Compression.ZipArchive($zipStream, [System.IO.Compression.ZipArchiveMode]::Create, $false)
    try {
        $stageFull = (Resolve-Path -LiteralPath $tmpArchiveStage).Path
        foreach ($file in (Get-ChildItem -LiteralPath $stageFull -Recurse -File)) {
            $rel = $file.FullName.Substring($stageFull.Length).TrimStart('\', '/') -replace '\\', '/'
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zipArchive, $file.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally {
        $zipArchive.Dispose()
    }
} finally {
    $zipStream.Dispose()
}
Remove-Item -LiteralPath $tmpArchiveStage -Recurse -Force

$zipSize = (Get-Item -LiteralPath $zipPath).Length
Write-Host "Packaged mobile mod -> $zipPath ($('{0:N0}' -f $zipSize) bytes, server=$ServerHost`:$ServerPort)"
