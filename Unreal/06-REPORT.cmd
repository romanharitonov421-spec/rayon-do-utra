@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Scripts\Report.ps1"
set "phx_exit=%ERRORLEVEL%"
pause
exit /b %phx_exit%
