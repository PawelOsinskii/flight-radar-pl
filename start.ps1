# Uruchamia Flight Radar na tym komputerze: http://localhost:5070
# Dane (baza SQLite) leżą w %LOCALAPPDATA%\FlightRadar\flights.db – poza repozytorium.
#   .\start.cmd          – prawdziwe ceny z Ryanair i Wizz Air
#   .\start.cmd -Demo    – tryb pokazowy bez internetu (zapisane ceny ze stycznia 2027, osobna baza)
param([switch]$Demo)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$web = Join-Path $PSScriptRoot 'web'
$index = Join-Path $PSScriptRoot 'src\Api\wwwroot\index.html'
$newestSource = Get-ChildItem (Join-Path $web 'src'), (Join-Path $web 'index.html') -Recurse -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not (Test-Path $index) -or $newestSource.LastWriteTime -gt (Get-Item $index).LastWriteTime) {
    Write-Host 'Budowanie interfejsu...' -ForegroundColor Cyan
    Push-Location $web
    if (-not (Test-Path 'node_modules')) { npm install --silent }
    npm run build
    Pop-Location
}

Write-Host 'Start: http://localhost:5070 (zamknij to okno, zeby zatrzymac)' -ForegroundColor Green
Start-Job { Start-Sleep 6; Start-Process 'http://localhost:5070' } | Out-Null
if ($Demo) {
    $db = Join-Path $env:LOCALAPPDATA 'FlightRadar\demo.db'
    dotnet run --project src/Api -c Release --no-launch-profile -- --urls http://localhost:5070 --Demo true --DbPath $db
} else {
    dotnet run --project src/Api -c Release --no-launch-profile -- --urls http://localhost:5070
}
