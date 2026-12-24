# Builds dist\Loopyball.exe with the compiler that comes with Windows
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $out = Join-Path $here 'dist'; New-Item -ItemType Directory -Force $out | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$ico = Join-Path $here 'src\app.ico'
$a = @('/nologo','/target:winexe','/platform:x64','/optimize+','/warn:3',"/out:$out\Loopyball.exe","/win32manifest:$here\src\app.manifest","/resource:$here\fonts\PressStart2P-Regular.ttf,font.ttf",'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
if (Test-Path $ico) { $a += "/win32icon:$ico" }
& $csc @a "$here\src\Loopyball.cs" "$here\src\Demo.cs" "$here\src\Blocks.cs" "$here\src\Panel.cs"
if ($LASTEXITCODE) { throw 'build failed' }
"built $out\Loopyball.exe ($([int]((Get-Item "$out\Loopyball.exe").Length/1KB)) KB)"
