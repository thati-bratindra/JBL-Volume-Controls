# Installs JBL Volume Controls for the current user (no admin rights needed):
# copies it to %LOCALAPPDATA%\Programs\JBLVolumeControls, makes it start with Windows, and starts it.
param([switch]$NoLaunch)
$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot 'bin'
if (-not (Test-Path (Join-Path $bin 'JBLVolumeControls.exe'))) { & (Join-Path $PSScriptRoot 'build.ps1') }

$installFolder = Join-Path $env:LOCALAPPDATA 'Programs\JBLVolumeControls'
New-Item -ItemType Directory -Force $installFolder | Out-Null

# Close a running copy of this app so its file can be replaced.
Get-Process -Name JBLVolumeControls -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

Copy-Item (Join-Path $bin 'JBLVolumeControls.exe'), (Join-Path $bin 'JBLVolumeControlsProbe.exe') $installFolder -Force
$exe = Join-Path $installFolder 'JBLVolumeControls.exe'
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name JBLVolumeControls -Value "`"$exe`""
"Installed to $installFolder (starts with Windows)"

if (-not $NoLaunch) {
    Start-Process explorer.exe "`"$exe`""   # started through Explorer so it keeps running after this window closes
    Start-Sleep -Seconds 2
    Get-Process -Name JBLVolumeControls | Select-Object Id, Path | Format-Table -AutoSize
}
