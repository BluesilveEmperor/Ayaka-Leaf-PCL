@echo off
rem AyakaLauncher CA certificate installer - starts the PowerShell installer with execution policy bypass
setlocal
set "SCRIPT=%~dp0Install-AyakaCA.ps1"
if not exist "%SCRIPT%" (
    echo [Error] Install-AyakaCA.ps1 not found next to this launcher.
    pause
    exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" %*
set "RC=%ERRORLEVEL%"
if "%~1"=="" pause
exit /b %RC%
