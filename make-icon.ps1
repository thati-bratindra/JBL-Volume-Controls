# Remakes src\app.ico (the exe's icon) from the tray icon drawing in src\TrayIcons.cs.
# Only needed after changing that drawing; build.ps1 uses the saved src\app.ico.
$ErrorActionPreference = 'Stop'

$compiler = 'Framework64', 'Framework' |
    ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $compiler) { throw 'The .NET Framework 4 C# compiler (csc.exe) was not found. It comes with Windows 10 and 11.' }

$tool = Join-Path ([IO.Path]::GetTempPath()) 'JBLVolumeControlsMakeIcon.exe'
& $compiler /nologo /target:exe "/out:$tool" /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    (Join-Path $PSScriptRoot 'tools\MakeIcon.cs') (Join-Path $PSScriptRoot 'src\TrayIcons.cs')
if ($LASTEXITCODE) { throw 'Building the icon maker failed.' }

& $tool (Join-Path $PSScriptRoot 'src\app.ico')
Remove-Item $tool -ErrorAction SilentlyContinue
