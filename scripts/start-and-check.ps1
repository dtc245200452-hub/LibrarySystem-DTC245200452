# Script tiền kiểm xung đột cổng và khởi chạy toàn bộ 5 container Đề tài 20
# Usage: powershell -ExecutionPolicy Bypass -File scripts\start-and-check.ps1

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   KHỞI CHẠY & KIỂM TRA HỆ THỐNG THƯ VIỆN PHÂN TÁN (ĐỀ 20)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

function Test-TcpPortInUse([int]$Port) {
    try {
        $listeners = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
        return ($listeners | Where-Object { $_.Port -eq $Port }).Count -gt 0
    } catch {
        return $false
    }
}

$envFile = Join-Path $repoRoot ".env"
$envMap = @{}
if (Test-Path $envFile) {
    Get-Content $envFile | Where-Object { $_ -match '^\s*[^#]\S+=' } | ForEach-Object {
        $parts = $_ -split '=', 2
        $envMap[$parts[0].Trim()] = $parts[1].Trim()
    }
}

$rmqPort = if ($envMap.ContainsKey("RABBITMQ_PORT")) { [int]$envMap["RABBITMQ_PORT"] } else { 5672 }
$rmqMgmtPort = if ($envMap.ContainsKey("RABBITMQ_MGMT_PORT")) { [int]$envMap["RABBITMQ_MGMT_PORT"] } else { 15672 }
$apiPort = if ($envMap.ContainsKey("API_PORT")) { [int]$envMap["API_PORT"] } else { 5000 }
$webPort = if ($envMap.ContainsKey("WEB_PORT")) { [int]$envMap["WEB_PORT"] } else { 5001 }

# Kiểm tra xung đột cổng 5672/15672 từ container bên ngoài (ví dụ edusubmit-rabbitmq) mà KHÔNG dừng container đó
$ourRmqRunning = (docker ps --filter "name=^/library-rabbitmq$" --format "{{.Names}}" 2>$null) -eq "library-rabbitmq"
if (-not $ourRmqRunning -and ((Test-TcpPortInUse $rmqPort) -or (Test-TcpPortInUse $rmqMgmtPort))) {
    Write-Host "[Cảnh báo] Cổng host $rmqPort/$rmqMgmtPort đang được dùng bởi dịch vụ khác (không can thiệp dịch vụ đó)." -ForegroundColor Yellow
    $rmqPort = 5673
    $rmqMgmtPort = 15673
    Write-Host "-> Tự động cấu hình ánh xạ cổng RabbitMQ của Đề 20 sang host $rmqPort / $rmqMgmtPort trong .env (nội bộ Docker vẫn dùng rabbitmq:5672)." -ForegroundColor Green

    $envMap["RABBITMQ_PORT"] = "$rmqPort"
    $envMap["RABBITMQ_MGMT_PORT"] = "$rmqMgmtPort"
    $envMap["API_PORT"] = "$apiPort"
    $envMap["WEB_PORT"] = "$webPort"
    $lines = $envMap.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }
    Set-Content -Path $envFile -Value $lines -Encoding UTF8
}

Write-Host "`n[1/3] Build và khởi chạy 5 container bằng Docker Compose..." -ForegroundColor Yellow
docker compose up -d --build
if ($LASTEXITCODE -ne 0) {
    Write-Host "-> Lỗi khi chạy docker compose up!" -ForegroundColor Red
    exit 1
}

Write-Host "`n[2/3] Chờ Library API (/healthz) đạt trạng thái Healthy..." -ForegroundColor Yellow
$healthy = $false
for ($i = 1; $i -le 30; $i++) {
    try {
        $resp = Invoke-WebRequest -Uri "http://localhost:$apiPort/healthz" -UseBasicParsing -TimeoutSec 3
        if ($resp.StatusCode -eq 200) {
            $healthy = $true
            Write-Host "-> /healthz trả về 200 OK sau $i giây!" -ForegroundColor Green
            Write-Host $resp.Content
            break
        }
    } catch {
        Start-Sleep -Seconds 2
    }
}

if (-not $healthy) {
    Write-Host "-> API chưa sẵn sàng sau thời gian chờ. Kiểm tra docker compose logs!" -ForegroundColor Red
    docker compose ps
    exit 1
}

Write-Host "`n[3/3] Trạng thái 5 container của Đề tài 20:" -ForegroundColor Yellow
docker compose ps

Write-Host "`nĐịa chỉ truy cập dịch vụ:" -ForegroundColor Cyan
Write-Host " - Web Client (Razor Pages + SignalR): http://localhost:$webPort" -ForegroundColor Green
Write-Host " - Library API & Swagger UI:           http://localhost:$apiPort/swagger" -ForegroundColor Green
Write-Host " - Health Check Endpoint:              http://localhost:$apiPort/healthz" -ForegroundColor Green
Write-Host " - RabbitMQ Management UI:             http://localhost:$rmqMgmtPort (guest / guest)" -ForegroundColor Green
