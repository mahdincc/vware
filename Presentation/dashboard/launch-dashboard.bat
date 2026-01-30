@echo off
title VWare Dashboard
cd /d "%~dp0"

:: Check if Python is installed
python --version >nul 2>&1
if errorlevel 1 (
    echo Python is not installed. Please install Python 3.8+
    pause
    exit /b 1
)

:: Start the server in background and open browser
echo Starting VWare Dashboard...
echo Browser will open automatically when server is ready.
echo.
python server.py
