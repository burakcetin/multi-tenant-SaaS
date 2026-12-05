@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

rem Her şeyi build eder ve ayağa kaldırır: PostgreSQL, RabbitMQ, iki API, OCR, web arayüzü, Loki, Prometheus, Tempo, Grafana.
rem Proje adı Visual Studio (docker-compose.dcproj) ile aynı; ikisi aynı container'ları kullanır.
set PROJECT=expense-platform

docker info >nul 2>&1
if errorlevel 1 (
    echo Docker çalışmıyor. Docker Desktop'ı açıp tekrar deneyin.
    pause
    exit /b 1
)

echo İmajlar build ediliyor, container'lar başlatılıyor. İlk seferde birkaç dakika sürer...
docker compose -p %PROJECT% up -d --build --wait
if errorlevel 1 (
    echo.
    echo Başlatılamadı. Ayrıntı için: docker compose -p %PROJECT% logs
    pause
    exit /b 1
)

echo.
echo Hazır.
echo   Web arayüzü      http://localhost:5000
echo   Expense API      http://localhost:5001/swagger
echo   Notification API http://localhost:5002/swagger
echo   OCR              http://localhost:5003/docs
echo   Grafana          http://localhost:3000/d/expense-performance
echo   Trace'ler        http://localhost:3000/d/expense-traces
echo   Prometheus       http://localhost:9090
echo   RabbitMQ         http://localhost:15672  [guest / guest]
echo.
echo Durdurmak için:            docker compose -p %PROJECT% down
echo Veritabanını sıfırlamak:   docker compose -p %PROJECT% down -v

start "" http://localhost:5000
endlocal
