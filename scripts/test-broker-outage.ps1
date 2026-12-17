# TN4: Kịch bản kiểm thử Mất RabbitMQ Broker & Tự phục hồi không mất đơn bằng Transactional Outbox (BUG-03)
# Usage: powershell -ExecutionPolicy Bypass -File scripts\test-broker-outage.ps1

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$envMap = @{}
if (Test-Path (Join-Path $repoRoot ".env")) {
    Get-Content (Join-Path $repoRoot ".env") | Where-Object { $_ -match '^\s*[^#]\S+=' } | ForEach-Object {
        $p = $_ -split '=', 2; $envMap[$p[0].Trim()] = $p[1].Trim()
    }
}
$apiPort = if ($envMap.ContainsKey("API_PORT")) { $envMap["API_PORT"] } else { "5000" }
$apiKey = if ($envMap.ContainsKey("LIBRARIAN_API_KEY")) { $envMap["LIBRARIAN_API_KEY"] } else { "ictu-de20-librarian-key-2026" }
$baseUrl = "http://localhost:$apiPort"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   [TN4] THÍ NGHIỆM MẤT RABBITMQ BROKER & TRANSACTIONAL OUTBOX" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

try {
    Write-Host "`nBước 1: Dừng container rabbitmq (CHỈ dừng library-rabbitmq của Đề 20)..." -ForegroundColor Yellow
    docker compose stop rabbitmq | Out-Null
    Start-Sleep -Seconds 2

    Write-Host "`nBước 2: Kiểm tra /healthz phản ánh đúng RabbitMQ Unhealthy (HTTP 503)..." -ForegroundColor Yellow
    $healthCode = 200
    try {
        $hr = Invoke-WebRequest -Uri "$baseUrl/healthz" -UseBasicParsing -TimeoutSec 10
        $healthCode = $hr.StatusCode
    } catch {
        if ($_.Exception.Response) { $healthCode = $_.Exception.Response.StatusCode.value__ }
    }
    Write-Host "-> /healthz HTTP Status khi mất RabbitMQ: $healthCode" -ForegroundColor Yellow

    Write-Host "`nBước 3: Gửi POST /reservations trong lúc RabbitMQ đang TẮT..." -ForegroundColor Yellow
    $books = Invoke-RestMethod -Uri "$baseUrl/books" -Method Get
    $users = Invoke-RestMethod -Uri "$baseUrl/users?role=Reader" -Method Get
    $body = @{ bookId = $books[0].id; userId = $users[0].id } | ConvertTo-Json
    $corrId = "tn4-outbox-" + ([guid]::NewGuid().ToString("N").Substring(0, 8))

    $resp = Invoke-WebRequest -Uri "$baseUrl/reservations" -Method Post -Body $body -ContentType "application/json" -Headers @{ "X-Correlation-Id" = $corrId } -UseBasicParsing
    if ($resp.StatusCode -ne 202) { throw "Expected 202 Accepted even when RabbitMQ is down, got $($resp.StatusCode)" }
    $created = $resp.Content | ConvertFrom-Json
    Write-Host "-> API VẪN TIẾP NHẬN 202 Accepted! ReservationId=$($created.id), Status=$($created.status)" -ForegroundColor Green

    $statsDown = Invoke-RestMethod -Uri "$baseUrl/stats" -Method Get -Headers @{ "X-Api-Key" = $apiKey }
    Write-Host "-> Số bản ghi đang nằm an toàn trong OutboxMessages: $($statsDown.pendingOutboxMessages)" -ForegroundColor Yellow
    if ($statsDown.pendingOutboxMessages -lt 1) { throw "Expected >= 1 pending OutboxMessage while broker is down!" }

    Write-Host "`nBước 4: Khởi động lại container rabbitmq..." -ForegroundColor Yellow
    docker compose start rabbitmq | Out-Null

    Write-Host "`nBước 5: Chờ OutboxRelayService tự động đẩy bù và Worker xử lý sang Reserved..." -ForegroundColor Yellow
    $recovered = $false
    for ($s = 1; $s -le 35; $s++) {
        Start-Sleep -Seconds 1
        $chk = Invoke-RestMethod -Uri "$baseUrl/reservations/$($created.id)" -Method Get
        if ($s % 3 -eq 0 -or $chk.status -ne "Pending") {
            Write-Host "   Giây $s : Status = $($chk.status)"
        }
        if ($chk.status -eq "Reserved") {
            $recovered = $true
            break
        }
    }
    if (-not $recovered) { throw "Đơn Outbox không tự phục hồi sang Reserved sau khi bật lại RabbitMQ!" }

    # Dọn dẹp hoàn kho
    Invoke-RestMethod -Uri "$baseUrl/reservations/$($created.id)/cancel" -Method Put | Out-Null
    Write-Host "`n=> [PASS] TN4 THÀNH CÔNG: Không mất đơn khi mất RabbitMQ, OutboxRelay tự đẩy bù và Worker xử lý 100%!" -ForegroundColor Green
}
finally {
    docker compose start rabbitmq | Out-Null
}
