@echo off
powershell -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 exit /b %errorlevel%
echo.
echo Run "%~dp0dist\SnapStash.exe" to start SnapStash v2!
