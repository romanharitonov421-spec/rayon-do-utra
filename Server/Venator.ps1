#requires -Version 5.1
# Only directory links are created. No game files are unpacked or edited.
function Connect-VenatorPacks([string]$GameRoot,[string]$WorkshopRoot,[switch]$Disconnect,[switch]$ClonesOnly) {
    $map=@('1257128301','1251088550','1841418570','946190478')
    $sets=@('2846668241','3102090653','1814727199','2044717854')
    $ids=@()
    if (!$ClonesOnly -or $Disconnect) {$ids+=$map}
    foreach ($set in $sets) {
        if ($Disconnect -or (Test-Path -LiteralPath (Join-Path $WorkshopRoot $set) -PathType Container)) {
            $ids+=$set
        } else {
            Write-Host "Дополнительная подписка   https://steamcommunity.com/sharedfiles/filedetails/?id=$set"
        }
    }
    if (!$ids.Count) {throw 'Для примерочной нужен хотя бы один набор бойцов. Выберите подписку выше и дождитесь установки.'}
    if (!(Test-Path -LiteralPath (Join-Path $GameRoot 'garrysmod/garrysmod_dir.vpk') -PathType Leaf)) {
        throw 'Укажите корневую папку GarrysMod. Внутри нужен garrysmod/garrysmod_dir.vpk.'
    }
    $links=@()
    foreach ($id in $ids) {
        $target=[IO.Path]::GetFullPath((Join-Path $WorkshopRoot $id))
        $path=Join-Path $GameRoot "rayon-venator-$id"
        $item=Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
        if ($item) {
            if ($item.LinkType -notin @('Junction','SymbolicLink') -or @($item.Target).Count -ne 1 -or
                [IO.Path]::GetFullPath([string]@($item.Target)[0]) -ne $target) {
                throw "Путь rayon-venator-$id уже занят. Чужие файлы не менялись."
            }
        }
        if (!$Disconnect) {
            $files=@(Get-ChildItem -LiteralPath $target -Filter '*.gma' -File -ErrorAction SilentlyContinue)
            if ($files.Count -ne 1) {throw "Нужен один GMA Workshop $id. Проверьте подписки из VENATOR.md и дождитесь установки в Steam."}
            $stream=[IO.File]::OpenRead($files[0].FullName)
            try {
                $magic=New-Object byte[] 4
                if ($stream.Read($magic,0,4) -ne 4 -or [Text.Encoding]::ASCII.GetString($magic) -ne 'GMAD') {
                    throw "Workshop $id не распознан как GMA."
                }
            } finally {$stream.Dispose()}
        }
        if ([bool]$item -eq [bool]$Disconnect) {$links+=@{Path=$path; Target=$target}}
    }
    $kind=if ($env:OS -eq 'Windows_NT') {'Junction'} else {'SymbolicLink'}
    if ($Disconnect) {
        # Never recursively remove a Workshop directory.
        foreach ($link in $links) {[IO.Directory]::Delete($link.Path)}
        Write-Host 'Ссылки на пакеты отключены. Файлы Steam сохранены.'
        return
    }
    $created=@()
    try {
        foreach ($link in $links) {
            [void](New-Item -ItemType $kind -Path $link.Path -Target $link.Target -ErrorAction Stop)
            $created+=$link.Path
        }
    } catch {
        foreach ($path in $created) {[IO.Directory]::Delete($path)}
        throw
    }
    $count=@($ids | Where-Object {$_ -in $sets}).Count
    Write-Host "Workshop • наборы бойцов $count из $($sets.Count). В примерочной клавиша C переключает форму."
    if (!$ClonesOnly) {Write-Host 'Venator • карта и три пакета обстановки доступны.'}
}
