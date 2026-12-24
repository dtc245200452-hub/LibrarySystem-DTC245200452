<#
.SYNOPSIS
    Chay DAST bang OWASP ZAP qua Docker tren localhost (Baseline WebClient :5001 + OpenAPI API :5000).
.DESCRIPTION
    Chi quet cuc bo tren localhost / host.docker.internal. Ket qua JSON/HTML luu tai security-audit/.raw/.
#>
param(
    [string]$ApiUrl = "http://host.docker.internal:5000",
    [string]$WebUrl = "http://host.docker.internal:5001"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$RawDir = Join-Path $RepoRoot "security-audit\.raw"
New-Item -ItemType Directory -Force -Path $RawDir | Out-Null

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   [OWASP ZAP] DAST SCAN (LOCALHOST ONLY)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

Write-Host "`n[1/2] Baseline Scan -> WebClient ($WebUrl)..." -ForegroundColor Yellow
docker run --rm --add-host=host.docker.internal:host-gateway `
    -v "${RawDir}:/zap/wrk:rw" `
    ghcr.io/zaproxy/zaproxy:stable zap-baseline.py `
    -t $WebUrl -J zap-webclient.json -r zap-webclient.html -I

Write-Host "`n[2/2] OpenAPI Scan -> Library.Api ($ApiUrl/swagger/v1/swagger.json)..." -ForegroundColor Yellow
docker run --rm --add-host=host.docker.internal:host-gateway `
    -v "${RawDir}:/zap/wrk:rw" `
    ghcr.io/zaproxy/zaproxy:stable zap-api-scan.py `
    -t "$ApiUrl/swagger/v1/swagger.json" -f openapi -J zap-api.json -r zap-api.html -I

Write-Host "`n=> [DONE] Bao cao ZAP da luu tai: security-audit/.raw/" -ForegroundColor Green
