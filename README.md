<p align="left"><img src="App/chillcontrol_logo.png" width="96" alt="ChillControl Logo" /></p>

# ChillControl (`v0.0.12 Alpha`)

**Created by Rhys Hobbs-McClean** • Contact: `atomfix@gmail.com`

A lightweight, **driver-free** Windows power, thermal, and dGPU sleep control utility built for **Acer Predator** laptops (developed on **Predator PHN16-73**, Intel Core Ultra 9 275HX + NVIDIA GeForce RTX 5070 Ti).

---

## Why ChillControl?
Even in PredatorSense's **Quiet / Eco** mode while plugged in, Windows often leaves CPU Turbo Boost on *Aggressive*, keeps high Energy Performance Preference (EPP) on AC, and allows background apps to wake the discrete GPU—causing unnecessary heat and fan noise.

**ChillControl** syncs with your laptop's physical Mode button and applies clean, native Windows `powercfg` & WMI optimizations—with **zero vulnerable kernel drivers** (`WinRing0`-free) and **HVCI / Memory Integrity compatibility**.

---

## Key Features
* **Automatic 4-Mode Sync:** Detects your PredatorSense Mode button (`Quiet / Cold Eco`, `Balanced / Cool Daily`, `Performance / Cool Gaming`, `Turbo / Uncapped`, and `Battery Eco`) and applies tailored AC/DC profiles automatically.
* **RGB Keyboard & Chassis Lighting:** Native OpenRGB SDK client (`127.0.0.1:6742`) supporting Static, Breathing, Neon, Wave, Shifting, Zoom, Meteor, and Twinkling effects, per-device control, Mode-Color Sync, and Battery Eco Auto-Off (no raw HID writes or kernel drivers).
* **Zero-Wake dGPU Monitoring:** Checks the discrete GPU's `D3 (0W)` vs `D0 (Awake)` state without waking it; only queries GPU temperature when already awake, with a one-click **Sleep dGPU (Stop Wakers)** helper.
* **Custom Tuning (Basic & Expert):** Customize P-Core / E-Core Max MHz, Boost Mode, Thread Scheduling, EPP, Core Parking, Boost Policy, Increase/Decrease Thresholds, Cooling Policy, PCIe ASPM, NVMe Idle Timeouts, Wi-Fi Power Saving, USB Selective Suspend, and Auto Screen Brightness—plus **Export/Import JSON** and **Reset Defaults**.
* **Per-App Auto-Switcher (`App Rules`):** Automatically switch to *Cool Gaming* or *Turbo* when a chosen `.exe` launches, and revert when it closes.
* **5 Themes & 9 Languages:** *Predator Cyan*, *Predator Crimson*, *Emerald Eco*, *Clean Light*, and *High Contrast*; *English, Español, Français, Deutsch, Português, Polski, 日本語, 中文 (简体)*.
* **Tray Icon, Mini-Widget & Battery Tools:** Color-coded tray badge, draggable always-on-top Mini-Widget, Battery Health & Wear %, 80%/20% charge alerts, Auto Refresh Rate (`60 Hz <-> Max Hz`), and optional **HWiNFO64 Shared Memory** support.
* **Single-EXE First-Run Setup:** Prompts on first launch to install the silent Windows Logon task (no `.bat` files required).

---

## Quick Start
1. Download `ChillControl.exe` (or build from `App/*.cs` using .NET Framework `csc.exe`).
2. Run `ChillControl.exe` (Administrator privileges are requested automatically).
3. Accept the first-run prompt to enable automatic silent startup at Windows logon, or manage it anytime under **Settings → Install Auto-Start**.
4. Double-click the system tray icon to open the dashboard.

## Building from Source
```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:ChillControl.exe /win32manifest:App\app.manifest /win32icon:App\chillcontrol.ico /resource:App\chillcontrol_logo.png,chillcontrol_logo.png /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll,System.Web.Extensions.dll App\*.cs
```
