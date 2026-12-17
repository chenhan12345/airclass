@echo off
chcp 65001 >nul
set "ROOT=%~dp0"
set "TOOLBAR=%ROOT%AirClassToolbar.exe"

if not exist "%TOOLBAR%" (
    echo [ERROR] Cannot find AirClassToolbar.exe
    echo Please download AirClass-Classroom-Pack.zip and extract all files.
    pause
    exit /b 1
)

start "" /D "%ROOT%" "%TOOLBAR%"
