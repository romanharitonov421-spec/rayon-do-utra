@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Scripts\Start.ps1" -Mode Join
set "phx_exit=%ERRORLEVEL%"
if not "%phx_exit%"=="0" pause
exit /b %phx_exit%
