# PredatorColdEco (v0.0.7 Alpha)

**Created by Rhys Hobbs-McClean** (`atomfix@gmail.com`)

A lightweight, **driver-free** Windows power & thermal control utility built for Acer Predator laptops (tested on **Predator PHN16-73**, Intel Core Ultra 9 275HX + RTX 5070 Ti).

## Features
- **Automatic PredatorSense Mode Sync:** Mirrors your physical Mode button (`Quiet / Cold Eco`, `Balanced / Cool Daily`, `Performance / Cool Gaming`, `Turbo / Uncapped`, and `Battery Eco`).
- **Native Per-Core-Class Tuning:** Controls Windows Power Overlays, CPU Boost Mode, P-Core / E-Core Max MHz, Thread Scheduling, EPP, Core Parking, PCIe ASPM, and NVMe Idle without vulnerable kernel drivers.
- **Zero-Wake dGPU Monitoring:** Checks `D3 (0W)` vs `D0 (Awake)` without waking a sleeping GPU; only queries GPU temperature when already awake.
- **Customizable UI:** 5 Themes, 9 Languages, Compact Mini-Widget, Per-App Auto-Switcher, Auto Refresh Rate (`60 Hz <-> Max Hz`), Optional HWiNFO64 Shared Memory support, and Built-In Logon Task Installer.

## Quick Start
1. Run `PredatorColdEcoApp.exe` as Administrator (or open **Settings -> Install Auto-Start** inside the app).
2. Double-click the system tray icon to open the dashboard.
