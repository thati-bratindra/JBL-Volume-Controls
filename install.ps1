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
# Start at sign-in with a Task Scheduler task: Windows runs it right away, while Run key apps wait in line.
# Same settings as the app's own "Start with Windows" (see src\Autostart.cs).
$user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
Register-ScheduledTask -TaskName JBLVolumeControls -Force `
    -Description 'Starts JBL Volume Controls when you sign in. Turn it off from the app''s tray menu.' `
    -Action (New-ScheduledTaskAction -Execute "`"$exe`"") `
    -Trigger (New-ScheduledTaskTrigger -AtLogOn -User $user) `
    -Principal (New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited) `
    -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
                   -ExecutionTimeLimit ([TimeSpan]::Zero) -Priority 4 -MultipleInstances IgnoreNew) | Out-Null
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name JBLVolumeControls -ErrorAction SilentlyContinue   # 1.1.0 and earlier
"Installed to $installFolder (starts with Windows)"

if (-not $NoLaunch) {
    Start-Process explorer.exe "`"$exe`""   # started through Explorer so it keeps running after this window closes
    Start-Sleep -Seconds 2
    Get-Process -Name JBLVolumeControls | Select-Object Id, Path | Format-Table -AutoSize
}
