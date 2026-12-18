$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ("Rayon test "+[guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($root)
try {
    Copy-Item (Join-Path (Split-Path $PSScriptRoot -Parent) 'Playtest.ps1') $root
    . (Join-Path $root 'Playtest.ps1') -Mode test
    $serverlog=Join-Path $root 'sbox-server.log'
    [IO.File]::WriteAllText($serverlog,'')
    $Editor=Join-Path $root 'sbox-server.exe'
    [IO.File]::WriteAllText($Editor,'')
    if ((Find-Executable $true) -ne $Editor) {throw 'server selection'}
    $Editor=''
    $log=Join-Path $root 'sbox-dev.log'
    [IO.File]::WriteAllText($log,"Error old_session_only`n")
    New-Session $root
    [IO.File]::AppendAllText($serverlog,"[RDU092] vehicle.enter`n[RDU092] training.droid`n")
    [IO.File]::AppendAllText($log,@'
Error CS1234 C:\Users\ExampleUser\Rayon\Code\Host.cs(12,3) 76561199999999999 192.168.1.10:12345 test@example.org
[RDU093] scene.started
[RDU093] ship.ready
[RDU094] walk.ready
[RDU095] map.open
[RDU100] fixtures.ready
[RDU100] gallery.ready
[RDU100] camera.shoulder
[RDU092] venator.loaded
[RDU092] venator.props
[RDU092] venator.ready
[RDU092] clones.indexed
[RDU092] clones.loaded
[RDU092] clones.failed • leave_out
[RDU092] clones.ready
[RDU092] combat.assault
[RDU092] combat.victory
Exception token=leave_out
'@)
    Export-Report
    $zip=Get-ChildItem $reports -Filter '*.zip' | Select-Object -First 1
    Expand-Archive -LiteralPath $zip.FullName -DestinationPath (Join-Path $root 'result')
    $files=@(Get-ChildItem (Join-Path $root 'result'))
    if ($files.Count -ne 1) {throw 'archive contents'}
    $out=Get-Content -LiteralPath $files[0].FullName -Raw -Encoding UTF8
    if ($out -match 'old_session_only|ExampleUser|765611|192\.168|example.org|leave_out') {throw 'privacy'}
    if ($out -notmatch 'venator.ready' -or $out -notmatch 'venator.props') {throw 'missing map stages'}
    foreach ($stage in @('fixtures.ready','gallery.ready','camera.shoulder','map.open','walk.ready','ship.ready','clones.indexed','clones.loaded','clones.failed','clones.ready')) {
        if (!$out.Contains($stage)) {throw 'missing clone stages'}
    }
    if ($out -notmatch 'training.droid' -or $out -notmatch 'vehicle.enter') {throw 'missing server stages'}
    if ($out -notmatch 'combat.victory' -or $out -notmatch 'combat.assault' -or $out -notmatch 'scene.started' -or $out -notmatch 'Host.cs' -or $out -notmatch 'CS1234') {throw 'missing errors'}
    New-Session $root
    $s=Get-Content -LiteralPath $stamp -Raw | ConvertFrom-Json
    if ((Read-SessionLog $s 'sbox-dev.log')) {throw 'stale data'}
    [IO.File]::WriteAllText($log,'[RDU092] archive.loaded')
    if (!( (Read-SessionLog $s 'sbox-dev.log') -match 'archive.loaded')) {throw 'log rotation'}
    New-Session ''
    Export-Report
    $txt=Get-ChildItem $reports -Filter '*.txt' | Sort-Object Name | Select-Object -Last 1
    if ((Get-Content $txt.FullName -Raw -Encoding UTF8) -notmatch 'Console') {throw 'empty report'}
    Write-Host 'OK - session, privacy, ZIP, rotation, no logs'
} finally {Remove-Item -LiteralPath $root -Recurse -Force}
