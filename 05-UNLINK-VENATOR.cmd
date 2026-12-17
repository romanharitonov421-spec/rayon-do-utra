@echo off
setlocal
powershell.exe -NoLogo -NoProfile -STA -File "%~dp0Playtest.ps1" -Mode unlink
if errorlevel 1 (
  echo See VENATOR.md for manual steps.
  pause
  exit /b 1
)
