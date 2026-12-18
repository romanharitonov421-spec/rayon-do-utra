[CmdletBinding()]
param([string]$Dotnet = 'dotnet',[switch]$RefreshHost,[switch]$Offline)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# Git stores the large scenery library compressed. Editor kits already contain the GLB.
$scene = Join-Path $root 'Content/FlightDeck/Phoenix.glb'
if (!(Test-Path -LiteralPath $scene -PathType Leaf) -and (Test-Path -LiteralPath "$scene.gz" -PathType Leaf)) {
    $expected = '3dfd9904c12640357f117937523b77cd1998d14c7562e06445820ee32140a651'
    $staging = "$scene.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        $inFile = [IO.File]::OpenRead("$scene.gz")
        try {
            $gzip = [IO.Compression.GZipStream]::new($inFile, [IO.Compression.CompressionMode]::Decompress)
            try {
                $outFile = [IO.File]::Open($staging, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
                try { $gzip.CopyTo($outFile) } finally { $outFile.Dispose() }
            } finally { $gzip.Dispose() }
        } finally { $inFile.Dispose() }
        if ((Get-FileHash -LiteralPath $staging -Algorithm SHA256).Hash -ne $expected) {
            throw 'Проверка модели корабля не пройдена. Восстановите Phoenix.glb.gz из этой версии проекта.'
        }
        [IO.File]::Move($staging, $scene)
    } finally {
        if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Force }
    }
}

$plugin = Join-Path $root 'Plugins/glTFRuntime'
$version = '622006c68134c3aab1d022fa1a00483350d9f52c'
$sha256 = '0f7f01633365eeb9b664bf723524e8dcbec6601a8661ea4e1d4420022f923c91'
if (!(Test-Path -LiteralPath "$plugin/glTFRuntime.uplugin" -PathType Leaf)) {
    if ($Offline) { throw 'В комплекте нет glTFRuntime.' }
    if (Test-Path -LiteralPath $plugin) { throw "Неполная папка плагина $plugin. Сохраните её отдельно и повторите запуск." }
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('phx-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $temp | Out-Null
    try {
        $package = Join-Path $temp 'plugin.zip'
        Write-Host 'Загрузка исходников glTFRuntime из GitHub'
        Invoke-WebRequest -UseBasicParsing -Uri "https://codeload.github.com/rdeioris/glTFRuntime/zip/$version" -OutFile $package
        if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne $sha256) { throw 'SHA-256 архива плагина не совпал.' }
        Expand-Archive -LiteralPath $package -DestinationPath $temp
        $code = Join-Path $temp "glTFRuntime-$version"
        if (!(Test-Path -LiteralPath "$code/glTFRuntime.uplugin")) { throw 'Архив не содержит glTFRuntime.' }
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $plugin))
        Move-Item -LiteralPath $code -Destination $plugin
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -Recurse -Force -LiteralPath $temp }
    }
}
if ($RefreshHost -or !(Test-Path -LiteralPath "$root/Runtime/PhoenixHost.dll")) {
    if ($Offline) { throw 'Нет Runtime/PhoenixHost.dll.' }
    if (!(Test-Path -LiteralPath "$root/../Code/Rounds.cs")) { throw 'Для пересборки нужен каталог Code из репозитория.' }
    & $Dotnet publish "$root/Host/PhoenixHost.csproj" -c Release -o "$root/Runtime" --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать PhoenixHost. Для сборки исходников правил нужен SDK .NET 8 или выше.' }
}
foreach ($name in @('Content/FlightDeck/Guard88.glb','Content/FlightDeck/Phoenix.glb','Content/FlightDeck/ship.json','Content/FlightDeck/stage.json','Runtime/PhoenixHost.dll','Runtime/PhoenixHost.runtimeconfig.json','Runtime/PhoenixHost.deps.json','Plugins/glTFRuntime/glTFRuntime.uplugin','Phoenix.uproject')) {
    if (!(Test-Path -LiteralPath "$root/$name" -PathType Leaf) -or (Get-Item -LiteralPath "$root/$name").Length -lt 32) { throw "Повреждён или отсутствует $name" }
}
if ($Offline -and (Test-Path -LiteralPath "$root/checksums.sha256")) {
    foreach ($line in [IO.File]::ReadAllLines("$root/checksums.sha256")) {
        if ($line -notmatch '^([0-9A-Fa-f]{64})  (.+)$') { throw 'Не удалось прочитать checksums.sha256.' }
        $digest = $Matches[1]
        $name = $Matches[2]
        if ($name.StartsWith('/') -or $name.Contains('..') -or $name.Contains(':') -or $name.Contains('\')) { throw 'Недопустимый путь в checksums.sha256.' }
        if (!(Test-Path -LiteralPath "$root/$name" -PathType Leaf) -or (Get-FileHash -LiteralPath "$root/$name" -Algorithm SHA256).Hash -ne $digest) { throw "Изменён файл $name. Распакуйте архив в новую папку." }
    }
}
Write-Host 'Комплект проекта проверен.'
