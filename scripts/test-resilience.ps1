# TN2: Kịch bản kiểm thử Chịu lỗi & Phục hồi khi Worker tạm dừng (Queue Accumulation -> Auto Recovery)
# Usage: powershell -ExecutionPolicy Bypass -File scripts\test-resilience.ps1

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
$rmqMgmtPort = if ($envMap.ContainsKey("RABBITMQ_MGMT_PORT")) { $envMap["RABBITMQ_MGMT_PORT"] } else { "15672" }
$baseUrl = "http://localhost:$apiPort"

$basicAuth = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("guest:guest"))
$rmqHeaders = @{ Authorization = "Basic $basicAuth" }

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   [TN2] THÍ NGHIỆM DỪNG WORKER & TÍCH LŨY HÀNG ĐỢI" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

try {
    Write-Host "`nBước 1: Dừng container reservation-worker..." -ForegroundColor Yellow
    docker compose stop reservation-worker | Out-Null
    Write-Host "-> Worker đã dừng." -ForegroundColor Red

    Write-Host "`nBước 2: Gửi 3 yêu cầu đặt mượn từ 3 độc giả ICTU khi Worker đang TẮT..." -ForegroundColor Yellow
    $books = Invoke-RestMethod -Uri "$baseUrl/books" -Method Get
    $targetBook = $books | Where-Object { $_.availableCopies -ge 3 } | Select-Object -First 1
    $users = Invoke-RestMethod -Uri "$baseUrl/users?role=Reader" -Method Get
    $resIds = @()

    for ($i = 0; $i -lt 3; $i++) {
        $body = @{ bookId = $targetBook.id; userId = $users[$i].id } | ConvertTo-Json
        $resp = Invoke-RestMethod -Uri "$baseUrl/reservations" -Method Post -Body $body -ContentType "application/json"
        if ($resp.status -ne "Pending") { throw "Expected Pending while worker stopped, got $($resp.status)" }
        $resIds += $resp.id
        Write-Host "   -> Đơn $($i+1): $($resp.id) (Status = $($resp.status))" -ForegroundColor Green
    }

    $readyCount = 0
    $unackedCount = 0
    for ($qWait = 1; $qWait -le 10; $qWait++) {
        Start-Sleep -Seconds 1
        $queueInfo = Invoke-RestMethod -Uri "http://localhost:$rmqMgmtPort/api/queues/%2f/book-reservations" -Headers $rmqHeaders
        $readyCount = [int]$queueInfo.messages_ready
        $unackedCount = [int]$queueInfo.messages_unacknowledged
        if ($readyCount -ge 3) { break }
    }
    Write-Host "-> RabbitMQ Queue 'book-reservations': Ready = $readyCount | Unacked = $unackedCount" -ForegroundColor Yellow
    if ($readyCount -lt 3) { throw "Expected >= 3 Ready messages in RabbitMQ, got $readyCount" }

    Write-Host "`nBước 3: Khởi động lại reservation-worker..." -ForegroundColor Yellow
    docker compose start reservation-worker | Out-Null

    Write-Host "`nBước 4: Chờ Worker tự kết nối lại và xử lý hết 3 đơn tồn đọng..." -ForegroundColor Yellow
    $allDone = $false
    for ($s = 1; $s -le 20; $s++) {
        Start-Sleep -Seconds 1
        $pendingLeft = 0
        foreach ($id in $resIds) {
            $r = Invoke-RestMethod -Uri "$baseUrl/reservations/$id" -Method Get
            if ($r.status -eq "Pending") { $pendingLeft++ }
        }
        Write-Host "   Giây $s : Còn $pendingLeft/3 đơn Pending"
        if ($pendingLeft -eq 0) { $allDone = $true; break }
    }
    if (-not $allDone) { throw "Worker không xử lý hết 3 đơn sau khi khởi động lại!" }

    # Dọn dẹp: hủy 3 đơn thử nghiệm để trả lại tồn kho ban đầu
    foreach ($id in $resIds) {
        $r = Invoke-RestMethod -Uri "$baseUrl/reservations/$id" -Method Get
        Write-Host "   -> Kết quả đơn $($id.Substring(0,8)): $($r.status)" -ForegroundColor Green
        if ($r.status -eq "Reserved") {
            Invoke-RestMethod -Uri "$baseUrl/reservations/$id/cancel" -Method Put | Out-Null
        }
    }

    Write-Host "`n=> [PASS] TN2 THÀNH CÔNG: Hệ thống bảo toàn 100% đơn khi Worker dừng và tự phục hồi!" -ForegroundColor Green
}
finally {
    docker compose start reservation-worker | Out-Null
}
