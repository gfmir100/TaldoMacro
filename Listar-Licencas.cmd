@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\manage-licenses.ps1" list
pause
