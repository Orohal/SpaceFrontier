@echo off
setlocal
cd /d "%~dp0\.."
echo Starting SPACE FRONTIER Dedicated Server...
"D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --headless --path DedicatedServer
