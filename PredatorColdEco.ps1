<#
.SYNOPSIS
    PredatorColdEco - 4-Mode Native Power & Thermal Tuner for Acer PHN16-73 (Intel 275HX + RTX 5070 Ti).
    Automatically syncs with the physical PredatorSense Mode button (FanStatus):
      - Quiet (2):       Cold Eco (Best Power Efficiency, Turbo Disabled, 2400/2000 MHz cap, Prefer E-cores, Battery DC parity)
      - Balanced (0):    Cool Daily (Balanced overlay, Efficient Enabled boost, 4000/3400 MHz cap)
      - Performance (3): Cool Gaming (Balanced overlay, Enabled boost, 4500/3900 MHz cap, Prefer P-cores)
      - Turbo (4):       Full Stock Uncapped (Best Performance overlay, Aggressive boost, 5300 MHz)
#>
[CmdletBinding()]
param(
    [ValidateSet("Watch", "Probe", "Enable", "Disable", "Status")]
    [string]$Mode = "Status"
)

$ErrorActionPreference = "SilentlyContinue"
$ScriptDir  = Split-Path -Parent $MyInvocation.MyCommand.Path
$ConfigPath   = Join-Path $ScriptDir "settings.json"
$BackupPath   = Join-Path $ScriptDir "original_ac_backup.json"
$DcBackupPath = Join-Path $ScriptDir "original_dc_backup.json"
$LogPath      = Join-Path $ScriptDir "PredatorColdEco.log"

$SchemeGuid            = "381b4222-f694-41f0-9685-ff5bb260df2e" # Balanced
$OverlayEfficiencyGuid = "961cc777-2547-4f9d-8174-7d86181b8a7a"
$OverlayBalancedGuid   = "00000000-0000-0000-0000-000000000000"
$OverlayPerfGuid       = "ded574b5-45a0-4f42-8737-46345c09c238"
$DgpuInstanceId        = "PCI\VEN_10DE&DEV_2F58&SUBSYS_18301025&REV_A1\394DA8E7672DB04800"

$SubProc = "54533251-82be-4824-96c1-47b60b740d00"
$SubDisk = "0012ee47-9041-4b5d-9b77-535fba8b1442"
$SubPcie = "501a4d13-42af-4429-9fd1-a8218c268e20"
$SubNone = "fea3413e-7e05-4911-9a71-700331f1c294"
$SubWifi = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1"
$SubESav = "de830923-a562-41af-a086-e3a2c6bad2da"

# Common settings tracked for backup/restore
$TrackedSettings = @(
    @($SubProc, "be337238-0d82-4146-a960-4f3749d470c7"), # PERFBOOSTMODE
    @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e100"), # PROCFREQMAX (P-core)
    @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e101"), # PROCFREQMAX1 (E-core)
    @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e102"), # PROCFREQMAX2
    @($SubProc, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d"), # SCHEDPOLICY (Hetero thread scheduling)
    @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863"), # PERFEPP
    @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6864"), # PERFEPP1
    @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6865"), # PERFEPP2
    @($SubProc, "45bcc044-d885-43e2-8605-ee0ec6e96b59"), # PERFBOOSTPOL
    @($SubProc, "06cadf0e-64ed-448a-8927-ce7bf90eb35d"), # PERFINCTHRESHOLD
    @($SubProc, "06cadf0e-64ed-448a-8927-ce7bf90eb35e"), # PERFINCTHRESHOLD1
    @($SubProc, "0cc5b647-c1df-4637-891a-dec35c318583"), # CPMINCORES
    @($SubProc, "94d3a615-a899-4ac5-ae2b-e4d8f634367f"), # SYSCOOLPOL
    @($SubDisk, "d639518a-e56d-4345-8af2-b9f32fb26109"), # Primary NVMe Idle Timeout
    @($SubDisk, "d3d55efd-c1ff-424e-9dc3-441be7833010"), # Secondary NVMe Idle Timeout
    @($SubDisk, "fc7372b6-ab2d-43ee-8797-15e9841f2cca"), # NVMe NOPPME
    @($SubDisk, "fc95af4d-40e7-4b6d-835a-56d131dbc80e"), # Primary NVMe Latency Tolerance
    @($SubPcie, "ee12f906-d277-404b-b6da-e5fa1a576df5"), # ASPM
    @($SubNone, "4faab71a-92e5-4726-b531-224559672d19"), # Device idle policy
    @($SubWifi, "12bbebe6-58d6-4636-95bb-3217ef867c1a"), # Wi-Fi Power Saving
    @($SubESav, "5c5bb349-ad29-4ee2-9d0b-2b25270f7a81")  # Energy Saver Policy
)

# Per-mode AC profiles keyed by FanStatus (2=Quiet, 0=Balanced, 3=Performance, 4=Turbo)
$ModeProfiles = @{
    2 = @{
        Name     = "Quiet (Cold Eco)"
        Overlay  = $OverlayEfficiencyGuid
        Settings = @(
            @($SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 0),   # Boost: Disabled
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e100", 2400),# P-core Max: 2400 MHz
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e101", 2000),# E-core Max: 2000 MHz
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e102", 2000),# Class 2 Max: 2000 MHz
            @($SubProc, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", 4),   # Prefer efficient processors
            @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", 70),  # EPP 70%
            @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6864", 70),
            @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6865", 70),
            @($SubProc, "45bcc044-d885-43e2-8605-ee0ec6e96b59", 40),  # Boost policy 40%
            @($SubProc, "06cadf0e-64ed-448a-8927-ce7bf90eb35d", 90),  # Increase threshold 90%
            @($SubProc, "06cadf0e-64ed-448a-8927-ce7bf90eb35e", 90),
            @($SubProc, "0cc5b647-c1df-4637-891a-dec35c318583", 10),  # Min cores 10%
            @($SubProc, "94d3a615-a899-4ac5-ae2b-e4d8f634367f", 0),   # Passive cooling
            @($SubDisk, "d639518a-e56d-4345-8af2-b9f32fb26109", 100), # NVMe idle 100ms
            @($SubDisk, "d3d55efd-c1ff-424e-9dc3-441be7833010", 1000),# Secondary NVMe 1000ms
            @($SubDisk, "fc7372b6-ab2d-43ee-8797-15e9841f2cca", 0),
            @($SubDisk, "fc95af4d-40e7-4b6d-835a-56d131dbc80e", 50),
            @($SubPcie, "ee12f906-d277-404b-b6da-e5fa1a576df5", 2),   # ASPM Max power savings
            @($SubNone, "4faab71a-92e5-4726-b531-224559672d19", 1),   # Device idle: Power Saving
            @($SubWifi, "12bbebe6-58d6-4636-95bb-3217ef867c1a", 2),   # Wi-Fi Medium Power Saving
            @($SubESav, "5c5bb349-ad29-4ee2-9d0b-2b25270f7a81", 1)
        )
    }
    0 = @{
        Name     = "Balanced (Cool Daily)"
        Overlay  = $OverlayBalancedGuid
        Restore  = $true
        Settings = @(
            @($SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 3),   # Boost: Efficient Enabled
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e100", 4000),# P-core Max: 4000 MHz
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e101", 3400),# E-core Max: 3400 MHz
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e102", 3400),
            @($SubProc, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", 5),   # Automatic
            @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", 40)   # EPP 40%
        )
    }
    3 = @{
        Name     = "Performance (Cool Gaming)"
        Overlay  = $OverlayBalancedGuid
        Restore  = $true
        Settings = @(
            @($SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 1),   # Boost: Enabled
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e100", 4500),# P-core Max: 4500 MHz
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e101", 3900),# E-core Max: 3900 MHz
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e102", 3900),
            @($SubProc, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", 2),   # Prefer performant
            @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", 15)   # EPP 15%
        )
    }
    4 = @{
        Name     = "Turbo (Full Uncapped)"
        Overlay  = $OverlayPerfGuid
        Restore  = $true
        Settings = @(
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e100", 0),   # 0 = Unlimited (5300+ MHz)
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e101", 0),
            @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e102", 0),
            @($SubProc, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", 2)    # Prefer performant
        )
    }
}
# When plugging back into AC from Battery Eco (FanStatus=5), QA\settings.json can stay at 5
# until the Mode button is pressed; PredatorSense auto-reverts to Balanced on AC.
$ModeProfiles[5] = @{
    Name     = "Balanced (Cool Daily, post-Battery)"
    Overlay  = $ModeProfiles[0].Overlay
    Restore  = $true
    Settings = $ModeProfiles[0].Settings
}

# Battery (DC) Eco settings applied when unplugged in Eco mode (FanStatus 5 or 2)
$DcEcoSettings = @(
    @($SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 0),   # DC Boost: Disabled
    @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e100", 2200),# DC P-core Max: 2200 MHz
    @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e101", 1800),# DC E-core Max: 1800 MHz
    @($SubProc, "75b0ae3f-bce0-45a7-8c89-c9611c25e102", 1800),# DC Class 2 Max: 1800 MHz
    @($SubProc, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", 4),   # DC Prefer efficient processors
    @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", 80),  # DC EPP 80%
    @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6864", 80),
    @($SubProc, "36687f9e-e3a5-4dbf-b1dc-15eb381c6865", 80)
)

function Write-Log {
    param([string]$Message)
    $ts = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    $line = "[$ts] $Message"
    Add-Content -Path $LogPath -Value $line -ErrorAction SilentlyContinue
    if ($Mode -ne "Watch") { Write-Host $line }
}

function Load-Config {
    if (Test-Path $ConfigPath) {
        return (Get-Content $ConfigPath -Raw | ConvertFrom-Json)
    }
    $default = [PSCustomObject]@{
        QuietProfileValue = $null
        QuietFanStatus    = 2
        PollIntervalSec   = 2
    }
    $default | ConvertTo-Json | Set-Content $ConfigPath -Encoding UTF8
    return $default
}

function Save-Config($cfg) {
    $cfg | ConvertTo-Json | Set-Content $ConfigPath -Encoding UTF8
}

$overlayType = Add-Type -MemberDefinition @"
[DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme")]
public static extern uint PowerSetActiveOverlayScheme(ref Guid OverlaySchemeGuid);
"@ -Name "PowrProfOverlay" -Namespace "Win32" -PassThru -ErrorAction SilentlyContinue

function Set-PowerOverlay {
    param([string]$GuidString)
    try {
        $g = [Guid]::Parse($GuidString)
        if ($overlayType) {
            [void][Win32.PowrProfOverlay]::PowerSetActiveOverlayScheme([ref]$g)
        }
    } catch {}
}

function Get-PowerValueIndex {
    param([string]$Subgroup, [string]$Setting, [ValidateSet("AC","DC")][string]$PowerSource = "AC")
    $out = powercfg /qh $SchemeGuid $Subgroup $Setting
    $pattern = "Current $PowerSource Power Setting Index:\s+0x([0-9a-fA-F]+)"
    foreach ($line in $out) {
        if ($line -match $pattern) {
            return [Convert]::ToInt32($Matches[1], 16)
        }
    }
    return $null
}

function Backup-OriginalAcSettings {
    if (Test-Path $BackupPath) { return }
    $backup = @{
        OverlayAc = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes").ActiveOverlayAcPowerScheme
        Settings  = @{}
    }
    foreach ($item in $TrackedSettings) {
        $sub, $set = $item
        $orig = Get-PowerValueIndex -Subgroup $sub -Setting $set -PowerSource "AC"
        if ($null -ne $orig) {
            $backup.Settings["$sub|$set"] = $orig
        }
    }
    $backup | ConvertTo-Json -Depth 4 | Set-Content $BackupPath -Encoding UTF8
    Write-Log "Saved original AC power settings backup to $BackupPath"
}

function Restore-OriginalAcSettings {
    if (Test-Path $BackupPath) {
        $backup = Get-Content $BackupPath -Raw | ConvertFrom-Json
        foreach ($prop in $backup.Settings.PSObject.Properties) {
            $parts = $prop.Name -split "\|"
            powercfg /setacvalueindex $SchemeGuid $parts[0] $parts[1] ([int]$prop.Value) | Out-Null
        }
    }
}

function Backup-OriginalDcSettings {
    if (Test-Path $DcBackupPath) { return }
    $backup = @{
        OverlayDc = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes").ActiveOverlayDcPowerScheme
        Settings  = @{}
    }
    foreach ($item in $DcEcoSettings) {
        $sub, $set, $val = $item
        $orig = Get-PowerValueIndex -Subgroup $sub -Setting $set -PowerSource "DC"
        if ($null -ne $orig) {
            $backup.Settings["$sub|$set"] = $orig
        }
    }
    $backup | ConvertTo-Json -Depth 4 | Set-Content $DcBackupPath -Encoding UTF8
    Write-Log "Saved original DC power settings backup to $DcBackupPath"
}

function Restore-OriginalDcSettings {
    if (Test-Path $DcBackupPath) {
        $backup = Get-Content $DcBackupPath -Raw | ConvertFrom-Json
        foreach ($prop in $backup.Settings.PSObject.Properties) {
            $parts = $prop.Name -split "\|"
            powercfg /setdcvalueindex $SchemeGuid $parts[0] $parts[1] ([int]$prop.Value) | Out-Null
        }
    }
}

function Apply-DcProfile {
    param([int]$FanStatus)
    Backup-OriginalDcSettings
    if ($FanStatus -eq 5 -or $FanStatus -eq 2) {
        foreach ($item in $DcEcoSettings) {
            $sub, $set, $val = $item
            powercfg /setdcvalueindex $SchemeGuid $sub $set $val | Out-Null
        }
        powercfg /setactive $SchemeGuid | Out-Null
        Set-PowerOverlay -GuidString $OverlayEfficiencyGuid
        Write-Log "Applied DC profile: Eco (Battery) [FanStatus=$FanStatus]"
    } else {
        Restore-OriginalDcSettings
        powercfg /setactive $SchemeGuid | Out-Null
        Set-PowerOverlay -GuidString $OverlayBalancedGuid
        Write-Log "Restored original DC settings [FanStatus=$FanStatus]"
    }
}

function Apply-AcProfile {
    param([int]$FanStatus)
    Backup-OriginalAcSettings
    $profile = $ModeProfiles[$FanStatus]
    if (-not $profile) {
        Restore-OriginalAcSettings
        powercfg /setactive $SchemeGuid | Out-Null
        Set-PowerOverlay -GuidString $OverlayBalancedGuid
        Write-Log "Unknown FanStatus=$FanStatus -> Restored original AC settings."
        return
    }
    if ($profile.Restore) {
        Restore-OriginalAcSettings
    }
    foreach ($item in $profile.Settings) {
        $sub, $set, $val = $item
        powercfg /setacvalueindex $SchemeGuid $sub $set $val | Out-Null
    }
    powercfg /setactive $SchemeGuid | Out-Null
    Set-PowerOverlay -GuidString $profile.Overlay
    Write-Log "Applied AC profile: $($profile.Name) [FanStatus=$FanStatus]"
}

function Disable-ColdEco {
    Restore-OriginalAcSettings
    Restore-OriginalDcSettings
    powercfg /setactive $SchemeGuid | Out-Null
    Set-PowerOverlay -GuidString $OverlayBalancedGuid
    Write-Log "Restored original AC and DC power settings."
}

function Get-DgpuState {
    $prop = Get-PnpDeviceProperty -InstanceId $DgpuInstanceId -KeyName "DEVPKEY_Device_PowerData"
    if ($prop -and $prop.Data.Count -ge 5) {
        $state = $prop.Data[4]
        switch ($state) {
            1 { return "D0 (Awake)" }
            2 { return "D1" }
            3 { return "D2" }
            4 { return "D3 (Asleep / 0W)" }
            default { return "Unknown ($state)" }
        }
    }
    return "Unavailable"
}

function Get-DgpuWakingProcesses {
    return (Get-Process | Where-Object { $_.Modules.ModuleName -match "nvapi|nvcuda|nvlddmkm" } | Select-Object -ExpandProperty ProcessName -Unique)
}

function Get-AcerHardwareMode {
    $res = [ordered]@{
        WmiProfile = $null
        FanStatus  = $null
        OnAC       = $false
    }
    $bat = Get-CimInstance Win32_Battery | Select-Object -First 1
    if ($bat) { $res.OnAC = ($bat.BatteryStatus -eq 2) }
    $qaPath = "C:\ProgramData\Acer\QA\settings.json"
    if (Test-Path $qaPath) {
        $qa = Get-Content $qaPath -Raw | ConvertFrom-Json
        $res.FanStatus = [int]$qa.FanStatus
    }
    return $res
}

switch ($Mode) {
    "Status" {
        $hw      = Get-AcerHardwareMode
        $src     = if ($hw.OnAC) { "AC" } else { "DC" }
        $reg     = Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes"
        $overlay = if ($hw.OnAC) { $reg.ActiveOverlayAcPowerScheme } else { $reg.ActiveOverlayDcPowerScheme }
        $boost   = Get-PowerValueIndex -Subgroup $SubProc -Setting "be337238-0d82-4146-a960-4f3749d470c7" -PowerSource $src
        $pmax    = Get-PowerValueIndex -Subgroup $SubProc -Setting "75b0ae3f-bce0-45a7-8c89-c9611c25e100" -PowerSource $src
        $emax    = Get-PowerValueIndex -Subgroup $SubProc -Setting "75b0ae3f-bce0-45a7-8c89-c9611c25e101" -PowerSource $src
        $epp     = Get-PowerValueIndex -Subgroup $SubProc -Setting "36687f9e-e3a5-4dbf-b1dc-15eb381c6863" -PowerSource $src
        $sched   = Get-PowerValueIndex -Subgroup $SubProc -Setting "93b8b6dc-0698-4d1c-9ee4-0644e900c85d" -PowerSource $src
        $dgpu    = Get-DgpuState
        $wakers  = (Get-DgpuWakingProcesses) -join ", "
        $modeName = if ($ModeProfiles.ContainsKey($hw.FanStatus)) { $ModeProfiles[$hw.FanStatus].Name } elseif ($hw.FanStatus -eq 5) { "Eco (Battery)" } else { "Unknown ($($hw.FanStatus))" }

        Write-Host "=== PredatorColdEco Status ===" -ForegroundColor Cyan
        Write-Host "Power Source        : $(if ($hw.OnAC) {'AC (Plugged In)'} else {'Battery (DC)'})"
        Write-Host "PredatorSense Mode  : $modeName (FanStatus=$($hw.FanStatus))"
        Write-Host "$src Power Overlay    : $(if ($overlay) {$overlay} else {'Balanced (Default)'})"
        Write-Host "$src CPU Boost Mode   : $boost (0=Disabled, 1=Enabled, 2=Aggressive, 3=Efficient)"
        Write-Host "$src Max Freq (P / E) : $(if ($pmax -eq 0) {'Unlimited'} else {"$pmax MHz"}) / $(if ($emax -eq 0) {'Unlimited'} else {"$emax MHz"})"
        Write-Host "$src Sched Policy     : $sched (2=Prefer P, 4=Prefer E, 5=Auto)"
        Write-Host "$src CPU EPP          : $epp%"
        Write-Host "RTX 5070 Ti State   : $dgpu"
        Write-Host "Processes w/ NVAPI  : $(if ($wakers) {$wakers} else {'None'})"
    }

    "Enable" {
        Apply-AcProfile -FanStatus 2
    }

    "Disable" {
        Disable-ColdEco
    }

    "Watch" {
        $cfg = Load-Config
        $lastKey = $null
        Write-Log "4-Mode Watcher (AC + Battery Eco) started."
        while ($true) {
            $cfg = Load-Config
            $hw = Get-AcerHardwareMode
            if ($null -ne $hw.FanStatus) {
                $key = "$($hw.OnAC)|$($hw.FanStatus)"
                if ($key -ne $lastKey) {
                    if ($hw.OnAC) {
                        Apply-AcProfile -FanStatus $hw.FanStatus
                    } else {
                        Apply-DcProfile -FanStatus $hw.FanStatus
                    }
                    $lastKey = $key
                }
            }
            Start-Sleep -Seconds $cfg.PollIntervalSec
        }
    }
}
