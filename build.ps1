# Builds bin\JBLVolumeControls.exe (the tray app) and bin\JBLVolumeControlsProbe.exe (a diagnostic tool)
# with the C# compiler that comes with Windows 10 and 11 (.NET Framework 4.x). No SDK needed.
$ErrorActionPreference = 'Stop'

# 64-bit Windows has the compiler under Framework64; 32-bit Windows 10 only has Framework.
$compiler = 'Framework64', 'Framework' |
    ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $compiler) { throw 'The .NET Framework 4 C# compiler (csc.exe) was not found. It comes with Windows 10 and 11.' }

$src = Join-Path $PSScriptRoot 'src'
$sources = Get-ChildItem $src -Filter *.cs | ForEach-Object FullName
$out = Join-Path $PSScriptRoot 'bin'
$options = '/nologo', '/optimize+', "/win32manifest:$src\app.manifest", "/win32icon:$src\app.ico",
           '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
           '/r:System.Core.dll', '/r:Microsoft.CSharp.dll'   # for "dynamic", used to talk to Task Scheduler
New-Item -ItemType Directory -Force $out | Out-Null

& $compiler @options /target:winexe "/out:$out\JBLVolumeControls.exe" $sources
if ($LASTEXITCODE) { throw 'Building JBLVolumeControls.exe failed.' }

& $compiler @options /target:exe /define:PROBE "/out:$out\JBLVolumeControlsProbe.exe" $sources
if ($LASTEXITCODE) { throw 'Building JBLVolumeControlsProbe.exe failed.' }

"Built $out\JBLVolumeControls.exe and $out\JBLVolumeControlsProbe.exe"
