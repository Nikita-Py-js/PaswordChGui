#requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$PreviousExe,
    [Parameter(Mandatory)][string]$ReleaseDirectory
)
$ErrorActionPreference = 'Stop'
$release = (Resolve-Path -LiteralPath $ReleaseDirectory).Path
$oldHash = (Get-FileHash -LiteralPath $PreviousExe).Hash
$newHash = (Get-FileHash -LiteralPath (Join-Path $release 'PaswordChGui.exe')).Hash
$sandbox = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $sandbox | Out-Null
try {
    $target = Join-Path $sandbox 'PaswordChGui.exe'
    $backup = Join-Path $sandbox 'PaswordChGui.previous'
    Copy-Item -LiteralPath $PreviousExe -Destination $target
    foreach ($file in 'publisher.pub','Update-Gui.ps1') {
        Copy-Item -LiteralPath (Join-Path $release "Server\$file") -Destination $sandbox
    }
    . (Join-Path $sandbox 'Update-Gui.ps1')
    $script:payload = [IO.File]::ReadAllBytes((Join-Path $release 'PaswordChGui.update'))
    function Receive-GuiPackage { return ,$script:payload }
    $script:checks = 0
    function Test-GuiRunning { $script:checks++; return $script:checks -eq 1 }
    Invoke-GuiUpdate $target
    if ((Get-FileHash $target).Hash -ne $oldHash) { throw 'Замена при запущенном GUI' }

    $script:payload[400] = $script:payload[400] -bxor 1
    try {
        Invoke-GuiUpdate $target
        throw 'Повреждённый пакет принят'
    } catch {
        if ($_.Exception.Message -notlike '*Недействительная подпись*') { throw }
        Write-Output 'Повреждённый пакет отклонён.'
    }
    $script:payload[400] = $script:payload[400] -bxor 1
    Invoke-GuiUpdate $target -DryRun
    if ((Get-FileHash $target).Hash -ne $oldHash) { throw 'Проверка заменила EXE' }

    function Test-GuiRunning { $script:checks++; return $script:checks -eq 2 }
    $script:checks = 0
    Invoke-GuiUpdate $target
    if ((Get-FileHash $target).Hash -ne $oldHash) { throw 'GUI открылся во время загрузки' }
    Invoke-GuiUpdate $target
    Invoke-GuiUpdate $target
    if ((Get-FileHash $target).Hash -ne $newHash -or (Get-FileHash $backup).Hash -ne $oldHash) {
        throw 'Не совпадают контрольные суммы EXE и резервной копии'
    }
    Write-Output 'Обновление, резервная копия и повторный запуск проверены.'
}
finally {
    foreach ($name in 'PaswordChGui.exe','PaswordChGui.previous','publisher.pub','Update-Gui.ps1') {
        [IO.File]::Delete((Join-Path $sandbox $name))
    }
    [IO.Directory]::Delete($sandbox)
}
