# Starts PostgreSQL, Seq, Mailpit, the API and the web app. Ctrl+C stops the API and the web app.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

docker compose up -d --wait
if ($LASTEXITCODE -ne 0) { throw 'docker compose failed. Is Docker Desktop running?' }

if (-not (Test-Path frontend/node_modules)) {
    npm --prefix frontend ci
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
}

$api = Start-Process dotnet -ArgumentList 'run', '--project', 'backend/src/Conquest.Api' -PassThru -NoNewWindow
try {
    Write-Host 'Web: http://localhost:5173   API: http://localhost:5080   Seq: http://localhost:5341   Mail: http://localhost:8025'
    npm --prefix frontend run dev
}
finally {
    if (-not $api.HasExited) { taskkill /T /F /PID $api.Id | Out-Null }
}
