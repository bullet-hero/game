@echo off
rem Double-click entry point: finds the build, asks to confirm it, packs the installer.
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "%~dp0build-installer.ps1" %*
pause
