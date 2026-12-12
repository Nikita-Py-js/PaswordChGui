#requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$PreviousExe,
    [Parameter(Mandatory)][string]$PreviousService,
    [Parameter(Mandatory)][string]$ReleaseDirectory
)
$ErrorActionPreference = 'Stop'
$release = (Resolve-Path -LiteralPath $ReleaseDirectory).Path
$root = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$dir = Join-Path $root 'PaswordCh'
New-Item -ItemType Directory -Path $dir | Out-Null
$gui = Join-Path $dir 'PaswordChGui.exe'
$svc = Join-Path $dir 'PaswordChService.exe'
$gate = Join-Path $dir 'PaswordChService.lock'
$journal = Join-Path $root 'pending.json'
function Assert-Test($Condition, $Label) {
    if (!$Condition) { throw "FAIL: $Label" }
    Write-Output "OK: $Label"
}
try {
    Copy-Item -LiteralPath $PreviousExe -Destination $gui
    Copy-Item -LiteralPath $PreviousService -Destination $svc
    [IO.File]::WriteAllText($gate, '')
    [IO.File]::WriteAllText((Join-Path $dir 'my.ini'), 'fixture')
    foreach ($file in 'publisher.pub','Update-Gui.ps1') {
        Copy-Item -LiteralPath (Join-Path $release "Server\$file") -Destination $root
    }
    . (Join-Path $root 'Update-Gui.ps1')
    $oldGui = Get-FileDigest $gui
    $oldService = Get-FileDigest $svc
    $newGui = Get-FileDigest (Join-Path $release 'PaswordChGui.exe')
    $newService = Get-FileDigest (Join-Path $release 'PaswordChService.exe')
    $script:payload = [IO.File]::ReadAllBytes((Join-Path $release 'PaswordCh.update'))
    $script:open = $true
    $script:state = 'Running'
    $script:stops = 0
    $script:starts = 0
    $script:failStart = $false
    function Receive-Bundle { return ,$script:payload }
    function Test-GuiRunning { return $script:open }
    function Get-ServiceState { return $script:state }
    function Stop-ManagedService { $script:stops++; $script:state = 'Stopped' }
    function Start-ManagedService {
        $script:starts++
        if ($script:failStart) { $script:failStart = $false; throw 'test start failed' }
        $script:state = 'Running'
    }
    Assert-Test ((Invoke-PaswordChUpdate $dir) -like 'Отложено*') 'GUI in use'
    $script:open = $false
    $script:payload[-1] = $script:payload[-1] -bxor 1
    try { Invoke-PaswordChUpdate $dir; throw 'Accepted invalid signature' }
    catch { Assert-Test ($_.Exception.Message -like 'Недействительная подпись*') 'service payload tampering' }
    $script:payload[-1] = $script:payload[-1] -bxor 1
    Invoke-PaswordChUpdate $dir -DryRun
    Assert-Test ((Get-FileDigest $gui) -eq $oldGui -and (Get-FileDigest $svc) -eq $oldService) 'dry run'
    Assert-Test ((Invoke-PaswordChUpdate $dir) -like '*ручной остановке*') 'legacy service running'

    # Имитируем следующую пару версий службы, не запуская EXE или SCM.
    $script:readVersion = ${function:Get-ComponentVersion}
    function Get-ComponentVersion($Path, $Name) {
        $actual = & $script:readVersion $Path $Name
        if ($Name -eq 'PaswordChService') {
            if ((Get-FileDigest $Path) -eq $oldService) { return [version]'1.2.0.0' }
            return [version]'1.3.0.0'
        }
        return $actual
    }
    $busy = [IO.File]::Open($gate, 'Open', 'ReadWrite', 'ReadWrite')
    try {
        Assert-Test ((Invoke-PaswordChUpdate $dir) -like '*занята*' -and !$script:stops) 'busy service'
    } finally { $busy.Dispose() }

    $inUse = [IO.File]::OpenRead($svc)
    try {
        try { Invoke-PaswordChUpdate $dir; throw 'Expected replacement failure' }
        catch { Assert-Test ($_.Exception.Message -like 'Выполнен откат*') 'locked second file' }
    } finally { $inUse.Dispose() }
    Assert-Test ((Get-FileDigest $gui) -eq $oldGui -and $script:state -eq 'Running') 'partial rollback'
    $script:failStart = $true
    try { Invoke-PaswordChUpdate $dir; throw 'Expected startup failure' }
    catch { Assert-Test ($_.Exception.Message -like '*откат*test start failed*') 'startup failure' }
    Assert-Test ((Get-FileDigest $svc) -eq $oldService -and (Get-FileDigest $gui) -eq $oldGui -and $script:state -eq 'Running') 'both restored'
    Invoke-PaswordChUpdate $dir
    Assert-Test ((Get-FileDigest $svc) -eq $newService -and (Get-FileDigest $gui) -eq $newGui -and $script:state -eq 'Running') 'updated pair'
    Assert-Test ((Invoke-PaswordChUpdate $dir) -like '*актуальны*') 'idempotent'
    $script:state = 'Stopped'
    [IO.File]::WriteAllText($journal, (@{Service=$true; Restart=$true; PaswordChGui=$oldGui; PaswordChService=$oldService} | ConvertTo-Json))
    Invoke-PaswordChUpdate $dir
    Assert-Test ((Get-FileDigest $gui) -eq $oldGui -and (Get-FileDigest $svc) -eq $oldService -and $script:state -eq 'Running') 'interrupted update'
    $script:state = 'Stopped'
    $count = $script:starts
    Invoke-PaswordChUpdate $dir
    Assert-Test ($script:starts -eq $count -and $script:state -eq 'Stopped') 'preserve manual stop'
    $script:state = 'Running'
    Copy-Item -LiteralPath $PreviousExe -Destination $gui -Force
    Invoke-PaswordChUpdate $dir
    Assert-Test ($script:starts -eq $count -and (Get-FileDigest $gui) -eq $newGui) 'GUI only'
    Assert-Test ([IO.File]::ReadAllText((Join-Path $dir 'my.ini')) -eq 'fixture') 'configuration preserved'
}
finally {
    foreach ($folder in $dir,$root) {
        foreach ($file in [IO.Directory]::GetFiles($folder)) { [IO.File]::Delete($file) }
        [IO.Directory]::Delete($folder)
    }
}
