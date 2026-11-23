@echo off
title Bang Bang Rebirth
setlocal DisableDelayedExpansion
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Dev.ps1"
if errorlevel 1 pause
