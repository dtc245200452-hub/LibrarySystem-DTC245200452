# TN1: Kịch bản kiểm thử tự động toàn diện hệ thống phân tán (E2E + Auth + Cancel + Audit + Correlation ID)
# Usage: powershell -ExecutionPolicy Bypass -File scripts\test-system.ps1

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$envMap = @{}
if (Test-Path (Join-Path $repoRoot ".env")) {
    Get-Content (Join-Path $repoRoot ".env") | Where-Object { $_ -match '^\s*[^#]\S+=' } | ForEach-Object {
        $p = $_ -split '=', 2; $envMap[$p[0].Trim()] = $p[1].Trim()
    }
}

$apiPort = if ($envMap.ContainsKey("API_PORT")) { $envMap["API_PORT"] } else { "5000" }
$apiKey = if ($envMap.ContainsKey("LIBRARIAN_API_KEY")) { $envMap["LIBRARIAN_API_KEY"] } else { "ictu-de20-librarian-key-2026" }
$libUser = if ($envMap.ContainsKey("LIBRARIAN_USERNAME")) { $envMap["LIBRARIAN_USERNAME"] } else { "librarian" }
$libPass = if ($envMap.ContainsKey("LIBRARIAN_PASSWORD")) { $envMap["LIBRARIAN_PASSWORD"] } else { "Librarian@2026" }
$baseUrl = "http://localhost:$apiPort"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   [TN1] KIỂM THỬ TOÀN DIỆN HỆ THỐNG PHÂN TÁN (ĐỀ 20)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# 1. Health Check
Write-Host "`n[1/7] Kiểm tra Health Check (/healthz)..." -ForegroundColor Yellow
$health = Invoke-RestMethod -Uri "$baseUrl/healthz" -Method Get
if ($health.status -ne "Healthy") { throw "Health status is $($health.status)" }
Write-Host "-> Health: $($health.status) ($($health.totalDuration))" -ForegroundColor Green

# 2. Tra cứu danh sách & chi tiết sách + độc giả ICTU
Write-Host "`n[2/7] Tra cứu danh sách sách (GET /books), chi tiết sách (GET /books/{id}) và độc giả ICTU..." -ForegroundColor Yellow
$books = Invoke-RestMethod -Uri "$baseUrl/books" -Method Get
$targetBook = $books | Where-Object { $_.title -like "*Designing Data-Intensive*" } | Select-Object -First 1
if (-not $targetBook) { $targetBook = $books[0] }
$detail = Invoke-RestMethod -Uri "$baseUrl/books/$($targetBook.id)" -Method Get
$users = Invoke-RestMethod -Uri "$baseUrl/users?role=Reader" -Method Get
$datUser = $users | Where-Object { $_.studentCode -eq "DTC245200452" } | Select-Object -First 1
if (-not $datUser) { throw "Không tìm thấy sinh viên seed DTC245200452!" }
Write-Host "-> Tổng số sách: $($books.Count) | Sách thử nghiệm: '$($detail.title)' ($($detail.availableCopies)/$($detail.totalCopies) bản)" -ForegroundColor Green
Write-Host "-> Độc giả thử nghiệm: $($datUser.fullName) ($($datUser.studentCode))" -ForegroundColor Green
$initialCopies = $detail.availableCopies

# 3. Gửi yêu cầu đặt mượn kèm X-Correlation-Id
Write-Host "`n[3/7] Gửi yêu cầu đặt mượn bất đồng bộ (POST /reservations)..." -ForegroundColor Yellow
$corrId = "tn1-" + ([guid]::NewGuid().ToString("N").Substring(0, 10))
$body = @{ bookId = $targetBook.id; userId = $datUser.id } | ConvertTo-Json
$postResp = Invoke-WebRequest -Uri "$baseUrl/reservations" -Method Post -Body $body -ContentType "application/json" -Headers @{ "X-Correlation-Id" = $corrId } -UseBasicParsing
if ($postResp.StatusCode -ne 202) { throw "Expected 202 Accepted, got $($postResp.StatusCode)" }
$created = $postResp.Content | ConvertFrom-Json
$resId = $created.id
if ($created.status -ne "Pending") { throw "Expected string enum 'Pending', got '$($created.status)'" }
Write-Host "-> 202 Accepted | ReservationId: $resId | Status: $($created.status) | CorrelationId: $corrId" -ForegroundColor Green

# 4. Đợi Worker xử lý sang Reserved
Write-Host "`n[4/7] Chờ Worker tiêu thụ RabbitMQ và chuyển trạng thái sang Reserved..." -ForegroundColor Yellow
$finalStatus = "Pending"
for ($i = 1; $i -le 15; $i++) {
    Start-Sleep -Seconds 1
    $chk = Invoke-RestMethod -Uri "$baseUrl/reservations/$resId" -Method Get
    Write-Host "   Giây $i : Status = $($chk.status)"
    if ($chk.status -ne "Pending") {
        $finalStatus = $chk.status
        break
    }
}
if ($finalStatus -ne "Reserved") { throw "Expected 'Reserved', got '$finalStatus'" }
Write-Host "-> Worker xác nhận giữ sách thành công (Reserved)!" -ForegroundColor Green

# 5. Kiểm tra bảo mật Librarian (401 khi thiếu token -> 200 khi dùng JWT / X-Api-Key)
Write-Host "`n[5/7] Kiểm thử phân quyền Thủ thư (401 không Auth -> JWT Login -> Borrow -> Return)..." -ForegroundColor Yellow
$got401 = $false
try {
    Invoke-WebRequest -Uri "$baseUrl/reservations/$resId/borrow" -Method Put -UseBasicParsing | Out-Null
} catch {
    if ($_.Exception.Response.StatusCode.value__ -eq 401) { $got401 = $true }
}
if (-not $got401) { throw "API Thủ thư không chặn request chưa xác thực (expected 401)!" }
Write-Host "-> Đã chặn request không xác thực bằng HTTP 401 Unauthorized!" -ForegroundColor Green

$loginBody = @{ username = $libUser; password = $libPass } | ConvertTo-Json
$login = Invoke-RestMethod -Uri "$baseUrl/auth/login" -Method Post -Body $loginBody -ContentType "application/json"
$jwtHeaders = @{ "Authorization" = "Bearer $($login.accessToken)"; "X-Correlation-Id" = $corrId }
$apiKeyHeaders = @{ "X-Api-Key" = $apiKey; "X-Correlation-Id" = $corrId }

$borrowRes = Invoke-RestMethod -Uri "$baseUrl/reservations/$resId/borrow" -Method Put -Headers $jwtHeaders
if ($borrowRes.status -ne "Borrowed") { throw "Borrow failed: $($borrowRes.status)" }
Write-Host "-> Giao sách bằng JWT Bearer: Status = $($borrowRes.status)" -ForegroundColor Green

$returnRes = Invoke-RestMethod -Uri "$baseUrl/reservations/$resId/return" -Method Put -Headers $apiKeyHeaders
if ($returnRes.status -ne "Returned") { throw "Return failed: $($returnRes.status)" }
$bookAfter = Invoke-RestMethod -Uri "$baseUrl/books/$($targetBook.id)" -Method Get
if ($bookAfter.availableCopies -ne $initialCopies) { throw "Inventory mismatch after return: expected $initialCopies, got $($bookAfter.availableCopies)" }
Write-Host "-> Trả sách bằng X-Api-Key: Status = $($returnRes.status) | Tồn kho khôi phục chuẩn: $($bookAfter.availableCopies)/$($bookAfter.totalCopies)" -ForegroundColor Green

# 6. Kiểm tra luồng Hủy đặt chỗ (Reserve -> Cancel)
Write-Host "`n[6/7] Kiểm thử hủy giữ chỗ (PUT /reservations/{id}/cancel) hoàn kho nguyên tử..." -ForegroundColor Yellow
$c2Resp = Invoke-RestMethod -Uri "$baseUrl/reservations" -Method Post -Body $body -ContentType "application/json" -Headers @{ "X-Correlation-Id" = $corrId }
Start-Sleep -Seconds 2
$cancelRes = Invoke-RestMethod -Uri "$baseUrl/reservations/$($c2Resp.id)/cancel" -Method Put -Headers @{ "X-Correlation-Id" = $corrId }
if ($cancelRes.status -ne "Cancelled") { throw "Cancel failed: $($cancelRes.status)" }
$bookAfterCancel = Invoke-RestMethod -Uri "$baseUrl/books/$($targetBook.id)" -Method Get
if ($bookAfterCancel.availableCopies -ne $initialCopies) { throw "Inventory mismatch after cancel!" }
Write-Host "-> Hủy đặt thành công (Cancelled), tồn kho khôi phục: $($bookAfterCancel.availableCopies)/$($bookAfterCancel.totalCopies)" -ForegroundColor Green

# 7. Kiểm tra AuditEventSubscriber đã ghi đầy đủ sự kiện theo CorrelationId
Write-Host "`n[7/7] Kiểm tra AuditLogs từ Pub/Sub Subscriber theo CorrelationId '$corrId'..." -ForegroundColor Yellow
Start-Sleep -Seconds 2
$audits = Invoke-RestMethod -Uri "$baseUrl/audit-logs?correlationId=$corrId&limit=20" -Method Get -Headers $apiKeyHeaders
Write-Host "-> Số sự kiện Audit ghi nhận cho luồng $corrId : $($audits.Count)" -ForegroundColor Green
$audits | ForEach-Object { Write-Host "   - [$($_.routingKey)] $($_.eventType) | $($_.actor)" }
if ($audits.Count -lt 3) { throw "Expected >= 3 audit events for E2E flow, got $($audits.Count)" }

Write-Host "`n=> [PASS] TN1 HOÀN THÀNH 100%!" -ForegroundColor Green
