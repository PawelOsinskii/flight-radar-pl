# Starts Flight Radar on this computer: http://localhost:5070
# Data (SQLite database) lives in %LOCALAPPDATA%\FlightRadar\flights.db – outside the repository.
#   .\start.cmd          – live prices from Ryanair and Wizz Air
#   .\start.cmd -Demo    – demo mode without internet (saved January 2027 prices, separate database)
param([switch]$Demo)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$web = Join-Path $PSScriptRoot 'web'
$index = Join-Path $PSScriptRoot 'src\Api\wwwroot\index.html'
$newestSource = Get-ChildItem (Join-Path $web 'src'), (Join-Path $web 'index.html') -Recurse -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not (Test-Path $index) -or $newestSource.LastWriteTime -gt (Get-Item $index).LastWriteTime) {
    Write-Host 'Building the web UI...' -ForegroundColor Cyan
    Push-Location $web
    if (-not (Test-Path 'node_modules')) { npm install --silent }
    npm run build
    Pop-Location
}

Write-Host 'Running at http://localhost:5070 (close this window to stop)' -ForegroundColor Green
Start-Job { Start-Sleep 6; Start-Process 'http://localhost:5070' } | Out-Null
if ($Demo) {
    $db = Join-Path $env:LOCALAPPDATA 'FlightRadar\demo.db'
    dotnet run --project src/Api -c Release --no-launch-profile -- --urls http://localhost:5070 --Demo true --DbPath $db
} else {
    dotnet run --project src/Api -c Release --no-launch-profile -- --urls http://localhost:5070
}
