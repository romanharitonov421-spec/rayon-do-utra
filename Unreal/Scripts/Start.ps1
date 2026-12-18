[CmdletBinding()]
param(
    [ValidateSet('Play','Lite','Lan','Join','Smoke','Verify','Build')][string]$Mode='Play',
    [string]$EngineRoot=$env:UE_ROOT, [string]$Address, [string]$Dotnet=$env:PHOENIX_DOTNET
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$project=Join-Path $root 'Phoenix.uproject'
$save=Join-Path $root 'Saved'
$logs=Join-Path $save 'Logs'
[void][IO.Directory]::CreateDirectory($logs)
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)

function Find-PhoenixEngine {
    param([string]$Manual)
    if ($Manual) { $possible=@($Manual.Trim('"')) }
    else {
        $possible=@()
        foreach ($v in '5.6','5.7','5.8') {
            $entry=Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\EpicGames\Unreal Engine\$v" -ErrorAction SilentlyContinue
            if ($entry -and $entry.InstalledDirectory) { $possible+=$entry.InstalledDirectory }
            foreach ($drive in [System.IO.DriveInfo]::GetDrives()) {
                if ($drive.DriveType -ne 'Fixed' -or !$drive.IsReady) { continue }
                foreach ($base in 'Program Files\Epic Games','Epic Games','Games') { $possible+=Join-Path $drive.Name "$base\UE_$v" }
            }
        }
    }
    foreach ($dir in $possible) {
        if ((Test-Path -LiteralPath "$dir/Engine/Binaries/Win64/UnrealEditor.exe") -and (Test-Path -LiteralPath "$dir/Engine/Build/BatchFiles/Build.bat")) {
            return (Resolve-Path -LiteralPath $dir).Path
        }
    }
    throw 'Не найден UE5. Установите Unreal Engine 5.6 и укажите папку UE_5.6 в переменной UE_ROOT, если движок установлен вручную.'
}

function Find-PhoenixDotnet {
    param([string]$Manual,[string]$Engine)
    $possible=@()
    if ($Manual) { $possible+=$Manual.Trim('"') }
    if ($Engine) {
        $possible+=@(Get-ChildItem -LiteralPath "$Engine/Engine/Binaries/ThirdParty/DotNet" -Filter dotnet.exe -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '(arm64|x86\\|linux|osx)' } | Sort-Object FullName -Descending | Select-Object -ExpandProperty FullName)
    }
    $external=Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($external) { $possible+=$external.Source }
    foreach ($file in $possible) {
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) {continue}
        $runtimes=& $file --list-runtimes
        if ($LASTEXITCODE -eq 0 -and ($runtimes -match '^Microsoft\.NETCore\.App (8|9|[1-9]\d+)\.')) {return $file}
    }
    throw 'Не найден x64 .NET Runtime 8 или новее. Проверьте комплект UE или установите Microsoft .NET Runtime.'
}

try {
    if ($Mode -eq 'Verify') {
        & "$PSScriptRoot/Prepare.ps1" -Offline
        Write-Host 'Файлы на месте. Проверка не запускает сборку и редактор.'
        exit 0
    }
    $engine=Find-PhoenixEngine $EngineRoot
    $editor=Join-Path $engine 'Engine/Binaries/Win64/UnrealEditor.exe'
    $build=Join-Path $engine 'Engine/Build/BatchFiles/Build.bat'
    $env:PHOENIX_DOTNET=Find-PhoenixDotnet $Dotnet $engine
    Write-Host "Движок $engine"
    & "$PSScriptRoot/Prepare.ps1" -Dotnet $env:PHOENIX_DOTNET
    if ($Mode -eq 'Join') {
        if (!$Address) { $Address=Read-Host 'IPv4 компьютера с запущенным хостом' }
        $ip=$null
        if (![Net.IPAddress]::TryParse($Address,[ref]$ip) -or $ip.AddressFamily -ne 'InterNetwork') { throw 'Укажите IPv4.' }
        $Address=$ip.ToString()
        $oct=$ip.GetAddressBytes()
        if (!($oct[0] -eq 10 -or ($oct[0] -eq 192 -and $oct[1] -eq 168) -or ($oct[0] -eq 172 -and $oct[1] -ge 16 -and $oct[1] -le 31) -or $Address -eq '127.0.0.1')) { throw 'Режим предназначен только для доверенной локальной сети.' }
        if ($Address -ne '127.0.0.1') {
            $invite=Read-Host 'Вставь код invite.key из личного сообщения хоста' -AsSecureString
            $code=[System.Net.NetworkCredential]::new('',$invite).Password.Trim()
            if ($code -notmatch '^[0-9a-fA-F]{32}$') { throw 'Код приглашения должен содержать 32 знака.' }
            [IO.File]::WriteAllText("$save/Join.key",$code.ToLowerInvariant())
            $code=$null
        }
    }
    if ($Mode -eq 'Lan') {
        Write-Host 'Хост доступен в локальной сети на TCP 24883. Передавайте только invite.key, лично второму тестеру.'
    }
    Write-Host 'Собираю C++ модуль и glTFRuntime. Первая сборка и шейдеры могут занять время.'
    $params=@('PhoenixEditor','Win64','Development',"-Project=$project",'-WaitMutex','-NoHotReloadFromIDE')
    & $build @params 2>&1 | Tee-Object -FilePath "$logs/PhoenixBuild.log" | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Сборка остановлена. Смотрите Saved/Logs/PhoenixBuild.log. Нужны Visual Studio 2022 с компонентами C++ и Windows SDK.' }
    if ($Mode -eq 'Build') { exit 0 }
    $logName=if ($Mode -eq 'Smoke') {'PhoenixQA'} elseif ($Mode -eq 'Join') {'PhoenixGuest'} else {'Phoenix'}
    if ($Mode -eq 'Smoke' -and (Test-Path -LiteralPath "$logs/PhoenixQA.log")) {
        $stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
        Move-Item -LiteralPath "$logs/PhoenixQA.log" -Destination "$logs/PhoenixQA-$stamp.log"
    }
    $width=if ($Mode -eq 'Lite') {1152} else {1440}
    $height=if ($Mode -eq 'Lite') {648} else {810}
    $play=@(('"{0}"' -f $project),'/Engine/Maps/Entry','-game','-windowed',"-ResX=$width","-ResY=$height",'-NoP4','-log',('-abslog="{0}/{1}.log"' -f $logs,$logName))
    switch ($Mode) {
        'Lan'   { $play+='-PhoenixLAN' }
        'Join'  { $play+="-PhoenixServer=$Address"; $play+='-PhoenixGuest' }
        'Lite'  { $play+=@('-d3d11','-PhoenixLite','-ExecCmds="sg.ShadowQuality 1,sg.GlobalIlluminationQuality 0,sg.ReflectionQuality 0,sg.PostProcessQuality 1"') }
        'Smoke' { $play+=@('-PhoenixSmoke','-unattended','-nosplash','-nosound') }
    }
    $process=Start-Process -FilePath $editor -ArgumentList $play -WorkingDirectory $root -PassThru
    if ($Mode -eq 'Smoke') {
        $process.WaitForExit()
        if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath "$logs/PhoenixQA.log" -SimpleMatch 'PHX smoke.passed' -Quiet)) { throw 'Автопроверка не прошла. Приложите отчёт.' }
        Write-Host 'Пройдены регистрация, карта, дверь, движение и отметка в Академии.'
    }
    exit 0
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    [IO.File]::WriteAllText("$logs/PhoenixStart.log",$_.Exception.Message)
    exit 1
}
