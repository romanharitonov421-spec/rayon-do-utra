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
    [IO.File]::AppendAllText($serverlog,"[RDU091] vehicle.enter`n[RDU091] training.droid`n")
    [IO.File]::AppendAllText($log,@'
Error CS1234 C:\Users\ExampleUser\Rayon\Code\Host.cs(12,3) 76561199999999999 192.168.1.10:12345 test@example.org
[RDU091] scene.started
[RDU091] combat.assault
[RDU091] combat.victory
Exception token=leave_out
'@)
    Export-Report
    $zip=Get-ChildItem $reports -Filter '*.zip' | Select-Object -First 1
    Expand-Archive -LiteralPath $zip.FullName -DestinationPath (Join-Path $root 'result')
    $files=@(Get-ChildItem (Join-Path $root 'result'))
    if ($files.Count -ne 1) {throw 'archive contents'}
    $out=Get-Content -LiteralPath $files[0].FullName -Raw -Encoding UTF8
    if ($out -match 'old_session_only|ExampleUser|765611|192\.168|example.org|leave_out') {throw 'privacy'}
    if ($out -notmatch 'training.droid' -or $out -notmatch 'vehicle.enter') {throw 'missing server stages'}
    if ($out -notmatch 'combat.victory' -or $out -notmatch 'combat.assault' -or $out -notmatch 'scene.started' -or $out -notmatch 'Host.cs' -or $out -notmatch 'CS1234') {throw 'missing errors'}
    New-Session $root
    $s=Get-Content -LiteralPath $stamp -Raw | ConvertFrom-Json
    if ((Read-SessionLog $s 'sbox-dev.log')) {throw 'stale data'}
    [IO.File]::WriteAllText($log,'[RDU091] archive.loaded')
    if (!( (Read-SessionLog $s 'sbox-dev.log') -match 'archive.loaded')) {throw 'log rotation'}
    New-Session ''
    Export-Report
    $txt=Get-ChildItem $reports -Filter '*.txt' | Sort-Object Name | Select-Object -Last 1
    if ((Get-Content $txt.FullName -Raw -Encoding UTF8) -notmatch 'Console') {throw 'empty report'}
    Write-Host 'OK - session, privacy, ZIP, rotation, no logs'
} finally {Remove-Item -LiteralPath $root -Recurse -Force}
