@echo off
chcp 65001 >nul
cd /d "%~dp0"
docker compose up -d --build
if errorlevel 1 (echo LOI - xem thong bao phia tren & pause & exit /b 1)
echo Dang khoi dong... & timeout /t 25 >nul
docker compose ps
start http://localhost:8170
pause
