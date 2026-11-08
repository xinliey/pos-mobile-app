@echo off
rem Removes the DryLatex server Windows service and its firewall rule.
rem Right-click this file and choose "Run as administrator".
rem The files in C:\DryLatexServer, its settings and logs are left in place.
setlocal
set "SERVICE=DryLatexServer"
set "RULE=DryLatex server"

net session >nul 2>&1
if errorlevel 1 (
    echo [X] This needs administrator rights.
    echo     Right-click uninstall-service.bat and choose "Run as administrator".
    goto :end
)

sc query "%SERVICE%" >nul 2>&1
if errorlevel 1 (
    echo The %SERVICE% service is not installed.
) else (
    echo Stopping and removing the %SERVICE% service ...
    sc stop "%SERVICE%" >nul 2>&1
    ping -n 6 127.0.0.1 >nul
    sc delete "%SERVICE%" >nul
    if errorlevel 1 (
        echo [X] Could not remove the service.
    ) else (
        echo [OK] Service removed
    )
)
netsh advfirewall firewall delete rule name="%RULE%" >nul 2>&1
echo [OK] Firewall rule removed
echo The files in C:\DryLatexServer were not deleted.

:end
echo.
pause
