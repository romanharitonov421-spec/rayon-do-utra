[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$logs=Join-Path $root 'Saved/Logs'
$report=Join-Path $root 'Phoenix-Report.txt'
$lines=@('Phoenix 1.1.0-alpha.1','UE5  /  diagnostic excerpts','')
foreach ($name in 'PhoenixStart','PhoenixBuild','Phoenix','PhoenixGuest','PhoenixQA') {
    $file=Join-Path $logs ($name+'.log')
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) {continue}
    $lines+="[$name]"
    $reader=[IO.StreamReader]::new($file,[Text.Encoding]::UTF8,$true)
    $found=[Collections.Generic.Queue[string]]::new()
    try {
        while (($msg=$reader.ReadLine()) -ne $null) {
            if ($msg -match '(?i)(invite|commandline|command line|guest\.key|join\.key|commander\.key|\.json\b|\.key|token|supporters|account|user id|sessionid|authorization|loginid|email|password|https?://)') {continue}
            if ($name -ne 'PhoenixStart' -and $msg -notmatch '(?i)(PHX |fatal error|error (C|LNK|MSB)\d+|: error|Exception:|Assertion failed|BuildException|Missing precompiled|toolchain|Windows SDK|LogInit: Engine Version|LogWindows: Error|Failed to load|D3D device|No valid Visual Studio)') {continue}
            $msg=$msg -replace '(?i)([a-z]:[\\/]|/home/|/Users/|\\\\)[^"<>]*[\\/]','<path>/'
            $msg=$msg -replace '[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.\w+','<mail>'
            $msg=$msg -replace '\b(?:\d{1,3}\.){3}\d{1,3}\b','<ip>'
            $msg=$msg -replace '(?i)\b[0-9a-f-]{24,}\b','<id>'
            if ($env:USERNAME) { $msg=$msg -replace [regex]::Escape($env:USERNAME),'<user>' }
            $found.Enqueue($msg.Substring(0,[Math]::Min($msg.Length,520)))
            if ($found.Count -gt 120) { [void]$found.Dequeue() }
        }
    } finally { $reader.Dispose() }
    $lines+=$found.ToArray()
}
if ($lines.Count -le 3) { throw 'Пока нет логов. Сначала запустите проект или проверку.' }
[IO.File]::WriteAllLines($report,[string[]]$lines,[Text.UTF8Encoding]::new($true))
Write-Host "Готово. Перед отправкой проверьте текст $report. Скриншоты приложите отдельно."
