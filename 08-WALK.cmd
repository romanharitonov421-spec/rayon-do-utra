@echo off
setlocal
echo Open Assets/walk.scene and press Play. See WALK.md for Steam links.
powershell.exe -NoLogo -NoProfile -STA -File "%~dp0Playtest.ps1" -Mode walk
if errorlevel 1 (
  echo See WALK.md for manual steps.
  pause
  exit /b 1
)
