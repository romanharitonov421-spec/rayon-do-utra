@echo off
setlocal
powershell.exe -NoLogo -NoProfile -STA -File "%~dp0Playtest.ps1" -Mode server
if errorlevel 1 (
  echo See START-HERE.txt for manual steps.
  pause
  exit /b 1
)
