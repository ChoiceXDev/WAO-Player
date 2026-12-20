@echo off
setlocal
cd /d "%~dp0"

set "EXE_MAIN=%~dp0WAO-Player.exe"
set "EXE_RELEASE=%~dp0WaoPlayer\bin\Release\net8.0-windows\WaoPlayer.exe"
set "EXE_DEBUG=%~dp0WaoPlayer\bin\Debug\net8.0-windows\WaoPlayer.exe"
set "PROJECT=%~dp0WaoPlayer\WaoPlayer.csproj"

if exist "%EXE_MAIN%" (
    start "" "%EXE_MAIN%"
    exit /b 0
)

if exist "%EXE_RELEASE%" (
    start "" "%EXE_RELEASE%"
    exit /b 0
)

if exist "%EXE_DEBUG%" (
    start "" "%EXE_DEBUG%"
    exit /b 0
)

where dotnet >nul 2>&1
if errorlevel 1 (
    echo .NET SDK wurde nicht gefunden. Bitte .NET 8 SDK installieren.
    pause
    exit /b 1
)

echo WAO Player wird gebaut...
dotnet build "%PROJECT%" -c Debug
if errorlevel 1 (
    echo Build fehlgeschlagen.
    pause
    exit /b 1
)

if exist "%EXE_DEBUG%" (
    start "" "%EXE_DEBUG%"
    exit /b 0
)

echo WaoPlayer.exe wurde nicht gefunden.
pause
exit /b 1
