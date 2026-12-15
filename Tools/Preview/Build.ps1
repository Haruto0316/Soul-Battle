param([switch]$Verify)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$build = Join-Path $root 'Builds'
New-Item -ItemType Directory -Path $build -Force | Out-Null
$core = Get-ChildItem -Path "$root\Assets\Soul\Core\*.cs"
$source = Get-ChildItem -Path "$PSScriptRoot\*.cs"
$preview = Join-Path $build 'SoulPreview.exe'
& "$framework\csc.exe" /target:winexe /nologo /warnaserror /codepage:65001 /optimize+ "/out:$preview" `
    "/lib:$framework\WPF" /reference:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll `
    "/resource:$root\Assets\Soul\Resources\Movement.txt,Movement" "/resource:$root\Assets\Soul\Resources\Abilities.txt,Abilities" $core.FullName $source.FullName
if ($LASTEXITCODE) { throw 'Compilation failed.' }
Get-Item -LiteralPath $preview
if ($Verify) {
    $p = Start-Process -FilePath $preview -ArgumentList @('--verify', ('"{0}"' -f $build)) -WindowStyle Hidden -PassThru -Wait
    if ($p.ExitCode) { throw "Preview verification failed at step $($p.ExitCode)" }
    Write-Output 'Preview course completed, menu and reset passed.'
}
