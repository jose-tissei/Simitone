# e2e for the interface hooks (T15): every event reaches a module exactly once per action, also across lot exit and enter.
#   pwsh Tools/e2e/Events.ps1 [-Game out\game] [-House 7]
# Needs a Sims 1 install, a built game and a 1920x1080 window. Exit code 0 = all passed.
# Req: HOST-02
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [int]$House = 7,
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
$env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $Game; $env:SIMTOOL_ARGS = '-testhook -testprobe'
$failures = New-Object System.Collections.Generic.List[string]
$log = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone\mods.log'
$before = if (Test-Path $log) { [IO.File]::ReadAllBytes($log) } else { $null }
$script:seen = if (Test-Path $log) { @(Get-Content $log).Count } else { 0 }

# the events logged since the last call, as "name=count"
function Expect([string]$when, [string[]]$expected) {
    $null = Sim wait 3
    Start-Sleep -Milliseconds 500
    $lines = @(Get-Content $log | Select-Object -Skip $script:seen)
    $script:seen += $lines.Count
    $got = @($lines | Where-Object { $_ -match '\[testprobe\] ' } | ForEach-Object { ($_ -split '\[testprobe\] ')[1] } |
        Group-Object | ForEach-Object { "$($_.Name)=$($_.Count)" } | Sort-Object)
    $want = @($expected | Sort-Object)
    if (($got -join ', ') -eq ($want -join ', ')) { Write-Host "  PASS  ${when}: $($got -join ', ')" -ForegroundColor Green }
    else { $failures.Add($when); Write-Host "  FAIL  ${when}: got [$($got -join ', ')], expected [$($want -join ', ')]" -ForegroundColor Red }
}

$saved = $null
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-events-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
try {
    $saved = Protect-UserFiles $work
    Open-Lot $House
    Expect 'start and enter a lot' @('LotEntered=1', 'MainPanelCreated=1', 'ScreenChanged LoadingScreen=1', 'ScreenChanged TS1GameScreen=1')
    $null = Sim key f4
    Expect 'Options' @('OptionsRequested=1')
    $null = Sim key esc; $null = Sim wait 2; $null = Sim key f1
    Expect 'back to live mode' @()
    $null = Sim focus Betty; $null = Sim wait 2
    $sim = Locate 'Betty'
    if (-not $sim) { throw 'Betty not on screen' }
    $null = Sim move $sim[0] $sim[1]; $null = Sim wait 1; $null = Sim click $sim[0] $sim[1]
    Expect 'pie menu on a Sim' @('PieMenuRequested=1')
    $null = Sim click 1850 120
    Expect 'closing it' @()
    if (-not (Sim playhouse $House)) { throw "could not load the lot again: $(Ask lotinfo)" }
    if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $House did not load again" }
    Expect 'leaving and entering a lot' @('LotEntered=1', 'LotLeft=1', 'MainPanelCreated=1')
}
catch { $failures.Add("$_"); Write-Host "  FAIL  $_" -ForegroundColor Red }
finally {
    $null = Sim kill
    Start-Sleep 2
    if ($saved -and (Restore-UserFiles $saved)) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    if ($null -ne $before) { [IO.File]::WriteAllBytes($log, $before) } elseif (Test-Path $log) { Remove-Item -LiteralPath $log -Force }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failures.Count) { Write-Host "$($failures.Count) failed" -ForegroundColor Red; exit 1 }
Write-Host 'all passed' -ForegroundColor Green; exit 0
