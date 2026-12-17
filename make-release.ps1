# Builds the app and puts the release files in the release folder:
#   release\JBLVolumeControls.exe
#   release\JBLVolumeControls-v<version>.zip   (the exe plus the easy connection guide)
param([string]$Version = '1.2.0')
$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'build.ps1')

$release = Join-Path $PSScriptRoot 'release'
$staging = Join-Path $release 'staging'
Remove-Item $release -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $staging | Out-Null

$exe = Join-Path $PSScriptRoot 'bin\JBLVolumeControls.exe'
Copy-Item $exe $release
Copy-Item $exe $staging
Copy-Item (Join-Path $PSScriptRoot 'HOW-TO-CONNECT.md') (Join-Path $staging 'How to connect your JBL Charge 5.txt')

$zip = Join-Path $release "JBLVolumeControls-v$Version.zip"
Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip
Remove-Item $staging -Recurse -Force

Get-ChildItem $release | Select-Object Name, Length | Format-Table -AutoSize
