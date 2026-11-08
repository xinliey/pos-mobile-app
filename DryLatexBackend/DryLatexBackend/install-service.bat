@echo off
rem One-time setup of the DryLatex server on the shop PC.
rem Right-click this file and choose "Run as administrator". It:
rem   1. copies this server folder to C:\DryLatexServer
rem   2. installs it as the Windows service "DryLatexServer": starts with Windows (nobody has to log in),
rem      starts after MySQL, and restarts by itself if it ever crashes
rem   3. opens port 5205 in the firewall for devices on the shop network
rem   4. starts it and checks that it answers
rem Running it again later from a newer server folder updates the installed server.
setlocal
set "SERVICE=DryLatexServer"
set "TARGET=C:\DryLatexServer"
set "PORT=5205"
set "RULE=DryLatex server"
rem the address the tablet app looks for (BaseUrl in DryLatexFrontend\Api.cs)
set "APP_IP=192.168.1.181"
set "SRC=%~dp0"
set "SRC=%SRC:~0,-1%"

echo ==== DryLatex server setup ====
echo.

net session >nul 2>&1
if errorlevel 1 (
    echo [X] This needs administrator rights.
    echo     Right-click install-service.bat and choose "Run as administrator".
    goto :fail
)

if not exist "%SRC%\DryLatexBackend.exe" (
    echo [X] DryLatexBackend.exe is not next to this file.
    echo     Run install-service.bat from inside the server folder made by build-server.bat.
    goto :fail
)
if not exist "%SRC%\appsettings.Local.json" (
    echo [X] appsettings.Local.json is missing, so the server would not know the database password.
    echo     Build the server again with build-server.bat on the computer that has that file.
    goto :fail
)

dotnet --list-runtimes 2>nul | findstr /R /C:"Microsoft\.AspNetCore\.App [89]\." /C:"Microsoft\.AspNetCore\.App [1-9][0-9]\." >nul
if errorlevel 1 (
    echo [X] ASP.NET Core Runtime 8 or newer is not installed on this PC.
    echo     Download "ASP.NET Core Runtime - Windows Hosting Bundle" from https://dotnet.microsoft.com/download
    echo     install it, then run this file again.
    goto :fail
)
echo [OK] ASP.NET Core Runtime found

rem an update: stop the installed version so its files can be replaced
sc query "%SERVICE%" >nul 2>&1
if not errorlevel 1 (
    echo Stopping the installed server ...
    sc stop "%SERVICE%" >nul 2>&1
    call :wait_for STOPPED 30
)

rem a server still open in a run.bat window would hold the port and block the service
netstat -ano | findstr /R /C:"TCP.*:%PORT% .*LISTENING" >nul
if not errorlevel 1 (
    echo [X] Port %PORT% is already in use, probably by the server open in a run.bat window.
    echo     Close that window, remove run.bat from the Startup folder if it is there, and run this again.
    goto :fail
)

if /I "%SRC%"=="%TARGET%" (
    echo Running from %TARGET% itself, nothing to copy.
) else (
    echo Copying the server to %TARGET% ...
    robocopy "%SRC%" "%TARGET%" /E /XD logs /R:3 /W:2 /NFL /NDL /NJH /NJS /NP >nul
    if errorlevel 8 (
        echo [X] Could not copy the files to %TARGET%.
        goto :fail
    )
)
echo [OK] Files in %TARGET%

set "EXE=%TARGET%\DryLatexBackend.exe"
sc query "%SERVICE%" >nul 2>&1
if errorlevel 1 (
    sc create "%SERVICE%" binPath= "%EXE%" start= delayed-auto DisplayName= "DryLatex Server" >nul
) else (
    sc config "%SERVICE%" binPath= "%EXE%" start= delayed-auto DisplayName= "DryLatex Server" >nul
)
if errorlevel 1 (
    echo [X] Could not register the Windows service.
    goto :fail
)
sc description "%SERVICE%" "Server for the DryLatex tablet app, port %PORT%. Problem logs: %TARGET%\logs" >nul
rem if it ever crashes: restart after 10 s, 30 s, then every 60 s
sc failure "%SERVICE%" reset= 86400 actions= restart/10000/restart/30000/restart/60000 >nul
sc failureflag "%SERVICE%" 1 >nul
echo [OK] Windows service "%SERVICE%" registered, starts with Windows

rem start after MySQL, so the database is there when the server starts
set "DB_SERVICE="
for /f "tokens=2" %%s in ('sc query state^= all ^| findstr /I /B /C:"SERVICE_NAME: MySQL" /C:"SERVICE_NAME: MariaDB"') do if not defined DB_SERVICE set "DB_SERVICE=%%s"
if defined DB_SERVICE (
    sc config "%SERVICE%" depend= "%DB_SERVICE%" >nul
    sc config "%DB_SERVICE%" start= auto >nul
    echo [OK] Starts after the MySQL service "%DB_SERVICE%"
) else (
    echo [!] No MySQL service found on this PC. The server needs MySQL running on this PC.
)

netsh advfirewall firewall delete rule name="%RULE%" >nul 2>&1
netsh advfirewall firewall add rule name="%RULE%" dir=in action=allow protocol=TCP localport=%PORT% remoteip=localsubnet profile=any >nul
if errorlevel 1 (
    echo [!] Could not open port %PORT% in the firewall. Allow it by hand in Windows Defender Firewall.
) else (
    echo [OK] Firewall: port %PORT% open for devices on the shop network
)

echo Starting the server ...
sc start "%SERVICE%" >nul 2>&1
call :wait_for RUNNING 30
if errorlevel 1 (
    echo [X] The server service did not start.
    echo     See why in Event Viewer: Windows Logs ^> Application, and in %TARGET%\logs
    echo     If Windows says it blocked DryLatexBackend.dll, Smart App Control is blocking it.
    goto :fail
)

echo Checking that it answers ...
set "TRIES=15"
:probe
set "CODE=000"
for /f %%c in ('curl -s -m 5 -o nul -w "%%{http_code}" http://localhost:%PORT%/api/Prices/today 2^>nul') do set "CODE=%%c"
if "%CODE%"=="200" goto :answered
set /a TRIES-=1
if %TRIES% GTR 0 (
    ping -n 3 127.0.0.1 >nul
    goto :probe
)
echo [!] The server is running but did not answer correctly (HTTP %CODE%).
if "%CODE%"=="000" (
    echo     No answer at all. See Event Viewer: Windows Logs ^> Application.
) else (
    echo     Probably the database: check that MySQL runs and the password in %TARGET%\appsettings.Local.json
)
echo     Details are in %TARGET%\logs
goto :fail

:answered
echo [OK] The server answers on port %PORT%
echo.
ipconfig | findstr /C:"%APP_IP%" >nul
if errorlevel 1 (
    echo [!] This PC's address is not %APP_IP%, but the tablet app looks for the server there.
    echo     This PC's addresses:
    ipconfig | findstr /C:"IPv4"
    echo     Give this PC the fixed address %APP_IP% in the router ^(DHCP reservation^).
    echo.
)

echo ==== Done ====
echo The DryLatex server is installed as a Windows service:
echo  - it starts by itself about 3 minutes after Windows starts, nobody needs to log in
echo  - it restarts by itself if it crashes
echo  - there is no window to keep open: do not use run.bat on this PC any more
echo  - problem logs: %TARGET%\logs
echo To update it later, run install-service.bat again from the new server folder.
echo To remove it, run uninstall-service.bat as administrator.
echo.
pause
exit /b 0

:fail
echo.
echo Setup did not finish.
pause
exit /b 1

rem waits until the service reaches state %1 (STOPPED or RUNNING), at most %2 seconds
:wait_for
set /a "LEFT=%~2"
:wait_loop
sc query "%SERVICE%" | find "%~1" >nul && exit /b 0
if %LEFT% LEQ 0 exit /b 1
set /a LEFT-=1
ping -n 2 127.0.0.1 >nul
goto :wait_loop
