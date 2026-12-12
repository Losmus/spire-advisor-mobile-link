@echo off
chcp 65001 >nul
title SpireAdvisor Mobile Link - PC LAN Server
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start_pc_lan_server.ps1" %*
if errorlevel 1 (
    echo.
    pause
)
