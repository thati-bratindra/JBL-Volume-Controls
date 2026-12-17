# Removes JBL Volume Controls: closes it, stops it starting with Windows, and deletes the installed files.
# Settings in %APPDATA%\JBLVolumeControls are kept unless you add -RemoveSettings.
param([switch]$RemoveSettings)

Get-Process -Name JBLVolumeControls -ErrorAction SilentlyContinue | Stop-Process -Force
Unregister-ScheduledTask -TaskName JBLVolumeControls -Confirm:$false -ErrorAction SilentlyContinue
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name JBLVolumeControls -ErrorAction SilentlyContinue   # 1.1.0 and earlier
Start-Sleep -Milliseconds 500
Remove-Item (Join-Path $env:LOCALAPPDATA 'Programs\JBLVolumeControls') -Recurse -Force -ErrorAction SilentlyContinue
if ($RemoveSettings) { Remove-Item (Join-Path $env:APPDATA 'JBLVolumeControls') -Recurse -Force -ErrorAction SilentlyContinue }

'JBL Volume Controls removed. App volumes stay where they were. To reset them, open Settings > System > Sound and pick'
'"Volume mixer" (Windows 11) or "App volume and device preferences" (Windows 10).'
