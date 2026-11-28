<#
.SYNOPSIS
    Installs PredatorColdEcoApp.exe as an elevated Scheduled Task running minimized to the system tray at logon.
    Run this script as Administrator.
#>
$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$TargetExe = Join-Path $ScriptDir "PredatorColdEcoApp.exe"
$StagedExe = Join-Path $ScriptDir "PredatorColdEcoApp_new.exe"
$TaskName  = "PredatorColdEcoWatcher"

# Stop old PowerShell watcher or previous app instance if running
Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object { $_.CommandLine -match "PredatorColdEco\.ps1.*-Mode Watch" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Stop-Process -Name "PredatorColdEcoApp" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

if (Test-Path $StagedExe) {
    Move-Item -Path $StagedExe -Destination $TargetExe -Force
}

$Action    = New-ScheduledTaskAction -Execute $TargetExe -Argument "--minimized"
$Trigger   = New-ScheduledTaskTrigger -AtLogOn
$Principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest
$Settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Days 0) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -MultipleInstances IgnoreNew

Register-ScheduledTask -TaskName $TaskName -Action $Action -Trigger $Trigger -Principal $Principal -Settings $Settings -Force | Out-Null
Start-ScheduledTask -TaskName $TaskName

Write-Host "Installed and started '$TaskName' -> $TargetExe (minimized to system tray, Highest Privileges)." -ForegroundColor Green
