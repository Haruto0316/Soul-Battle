param(
    [ValidateSet('Test','Build','All')][string]$Task = 'All',
    [string]$Editor = "$env:ProgramFiles\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$build = Join-Path $root 'Builds'
if (!(Test-Path -LiteralPath $Editor)) { throw "Unity Editor not found at $Editor. Specify -Editor if installed elsewhere." }
New-Item -ItemType Directory -Path $build -Force | Out-Null

function Invoke-CourseEditor([string]$Name, [string[]]$Options) {
    $log = Join-Path $build "$Name.log"
    $base = @('-batchmode', '-projectPath', ('"{0}"' -f $root), '-logFile', ('"{0}"' -f $log))
    $process = Start-Process -FilePath $Editor -ArgumentList ($base + $Options) -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        Get-Content -LiteralPath $log -Tail 50
        throw "Unity $Name exited with $($process.ExitCode). See $log"
    }
}

if ($Task -ne 'Build') {
    $results = Join-Path $build ('playmode-{0}.xml' -f [guid]::NewGuid())
    Invoke-CourseEditor 'Tests' @('-runTests', '-testPlatform', 'PlayMode', '-testResults', ('"{0}"' -f $results))
    [xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
    $run = $report.'test-run'
    if ($run.result -ne 'Passed' -or [int]$run.passed -lt 13) { throw "Tests did not pass. See $results" }
    Write-Output "$($run.passed) Unity PlayMode tests passed."
}
if ($Task -ne 'Test') {
    Invoke-CourseEditor 'Build' @('-executeMethod', 'Soul.Editor.WindowsBuild.Build', '-quit')
    Get-Item -LiteralPath "$build\Windows-x64\SoulCourse.exe"
}
