@echo off
rem One click on the shop PC: gets the latest code, builds the server and installs it as the Windows service
rem "DryLatexServer" (starts with Windows). Double-click it, then answer Yes when Windows asks for permission.
rem The old server keeps running until the new one is built, so a failed build changes nothing.
rem Needs on this PC: the .NET SDK (comes with Visual Studio) and appsettings.Local.json (database password).
setlocal
cd /d "%~dp0"
set "DONE=[OK] The new server is installed and running."
if "%~1"=="pulled" goto :build

set "GIT=git"
where git >nul 2>nul && goto :pull
rem not installed on its own: use the one inside Visual Studio
for /d %%v in ("%ProgramFiles%\Microsoft Visual Studio\*") do for /d %%e in ("%%v\*") do (
    if exist "%%e\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe" set "GIT=%%e\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe"
)

:pull
echo ==== 1 of 3: getting the latest code ====
rem starts this file again after the download, because the download can replace this file while it runs
"%GIT%" pull --ff-only && "%~f0" pulled
echo.
echo [!] Could not get the latest code. Read the lines above (no internet, or files changed on this PC).
choice /C YN /N /M "Install the code that is already in this folder? [Y/N] "
if errorlevel 2 goto :fail
set "DONE=[!] Installed and running, but with the code that was already in this folder, NOT the latest."

:build
echo.
echo ==== 2 of 3: building ====
set "ONE_CLICK=1"
call "%~dp0build-server.bat"
if errorlevel 1 exit /b 1

echo ==== 3 of 3: installing ====
echo Windows now asks for permission: answer Yes. The result shows in a new window.
set "INSTALL=%CD%\server\install-service.bat"
powershell -NoProfile -Command "try { $p = Start-Process -FilePath $env:INSTALL -Verb RunAs -Wait -PassThru -ErrorAction Stop; if ($p.ExitCode -eq 0) { exit 0 } } catch { }; exit 1"
if errorlevel 1 (
    echo.
    echo [X] The new server was not installed, or it did not start. See the other window, or answer Yes next time.
    goto :fail
)
echo.
echo %DONE%
echo.
pause
exit /b 0

:fail
echo.
pause
exit /b 1
