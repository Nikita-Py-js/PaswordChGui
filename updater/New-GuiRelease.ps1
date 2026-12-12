#requires -Version 5.1
using namespace System.Security.Cryptography
using namespace System.IO

param(
    [switch]$InitializeKey,
    [string]$ServiceRepo = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'PaswordChService')
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'PaswordChGui\PaswordChGui.csproj'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -prerelease -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
if (!$msbuild) { throw 'Не найден MSBuild.' }
& $msbuild $project /t:Rebuild /p:Configuration=Release /p:OutputPath=bin/Publish/ /v:minimal
if ($LASTEXITCODE) { throw 'Сборка завершилась с ошибкой.' }
$exe = Join-Path $repo 'PaswordChGui\bin\Publish\PaswordChGui.exe'
$version = [version][Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion
$tag = 'v' + $version.ToString(3)
if ($version.Revision -ne 0) { throw 'Ожидается версия X.Y.Z.0.' }
$serviceProject = Join-Path $ServiceRepo 'PaswordChService\PaswordChService.csproj'
& $msbuild $serviceProject /t:Rebuild /p:Configuration=Release /p:OutputPath=bin/Publish/ /v:minimal
if ($LASTEXITCODE) { throw 'Сборка службы завершилась с ошибкой.' }
$serviceExe = (Resolve-Path (Join-Path $ServiceRepo 'PaswordChService\bin\Publish\PaswordChService.exe')).Path
$serviceVersion = [Reflection.AssemblyName]::GetAssemblyName($serviceExe).Version
if ($serviceVersion -lt [version]'1.2.0.0') { throw 'Нужна служба с поддержкой блокировки обновления.' }
$outDir = Join-Path $repo "releases\$tag"
$kit = Join-Path $outDir 'Server'
New-Item -ItemType Directory -Path $kit -Force | Out-Null

# Закрытый ключ остаётся в Windows CNG текущего пользователя.
$name = 'PaswordChGui.Release.v1'
if (![CngKey]::Exists($name)) {
    if (!$InitializeKey) { throw 'Ключ не найден. Используйте исходный профиль издателя.' }
    $options = [CngKeyCreationParameters]::new()
    $options.KeyUsage = [CngKeyUsages]::Signing
    $options.Parameters.Add([CngProperty]::new('Length', [BitConverter]::GetBytes(3072), [CngPropertyOptions]::None))
    $key = [CngKey]::Create([CngAlgorithm]::Rsa, $name, $options)
} else {
    $key = [CngKey]::Open($name)
}
$rsa = [RSACng]::new($key)
try {
    $bytes = [File]::ReadAllBytes($exe)
    $signature = $rsa.SignData($bytes, [HashAlgorithmName]::SHA256, [RSASignaturePadding]::Pss)
    if ($signature.Length -ne 384 -or $bytes.Length + 384 -gt 16MB) { throw 'Неверный размер пакета.' }
    # Старый пакет оставляем для серверов, на которых ещё установлен обновлятор 1.1.
    $serviceBytes = [File]::ReadAllBytes($serviceExe)
    $bundle = [byte[]]([BitConverter]::GetBytes($bytes.Length) + $bytes + $serviceBytes)
    if ($bundle.Length + 384 -gt 16MB) { throw 'Слишком большой пакет.' }
    $bundleSignature = $rsa.SignData($bundle, [HashAlgorithmName]::SHA256, [RSASignaturePadding]::Pss)
    [File]::WriteAllBytes((Join-Path $outDir 'PaswordCh.update'), [byte[]]($bundleSignature + $bundle))
    $public = $key.Export([CngKeyBlobFormat]::GenericPublicBlob)
    [File]::WriteAllBytes((Join-Path $kit 'publisher.pub'), $public)
    [File]::WriteAllBytes((Join-Path $outDir 'PaswordChGui.update'), [byte[]]($signature + $bytes))
}
finally { $rsa.Dispose(); $key.Dispose() }
Copy-Item -LiteralPath $exe,$serviceExe -Destination $outDir -Force
foreach ($file in 'Update-Gui.ps1','Install-GuiUpdate.ps1') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $kit -Force
}
$kitFiles = 'Update-Gui.ps1','Install-GuiUpdate.ps1','publisher.pub' | ForEach-Object { Join-Path $kit $_ }
$kitFiles += Join-Path $outDir 'PaswordCh.update'
Compress-Archive -LiteralPath $kitFiles -DestinationPath (Join-Path $outDir 'PaswordCh-Server.zip') -Force
Write-Output "Релиз $tag готов: $outDir"
