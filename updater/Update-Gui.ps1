#requires -Version 5.1
using namespace System.Security.Cryptography
using namespace System.IO

param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'

function Get-GuiVersion([string]$Path) {
    $identity = [Reflection.AssemblyName]::GetAssemblyName($Path)
    if ($identity.Name -cne 'PaswordChGui') { throw 'Ожидалась сборка PaswordChGui.' }
    return $identity.Version
}
function Test-GuiRunning {
    # Проверяем все сеансы, включая отключённые сессии RDP.
    return [Diagnostics.Process]::GetProcessesByName('PaswordChGui').Length -gt 0
}

function Receive-GuiPackage {
    Add-Type -AssemblyName System.Net.Http
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $client = [Net.Http.HttpClient]::new()
    try {
        $client.Timeout = [TimeSpan]::FromSeconds(60)
        $client.MaxResponseContentBufferSize = 16MB
        $url = 'https://github.com/Nikita-Py-js/PaswordChGui/releases/latest/download/PaswordChGui.update'
        $bytes = $client.GetByteArrayAsync($url).GetAwaiter().GetResult()
        return ,$bytes
    }
    finally { $client.Dispose() }
}

function Invoke-GuiUpdate([string]$Target, [switch]$DryRun) {
    foreach ($path in @($PSScriptRoot, [Path]::GetDirectoryName($Target), $Target)) {
        if ([File]::GetAttributes($path) -band [FileAttributes]::ReparsePoint) {
            throw "Ссылки и точки подключения не поддерживаются: $path"
        }
    }
    if (Test-GuiRunning) { return 'Отложено: PaswordChGui открыт.' }
    $current = Get-GuiVersion $Target
    $public = [File]::ReadAllBytes((Join-Path $PSScriptRoot 'publisher.pub'))
    $key = [CngKey]::Import($public, [CngKeyBlobFormat]::GenericPublicBlob)
    $rsa = [RSACng]::new($key)
    try {
        # Формат пакета: подпись RSA-3072 (384 байта), затем полный EXE.
        [byte[]]$package = Receive-GuiPackage
        if ($rsa.KeySize -ne 3072 -or $package.Length -le 384) { throw 'Неверный формат пакета.' }
        $signature = [byte[]]::new(384)
        $exe = [byte[]]::new($package.Length - 384)
        [Array]::Copy($package, $signature, 384)
        [Array]::Copy($package, 384, $exe, 0, $exe.Length)
        if (!$rsa.VerifyData($exe, $signature, [HashAlgorithmName]::SHA256, [RSASignaturePadding]::Pss)) {
            throw 'Недействительная подпись обновления.'
        }
    }
    finally { $rsa.Dispose(); $key.Dispose() }

    $stage = Join-Path $PSScriptRoot ([Path]::GetRandomFileName())
    $backup = Join-Path $PSScriptRoot 'PaswordChGui.previous'
    try {
        $stream = [File]::Open($stage, [FileMode]::CreateNew, [FileAccess]::Write, [FileShare]::None)
        try { $stream.Write($exe, 0, $exe.Length) } finally { $stream.Dispose() }
        $next = Get-GuiVersion $stage
        if ($next -le $current) { return "Установлено $current, в релизе $next. Замена не нужна." }
        if ($DryRun) { return "Доступно обновление $current -> $next." }
        if ((Test-GuiRunning) -or (Get-GuiVersion $Target) -ne $current) {
            return 'Отложено: приложение открыто или версия изменилась.'
        }
        [File]::Replace($stage, $Target, $backup)
        return "Обновлено $current -> $next."
    }
    finally { if ([File]::Exists($stage)) { [File]::Delete($stage) } }
}

# При подключении в тестах загружаются только функции.
if ($MyInvocation.InvocationName -eq '.') { return }
$targetPath = Join-Path $env:ProgramFiles 'PaswordCh\PaswordChGui.exe'
$log = Join-Path $PSScriptRoot 'update.log'
function Write-UpdateLog([string]$Message) {
    if ([File]::Exists($log) -and [FileInfo]::new($log).Length -gt 1MB) {
        [File]::Delete($log)
    }
    $line = "$(Get-Date -Format s) $Message"
    [File]::AppendAllText($log, $line + [Environment]::NewLine)
    Write-Output $line
}
try {
    $result = Invoke-GuiUpdate $targetPath -DryRun:$CheckOnly
    Write-UpdateLog $result
}
catch {
    Write-UpdateLog "Ошибка: $($_.Exception.GetBaseException().Message)"
    throw
}
