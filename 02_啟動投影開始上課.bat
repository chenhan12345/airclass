@echo off
chcp 65001 >nul
set "ROOT=%~dp0"
set "CORE=%ROOT%core"

echo 正在啟動 AirPlay 投影接收介面與課堂浮動工具列...

:: 1. 啟動課堂浮動工具列
start "" powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "%ROOT%tools\classroom-toolbar.ps1"

:: 2. 尋找並啟動 core\ 內的 UxPlay Studio 主視窗程式
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$c='%CORE%'; $exe=Get-ChildItem -Path $c -Filter '*.exe' -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Name -notmatch 'unins|crash|elevate' } | Sort-Object { $_.Name -match 'studio|uxplay' } -Descending | Select-Object -First 1; if($exe){ Start-Process $exe.FullName -WorkingDirectory $exe.DirectoryName } else { Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show('找不到 core\ 內的投影主程式，請確認下載的是 AirClass-Classroom-Pack.zip（而非 Source code）。','AirClass',0,48) }"
