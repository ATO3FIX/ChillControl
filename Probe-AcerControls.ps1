<#
.SYNOPSIS
    Probes AcerGamingFunction WMI settings while you toggle Battery 80% Limit, LCD Overdrive, and Keyboard Lighting in PredatorSense.
    Saves results to wmi_probe_results.txt.
#>
$ErrorActionPreference = "SilentlyContinue"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$OutFile   = Join-Path $ScriptDir "wmi_probe_results.txt"

$agf = Get-CimInstance -Namespace root\wmi -ClassName AcerGamingFunction
if (-not $agf) {
    Write-Host "AcerGamingFunction WMI class not found (or not running as Administrator)." -ForegroundColor Red
    exit 1
}

function Get-Snapshot {
    $snap = [ordered]@{}
    foreach ($idx in 0..15) {
        $r = $agf | Invoke-CimMethod -MethodName GetGamingMiscSetting -Arguments @{ gmInput = [uint64]$idx }
        if ($r) { $snap["Misc_$idx"] = "0x{0:X}" -f [uint64]$r.gmOutput }
    }
    $kb = $agf | Invoke-CimMethod -MethodName GetGamingKBBacklight -Arguments @{ gmInput = [uint64]0 }
    if ($kb) { $snap["KBBacklight_0"] = "0x{0:X}" -f [uint64]$kb.gmOutput }
    $sys = $agf | Invoke-CimMethod -MethodName GetGamingSysInfo -Arguments @{ gmInput = [uint64]0 }
    if ($sys) { $snap["SysInfo_0"] = "0x{0:X}" -f [uint64]$sys.gmOutput }
    return $snap
}

$log = New-Object System.Collections.Generic.List[string]
$base = Get-Snapshot
$log.Add("=== BASELINE $(Get-Date -Format 'HH:mm:ss') ===")
foreach ($k in $base.Keys) { $log.Add("$k = $($base[$k])") }

Write-Host "=== Acer WMI Control Probe ===" -ForegroundColor Cyan
Write-Host "Baseline captured! Now, over the next 60 seconds, toggle in PredatorSense:" -ForegroundColor Yellow
Write-Host "  1. Battery 80% Charge Limit (ON/OFF)" -ForegroundColor Green
Write-Host "  2. LCD Overdrive (ON/OFF)" -ForegroundColor Green
Write-Host "  3. Keyboard Backlight Brightness / Color" -ForegroundColor Green
Write-Host ""

$prev = $base
for ($i = 0; $i -lt 120; $i++) {
    Start-Sleep -Milliseconds 500
    $curr = Get-Snapshot
    foreach ($k in $curr.Keys) {
        if ($curr[$k] -ne $prev[$k]) {
            $msg = "[$(Get-Date -Format 'HH:mm:ss')] CHANGED $k : $($prev[$k]) -> $($curr[$k])"
            Write-Host $msg -ForegroundColor Cyan
            $log.Add($msg)
        }
    }
    $prev = $curr
}

$log | Set-Content -Path $OutFile -Encoding UTF8
Write-Host "`nDone! Saved results to $OutFile" -ForegroundColor Green
