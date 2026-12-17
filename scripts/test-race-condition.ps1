# Kịch bản kiểm thử Tranh chấp đồng thời ĐA LUỒNG THẬT (5 độc giả ICTU cùng đặt 1 cuốn sách chỉ có 1 bản)
# Usage: powershell -ExecutionPolicy Bypass -File scripts\test-race-condition.ps1

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$envMap = @{}
if (Test-Path (Join-Path $repoRoot ".env")) {
    Get-Content (Join-Path $repoRoot ".env") | Where-Object { $_ -match '^\s*[^#]\S+=' } | ForEach-Object {
        $p = $_ -split '=', 2; $envMap[$p[0].Trim()] = $p[1].Trim()
    }
}
$apiPort = if ($envMap.ContainsKey("API_PORT")) { $envMap["API_PORT"] } else { "5000" }
$baseUrl = "http://localhost:$apiPort"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   KIỂM THỬ TRANH CHẤP ĐỒNG THỜI ĐA LUỒNG THẬT (5 THREADS)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

$books = Invoke-RestMethod -Uri "$baseUrl/books" -Method Get
$book = $books | Where-Object { $_.title -like "*Pragmatic*" } | Select-Object -First 1
if (-not $book) { throw "Không tìm thấy cuốn sách thử nghiệm The Pragmatic Programmer!" }

Write-Host "`nCuốn sách thử nghiệm: '$($book.title)'"
Write-Host "Số bản khả dụng ban đầu: $($book.availableCopies)/$($book.totalCopies)" -ForegroundColor Yellow
if ($book.availableCopies -ne 1) {
    throw "Sách thử nghiệm cần có đúng 1 bản khả dụng (hiện có $($book.availableCopies))."
}

$users = Invoke-RestMethod -Uri "$baseUrl/users?role=Reader" -Method Get
if ($users.Count -lt 5) { throw "Cần ít nhất 5 độc giả ICTU để bắn đồng thời 5 luồng!" }

Write-Host "`nĐang bắn SONG SONG 5 HTTP POST /reservations đồng thời từ 5 độc giả ICTU..." -ForegroundColor Yellow

# Dùng RunspacePool để bắn 5 request HTTP song song thật sự trong PowerShell 5.1
$pool = [RunspaceFactory]::CreateRunspacePool(1, 5)
$pool.Open()
$handles = @()

for ($i = 0; $i -lt 5; $i++) {
    $ps = [PowerShell]::Create()
    $ps.RunspacePool = $pool
    $null = $ps.AddScript({
        param($Url, $BookId, $UserId, $StudentCode)
        $body = @{ bookId = $BookId; userId = $UserId } | ConvertTo-Json
        $corr = "race-$StudentCode-" + ([guid]::NewGuid().ToString("N").Substring(0, 6))
        $resp = Invoke-RestMethod -Uri "$Url/reservations" -Method Post -Body $body -ContentType "application/json" -Headers @{ "X-Correlation-Id" = $corr }
        return [PSCustomObject]@{ Id = $resp.id; StudentCode = $StudentCode; CorrelationId = $corr; InitialStatus = $resp.status }
    }).AddArgument($baseUrl).AddArgument($book.id).AddArgument($users[$i].id).AddArgument($users[$i].studentCode)

    $handles += [PSCustomObject]@{ PowerShell = $ps; Handle = $ps.BeginInvoke() }
}

$submitted = @()
foreach ($h in $handles) {
    $res = $h.PowerShell.EndInvoke($h.Handle)
    $h.PowerShell.Dispose()
    $submitted += $res
    Write-Host "   -> [$($res.StudentCode)] 202 Accepted | Id=$($res.Id) | Corr=$($res.CorrelationId)"
}
$pool.Close()
$pool.Dispose()

Write-Host "`nChờ Worker xử lý xong toàn bộ 5 yêu cầu song song..." -ForegroundColor Yellow
for ($s = 1; $s -le 15; $s++) {
    Start-Sleep -Seconds 1
    $pending = 0
    foreach ($item in $submitted) {
        $chk = Invoke-RestMethod -Uri "$baseUrl/reservations/$($item.Id)" -Method Get
        if ($chk.status -eq "Pending") { $pending++ }
    }
    if ($pending -eq 0) { break }
}

$reservedCount = 0
$rejectedCount = 0
$winnerId = $null

Write-Host "`nKết quả chi tiết từng độc giả:" -ForegroundColor Yellow
foreach ($item in $submitted) {
    $r = Invoke-RestMethod -Uri "$baseUrl/reservations/$($item.Id)" -Method Get
    if ($r.status -eq "Reserved") {
        Write-Host "   - [$($item.StudentCode)] $($item.Id.Substring(0,8)) -> RESERVED (Thắng cuộc)" -ForegroundColor Green
        $reservedCount++
        $winnerId = $item.Id
    } else {
        Write-Host "   - [$($item.StudentCode)] $($item.Id.Substring(0,8)) -> $($r.status) ($($r.rejectReason))" -ForegroundColor Red
        $rejectedCount++
    }
}

$bookFinal = Invoke-RestMethod -Uri "$baseUrl/books/$($book.id)" -Method Get
Write-Host "`nTổng kết Race Condition:" -ForegroundColor Cyan
Write-Host " -> Reserved: $reservedCount | Rejected: $rejectedCount | Kho còn lại: $($bookFinal.availableCopies)/$($bookFinal.totalCopies)" -ForegroundColor Green

if ($reservedCount -ne 1 -or $rejectedCount -ne 4 -or $bookFinal.availableCopies -ne 0) {
    throw "SAI LỆCH CONCURRENCY: Reserved=$reservedCount, Rejected=$rejectedCount, Available=$($bookFinal.availableCopies)"
}

# Hoàn kho sạch sau thí nghiệm để sẵn sàng cho lần demo tiếp theo
if ($winnerId) {
    Invoke-RestMethod -Uri "$baseUrl/reservations/$winnerId/cancel" -Method Put | Out-Null
    Write-Host " -> Đã tự động hủy đơn thắng cuộc để khôi phục 1/1 bản cho lần demo kế tiếp." -ForegroundColor DarkGray
}

Write-Host "`n=> [PASS] CHỨNG MINH THÀNH CÔNG: Đúng 1/5 thành công, 4/5 từ chối, tồn kho tuyệt đối không âm!" -ForegroundColor Green
