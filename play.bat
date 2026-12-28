@echo off
rem Starts the game. Rebuilds "build\Prova Speciale\Prova Speciale.exe" first if anything changed since the last time.
setlocal
cd /d "%~dp0"
set "EXE=%~dp0build\Prova Speciale\Prova Speciale.exe"
powershell -NoProfile -Command "$e='%EXE%'; if(-not(Test-Path $e)){exit 1}; $t=(Get-Item $e).LastWriteTime; $n=Get-ChildItem game,sim -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.godot)\\' -and $_.LastWriteTime -gt $t } | Select-Object -First 1; if($n){exit 1}; exit 0"
if not errorlevel 1 goto run

echo Building Prova Speciale, about 20 seconds...
set "GODOT="
for /f "delims=" %%G in ('dir /s /b "%LOCALAPPDATA%\Microsoft\WinGet\Packages\Godot_v4.8*_mono_win64_console.exe" 2^>nul') do set "GODOT=%%G"
if not defined GODOT echo The build tool is missing. Install it with: winget install GodotEngine.GodotEngine.Mono & pause & exit /b 1
if not exist "build\Prova Speciale" mkdir "build\Prova Speciale"
"%ProgramFiles%\dotnet\dotnet.exe" build -v q game\RallyGame.sln || (pause & exit /b 1)
rem The console version of Godot closes only when everything it started has closed too. Compiler helpers stay for ten minutes, so do without them.
set "UseSharedCompilation=false"
set "MSBUILDDISABLENODEREUSE=1"
"%GODOT%" --headless --import --path game >nul 2>&1
"%GODOT%" --headless --path game --export-release Windows "../build/Prova Speciale/Prova Speciale.exe" >build\export.log 2>&1
if errorlevel 1 echo The build failed, is the game still running? Details are in build\export.log & pause & exit /b 1

:run
start "" "%EXE%" %*
