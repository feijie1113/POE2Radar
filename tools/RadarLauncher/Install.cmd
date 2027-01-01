@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Radar.ps1" -Mode Install
if errorlevel 1 exit /b 1
echo Install OK
pause
