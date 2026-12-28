@echo off
rem Builds the game if anything changed, then starts it.
setlocal
cd /d "%~dp0"
set "GODOT="
for /f "delims=" %%G in ('dir /s /b "%LOCALAPPDATA%\Microsoft\WinGet\Packages\Godot_v4.8*_mono_win64.exe" 2^>nul') do set "GODOT=%%G"
if not defined GODOT echo Godot 4.8 .NET was not found. Install it with: winget install GodotEngine.GodotEngine.Mono & pause & exit /b 1
"%ProgramFiles%\dotnet\dotnet.exe" build -v q game\RallyGame.sln || (pause & exit /b 1)
start "" "%GODOT%" --path "%~dp0game" %*
