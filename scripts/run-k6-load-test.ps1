<#
.SYNOPSIS
    Chạy kiểm thử tải & tranh chấp đồng thời 50 VUs (20 Browse/GraphQL + 30 Burst Reservations) bằng Grafana k6 qua Docker.
.DESCRIPTION
    Không cần cài k6 lên Windows; tự động kiểm tra tồn kho không âm sau đợt bắn 30 luồng song song và khôi phục các đơn k6 test.
#>
$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   [k6] LOAD & CONCURRENCY TEST (50 VUs - REST + GraphQL)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

docker run --rm --add-host=host.docker.internal:host-gateway `
    -v "${RepoRoot}\scripts:/scripts:ro" `
    -e API_BASE_URL="http://host.docker.internal:5000" `
    grafana/k6 run /scripts/k6-load-test.js

$k6Exit = $LASTEXITCODE

Write-Host "`n[Hau kiem] Cho Worker xu ly xong dot k6 burst (3s) va kiem tra ton kho khong am..." -ForegroundColor Yellow
Start-Sleep -Seconds 3

$books = Invoke-RestMethod -Uri "http://localhost:5000/books"
$negBooks = @($books | Where-Object { $_.availableCopies -lt 0 })
Write-Host "-> Tong so sach kiem tra: $($books.Count) | Sach bi am kho: $($negBooks.Count)" -ForegroundColor Green
if ($negBooks.Count -gt 0) {
    throw "PHAT HIEN AM KHO SAU K6 BURST!"
}

# Tu dong huy cac don Reserved sinh ra tu k6-race-* de giu sach du lieu demo
$reservations = Invoke-RestMethod -Uri "http://localhost:5000/reservations?pageSize=200"
$k6Reserved = @($reservations | Where-Object { $_.correlationId -like "k6-race-*" -and $_.status -eq "Reserved" })
foreach ($r in $k6Reserved) {
    try {
        $null = Invoke-RestMethod -Uri "http://localhost:5000/reservations/$($r.id)/cancel" -Method Put
    } catch { }
}
Write-Host "-> Da tu dong hoan kho $($k6Reserved.Count) don k6-race-* de giu kho sach sach cho demo." -ForegroundColor DarkGray

if ($k6Exit -ne 0) {
    exit $k6Exit
}
Write-Host "`n=> [PASS] K6 LOAD & CONCURRENCY TEST HOAN TAT!" -ForegroundColor Green
