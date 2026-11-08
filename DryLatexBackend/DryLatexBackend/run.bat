@echo off
rem Starts the server in this window; close the window to stop it.
rem Not for a PC where install-service.bat installed the server as a Windows service (it already runs there).
cd /d "%~dp0"
dotnet DryLatexBackend.dll
pause
