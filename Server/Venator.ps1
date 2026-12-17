#requires -Version 5.1
# Only directory links are created. No game files are unpacked or edited.
function Connect-VenatorPacks([string]$GameRoot,[string]$WorkshopRoot,[switch]$Disconnect) {
    $ids=@('1257128301','1251088550','1841418570','946190478')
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
    foreach ($link in $links) {
        if ($Disconnect) {
            # Never recursively remove a Workshop folder.
            [IO.Directory]::Delete($link.Path)
        } else {
            [void](New-Item -ItemType $kind -Path $link.Path -Target $link.Target)
        }
    }
    if ($Disconnect) {Write-Host 'Ссылки на пакеты отключены. Файлы Steam сохранены.'}
    else {Write-Host 'Venator • доступны четыре архива Workshop. Загрузку сцены подтвердит метка venator.ready.'}
}
