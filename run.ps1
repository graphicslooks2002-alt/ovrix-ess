# Starts the Ovrix ESS backend (API) and frontend (web) in separate PowerShell windows.
# Usage:  ./run.ps1
$root = $PSScriptRoot

Write-Host "Starting Ovrix API on http://localhost:5159 ..." -ForegroundColor Green
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$root/src/Ovrix.Api'; dotnet run --launch-profile http"

Start-Sleep -Seconds 3

Write-Host "Starting Ovrix Web on http://localhost:5173 ..." -ForegroundColor Green
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$root/src/ovrix-web'; npm run dev"

Write-Host ""
Write-Host "Open http://localhost:5173  (login: admin / admin123)" -ForegroundColor Yellow
