# e2e for the pie menu (T21): ours replaces the game's, opens submenus and goes back, sends the chosen action, and every
# way of leaving it closes it.
#   pwsh Tools/e2e/Pie.ps1 [-Game out\game] [-House 7] [-Out <dir>]
# Needs a Sims 1 install, a built game and a 1920x1080 window. Exit code 0 = all passed.
# Req: PIE-01, PIE-03
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [int]$House = 7,
    [string]$Out,
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
$env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $Game; $env:SIMTOOL_ARGS = '-testhook'
$failures = New-Object System.Collections.Generic.List[string]
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-pie-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
if (-not $Out) { $Out = Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-pie-shots' }
New-Item -ItemType Directory -Force $Out | Out-Null

function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "  PASS  $name" -ForegroundColor Green }
    else { $failures.Add($name); Write-Host "  FAIL  $name $detail" -ForegroundColor Red }
}
function Open-Count([int]$n) { return Sim until 5 "PieMenu=$n$" uiopen PieMenu }
# the bubbles on screen: label -> point
function Items {
    $found = [ordered]@{}
    foreach ($part in ((Ask uiitems PieMenu) -replace '^ok ', '') -split ';') {
        if ($part -match '^(.*)@(-?\d+),(-?\d+)$') { $found[$Matches[1]] = @([int]$Matches[2], [int]$Matches[3]) }
    }
    return $found
}
function Click($pt) {
    $null = Sim move $pt[0] $pt[1]; $null = Sim wait 1
    $null = Sim click $pt[0] $pt[1]; $null = Sim wait 2
}
function Open-Pie {
    $pt = Locate 'Betty'
    if (-not $pt) { throw 'Betty not on screen' }
    Click $pt
    if (-not (Open-Count 1)) { throw "the pie did not open: $(Ask uiopen PieMenu)" }
}
function Queue { return (Ask state) }

$saved = $null
try {
    $saved = Protect-UserFiles $work
    Open-Lot $House
    $null = Sim focus Betty; $null = Sim wait 2

    Open-Pie
    $null = Save-Shot (Join-Path $Out 'pie-top.png')
    Check "the game's own pie is not shown" ((Ask uiopen UIPieMenu) -match 'UIPieMenu=0$') (Ask uiopen UIPieMenu)
    $top = Items
    Write-Host "        top: $($top.Keys -join ' | ')"
    $submenu = @($top.Keys | Where-Object { $_.EndsWith('+') })[0]
    Check 'there is a submenu to open' ([bool]$submenu)
    if ($submenu) {
        Click $top[$submenu]
        $inner = Items
        $null = Save-Shot (Join-Path $Out 'pie-submenu.png')
        Check 'a submenu opens, with a way back' ((Open-Count 1) -and $inner.Contains('back') -and $inner.Count -gt 1) "($($inner.Keys -join ' | '))"
        Click $inner['back']
        $again = Items
        Check 'back returns to the first level' (($again.Keys -join '|') -eq ($top.Keys -join '|')) "($($again.Keys -join ' | '))"
    }

    Click @(1850, 120)
    Check 'a click outside closes it' (Open-Count 0)

    Open-Pie
    $null = Sim key esc; $null = Sim wait 3
    Check 'Esc closes it' (Open-Count 0)
    # Esc may also be the game's own shortcut; get back to live mode before the next step
    $null = Sim key f1; $null = Sim wait 3

    Open-Pie
    $null = Sim rclick 1850 120; $null = Sim wait 3
    Check 'the right button closes it' (Open-Count 0)

    Open-Pie
    $null = Sim key f2; $null = Sim wait 5
    Check 'leaving live mode closes it' (Open-Count 0)
    $null = Sim key f1; $null = Sim wait 3

    Open-Pie
    $null = Sim key f4; $null = Sim wait 5
    Check 'opening Options closes it' ((Open-Count 0) -and (Sim until 5 'OptionsPage=1$' uiopen OptionsPage))
    $null = Sim key esc; $null = Sim wait 3

    $before = Queue
    Open-Pie
    $items = Items
    $leaf = @($items.Keys | Where-Object { -not $_.EndsWith('+') -and $_ -ne 'back' })[0]
    Check 'there is an action to pick' ([bool]$leaf)
    if ($leaf) {
        Click $items[$leaf]
        Check 'choosing an action closes the pie' (Open-Count 0)
        $null = Sim wait 5
        $after = Queue
        Write-Host "        picked '$leaf'"
        Write-Host "        before: $before"
        Write-Host "        after:  $after"
        Check 'and queues it' ($after -ne $before)
    }
}
catch { $failures.Add("$_"); Write-Host "  FAIL  $_" -ForegroundColor Red }
finally {
    $null = Sim kill
    Start-Sleep 2
    if ($saved -and (Restore-UserFiles $saved)) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failures.Count) { Write-Host "$($failures.Count) failed" -ForegroundColor Red; exit 1 }
Write-Host 'all passed' -ForegroundColor Green; exit 0
