@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Uninstall-MorphCursor.ps1"
if errorlevel 1 (
  echo.
  echo Uninstallation failed. See the message above.
  pause
)
