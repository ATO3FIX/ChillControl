<#
.SYNOPSIS
    Stops and removes the PredatorColdEcoWatcher Scheduled Task and restores original AC power settings.
    Run this script as Administrator.
#>
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$TargetScript = Join-Path $ScriptDir "PredatorColdEco.ps1"
$TaskName = "PredatorColdEcoWatcher"

Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$TargetScript" -Mode Disable

Write-Host "Removed '$TaskName' and restored original AC settings." -ForegroundColor Yellow
