@echo off
chcp 65001 >nul
set "ROOT=%~dp0"
set "STUDIO=%ROOT%core\uxplay-studio.exe"

if not exist "%STUDIO%" (
    echo [ERROR] Cannot find core\uxplay-studio.exe
    echo Please download AirClass-Classroom-Pack.zip from Releases Assets and extract all files.
    pause
    exit /b 1
)

start "" /D "%ROOT%core" "%STUDIO%"

if exist "%ROOT%tools\classroom-toolbar.ps1" (
    start "" powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "%ROOT%tools\classroom-toolbar.ps1"
)
