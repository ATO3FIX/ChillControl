<#
.SYNOPSIS
    Stops and removes the ChillControlWatcher Scheduled Task and restores original AC/DC power settings.
    Run this script as Administrator.
#>
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$TargetScript = Join-Path $ScriptDir "PredatorColdEco.ps1"
$TaskName = "ChillControlWatcher"

Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
Stop-ScheduledTask -TaskName "PredatorColdEcoWatcher" -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName "PredatorColdEcoWatcher" -Confirm:$false -ErrorAction SilentlyContinue
Stop-Process -Name "ChillControl","PredatorColdEcoApp" -Force -ErrorAction SilentlyContinue

if (Test-Path $TargetScript) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$TargetScript" -Mode Disable
}

Write-Host "Removed '$TaskName' and restored original AC/DC settings." -ForegroundColor Yellow
