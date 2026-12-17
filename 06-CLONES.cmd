@echo off
setlocal
echo Open Assets/clones.scene and press Play. See VENATOR.md for Steam links.
powershell.exe -NoLogo -NoProfile -STA -File "%~dp0Playtest.ps1" -Mode clones
if errorlevel 1 (
  echo See VENATOR.md for manual steps.
  pause
  exit /b 1
)
