@echo off
setlocal EnableExtensions

rem ============================================================
rem  pull_level.bat - pull one Bullet Hero level from Android
rem  Usage: pull_level.bat <level-guid>
rem  Example: pull_level.bat ea20647f-2ca5-4ffd-8961-5d2b9af137a2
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
set "STAGING_ROOT=%TEMP%\bh_pull_%GUID%"

where adb >nul 2>&1
if errorlevel 1 (
    echo [ERROR] adb not found in PATH.
    exit /b 1
)

echo [INFO] Waiting for device...
adb wait-for-device
if errorlevel 1 (
    echo [ERROR] No device connected.
    exit /b 1
)

adb shell ls "%REMOTE_DIR%" >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Level folder not found on device:
    echo         %REMOTE_DIR%
    exit /b 1
)

if not exist "%LOCAL_ROOT%\" mkdir "%LOCAL_ROOT%"
if errorlevel 1 (
    echo [ERROR] Failed to create local folder: %LOCAL_ROOT%
    exit /b 1
)

rem pull into a staging folder first, so a failed pull never destroys
rem the local copy; adb names the result after the source folder
if exist "%STAGING_ROOT%\" rmdir /s /q "%STAGING_ROOT%"
mkdir "%STAGING_ROOT%"

echo [INFO] Pulling level %GUID% ...
adb pull "%REMOTE_DIR%" "%STAGING_ROOT%\"
if errorlevel 1 (
    echo [ERROR] Pull failed.
    rmdir /s /q "%STAGING_ROOT%"
    exit /b 1
)

rem remove old version so deleted files do not linger locally
if exist "%LOCAL_DIR%\" rmdir /s /q "%LOCAL_DIR%"
if exist "%LOCAL_DIR%\" (
    echo [ERROR] Failed to remove old local folder. Is it open in the game or editor?
    echo         Pulled copy kept at: %STAGING_ROOT%\%GUID%
    exit /b 1
)

move "%STAGING_ROOT%\%GUID%" "%LOCAL_ROOT%\" >nul
if errorlevel 1 (
    echo [ERROR] Failed to move level into %LOCAL_ROOT%
    echo         Pulled copy kept at: %STAGING_ROOT%\%GUID%
    exit /b 1
)
rmdir /s /q "%STAGING_ROOT%"

echo [OK] Level %GUID% pulled successfully.
exit /b 0
