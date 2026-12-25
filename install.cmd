@echo off
rem XPerienceME setup launcher: makes sure .NET 2.0 is present, then opens Setup.
setlocal
cd /d "%~dp0"
reg query "HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v2.0.50727" /v Install 2>nul | find "0x1" >nul
if not errorlevel 1 goto run
if exist "NetFx20SP2_x86.exe" goto dotnet
echo XPerienceME needs Microsoft .NET Framework 2.0 SP2 or 3.5 SP1.
echo Install it, then run this file again.
pause
exit /b 1
:dotnet
echo Installing Microsoft .NET Framework 2.0 SP2...
start /wait NetFx20SP2_x86.exe
reg query "HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v2.0.50727" /v Install 2>nul | find "0x1" >nul
if errorlevel 1 (echo .NET was not installed. & pause & exit /b 1)
:run
start "" "XPerienceME.exe" /setup
