# Builds bin\JBLVolumeControls.exe (the tray app) and bin\JBLVolumeControlsProbe.exe (a diagnostic tool)
# with the C# compiler that comes with Windows. No SDK needed.
$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object FullName
$out = Join-Path $PSScriptRoot 'bin'
$references = '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll'
New-Item -ItemType Directory -Force $out | Out-Null

& $compiler /nologo /optimize+ /target:winexe "/out:$out\JBLVolumeControls.exe" @references $sources
if ($LASTEXITCODE) { throw 'Building JBLVolumeControls.exe failed.' }

& $compiler /nologo /optimize+ /target:exe /define:PROBE "/out:$out\JBLVolumeControlsProbe.exe" @references $sources
if ($LASTEXITCODE) { throw 'Building JBLVolumeControlsProbe.exe failed.' }

"Built $out\JBLVolumeControls.exe and $out\JBLVolumeControlsProbe.exe"
