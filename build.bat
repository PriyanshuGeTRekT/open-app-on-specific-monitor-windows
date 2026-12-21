@echo off
setlocal
cd /d "%~dp0"
echo Building MonitorPin (Release)...
dotnet build MonitorPin.csproj -c Release -nologo
if errorlevel 1 (
  echo Build failed.
  exit /b 1
)
if not exist dist mkdir dist
copy /y "bin\Release\net48\MonitorPin.exe" "dist\MonitorPin.exe" >nul
echo.
echo Done: dist\MonitorPin.exe
endlocal
