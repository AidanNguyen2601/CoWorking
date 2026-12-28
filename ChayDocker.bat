@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem Lay cong web tu .env (WEB_PORT), mac dinh 8171
set "WEB_PORT=8171"
if exist .env for /f "usebackq tokens=1,* delims==" %%a in (".env") do if /i "%%a"=="WEB_PORT" set "WEB_PORT=%%b"
docker compose up -d --build
if errorlevel 1 (echo LOI - xem thong bao phia tren & pause & exit /b 1)
echo Dang khoi dong... & timeout /t 25 >nul
docker compose ps
start http://localhost:%WEB_PORT%
pause
