@echo off
setlocal
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
set "RADAR_SCRIPT=C:\Users\feiji\Documents\ChatGPT\pc\POE2Radar\tools\RadarLauncher\Radar.ps1"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; if ((Get-FileHash -LiteralPath $env:RADAR_SCRIPT -Algorithm SHA256).Hash -ne '83CF39FBCA99C3D6A5E4290AAC519E0157687B711858797276CC41F751B40738') {throw 'Radar.ps1 missing or changed.'}; & $env:RADAR_SCRIPT -Mode Install"
if errorlevel 1 (
 echo Install failed. See error above.
 pause
 exit /b 1
)
echo Install OK
pause

