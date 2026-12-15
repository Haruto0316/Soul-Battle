$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $root 'Assets'
$ids = @{}
foreach ($asset in (Get-ChildItem -Path $assets -Recurse)) {
    if ($asset.Extension -eq '.meta') { continue }
    $meta = Get-Content -Raw -LiteralPath ($asset.FullName + '.meta')
    if ($meta -notmatch '(?m)^guid: ([a-f0-9]{32})\s*$') { throw "Missing GUID for $asset" }
    if ($ids.ContainsKey($Matches[1])) { throw "Duplicate GUID for $asset" }
    $ids[$Matches[1]] = $asset.FullName
    if ($asset.Extension -eq '.asmdef') { Get-Content -Raw -LiteralPath $asset.FullName | ConvertFrom-Json | Out-Null }
}
Get-Content -Raw -LiteralPath "$root\Packages\manifest.json" | ConvertFrom-Json | Out-Null
$scene = Get-Content -Raw -LiteralPath "$assets\Soul\Scenes\Course.unity"
$buildList = Get-Content -Raw -LiteralPath "$root\ProjectSettings\EditorBuildSettings.asset"
if ($scene -notmatch 'm_Script: .*guid: ([a-f0-9]{32})' -or
    $ids[$Matches[1]] -ne "$assets\Soul\Runtime\CourseGame.cs") { throw 'Broken CourseGame scene reference' }
if ($buildList -notmatch 'path: Assets/Soul/Scenes/Course.unity\s+guid: ([a-f0-9]{32})' -or
    $ids[$Matches[1]] -ne "$assets\Soul\Scenes\Course.unity") { throw 'Broken scene reference in build settings' }
Write-Output "Validated $($ids.Count) asset references and project manifests."
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build = Join-Path $root 'Builds'
New-Item -ItemType Directory -Path $build -Force | Out-Null
$exe = Join-Path $build 'Checks.exe'
$core = Get-ChildItem -Path "$root\Assets\Soul\Core\*.cs"
& $compiler /nologo /warnaserror /codepage:65001 "/out:$exe" $core.FullName "$PSScriptRoot\Check.cs"
if ($LASTEXITCODE) { throw 'Compilation failed' }
& $exe "$root\Assets\Soul\Resources\Movement.txt" "$root\Assets\Soul\Resources\Abilities.txt"
if ($LASTEXITCODE) { throw 'Tests failed' }
