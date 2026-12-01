@echo off
rem Builds a signed EmoTracker Android release APK. Double-click to run.
rem The work is done by build-release-apk.ps1 next to this file.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-release-apk.ps1"
echo.
pause
