# VWare Crawler Service - Scheduled Runner
# Runs the crawler every 20 minutes in a loop

Write-Host "STOPPED: This script has been disabled."
return

$intervalMinutes = 20
$intervalSeconds = $intervalMinutes * 60

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "VWare Crawler Service - Scheduled Runner" -ForegroundColor Cyan
Write-Host "Interval: Every $intervalMinutes minutes" -ForegroundColor Cyan
Write-Host "Press Ctrl+C to stop" -ForegroundColor Yellow
Write-Host "========================================" -ForegroundColor Cyan

$runCount = 0

while ($true) {
    $runCount++
    $startTime = Get-Date

    Write-Host ""
    Write-Host "[$startTime] Run #$runCount - Starting crawler..." -ForegroundColor Green
    Write-Host "----------------------------------------"

    Set-Location "D:\Games\V_Ware\codex\VWare\Client\VWare.Crawler.Service"

    dotnet run --configuration Release -- `
        --source Live `
        --useDb true `
        --max 999999

    $endTime = Get-Date
    $duration = $endTime - $startTime

    Write-Host "----------------------------------------"
    Write-Host "[$endTime] Run #$runCount completed in $($duration.ToString('hh\:mm\:ss'))" -ForegroundColor Green

    $nextRun = $endTime.AddSeconds($intervalSeconds)
    Write-Host "Next run at: $nextRun" -ForegroundColor Cyan
    Write-Host "Waiting $intervalMinutes minutes..." -ForegroundColor Yellow

    Start-Sleep -Seconds $intervalSeconds
}
