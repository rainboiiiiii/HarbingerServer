@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>&1
if errorlevel 1 (
    echo .NET SDK was not found. Install the .NET 8 SDK and try again.
    pause
    exit /b 1
)

echo Starting Harbinger server...
echo Swagger: http://localhost:5276/swagger
echo Health:  http://localhost:5276/health
echo.

dotnet run --launch-profile http
if errorlevel 1 (
    echo.
    echo Server exited with an error.
    pause
)
