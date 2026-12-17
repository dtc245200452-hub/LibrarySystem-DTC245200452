# TN3: Kịch bản kiểm thử Poison Message -> Dead-Letter Queue (DLQ) & Cô lập lỗi không làm tắc Queue chính
# Usage: powershell -ExecutionPolicy Bypass -File scripts\test-dlq-retry.ps1

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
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
Write-Host "   [TN3] THÍ NGHIỆM POISON MESSAGE & DEAD-LETTER QUEUE" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# 1. Đọc số lượng message hiện có trong DLQ trước khi bơm
$dlqBefore = (Invoke-RestMethod -Uri "http://localhost:$rmqMgmtPort/api/queues/%2f/book-reservations.dlq" -Headers $rmqHeaders).messages
Write-Host "`n[1/3] Số message trong 'book-reservations.dlq' trước thí nghiệm: $dlqBefore" -ForegroundColor Yellow

# 2. Bơm 1 thông điệp JSON hỏng (Poison Message) vào queue chính
Write-Host "`n[2/3] Bơm 1 Poison Message (JSON không hợp lệ) vào 'book-reservations'..." -ForegroundColor Yellow
$poisonBody = @{
    properties = @{ correlation_id = "tn3-poison-test"; delivery_mode = 2 }
    routing_key = "book-reservations"
    payload = "{broken_json_payload_for_dlq_test"
    payload_encoding = "string"
} | ConvertTo-Json -Depth 4

$pubRes = Invoke-RestMethod -Uri "http://localhost:$rmqMgmtPort/api/exchanges/%2f/amq.default/publish" -Method Post -Headers $rmqHeaders -Body $poisonBody -ContentType "application/json"
if (-not $pubRes.routed) { throw "Không đẩy được poison message vào queue chính!" }

$dlqAfter = $dlqBefore
for ($w = 1; $w -le 10; $w++) {
    Start-Sleep -Seconds 1
    $dlqAfter = [int](Invoke-RestMethod -Uri "http://localhost:$rmqMgmtPort/api/queues/%2f/book-reservations.dlq" -Headers $rmqHeaders).messages
    if ($dlqAfter -gt $dlqBefore) { break }
}
Write-Host "-> Số message trong 'book-reservations.dlq' sau thí nghiệm: $dlqAfter" -ForegroundColor Green
if ($dlqAfter -le $dlqBefore) { throw "Poison message chưa được định tuyến sang DLQ!" }

# 3. Kiểm chứng Worker vẫn khỏe mạnh xử lý đơn hợp lệ tiếp theo
Write-Host "`n[3/3] Gửi 1 đơn hợp lệ ngay sau Poison Message để kiểm chứng Queue không bị tắc..." -ForegroundColor Yellow
$books = Invoke-RestMethod -Uri "$baseUrl/books" -Method Get
$users = Invoke-RestMethod -Uri "$baseUrl/users?role=Reader" -Method Get
$validBody = @{ bookId = $books[0].id; userId = $users[0].id } | ConvertTo-Json
$created = Invoke-RestMethod -Uri "$baseUrl/reservations" -Method Post -Body $validBody -ContentType "application/json"

$ok = $false
for ($i = 1; $i -le 10; $i++) {
    Start-Sleep -Seconds 1
    $chk = Invoke-RestMethod -Uri "$baseUrl/reservations/$($created.id)" -Method Get
    if ($chk.status -eq "Reserved") { $ok = $true; break }
}
if (-not $ok) { throw "Worker không xử lý được đơn hợp lệ sau poison message!" }

# Hoàn kho sạch sau test
Invoke-RestMethod -Uri "$baseUrl/reservations/$($created.id)/cancel" -Method Put | Out-Null
Write-Host "-> Đơn hợp lệ $($created.id) đã được xử lý Reserved bình thường và hoàn kho sạch sẽ." -ForegroundColor Green
Write-Host "`n=> [PASS] TN3 THÀNH CÔNG: Poison Message đã được cô lập vào DLQ, hệ thống tiếp tục vận hành trơn tru!" -ForegroundColor Green
