# Puts the ready mod into the Mods folder of tModLoader. Runs when "УСТАНОВИТЬ МОД.bat" is opened and after every "Pull origin".
# The mod is large, so it is not kept in the repository: it is taken from the latest release and compared with version.txt.
param([switch]$FromPull, [switch]$Hidden, [switch]$Quiet, [switch]$Wait, [string]$Mods = "$([Environment]::GetFolderPath('MyDocuments'))\My Games\Terraria\tModLoader\Mods")
$ErrorActionPreference = 'Stop'
if ($env:FARGOGUIDE_TEST_MODS) { $Mods = $env:FARGOGUIDE_TEST_MODS; $Quiet = $true } # for tests: another folder, no windows
$title = 'Fargo Souls Returnal 2.0 Guide in Game'
if ($FromPull) {
    # GitHub Desktop waits for the end of this script, so the work is done by a second, hidden one
    Start-Process powershell.exe -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Hidden -Mods `"$Mods`""
    exit 0
}
function Say([string]$text, [int]$buttons = 0, [int]$icon = 64) {
    if ($Quiet) { [Console]::OutputEncoding = [Text.Encoding]::UTF8; Write-Host $text; return 2 }
    return (New-Object -ComObject WScript.Shell).Popup($text, 0, $title, $buttons + $icon + 0x40000)
}
# the mod is only for the client, so no server switches it on when you join: the installer does it
function Enable {
    $list = Join-Path $Mods 'enabled.json'
    $on = if (Test-Path -LiteralPath $list) { Get-Content -LiteralPath $list -Raw -Encoding UTF8 } else { '[]' }
    if ($on -match '"FargoGuide"' -or $on -notmatch '^\s*\[[\s\S]*\]\s*$') { return $false }
    $names = @(ConvertFrom-Json $on | ForEach-Object { $_ }) + 'FargoGuide'
    [IO.File]::WriteAllText($list, (ConvertTo-Json -InputObject $names))
    return $true
}
function Hash([string]$path) { return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLower() }
try {
    # from now on every pull installs the update
    $hooks = Join-Path (Split-Path $PSScriptRoot) '.git\hooks'
    $canPull = Test-Path -LiteralPath (Split-Path $hooks)
    if ($canPull) {
        New-Item -ItemType Directory -Force $hooks | Out-Null
        $hook = Join-Path $hooks 'post-merge'
        $text = "#!/bin/sh`n# installs the mod after every pull`n`"`$SYSTEMROOT/System32/WindowsPowerShell/v1.0/powershell.exe`" -NoProfile -ExecutionPolicy Bypass -File ready/install.ps1 -FromPull`nexit 0`n"
        if (-not (Test-Path -LiteralPath $hook) -or (Get-Content -LiteralPath $hook -Raw) -match 'ready/install\.ps1') { [IO.File]::WriteAllText($hook, $text) }
    }
    if (-not (Test-Path -LiteralPath (Split-Path $Mods))) { [void](Say 'Папка tModLoader не найдена. Запусти игру через tModLoader один раз, закрой её и повтори установку.' 0 48); exit 1 }
    New-Item -ItemType Directory -Force $Mods | Out-Null
    $info = @(Get-Content -LiteralPath "$PSScriptRoot\version.txt"); $want = $info[0].Trim(); $target = Join-Path $Mods 'FargoGuide.tmod'
    $first = -not (Test-Path -LiteralPath $target)
    if (-not $first -and (Hash $target) -eq $want) {
        if (-not $Hidden) {
            $said = "Уже стоит последняя версия (сборка $($info[1]))."
            if (Enable) { $said += "`n`nОна была выключена, теперь включена. Если игра открыта, перезапусти её." }
            [void](Say $said)
        }
        exit 0
    }
    $new = "$target.new"
    $near = "$PSScriptRoot\FargoGuide.tmod"
    if ((Test-Path -LiteralPath $new) -and (Hash $new) -eq $want) { } # it was downloaded while the game was open
    elseif ((Test-Path -LiteralPath $near) -and (Hash $near) -eq $want) { Copy-Item -LiteralPath $near -Destination $new -Force }
    else {
        if (-not $Hidden) { [Console]::OutputEncoding = [Text.Encoding]::UTF8; Write-Host 'Скачиваю книгу, около 50 МБ. Подожди минуту, окно закроется само.' }
        [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
        $web = New-Object Net.WebClient # much faster than Invoke-WebRequest for a large file
        try { $web.DownloadFile('https://github.com/mykytacore16/Fargo-Souls-Returnal-2.0-Guide-in-Game/releases/latest/download/FargoGuide.tmod', $new) } finally { $web.Dispose() }
    }
    if ((Hash $new) -ne $want) { Remove-Item -LiteralPath $new; throw 'Файл мода скачался не полностью или прямо сейчас обновляется. Повтори установку через несколько минут.' }
    try { Move-Item -LiteralPath $new -Destination $target -Force }
    catch {
        # the game holds the old file: the new one lies ready and takes its place by itself when the game is closed
        if ($Wait) { exit 2 }
        $again = "`$n = 0; do { Start-Sleep 5; & '$($PSCommandPath -replace "'", "''")' -Wait -Hidden -Quiet -Mods '$($Mods -replace "'", "''")' *> `$null; `$n++ } while (`$LASTEXITCODE -eq 2 -and `$n -lt 9000)"
        Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($again)))
        if (-not $Hidden) { [void](Say 'Гайд скачан, но tModLoader сейчас открыт. Ничего делать не нужно: мод поставится сам, как только ты закроешь игру.') }
        exit 0
    }
    $note = "Мод установлен (сборка $($info[1])). Можно запускать tModLoader."
    if ($first) { $note += "`n`nКниге нужен мод Fargo's Souls из Мастерской Steam. В игре она открывается клавишей N." }
    if (Enable) { $note += "`n`nМод уже включён, в игре ничего нажимать не нужно." }
    if ($canPull -and -not $Hidden) { $note += "`n`nДальше обновления ставятся сами: в GitHub Desktop нажми «Fetch origin», потом «Pull origin»." }
    [void](Say $note)
} catch { if ($new) { Remove-Item -LiteralPath $new -Force -ErrorAction SilentlyContinue }; [void](Say "Не получилось установить мод.`n`n$($_.Exception.Message)" 0 16); exit 1 }
