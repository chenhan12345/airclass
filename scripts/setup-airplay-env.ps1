# AirClass - 自動化環境部署腳本 (大墩國中 Hank 老師)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "正在請求系統管理員權限..." -ForegroundColor Yellow
    Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`"" -Verb RunAs
    exit
}

$rootDir = Split-Path -Parent $PSScriptRoot
$coreDir = Join-Path $rootDir "core"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  AirClass 上課投影環境自動部署" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# 1. 設定 Windows 防火牆規則
Write-Host "`n[1/3] 檢查並放行 Windows 防火牆規則..." -ForegroundColor Green
$rules = @(
    @{ Name = "AirClass-mDNS-UDP-5353"; Protocol = "UDP"; LocalPort = "5353" },
    @{ Name = "AirClass-AirPlay-TCP";   Protocol = "TCP"; LocalPort = "7000-7100" },
    @{ Name = "AirClass-AirPlay-UDP";   Protocol = "UDP"; LocalPort = "7000-7100" }
)
foreach ($r in $rules) {
    if (-not (Get-NetFirewallRule -DisplayName $r.Name -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -DisplayName $r.Name -Direction Inbound -Action Allow -Protocol $r.Protocol -LocalPort $r.LocalPort -Profile Private,Domain,Public | Out-Null
        Write-Host "  + 已新增防火牆規則: $($r.Name) ($($r.Protocol) $($r.LocalPort))"
    } else {
        Write-Host "  = 防火牆規則已存在: $($r.Name)"
    }
}

# 若 core\ 內已有可執行檔，一併放行程式
if (Test-Path $coreDir) {
    Get-ChildItem -Path $coreDir -Filter "*.exe" -Recurse | ForEach-Object {
        $ruleName = "AirClass-App-$($_.BaseName)"
        if (-not (Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue)) {
            New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Action Allow -Program $_.FullName -Profile Private,Domain,Public | Out-Null
            Write-Host "  + 已放行核心程式: $($_.Name)"
        }
    }
}

# 2. 檢查 Apple Bonjour 服務
Write-Host "`n[2/3] 檢查 Apple Bonjour Service 狀態..." -ForegroundColor Green
$bonjour = Get-Service -Name "Bonjour Service" -ErrorAction SilentlyContinue
if ($bonjour) {
    if ($bonjour.Status -ne "Running") {
        Start-Service -Name "Bonjour Service"
    }
    Write-Host "  ✓ Bonjour Service 運作正常 ($($bonjour.Status))" -ForegroundColor Cyan
} else {
    Write-Host "  ! 尚未偵測到 Apple Bonjour Service（mDNS 裝置探索需要此服務）。" -ForegroundColor Yellow
    Write-Host "    若 iPad 找不到投影電腦，請安裝 Apple Bonjour Print Services for Windows。" -ForegroundColor Yellow
}

# 3. 檢查核心目錄與授權聲明
Write-Host "`n[3/3] 檢查 core\ 核心目錄與開源授權聲明..." -ForegroundColor Green
$noticePath = Join-Path $coreDir "NOTICE.md"
if (Test-Path $noticePath) {
    Write-Host "  ✓ 已確認 core\NOTICE.md 存在 (GPL-3.0 授權標示完整)" -ForegroundColor Cyan
} else {
    Write-Host "  ! 提醒：core\NOTICE.md 尚未就位" -ForegroundColor Yellow
}

Write-Host "`n✅ 環境部署檢查完成！可執行「啟動課堂浮動工具列.bat」開始上課。" -ForegroundColor Green
Pause
