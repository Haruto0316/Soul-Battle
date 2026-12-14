$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build = Join-Path $root 'Builds'
New-Item -ItemType Directory -Path $build -Force | Out-Null
$exe = Join-Path $build 'Checks.exe'
$core = Get-ChildItem -Path "$root\Assets\Soul\Core\*.cs"
& $compiler /nologo /warnaserror /codepage:65001 "/out:$exe" $core.FullName "$PSScriptRoot\Check.cs"
if ($LASTEXITCODE) { throw 'Compilation failed' }
& $exe "$root\Assets\Soul\Resources\Movement.txt"
if ($LASTEXITCODE) { throw 'Tests failed' }
