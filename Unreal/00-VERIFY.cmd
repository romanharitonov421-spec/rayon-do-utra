@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Scripts\Start.ps1" -Mode Verify
set "phx_exit=%ERRORLEVEL%"
pause
exit /b %phx_exit%
