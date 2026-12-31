@echo off
setlocal
cd /d "%~dp0"
if not defined AETHER_DATA_DIR set "AETHER_DATA_DIR=%CD%\.tools\Aether-data"
if not defined DOTNET_CLI_HOME set "DOTNET_CLI_HOME=%CD%\.tools"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
if exist ".tools\dotnet\dotnet.exe" (
    set "AETHER_DOTNET=%CD%\.tools\dotnet\dotnet.exe"
) else (
    set "AETHER_DOTNET=dotnet"
)
"%AETHER_DOTNET%" run --project "src\Desktop\Assistant.App\Assistant.App.csproj" --configuration Release
if errorlevel 1 pause
