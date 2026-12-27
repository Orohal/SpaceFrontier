@echo off
setlocal
cd /d "%~dp0\.."

echo === SPACE FRONTIER Server Packaging ===

set BUILD_DIR=SpaceFrontierServer

echo Cleaning build directory...
if exist "%BUILD_DIR%" rmdir /s /q "%BUILD_DIR%"
mkdir "%BUILD_DIR%"
mkdir "%BUILD_DIR%\config"
mkdir "%BUILD_DIR%\Database"
mkdir "%BUILD_DIR%\Backups"
mkdir "%BUILD_DIR%\Logs"

echo Copying Godot runtime...
copy /y "D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" "%BUILD_DIR%\Godot_v4.8-stable_mono_win64_console.exe" >nul
copy /y "D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" "%BUILD_DIR%\Godot_v4.8-stable_mono_win64.exe" >nul

echo Copying project files (without .git)...
xcopy /s /e /y /q "DedicatedServer" "%BUILD_DIR%\DedicatedServer\" >nul
xcopy /s /e /y /q "Scripts" "%BUILD_DIR%\Scripts\" >nul
xcopy /s /e /y /q "Documentation" "%BUILD_DIR%\Documentation\" >nul
copy /y "export_presets.cfg" "%BUILD_DIR%\" >nul 2>nul

echo Copying config template...
copy /y "DedicatedServer\config\server.ini.template" "%BUILD_DIR%\config\server.ini" >nul

echo Creating start script (uses project-local path)...
(
echo @echo off
echo cd /d "%%~dp0"
echo Godot_v4.8-stable_mono_win64_console.exe --headless --path "%%~dp0DedicatedServer"
) > "%BUILD_DIR%\StartServer.bat"

echo Creating stop script...
(
echo @echo off
echo echo Use server console command: shutdown
echo echo Or close the server window.
) > "%BUILD_DIR%\StopServer.bat"

echo Creating README...
(
echo SPACE FRONTIER Dedicated Server
echo ==============================
echo.
echo Start: StartServer.bat
echo Stop:  StopServer.bat or type 'shutdown' in server console
echo.
echo Config: config\server.ini
echo Database: Database\spacefrontier.db
echo Logs: Logs\
echo Backups: Backups\
echo.
echo Default port: UDP 27015
echo Max players: 10
echo.
echo Requirements: .NET 10 Runtime (for Godot .NET)
echo Note: First run may take a few seconds to initialize.
) > "%BUILD_DIR%\README.txt"

echo.
echo === Build complete ===
echo Package: %BUILD_DIR%\
