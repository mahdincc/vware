@echo off
title VWare Dashboard
echo.
echo  ========================================
echo       VWare Dashboard Launcher
echo  ========================================
echo.

cd /d "%~dp0"

:: Check if Python is installed
python --version >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Python is not installed or not in PATH.
    echo Please install Python 3.8+ from https://www.python.org/
    pause
    exit /b 1
)

echo Starting VWare Dashboard Server...
echo.
echo Dashboard URL: http://localhost:8080/index.html
echo.
echo Press Ctrl+C to stop the server.
echo.

:: Start the server
python server.py

pause
