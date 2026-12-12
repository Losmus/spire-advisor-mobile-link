<#
Start the PC SpireAdvisor Python TCP inference server bound to 0.0.0.0:47811 for LAN mobile connections.
Uses dedicated port 47811 by default so it never conflicts with PC SpireAdvisor (47800).
Reuses the server and .pt models already installed by SpireAdvisor on this PC.

Usage:
  powershell -ExecutionPolicy Bypass -File scripts\start_pc_lan_server.ps1
#>
param(
    [string]$Bind = "0.0.0.0",
    [int]$Port = 47811,
    [string]$Device = "auto",
    [string]$GameDir = "",
    [string]$ModelsDir = ""
)

$ErrorActionPreference = "Stop"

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
    throw "Steam install of Slay the Spire 2 not found; pass -GameDir explicitly."
}

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $GameDir = Find-SteamGame
}

$serverScript = Join-Path $GameDir "mods\SpireAdvisor\server\start_server.ps1"
$vocabDir = Join-Path $GameDir "mods\SpireAdvisor\vocab"
if (-not (Test-Path -LiteralPath $serverScript)) {
    Write-Host "未找到 PC 版 SpireAdvisor 服务端脚本 / PC SpireAdvisor server script not found:" -ForegroundColor Red
    Write-Host "  $serverScript" -ForegroundColor Red
    Write-Host "请先在电脑端安装 SpireAdvisor: https://github.com/YuuLuo/spire-advisor" -ForegroundColor Yellow
    exit 1
}

$extraDirs = @()
if ([string]::IsNullOrWhiteSpace($ModelsDir)) {
    $appDataModels = Join-Path $env:LOCALAPPDATA "SpireAdvisor\models"
    $gameModModels = Join-Path $GameDir "mods\SpireAdvisor\models"
    $hasAppDataPt = (Test-Path -LiteralPath $appDataModels) -and @(Get-ChildItem -LiteralPath $appDataModels -Filter "*.pt" -File -ErrorAction SilentlyContinue).Count -gt 0
    $hasGameModPt = (Test-Path -LiteralPath $gameModModels) -and @(Get-ChildItem -LiteralPath $gameModModels -Filter "*.pt" -File -ErrorAction SilentlyContinue).Count -gt 0

    if ($hasAppDataPt) {
        $ModelsDir = $appDataModels
        if ($hasGameModPt) { $extraDirs += $gameModModels }
    } elseif ($hasGameModPt) {
        $ModelsDir = $gameModModels
    } else {
        Write-Host "未找到任何 SpireNet 模型权重 (.pt) / No SpireNet .pt model weights found." -ForegroundColor Red
        Write-Host "已检查以下目录 / Checked directories:" -ForegroundColor Yellow
        Write-Host "  - $appDataModels" -ForegroundColor Yellow
        Write-Host "  - $gameModModels" -ForegroundColor Yellow
        Write-Host "请先下载 SpireNet 权重 (.pt) 放入上述任一目录后重试 / Download .pt weights from:" -ForegroundColor Yellow
        Write-Host "  https://github.com/YuuLuo/spirenet/releases" -ForegroundColor Cyan
        exit 1
    }
} elseif (-not (Test-Path -LiteralPath $ModelsDir) -or @(Get-ChildItem -LiteralPath $ModelsDir -Filter "*.pt" -File -ErrorAction SilentlyContinue).Count -eq 0) {
    Write-Host "指定的模型目录中未找到 .pt 权重文件 / No .pt weights found in: $ModelsDir" -ForegroundColor Red
    Write-Host "请放入 SpireNet (.pt) 权重文件后重试: https://github.com/YuuLuo/spirenet/releases" -ForegroundColor Yellow
    exit 1
}

$lanIps = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
    Where-Object {
        $_.IPAddress -notlike "127.*" -and
        $_.IPAddress -notlike "169.254.*" -and
        $_.IPAddress -notlike "198.18.*" -and
        $_.InterfaceAlias -notmatch "WSL|vEthernet|Loopback"
    }

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  SpireAdvisor Mobile Link - PC LAN Inference Host" -ForegroundColor Cyan
foreach ($ip in $lanIps) {
    Write-Host ("  LAN Endpoint ({0}): {1}:{2}" -f $ip.InterfaceAlias, $ip.IPAddress, $Port) -ForegroundColor Green
}
Write-Host "============================================================" -ForegroundColor Cyan

# Lightweight Windows Firewall inbound check (non-blocking; prints copy-paste command if blocked).
try {
    $hasRule = Get-NetFirewallRule -Direction Inbound -Action Allow -Enabled True -ErrorAction SilentlyContinue |
        Get-NetFirewallPortFilter -ErrorAction SilentlyContinue |
        Where-Object { $_.Protocol -eq "TCP" -and ($_.LocalPort -eq "$Port" -or $_.LocalPort -eq "Any") } |
        Select-Object -First 1
    if (-not $hasRule) {
        Write-Host ("[Hint] No explicit Windows Firewall inbound allow rule found for TCP port {0}." -f $Port) -ForegroundColor Yellow
        Write-Host ("       If your phone cannot connect, run in Admin PowerShell:") -ForegroundColor Yellow
        Write-Host ("       netsh advfirewall firewall add rule name=`"SpireAdvisor LAN $Port`" dir=in action=allow protocol=TCP localport=$Port") -ForegroundColor Yellow
    }
} catch { }

$existing = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($existing) {
    $proc = Get-Process -Id $existing.OwningProcess -ErrorAction SilentlyContinue
    $procName = if ($proc) { $proc.ProcessName } else { "unknown" }
    Write-Host ("Port {0} is already in use by PID {1} ({2})." -f $Port, $existing.OwningProcess, $procName) -ForegroundColor Yellow
    Write-Host "SpireAdvisor LAN server may already be running in another window. Close it first if you want to restart." -ForegroundColor Yellow
    exit 1
}

$launchArgs = @(
    "-NoProfile",
    "-ExecutionPolicy", "Bypass",
    "-File", $serverScript,
    "-Bind", $Bind,
    "-Port", $Port,
    "-Device", $Device,
    "-ModelsDir", $ModelsDir,
    "-VocabDir", $vocabDir
)
if ($extraDirs.Count -gt 0) {
    $launchArgs += @("-ExtraModelsDirs", ($extraDirs -join [System.IO.Path]::PathSeparator))
}
$readyShown = $false
$prevEap = $ErrorActionPreference
$ErrorActionPreference = "Continue"
try {
    & powershell @launchArgs 2>&1 | ForEach-Object {
        $line = "$_"
        Write-Host $line
        if (-not $readyShown -and $line -match '\[SA_STAGE\]\s+READY') {
            $readyShown = $true
            Write-Host ""
            Write-Host "服务启动成功！请勿关闭本窗口，并保持电脑不休眠；现在可在手机端「LAN -> 自动搜索电脑」连接。" -ForegroundColor Green
            Write-Host ""
        }
    }
} finally {
    $ErrorActionPreference = $prevEap
}
exit $LASTEXITCODE
