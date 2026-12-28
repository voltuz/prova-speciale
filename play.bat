@echo off
rem Starts the game. Rebuilds "build\Rally Game\Rally Game.exe" first if anything changed since the last time.
setlocal
cd /d "%~dp0"
set "EXE=%~dp0build\Rally Game\Rally Game.exe"
powershell -NoProfile -Command "$e='%EXE%'; if(-not(Test-Path $e)){exit 1}; $t=(Get-Item $e).LastWriteTime; $n=Get-ChildItem game,sim -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.godot)\\' -and $_.LastWriteTime -gt $t } | Select-Object -First 1; if($n){exit 1}; exit 0"
if not errorlevel 1 goto run

echo Building Rally Game, about 20 seconds...
set "GODOT="
for /f "delims=" %%G in ('dir /s /b "%LOCALAPPDATA%\Microsoft\WinGet\Packages\Godot_v4.8*_mono_win64_console.exe" 2^>nul') do set "GODOT=%%G"
if not defined GODOT echo The build tool is missing. Install it with: winget install GodotEngine.GodotEngine.Mono & pause & exit /b 1
if not exist "build\Rally Game" mkdir "build\Rally Game"
"%ProgramFiles%\dotnet\dotnet.exe" build -v q game\RallyGame.sln || (pause & exit /b 1)
"%GODOT%" --headless --import --path game >nul 2>&1
"%GODOT%" --headless --path game --export-release Windows "../build/Rally Game/Rally Game.exe" >build\export.log 2>&1
if errorlevel 1 echo The build failed, is the game still running? Details are in build\export.log & pause & exit /b 1

:run
start "" "%EXE%" %*
