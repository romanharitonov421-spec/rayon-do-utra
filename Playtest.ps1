#requires -Version 5.1
param([ValidateSet('start','server','report','test','venator','ship','walk','clones','unlink')] [string]$Mode='start',[string]$Editor='')
$ErrorActionPreference='Stop'
$build='1.0.0-rc.1'
$project=Join-Path $PSScriptRoot 'Rayon.sbproj'
$stamp=Join-Path $PSScriptRoot '.playtest.json'
$reports=Join-Path $PSScriptRoot 'Reports'
$logNames=@('sbox-dev.log','sbox-editor.log','sbox-server.log','sbox-dedicated.log')
$utf8=New-Object System.Text.UTF8Encoding($true)

function Get-SteamLibraries {
    $steam=(Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if ($steam) {
        $libraries=@($steam)
        $list=Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $list) {
            foreach ($line in Get-Content -LiteralPath $list -Encoding UTF8) {
                if ($line -match '^\s*"path"\s+"([^"]+)"') { $libraries+=$Matches[1].Replace('\\','\') }
            }
        }
        $libraries | Select-Object -Unique
    }
}
function Set-VenatorLinks {
    . (Join-Path $PSScriptRoot 'Server/Venator.ps1')
    foreach ($library in (Get-SteamLibraries)) {
        $root=Join-Path $library 'steamapps/common/GarrysMod'
        if (!(Test-Path -LiteralPath (Join-Path $root 'garrysmod/garrysmod_dir.vpk'))) {continue}
        $packs=Join-Path $library 'steamapps/workshop/content/4000'
        Connect-VenatorPacks -GameRoot $root -WorkshopRoot $packs -Disconnect:($Mode -eq 'unlink') -ClonesOnly:($Mode -eq 'clones')
        return
    }
    throw "Steam не нашёл Garry's Mod. См. VENATOR.md."
}
function Find-Executable([bool]$dedicated) {
    $filename=if ($dedicated) {'sbox-server.exe'} else {'sbox-dev.exe'}
    $folders=if ($dedicated) {@('sbox dedicated server','sbox-server')} else {@('sbox','sbox editor','sbox-editor')}
    if ($Editor) {
        $chosen=Get-Item -LiteralPath $Editor
        if ($chosen.Name -ne $filename -or $chosen.PSIsContainer) {throw "Нужен файл $filename"}
        return $chosen.FullName
    }
    foreach ($dir in (Get-SteamLibraries)) {
        foreach ($folder in $folders) {
            $exe=Join-Path $dir "steamapps\common\$folder\$filename"
            if (Test-Path -LiteralPath $exe -PathType Leaf) {return $exe}
        }
    }
    Add-Type -AssemblyName System.Windows.Forms
    $dialog=New-Object System.Windows.Forms.OpenFileDialog
    $dialog.Title="Выберите $filename из папки установки Steam"
    $dialog.Filter="s&box|$filename"
    if ($dialog.ShowDialog() -eq 'OK' -and (Split-Path $dialog.FileName -Leaf) -eq $filename) {return $dialog.FileName}
}
function Open-Log([string]$path) {
    return [IO.File]::Open($path,'Open','Read',([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
}
function Read-Signature($stream,[long]$offset) {
    $size=[int][Math]::Min(256L,$offset)
    $stream.Position=$offset-$size
    $bytes=New-Object byte[] $size
    [void]$stream.Read($bytes,0,$size)
    $hash=[Security.Cryptography.SHA256]::Create()
    try {return [Convert]::ToBase64String($hash.ComputeHash($bytes))} finally {$hash.Dispose()}
}
function New-Session([string]$directory) {
    $state=[ordered]@{version=$build; utc=[DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'); directory=$directory; logs=@{}}
    if ($directory) {
        foreach ($name in $logNames) {
            $path=Join-Path $directory $name
            if (!(Test-Path -LiteralPath $path -PathType Leaf)) {continue}
            try {
                $stream=Open-Log $path
                try {
                    $end=$stream.Length
                    $state.logs[$name]=@{length=$end; signature=(Read-Signature $stream $end)}
                } finally {$stream.Dispose()}
            } catch {Write-Warning "Не удалось запомнить начало $name"}
        }
    }
    [IO.File]::WriteAllText($stamp,($state | ConvertTo-Json -Depth 5),$utf8)
}
function Clean-Line([string]$line) {
    if ($line -match '\[(RDU(?:09[2345]|100))\]\s+([a-z.]+)') {return "[$($Matches[1])] $($Matches[2])"}
    if ($env:USERNAME -and $env:USERNAME.Length -ge 3) {
        $line=$line -replace ('(?i)(?<![a-z0-9])'+[regex]::Escape($env:USERNAME)+'(?![a-z0-9])'),'[USER]'
    }
    if ($line -match '(?i)password|passwd|token|authorization|cookie|bearer|secret|api.key|steamid|connectionstring|private.key|chat\s*[:>]|balance|ledger') {return}
    if ($line -notmatch '(?i)\bCS\d{4}\b|error|exception|fatal|failed|accesscontrol|whitelist|not allowed|not permitted|\bRayon\.|\bGarrisonHost\b|garrison\.scene|\.cs\(\d+') {return}
    $line=$line -replace '(?i)https?://\S+','[URL]' -replace '(?i)(?:[A-Z]:[\\/]|\\\\)[^"<>|\r\n]*[\\/]','[PATH]/'
    $line=$line -replace '(?i)\b[\w.+-]+@[\w.-]+\.[a-z]+\b','[MAIL]' -replace '\b\d{15,20}\b','[ID]'
    $line=$line -replace '(?i)\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b','[GUID]' -replace '\b(?:\d{1,3}\.){3}\d{1,3}(:\d+)?\b','[IP]'
    $line=$line -replace '(?i)(?:[0-9a-f]{0,4}:){3,}[0-9a-f:]+','[IPv6]'
    return $line.Substring(0,[Math]::Min(700,$line.Length))
}
function Read-SessionLog($session,[string]$name) {
    $path=Join-Path $session.directory $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {return}
    $stream=Open-Log $path
    try {
        $old=$session.logs.$name
        $offset=0L
        if ($old -and $stream.Length -ge $old.length -and (Read-Signature $stream $old.length) -eq $old.signature) {$offset=[long]$old.length}
        if ($stream.Length -le $offset) {return}
        $stream.Position=[Math]::Max($offset,($stream.Length-4194304L))
        $reader=New-Object IO.StreamReader($stream,[Text.Encoding]::UTF8)
        try {
            "---- $name ----"
            $count=0
            while ($null -ne ($line=$reader.ReadLine())) {
                $result=Clean-Line $line
                if ($result) {
                    $result
                    if ((++$count) -ge 400) {'[400 строк, дальнейшие записи пропущены]'; break}
                }
            }
        } finally {$reader.Dispose()}
    } finally {$stream.Dispose()}
}
function Export-Report {
    if (!(Test-Path -LiteralPath $stamp)) {throw 'Сначала запустите сборку через 01, 03, 04 или 06 и повторите проблему.'}
    $session=Get-Content -LiteralPath $stamp -Raw -Encoding UTF8 | ConvertFrom-Json
    $rows=@("Район до утра   $build","Начало UTC   $($session.utc)","Конец UTC   $([DateTime]::UtcNow.ToString('u'))","ОС   $([Environment]::OSVersion.VersionString)","PowerShell   $($PSVersionTable.PSVersion)")
    $lines=@()
    if ($session.directory) {
        foreach ($name in $logNames) {
            try {$lines+=@(Read-SessionLog $session $name)} catch {$rows+="Не удалось прочесть $name"}
        }
    }
    if (!($lines | Where-Object {$_ -notlike '----*'})) {
        $rows+='Нет новых строк диагностики. Нужен снимок Console или ошибки запуска.'
        Write-Warning $rows[-1]
    }
    if (!($lines -match '\[RDU(?:09[2345]|100)\]')) {$rows+='Метки проекта не обнаружены. Запуск сцены не подтверждён.'}
    $rows+=$lines
    [void][IO.Directory]::CreateDirectory($reports)
    $base=Join-Path $reports ("Rayon-100-RC1-"+[DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff'))
    [IO.File]::WriteAllLines("$base.txt",[string[]]$rows,$utf8)
    Compress-Archive -LiteralPath "$base.txt" -DestinationPath "$base.zip"
    Write-Host "Готово. Проверьте TXT перед отправкой архива. Ничего не отправлено автоматически."
    Write-Host "$base.zip"
}
if ($Mode -eq 'test') {return}
if ($Mode -eq 'report') {
    Export-Report
    Start-Process explorer.exe -ArgumentList ('"'+$reports+'"')
    exit
}
foreach ($file in @('Rayon.sbproj','Assets/garrison.scene','Code/Host.cs','Code/Client.cs','Code/Display.cs','Code/Clearance.cs','Code/Radio.cs','Code/Medical.cs','Code/Skiff.cs','Code/DressCode.cs','Code/Decorations.cs','Code/UniformMenu.cs','Code/InsigniaArt.cs')) {
    if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $file) -PathType Leaf)) {throw "Нет $file. Распакуйте весь архив."}
}
if ($Mode -eq 'server') {
    if (Get-Process -Name 'sbox-server' -ErrorAction SilentlyContinue) {throw 'Выделенный сервер уже запущен.'}
    $exe=Find-Executable $true
    if (!$exe) {throw 'Установите s&box Dedicated Server через SteamCMD (1892930).'}
    $dir=Split-Path -Parent $exe
    New-Session (Join-Path $dir 'logs')
    Write-Host 'Сервер откроется в отдельном окне. Для подключения с этого же ПК выполните connect local в консоли игры.'
    Write-Host 'Закройте сервер перед сбором отчёта. Используйте отдельную папку для одновременного запуска редактора.'
    Start-Process -FilePath $exe -WorkingDirectory $dir -ArgumentList ('+net_allow_local 1 +game "'+$project+'"')
    exit
}
if (Get-Process -Name 'sbox-dev' -ErrorAction SilentlyContinue) {throw 'Сначала закройте редактор. Если тест уже выполнен, запустите 02-REPORT.cmd.'}
if ($Mode -eq 'unlink') {Set-VenatorLinks; exit}
if ($Mode -in @('venator','ship','walk','clones')) {
    foreach ($part in @("Assets/$Mode.scene",'Code/RenderVenator.cs','Code/UniformReview.cs','Code/VenatorPack.cs','Code/CloneKits.cs','Code/RenderClones.cs','Server/Venator.ps1')) {
        if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $part) -PathType Leaf)) {throw "Не найден $part"}
    }
}
$exe=Find-Executable $false
if (!$exe) {New-Session ''; throw 'Установите s&box editor в Steam и повторите запуск.'}
if ($Mode -in @('venator','ship','walk','clones')) {Set-VenatorLinks}
$dir=Split-Path -Parent $exe
$engineRoot=$env:FACEPUNCH_ENGINE
if (!$engineRoot) {$engineRoot=$dir}
New-Session (Join-Path $engineRoot 'logs')
Write-Host "Редактор   $exe"
$sceneName=if ($Mode -in @('venator','ship','walk','clones')) {$Mode} else {'garrison'}
Write-Host "Откройте Assets/$sceneName.scene и нажмите Play. После теста закройте редактор и запустите 02-REPORT.cmd."
Start-Process -FilePath $exe -WorkingDirectory $dir -ArgumentList ('-project "'+$project+'"')
