# Loops every scenario in -Scenarios on one running game until -Minutes are up (TEST-04). Stops at the first failed
# scenario, a "ModHost fault" line in Documents\Simitone\mods.log, or a game that stopped responding, and keeps the
# screenshots and logs in -Out.
#   pwsh Tools/e2e/Soak.ps1 -Minutes 30 [-App out\game] [-House 7]
# -Only <name> runs only the scenarios whose name contains it; -Rounds N stops after N rounds instead of after a time.
# A scenario is a script that throws when something is wrong; it gets -Out (a folder for its screenshots) and can use
# lib.ps1. Needs a 1920x1080 window. Exit code 0 = no failure.
# Req: TEST-04
param(
    [double]$Minutes = 30,
    [string]$App = (Join-Path $PSScriptRoot '..\..\out\game'),
    [string]$Proc = 'Simitone',
    [string]$GameArgs = ' -testhook',
    [int]$House = 7,
    [string]$Only = '',
    [int]$Rounds = 0,
    [string]$Scenarios = (Join-Path $PSScriptRoot 'scenarios'),
    [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) ('simitone-soak\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))),
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$App = (Resolve-Path $App).Path
$files = @(Get-ChildItem $Scenarios -Filter *.ps1 | Sort-Object Name | Where-Object { $_.BaseName -like "*$Only*" })
if (-not $files) { Write-Host "no scenarios in $Scenarios" -ForegroundColor Red; exit 1 }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$env:SIMTOOL_PROC = $Proc; $env:SIMTOOL_APP = $App; $env:SIMTOOL_ARGS = $GameArgs

$log = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone\mods.log'
function LogLines { if (Test-Path $log) { @(Get-Content $log) } else { @() } }
$mark = (LogLines).Count
function Assert-Healthy {
    $fault = LogLines | Select-Object -Skip $mark | Where-Object { $_ -match 'ModHost fault' } | Select-Object -First 1
    if ($fault) { throw "mod fault: $fault" }
    $status = Ask status
    if ($status -notmatch 'responding=True') { throw "game not responding: $status" }
}

$saved = Protect-UserFiles $Out
$failure = $null; $round = 0; $where = 'start'
try {
    Open-Lot $House
    $end = (Get-Date).AddMinutes($Minutes)
    do {
        $round++
        foreach ($f in $files) {
            $where = $f.BaseName
            $shots = Join-Path $Out $f.BaseName
            New-Item -ItemType Directory -Force $shots | Out-Null
            & $f.FullName -Out $shots
            Assert-Healthy
        }
        Write-Host "round $round ok"
    } while ($(if ($Rounds) { $round -lt $Rounds } else { (Get-Date) -lt $end }))
}
catch {
    $failure = "round $round, ${where}: $($_.Exception.Message)"
    $null = Sim shot (Join-Path $Out 'failure.png')
}
finally {
    $null = Sim disable; $null = Sim kill
    Start-Sleep 3
    if (Test-Path $log) { Copy-Item $log $Out -Force }
    if (-not (Restore-UserFiles $saved)) { $failure = "$failure (save not restored)" }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failure) { Write-Host "soak FAILED at $failure`nartefacts: $Out" -ForegroundColor Red; exit 1 }
Write-Host "soak passed: $round round(s)" -ForegroundColor Green
exit 0
