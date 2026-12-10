# e2e for the Sim Memory window, the Talk sheet and the Memory tab with its badge (T25): they open every time, also after
# loading the lot again with one still up, and every way of leaving gives the speed back.
#   pwsh Tools/e2e/Memory.ps1 [-Game out\game] [-Times 200] [-House 7] [-Out <dir>]
# Needs a Sims 1 install, a built game and a 1920x1080 window. Exit code 0 = all passed.
# Req: OPT-02, OPT-03, OPT-04
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [int]$Times = 200,
    [int]$House = 7,
    [string]$Out,
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
$env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $Game; $env:SIMTOOL_ARGS = '-testhook'
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-memory-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
if (-not $Out) { $Out = Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-memory-shots' }
New-Item -ItemType Directory -Force $Out | Out-Null

function Assert-Open([string]$page, [int]$count, [string]$when) {
    if (-not (Sim until 5 "$page=$count$" uiopen $page)) { throw "${when}: $(Ask uiopen $page), expected $count" }
}
function Assert-Speed([int]$speed, [string]$when) {
    if (-not (Sim until 5 "`"speed`":$speed\b" state)) { throw "${when}: speed is not ${speed}: $(Ask state)" }
}
# "name@x,y;..." of the first element of a type: name -> point
function Controls([string]$type, [string]$wanted) {
    if (-not (Sim until 5 "$wanted@" uiitems $type)) { throw "$type never showed '$wanted': $(Ask uiitems $type)" }
    $found = @{}
    foreach ($part in ((Ask uiitems $type) -replace '^ok ', '') -split ';') {
        if ($part -match '^(.*)@(-?\d+),(-?\d+)$') { $found[$Matches[1]] = @([int]$Matches[2], [int]$Matches[3]) }
    }
    return $found
}
function Click($pt) {
    $null = Sim move $pt[0] $pt[1]; $null = Sim wait 1
    $null = Sim click $pt[0] $pt[1]
}
# the panel is closed on a fresh lot: the Live button opens it on the Sim picker, a second press shows the tabs
function Open-Panel {
    $live = @(68, 828)
    Click $live; $null = Sim wait 20
    Click $live; $null = Sim wait 20
}
# the player's way in: the rail's button, then the Memory tab
function Open-Memory([string]$when) {
    Click (Controls TabBadge 'rail')['rail']
    Click (Controls TabBadge 'memory')['memory']
    Assert-Open SimMemoryPage 1 $when
    Assert-Speed 0 $when
}
function Open-Sheet([string]$when) {
    if (-not (Sim uicall TabBadge TestTalkSheet)) { throw "${when}: could not ask for the sheet" }
    Assert-Open TalkSheetPage 1 $when
    Assert-Speed -2 $when   # the engine's own waiting state
}
function Load-Again([string]$when) {
    if (-not (Sim playhouse $House)) { throw "could not load the lot again: $(Ask lotinfo)" }
    if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $House did not load again" }
    Assert-Open SimMemoryPage 0 "$when, after loading the lot again"
    Assert-Open TalkSheetPage 0 "$when, after loading the lot again"
    $null = Sim wait 3
    Open-Panel
    Assert-Open TabBadge 1 "$when, on the reloaded lot"
    $null = Sim key 1
    Assert-Speed 1 "$when, on the reloaded lot"
}

$failure = $null; $saved = $null; $memory = 0; $sheet = 0
try {
    $saved = Protect-UserFiles $work
    Open-Lot $House
    $null = Sim autodialog off   # it would answer the sheet and keep setting the speed
    $null = Sim focus Bob; $null = Sim wait 2
    Open-Panel
    Assert-Open TabBadge 1 'on the lot'
    $null = Sim key 1
    Assert-Speed 1 'before opening'

    Open-Memory 'first open'
    $null = Sim wait 3
    $null = Save-Shot (Join-Path $Out 'memory.png')
    $c = Controls SimMemoryPage 'close'
    if (-not $c.ContainsKey('switch')) { throw "the window has no News switch: $($c.Keys -join ', ')" }
    Click $c['switch']
    $null = Sim wait 5
    $null = Save-Shot (Join-Path $Out 'memory-news.png')
    if ((PixelDiff (Join-Path $Out 'memory.png') (Join-Path $Out 'memory-news.png')) -le 0.005) { throw 'the News switch changed nothing' }
    Click (Controls SimMemoryPage 'close')['close']
    Assert-Open SimMemoryPage 0 'close button'
    Assert-Speed 1 'close button'

    Open-Sheet 'first sheet'
    $null = Sim wait 3
    $null = Save-Shot (Join-Path $Out 'talk-sheet.png')
    $c = Controls TalkSheetPage 'say'
    foreach ($a in 'pick-0', 'pick-1', 'tone-bold', 'never', 'memory') {
        if (-not $c.ContainsKey($a)) { throw "the sheet has no '$a' control: $($c.Keys -join ', ')" }
    }
    # the dossier over the sheet: closing it leaves the sheet up and the game still waiting
    Click $c['memory']
    Assert-Open SimMemoryPage 1 'memory from the sheet'
    Click (Controls SimMemoryPage 'close')['close']
    Assert-Open SimMemoryPage 0 'memory from the sheet, closed'
    Assert-Open TalkSheetPage 1 'memory from the sheet, closed'
    Assert-Speed -2 'memory from the sheet, closed'
    $null = Sim key esc
    Assert-Open TalkSheetPage 0 'Esc on the sheet'
    Assert-Speed 1 'Esc on the sheet'

    $memoryWays = 'close button', 'Esc', 'click outside'
    for ($i = 1; $i -le $Times; $i++) {
        $way = $memoryWays[$i % 3]
        $when = "memory $i, $way"
        Open-Memory $when
        $memory++
        if ($i % 20 -eq 0) { Load-Again $when; continue }
        switch ($way) {
            'close button' { Click (Controls SimMemoryPage 'close')['close'] }
            'Esc' { $null = Sim key esc }
            'click outside' { $null = Controls SimMemoryPage 'close'; Click @(1880, 40) }
        }
        Assert-Open SimMemoryPage 0 $when
        Assert-Speed 1 $when
    }

    $sheetWays = 'never mind', 'Esc', 'say', 'row key', 'close button'
    for ($i = 1; $i -le $Times; $i++) {
        $way = $sheetWays[$i % 5]
        $when = "sheet $i, $way"
        Open-Sheet $when
        $sheet++
        if ($i % 20 -eq 0) { Load-Again $when; continue }
        switch ($way) {
            'never mind' { Click (Controls TalkSheetPage 'never')['never'] }
            'Esc' { $null = Sim key esc }
            'say' { Click (Controls TalkSheetPage 'say')['say'] }
            'row key' { $null = Controls TalkSheetPage 'say'; $null = Sim key 2; Click (Controls TalkSheetPage 'say')['say'] }
            'close button' { Click (Controls TalkSheetPage 'close')['close'] }
        }
        Assert-Open TalkSheetPage 0 $when
        Assert-Speed 1 $when
    }
}
catch { $failure = "$_"; $null = Sim shot (Join-Path $Out 'failure.png') }
finally {
    $null = Sim kill
    Start-Sleep 2
    if ($saved -and (Restore-UserFiles $saved)) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failure) { Write-Host "  FAIL  after $memory memory and $sheet sheet opens: $failure`n        screenshots in $Out" -ForegroundColor Red; exit 1 }
Write-Host "  PASS  Memory window $memory of $Times, Talk sheet $sheet of $Times, also across loading the lot again" -ForegroundColor Green; exit 0
