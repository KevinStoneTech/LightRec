@echo off
title LightRec - Build do Instalador
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build_installer.ps1"
echo.
pause