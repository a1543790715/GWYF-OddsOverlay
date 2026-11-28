@echo off
chcp 65001 >nul
title GWYF Odds Overlay
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Uninstall
echo.
pause
