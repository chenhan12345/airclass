# AirClass v2.0 - 自動化環境部署腳本 (大墩國中 Hank 老師)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "正在請求系統管理員權限..." -ForegroundColor Yellow
    Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`"" -Verb RunAs
    exit
}

$rootDir = Split-Path -Parent $PSScriptRoot
$uxplayExe = Join-Path $rootDir "core\bin\uxplay.exe"
$noticePath = Join-Path $rootDir "core\NOTICE.md"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  AirClass v2.0 原生投影環境自動部署" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# 1. 設定 Windows 防火牆規則
Write-Host "`n[1/2] 檢查並放行 Windows 防火牆規則..." -ForegroundColor Green
$rules = @(
    @{ Name = "AirClass-mDNS-UDP-5353"; Protocol = "UDP"; LocalPort = "5353" },
    @{ Name = "AirClass-AirPlay-TCP-5000"; Protocol = "TCP"; LocalPort = "5000" },
    @{ Name = "AirClass-AirPlay-TCP"; Protocol = "TCP"; LocalPort = "7000-7100" },
    @{ Name = "AirClass-AirPlay-UDP"; Protocol = "UDP"; LocalPort = "7000-7100" }
)
foreach ($r in $rules) {
    if (-not (Get-NetFirewallRule -DisplayName $r.Name -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -DisplayName $r.Name -Direction Inbound -Action Allow -Protocol $r.Protocol -LocalPort $r.LocalPort -Profile Private,Domain,Public | Out-Null
        Write-Host "  + 已新增防火牆規則: $($r.Name) ($($r.Protocol) $($r.LocalPort))"
    } else {
        Write-Host "  = 防火牆規則已存在: $($r.Name)"
    }
}

if (Test-Path $uxplayExe) {
    $appRule = "AirClass-Native-UxPlay"
    $existing = Get-NetFirewallRule -DisplayName $appRule -ErrorAction SilentlyContinue
    if ($existing) { Remove-NetFirewallRule -DisplayName $appRule }
    New-NetFirewallRule -DisplayName $appRule -Direction Inbound -Action Allow -Program $uxplayExe -Profile Private,Domain,Public | Out-Null
    Write-Host "  + 已放行核心程式: $uxplayExe" -ForegroundColor Cyan
} else {
    Write-Host "  ! 提醒：尚未找到 core\bin\uxplay.exe" -ForegroundColor Yellow
}

$mdnsExe = Join-Path $rootDir "core\bin\mDNSResponder.exe"
if (Test-Path $mdnsExe) {
    $mdnsRule = "AirClass-mDNSResponder"
    $existingMdns = Get-NetFirewallRule -DisplayName $mdnsRule -ErrorAction SilentlyContinue
    if ($existingMdns) { Remove-NetFirewallRule -DisplayName $mdnsRule }
    New-NetFirewallRule -DisplayName $mdnsRule -Direction Inbound -Action Allow -Program $mdnsExe -Profile Private,Domain,Public | Out-Null
    Write-Host "  + 已放行探索服務: $mdnsExe" -ForegroundColor Cyan

    # 安裝並啟動 Bonjour Service（之後免系統管理員即可背景運作）
    $bonjour = Get-Service -Name "Bonjour Service" -ErrorAction SilentlyContinue
    if ($bonjour) {
        try { Set-Service -Name "Bonjour Service" -StartupType Automatic -ErrorAction SilentlyContinue } catch {}
        if ($bonjour.Status -ne "Running") {
            Start-Service -Name "Bonjour Service" -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
            $bonjour.Refresh()
        }
        # 若既有服務無法啟動（例如舊版資料夾已刪除導致路徑失效），清除後以目前路徑重裝
        if ($bonjour.Status -ne "Running") {
            Write-Host "  ! 偵測到既有 Bonjour Service 無法啟動，正在重新註冊為目前路徑..." -ForegroundColor Yellow
            sc.exe delete "Bonjour Service" | Out-Null
            Start-Sleep -Seconds 1
            $bonjour = $null
        }
    }
    if (-not $bonjour) {
        try {
            Start-Process -FilePath $mdnsExe -ArgumentList "-install" -Wait -WindowStyle Hidden
        } catch {}
        Start-Sleep -Seconds 1
        $bonjour = Get-Service -Name "Bonjour Service" -ErrorAction SilentlyContinue
        if (-not $bonjour) {
            New-Service -Name "Bonjour Service" -BinaryPathName "`"$mdnsExe`"" -DisplayName "Bonjour Service" -StartupType Automatic -ErrorAction SilentlyContinue | Out-Null
            $bonjour = Get-Service -Name "Bonjour Service" -ErrorAction SilentlyContinue
        }
    }
    if ($bonjour) {
        if ($bonjour.Status -ne "Running") {
            Start-Service -Name "Bonjour Service" -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
        }
        $bonjour.Refresh()
        Write-Host "  ✓ Bonjour Service 狀態: $($bonjour.Status)" -ForegroundColor Green
    }
}

# 2. 檢查授權聲明
Write-Host "`n[2/2] 檢查開源授權聲明..." -ForegroundColor Green
if (Test-Path $noticePath) {
    Write-Host "  ✓ 已確認 core\NOTICE.md 存在 (GPL-3.0)" -ForegroundColor Cyan
} else {
    Write-Host "  ! 提醒：core\NOTICE.md 尚未就位" -ForegroundColor Yellow
}

Write-Host "`n✅ 環境部署完成！請執行「02_啟動投影開始上課.bat」啟動課堂浮動工具列與投影服務。" -ForegroundColor Green
Pause
