param([switch]$Relay, [switch]$FullMatch)
$ErrorActionPreference = 'Stop'
$build = Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds'
$exe = Join-Path $build 'Windows-x64\SoulCourse.exe'
$mode = if ($Relay) { 'relay' } else { 'local' }
$id = [guid]::NewGuid().ToString('N')
$hostLog = Join-Path $build "room-$id-host.log"
$guestLog = Join-Path $build "room-$id-guest.log"

function Start-RoomProbe([string]$Role, [string]$Log) {
    $options = @('-batchmode', '-nographics', '-logFile', ('"{0}"' -f $Log), '-roomProbe', $mode, $Role)
    if ($FullMatch) { $options += '-fullMatch' }
    Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList $options
}

function Get-RoomResult([string]$Log) {
    if (Test-Path -LiteralPath $Log) {
        Get-Content -LiteralPath $Log -Encoding UTF8 | Where-Object {$_ -match '^ROOM_(SYNC|CITY|PASS|FAIL)'}
    }
}

$server = Start-RoomProbe 'host' $hostLog
$until = [DateTime]::UtcNow.AddSeconds(65)
while (!$server.HasExited -and [DateTime]::UtcNow -lt $until) {
    Start-Sleep -Milliseconds 250
    if (Test-Path -LiteralPath $hostLog) {
        $match = Select-String -LiteralPath $hostLog -Pattern '^ROOM_READY ([A-Z0-9]{4,12})$'
        if ($match) { break }
    }
}
if (!$match) { Get-RoomResult $hostLog; throw "Room unavailable. See $hostLog" }
$client = Start-RoomProbe $match.Matches[0].Groups[1].Value $guestLog
$clientDone = $client.WaitForExit($(if ($FullMatch) { 430000 } else { 110000 }))
$serverDone = $server.WaitForExit(40000)
$left = Get-RoomResult $hostLog
$right = Get-RoomResult $guestLog
$left
$right
if (!$clientDone -or !$serverDone -or $server.ExitCode -ne 0 -or $client.ExitCode -ne 0 -or
    $left -notcontains 'ROOM_PASS' -or $right -notcontains 'ROOM_PASS') {
    throw "Room test failed. See $hostLog and $guestLog"
}
Write-Output "$mode test passed. Two Windows players synchronized the city match and results."
