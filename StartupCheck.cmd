@echo off
setlocal EnableExtensions DisableDelayedExpansion
title MorphCursor
echo MorphCursor - Startup check
ver
echo.
set "result=20"
if not exist "%~dp0MorphCursor.exe" goto missing
if /i "%PROCESSOR_ARCHITECTURE%"=="x86" if not defined PROCESSOR_ARCHITEW6432 goto x86
echo Checking display scaling, stable settings and offline rendering...
echo No cursor changes, settings writes or data uploads.
echo.
"%~dp0MorphCursor.exe" --startup-check
set "result=%errorlevel%"
if "%result%"=="0" goto passed
if "%result%"=="11" echo Display scaling check failed.
if "%result%"=="12" echo Settings or preset check failed.
if "%result%"=="13" echo Could not create the settings window.
if "%result%"=="14" echo Could not render the settings window.
echo Check failed. Please report the code and the app version.
goto finish
:missing
echo MorphCursor.exe is missing. Extract the complete ZIP before running.
goto finish
:x86
set "result=21"
echo This 32-bit Windows installation cannot run the x64 build.
goto finish
:passed
echo OK. This check does not test the tray, recovery guard or cursor takeover.
:finish
echo.
echo MorphCursor result code = %result%
if /i not "%~1"=="--no-pause" pause
exit /b %result%
