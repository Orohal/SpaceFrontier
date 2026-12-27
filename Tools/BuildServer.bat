@echo off
setlocal
cd /d "%~dp0\.."
echo Building server...
dotnet build DedicatedServer/SpaceFrontier.DedicatedServer.csproj -c Release
if errorlevel 1 exit /b 1
echo Build OK.
