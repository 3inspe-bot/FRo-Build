@echo off
rem FRo Windows Update, by F4RIS: turns Windows Update on or off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0FRo-WindowsUpdate.ps1" %*
