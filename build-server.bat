@echo off
rem Builds the PC server into the "server" folder next to this file.
rem Double-click it after changing the server code, then start the server with server\run.bat.
rem Building needs the .NET SDK (comes with Visual Studio).
rem Running it only needs the ASP.NET Core runtime 8 or newer on the server PC.
setlocal
cd /d "%~dp0"

set "PROJECT=DryLatexBackend\DryLatexBackend\DryLatexBackend.csproj"
set "OUT=server"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [X] dotnet was not found. Install Visual Studio or the .NET SDK first.
    goto :fail
)

if not exist "DryLatexBackend\DryLatexBackend\appsettings.Local.json" (
    echo [X] DryLatexBackend\DryLatexBackend\appsettings.Local.json is missing.
    echo     It holds the database password. Copy appsettings.Local.example.json to that name and fill it in.
    goto :fail
)

echo Building the server into "%OUT%" ...
echo If the server is running from that folder, close its run.bat window first.
echo.

rem RollForward=Major: runs on ASP.NET Core 8, or on a newer version when 8 is not installed
rem ErrorsOnly: old code warnings are hidden so a real error stands out
dotnet publish "%PROJECT%" -c Release -o "%OUT%" --nologo -p:RollForward=Major -clp:ErrorsOnly
if errorlevel 1 (
    echo.
    echo [X] Build failed. Read the red lines above.
    echo     "being used by another process" means the server is still running: close run.bat and try again.
    goto :fail
)

rem the start script, in case the folder is new
if not exist "%OUT%\run.bat" (
    > "%OUT%\run.bat" (
        echo @echo off
        echo rem always run from the folder this file is in, wherever the server folder was copied to
        echo cd /d "%%~dp0"
        echo dotnet DryLatexBackend.dll
        echo pause
    )
)

echo.
echo [OK] Server built in "%CD%\%OUT%"
echo      Start it with %OUT%\run.bat. To move it to the shop PC, copy the whole "%OUT%" folder.
echo      The folder holds the database password (appsettings.Local.json): do not share it or put it in git.
echo.
pause
exit /b 0

:fail
echo.
pause
exit /b 1
