$ErrorActionPreference='Stop'
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'Server/Venator.ps1')
$root=Join-Path ([IO.Path]::GetTempPath()) ("Venator test "+[guid]::NewGuid())
$game=Join-Path $root 'GarrysMod'
$packs=Join-Path $root 'Workshop'
$ids=@(1257128301,1251088550,1841418570,946190478)
function Expect-Failure([scriptblock]$action) {
    $caught=$false
    try {& $action} catch {$caught=$true}
    if (!$caught) {throw 'Expected failure'}
}
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $game 'garrysmod'))
    [IO.File]::WriteAllText((Join-Path $game 'garrysmod/garrysmod_dir.vpk'),'test')
    foreach ($id in $ids) {
        $dir=Join-Path $packs "$id"
        [void][IO.Directory]::CreateDirectory($dir)
        [IO.File]::WriteAllText((Join-Path $dir 'temp.gma'),'GMAD')
    }
    $p=Join-Path $packs '946190478/temp.gma'
    [IO.File]::WriteAllText($p,'bad')
    Expect-Failure {Connect-VenatorPacks $game $packs}
    if (Test-Path -LiteralPath (Join-Path $game 'rayon-venator-1257128301')) {throw 'partial preflight'}
    [IO.File]::WriteAllText($p,'GMAD')
    $taken=Join-Path $game 'rayon-venator-946190478'
    [void][IO.Directory]::CreateDirectory($taken)
    Expect-Failure {Connect-VenatorPacks $game $packs}
    Expect-Failure {Connect-VenatorPacks $game $packs -Disconnect}
    [IO.Directory]::Delete($taken)
    Connect-VenatorPacks $game $packs
    Connect-VenatorPacks $game $packs
    foreach ($id in $ids) {
        $path=Join-Path $game "rayon-venator-$id/temp.gma"
        if ([IO.File]::ReadAllText($path) -ne 'GMAD') {throw 'missing link'}
    }
    Connect-VenatorPacks $game $packs -Disconnect
    Connect-VenatorPacks $game $packs -Disconnect
    foreach ($id in $ids) {
        if (Test-Path -LiteralPath (Join-Path $game "rayon-venator-$id")) {throw 'stale link'}
        if ([IO.File]::ReadAllText((Join-Path $packs "$id/temp.gma")) -ne 'GMAD') {throw 'lost source'}
    }
    Write-Host 'OK - Workshop links, idempotency, invalid input, collision, unlink'
} finally {
    # All targets in this test are inside the private temporary directory.
    Remove-Item -LiteralPath $root -Recurse -Force
}
