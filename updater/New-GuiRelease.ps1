#requires -Version 5.1
using namespace System.Security.Cryptography
using namespace System.IO

param([switch]$InitializeKey)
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
    $public = $key.Export([CngKeyBlobFormat]::GenericPublicBlob)
    [File]::WriteAllBytes((Join-Path $kit 'publisher.pub'), $public)
    [File]::WriteAllBytes((Join-Path $outDir 'PaswordChGui.update'), [byte[]]($signature + $bytes))
}
finally { $rsa.Dispose(); $key.Dispose() }
Copy-Item -LiteralPath $exe -Destination $outDir -Force
foreach ($file in 'Update-Gui.ps1','Install-GuiUpdate.ps1') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $kit -Force
}
Compress-Archive -Path (Join-Path $kit '*') -DestinationPath (Join-Path $outDir 'PaswordChGui-Server.zip') -Force
Write-Output "Релиз $tag готов: $outDir"
