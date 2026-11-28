@echo off
echo Installing Git for Windows (Admin)...
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Start-Process winget -Verb RunAs -Wait -ArgumentList 'install --id Git.Git -e --accept-package-agreements --accept-source-agreements'"
echo.
echo Now signing into GitHub CLI (gh)...
"C:\Program Files\GitHub CLI\gh.exe" auth login --web -p https
pause
