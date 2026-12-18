@echo off
setlocal
echo Open Assets/ship.scene and press Play. See SHIP.md for Steam links.
powershell.exe -NoLogo -NoProfile -STA -File "%~dp0Playtest.ps1" -Mode ship
if errorlevel 1 (
  echo See SHIP.md for manual steps.
  pause
  exit /b 1
)
