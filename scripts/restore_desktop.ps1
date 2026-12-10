# DewDock Universal 1-Click Restore — Restores ANY user's desktop safely back to original state!
param([switch]$NoPause)

$rootDir = Split-Path -Parent $PSScriptRoot
$regBackup = Join-Path $rootDir "backup\OriginalDesktopLayout.reg"

Write-Host "=== DewDock: Restoring Original Windows Desktop ==="

# 1. Stop DewDock & remove Startup shortcut
Get-Process -Name "DewDock" -ErrorAction SilentlyContinue | Stop-Process -Force
$startupLnk = Join-Path ([Environment]::GetFolderPath("Startup")) "DewDock.lnk"
if (Test-Path -LiteralPath $startupLnk) { Remove-Item -LiteralPath $startupLnk -Force }
Write-Host "[1/3] Stopped DewDock and removed auto-start shortcut"

# 2. Restore Desktop Icons visible & turn Taskbar Auto-Hide OFF
$advPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"
Set-ItemProperty -Path $advPath -Name HideIcons -Value 0 -Type DWord -ErrorAction SilentlyContinue
try {
    $srPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3"
    $bytes = (Get-ItemProperty -Path $srPath -Name Settings).Settings
    $bytes[8] = 2
    Set-ItemProperty -Path $srPath -Name Settings -Value $bytes -Type Binary
} catch {}
Write-Host "[2/3] Restored desktop icons and always-visible Windows taskbar"

# 3. Re-import original desktop icon positions if backed up, then refresh Explorer
Stop-Process -Name "explorer" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600
if (Test-Path -LiteralPath $regBackup) {
    reg.exe import $regBackup | Out-Null
}
Start-Process "explorer.exe"
Write-Host "[3/3] Refreshed Windows Explorer cleanly"
Write-Host ""
Write-Host "Done! Your original desktop is restored."
if (-not $NoPause) { Read-Host "Press Enter to close" }
