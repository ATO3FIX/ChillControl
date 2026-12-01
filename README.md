<p align="left"><img src="App/chillcontrol_logo.png" width="96" alt="ChillControl Logo" /></p>

# ChillControl (`v0.0.14 Alpha`)

**Created by ATO3FIX** • Contact: `atomfix@gmail.com`

A **100% standalone, single-file, driver-free** Windows power, thermal, RGB lighting, and dGPU sleep control utility built for **Acer Predator** laptops (developed on **Predator PHN16-73**, Intel Core Ultra 9 275HX + NVIDIA GeForce RTX 5070 Ti).

No external PowerShell scripts, `.bat` files, or kernel drivers are required—everything is built directly into **`ChillControl.exe`**.

---

## Why ChillControl?
Even in PredatorSense's **Quiet / Eco** mode while plugged in, Windows often leaves CPU Turbo Boost on *Aggressive*, keeps high Energy Performance Preference (EPP) on AC, and allows background apps to wake the discrete GPU—causing unnecessary heat and fan noise.

**ChillControl** syncs with your laptop's physical Mode button and applies clean, native Windows `powercfg` & WMI optimizations—with **zero vulnerable kernel drivers** (`WinRing0`-free) and **HVCI / Memory Integrity compatibility**.

---

## Key Features
* **100% Standalone Single-File App:** Everything—power/thermal watcher, automatic backup/restore, logon task installer, GitHub Releases update checker, and uninstaller—is built into `ChillControl.exe`.
* **Automatic 4-Mode Sync:** Detects your PredatorSense Mode button (`Quiet / Cold Eco`, `Balanced / Cool Daily`, `Performance / Cool Gaming`, `Turbo / Uncapped`, and `Battery Eco`) and applies tailored AC/DC profiles automatically.
* **RGB Keyboard & Chassis Lighting:** Native OpenRGB SDK client (`127.0.0.1:6742`) supporting Static, Breathing, Neon, Wave, Shifting, Zoom, Meteor, and Twinkling effects, per-device control, Mode-Color Sync, and Battery Eco Auto-Off (no raw HID writes or kernel drivers).
* **Zero-Wake dGPU Monitoring:** Checks the discrete GPU's `D3 (0W)` vs `D0 (Awake)` state without waking it; only queries GPU temperature when already awake, with a one-click **Sleep dGPU (Stop Wakers)** helper.
* **Custom Tuning (Basic & Expert):** Customize P-Core / E-Core Max MHz, Boost Mode, Thread Scheduling, EPP, Core Parking, Boost Policy, Increase/Decrease Thresholds, Cooling Policy, PCIe ASPM, NVMe Idle Timeouts, Wi-Fi Power Saving, USB Selective Suspend, and Auto Screen Brightness—plus **Export/Import JSON** and **Reset Defaults**.
* **Per-App Auto-Switcher (`App Rules`):** Automatically switch to *Cool Gaming* or *Turbo* when a chosen `.exe` launches, and revert when it closes.
* **5 Themes & 9 Languages:** *Predator Cyan*, *Predator Crimson*, *Emerald Eco*, *Clean Light*, and *High Contrast*; *English, Español, Français, Deutsch, Português, Polski, 日本語, 中文 (简体)*.
* **Tray Icon, Mini-Widget & Battery Tools:** Color-coded tray badge, draggable always-on-top Mini-Widget, Battery Health & Wear %, 80%/20% charge alerts, Auto Refresh Rate (`60 Hz <-> Max Hz`), and optional **HWiNFO64 Shared Memory** support.

---

## Quick Start & First-Run Setup
1. Download **`ChillControl.exe`** (or compile from `App\*.cs` below) and place it in any folder you like.
2. Double-click **`ChillControl.exe`** (Administrator privileges are requested so it can update Windows `powercfg` profiles and manage the logon task).
3. **First-Time Setup Popup:** On first launch, ChillControl displays a clear summary of what it does (backing up your original AC/DC Windows power settings, monitoring your Mode button offline, applying cool/quiet profiles, and monitoring dGPU sleep) and asks if you want to enable automatic silent startup at Windows logon:
   * **Yes (Accept):** Installs the `ChillControlWatcher` Windows Scheduled Task so ChillControl starts minimized to your system tray automatically at every logon with no future UAC prompts.
   * **No (Decline):** Runs ChillControl manually only—no startup task is created. Your choice is saved so you won't be asked again (you can enable or remove auto-start anytime under **Settings**).
4. Double-click the system tray icon anytime to open the dashboard.

## Clean Uninstall
Open **Settings → Uninstall & Reset** inside ChillControl. This removes the `ChillControlWatcher` Windows Logon task and restores all of your original AC & DC Windows power settings from backup—after that, you can simply delete `ChillControl.exe`.

## Building from Source
```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:ChillControl.exe /win32manifest:App\app.manifest /win32icon:App\chillcontrol.ico /resource:App\chillcontrol_logo.png,chillcontrol_logo.png /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll,System.Web.Extensions.dll App\*.cs
```
