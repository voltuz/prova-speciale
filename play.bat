@echo off
rem Starts the game. Rebuilds "build\Prova Speciale\Prova Speciale.exe" first if anything changed since the last time.
setlocal
cd /d "%~dp0"
set "EXE=%~dp0build\Prova Speciale\Prova Speciale.exe"
powershell -NoProfile -Command "$e='%EXE%'; if(-not(Test-Path $e)){exit 1}; $t=(Get-Item $e).LastWriteTime; $n=Get-ChildItem game,sim -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.godot)\\' -and $_.LastWriteTime -gt $t } | Select-Object -First 1; if($n){exit 1}; exit 0"
if not errorlevel 1 goto run

echo Building Prova Speciale, about 10 seconds...
set "GODOT="
for /f "delims=" %%G in ('dir /s /b "%LOCALAPPDATA%\Microsoft\WinGet\Packages\Godot_v4.8*_mono_win64.exe" 2^>nul') do set "GODOT=%%G"
if not defined GODOT echo The build tool is missing. Install it with: winget install GodotEngine.GodotEngine.Mono & pause & exit /b 1
if not exist "build\Prova Speciale" mkdir "build\Prova Speciale"
rem Exporting also imports new pictures and compiles the code. Not the console version of Godot: it would wait for the compiler, which stays ready for ten minutes.
start "" /b /wait "%GODOT%" --headless --path game --export-release Windows "../build/Prova Speciale/Prova Speciale.exe" >build\export.log 2>&1
if errorlevel 1 echo The build failed, is the game still running? Details are in build\export.log & pause & exit /b 1
rem When the code doesn't compile, Godot reports success all the same and leaves a game without its program.
findstr /c:"Failed to build project" build\export.log >nul
if not errorlevel 1 del "%EXE%" & "%ProgramFiles%\dotnet\dotnet.exe" build -v q game\RallyGame.sln & echo The code does not compile, see above. & pause & exit /b 1
if not exist "%EXE%" echo The build failed. Details are in build\export.log & pause & exit /b 1

:run
start "" "%EXE%" %*
