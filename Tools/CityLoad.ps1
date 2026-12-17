param([switch]$FullMatch)
$ErrorActionPreference = 'Stop'
$build = Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds'
$exe = Join-Path $build 'Windows-x64\SoulCourse.exe'
$id = [guid]::NewGuid().ToString('N')
$hostLog = Join-Path $build "city-$id-server.log"
$loadLog = Join-Path $build "city-$id-load.log"

function Start-CityProcess([string[]]$Options, [string]$Log) {
    $arguments = @('-batchmode','-nographics','-logFile',('"{0}"' -f $Log)) + $Options
    if ($FullMatch) { $arguments += '-fullMatch' }
    Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
}

function Read-CityLog([string]$Log) {
    if (Test-Path -LiteralPath $Log) {
        Get-Content -LiteralPath $Log -Encoding UTF8 | Where-Object {$_ -match '^CITY_(START|RESULT|CLIENT|SERVER)|Exception:'}
    }
}

$city = Start-CityProcess -Options @('-cityServer','-cityTest') -Log $hostLog
$until = [DateTime]::UtcNow.AddSeconds(45)
while (!$city.HasExited -and [DateTime]::UtcNow -lt $until) {
    Start-Sleep -Milliseconds 250
    if (Test-Path -LiteralPath $hostLog) {
        $ready = Select-String -LiteralPath $hostLog -Pattern '^CITY_READY ([0-9]{6})$'
        if ($ready) { break }
    }
}
if (!$ready) { Read-CityLog $hostLog; throw "Dedicated server unavailable. See $hostLog" }
$load = Start-CityProcess -Options @('-cityLoad',$ready.Matches[0].Groups[1].Value) -Log $loadLog
$done = $load.WaitForExit($(if ($FullMatch) { 820000 } else { 170000 }))
$stopped = $city.WaitForExit(20000)
$serverEvents = Read-CityLog $hostLog
$clientEvents = Read-CityLog $loadLog
$serverEvents
$clientEvents
if (!$done -or !$stopped -or $load.ExitCode -ne 0 -or $city.ExitCode -ne 0 -or
    $serverEvents -notcontains 'CITY_SERVER_PASS' -or $clientEvents -notcontains 'CITY_CLIENT_PASS') {
    throw "12-seat check failed. See $hostLog and $loadLog"
}
