@echo off
setlocal EnableExtensions

rem ============================================================
rem  push_level.bat - push one Bullet Hero level to Android
rem  Usage: push_level.bat <level-guid>
rem  Example: push_level.bat ea20647f-2ca5-4ffd-8961-5d2b9af137a2
rem ============================================================

set "PACKAGE=com.vertoker.BulletHero"
set "LOCAL_ROOT=%USERPROFILE%\AppData\LocalLow\vertoker\Bullet Hero\levels"
set "REMOTE_ROOT=/storage/emulated/0/Android/data/%PACKAGE%/files/levels"

if "%~1"=="" (
    echo [ERROR] Level GUID is required.
    echo Usage: %~nx0 ^<level-guid^>
    exit /b 1
)

set "GUID=%~1"
set "LOCAL_DIR=%LOCAL_ROOT%\%GUID%"
set "REMOTE_DIR=%REMOTE_ROOT%/%GUID%"

where adb >nul 2>&1
if errorlevel 1 (
    echo [ERROR] adb not found in PATH.
    exit /b 1
)

if not exist "%LOCAL_DIR%\" (
    echo [ERROR] Level folder not found:
    echo         %LOCAL_DIR%
    exit /b 1
)

echo [INFO] Waiting for device...
adb wait-for-device
if errorlevel 1 (
    echo [ERROR] No device connected.
    exit /b 1
)

echo [INFO] Preparing remote folder: %REMOTE_ROOT%
adb shell mkdir -p "%REMOTE_ROOT%"
if errorlevel 1 (
    echo [ERROR] Failed to create remote folder. Is the app installed?
    exit /b 1
)

rem remove old version so deleted files do not linger on device
adb shell rm -rf "%REMOTE_DIR%"

rem push the folder INTO levels root - adb names it after the source folder,
rem so the result is %REMOTE_ROOT%/%GUID% without duplicating the guid
echo [INFO] Pushing level %GUID% ...
adb push "%LOCAL_DIR%" "%REMOTE_ROOT%/"
if errorlevel 1 (
    echo [ERROR] Push failed.
    exit /b 1
)

echo [OK] Level %GUID% pushed successfully.
exit /b 0