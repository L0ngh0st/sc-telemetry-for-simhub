@echo off
rem Double-click to install the SC Telemetry ShakeIt profile. Close SimHub first.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-ScProfiles.ps1"
echo.
pause
