# e2e for the Options page (T24): the Options button opens ours and only ours, every way of leaving it gives back live
# mode at the speed from before, and it keeps opening, also across loading the lot again.
#   pwsh Tools/e2e/Options.ps1 [-Game out\game] [-Times 200] [-House 7] [-Out <dir>]
# Needs a Sims 1 install, a built game and a 1920x1080 window. Exit code 0 = all passed.
# Req: OPT-01, OPT-03, OPT-04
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
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-options-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
if (-not $Out) { $Out = Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-options-shots' }
New-Item -ItemType Directory -Force $Out | Out-Null

function Assert-Page([int]$count, [string]$when) {
    if (-not (Sim until 5 "OptionsPage=$count$" uiopen OptionsPage)) { throw "${when}: $(Ask uiopen OptionsPage), expected $count" }
}
function Assert-Speed([int]$speed, [string]$when) {
    if (-not (Sim until 5 "`"speed`":$speed\b" state)) { throw "${when}: speed is not ${speed}: $(Ask state)" }
}
# the page's controls: action -> point (the page draws itself on the frame after opening)
function Controls {
    $null = Sim until 5 'close@' uiitems OptionsPage
    $found = @{}
    foreach ($part in ((Ask uiitems OptionsPage) -replace '^ok ', '') -split ';') {
        if ($part -match '^(.*)@(-?\d+),(-?\d+)$') { $found[$Matches[1]] = @([int]$Matches[2], [int]$Matches[3]) }
    }
    return $found
}
function Click($pt) {
    $null = Sim move $pt[0] $pt[1]; $null = Sim wait 1
    $null = Sim click $pt[0] $pt[1]
}

$failure = $null; $saved = $null; $opened = 0
try {
    $saved = Protect-UserFiles $work
    Open-Lot $House
    $null = Sim autodialog off   # it would keep setting the speed itself
    $null = Sim key 1
    Assert-Speed 1 'before opening'

    # the button on the panel opens the same page as F4
    $null = Sim key f4
    Assert-Page 1 'first open'
    Assert-Speed 0 'first open'
    $null = Save-Shot (Join-Path $Out 'options.png')
    if ((Ask uiopen UIButtonSubpanel) -notmatch '=0$') { throw "the game's own Options bar is shown too: $(Ask uiopen UIButtonSubpanel)" }
    $controls = Controls
    foreach ($a in 'close', 'save', 'hood', 'quit', 'toggle-convo', 'toggle-gossip', 'toggle-menu', 'toggle-theme') {
        if (-not $controls.ContainsKey($a)) { throw "the page has no '$a' control: $($controls.Keys -join ', ')" }
    }
    # the two conversation switches: off and back on, each kept in its own file
    $docs = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'
    foreach ($switch in @(@('toggle-convo', 'conversations.profile'), @('toggle-gossip', 'conversations.gossip.flag'))) {
        $control, $file = $switch
        $path = Join-Path $docs $file
        $before = if (Test-Path $path) { (Get-Content $path -Raw).Trim() } else { 'on' }
        foreach ($expected in @($(if ($before -eq 'off') { 'on', 'off' } else { 'off', 'on' }))) {
            Click (Controls)[$control]
            $null = Sim wait 3
            $now = if (Test-Path $path) { (Get-Content $path -Raw).Trim() } else { 'on' }
            if ($now -ne $expected) { throw "$control kept '$now', expected '$expected'" }
        }
    }

    Click $controls['toggle-theme']
    $null = Sim wait 5
    $null = Save-Shot (Join-Path $Out 'options-other-theme.png')
    if ((PixelDiff (Join-Path $Out 'options.png') (Join-Path $Out 'options-other-theme.png')) -le 0.01) { throw 'the theme switch changed nothing' }
    Click (Controls)['toggle-theme']
    $null = Sim wait 3
    Click (Controls)['close']
    Assert-Page 0 'close button'
    Assert-Speed 1 'close button'

    $ways = 'close button', 'Esc', 'click outside', 'F4'
    for ($i = 1; $i -le $Times; $i++) {
        $way = $ways[$i % 4]
        $when = "open $i, $way"
        $null = Sim key f4
        Assert-Page 1 $when
        Assert-Speed 0 $when
        $opened++
        if ($i % 20 -eq 0) {
            # leave the lot with the page still open: it has to be gone, and the next one has to open
            if (-not (Sim playhouse $House)) { throw "could not load the lot again: $(Ask lotinfo)" }
            if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $House did not load again" }
            Assert-Page 0 "$when, after loading the lot again"
            $null = Sim wait 3; $null = Sim key 1
            Assert-Speed 1 "$when, on the reloaded lot"
            continue
        }
        switch ($way) {
            'close button' { Click (Controls)['close'] }
            'Esc' { $null = Sim key esc }
            'click outside' { $null = Controls; Click @(1880, 40) }
            'F4' { $null = Sim key f4 }
        }
        Assert-Page 0 $when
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
if ($failure) { Write-Host "  FAIL  after $opened of $Times opens: $failure`n        screenshots in $Out" -ForegroundColor Red; exit 1 }
Write-Host "  PASS  $opened of $Times opens, every way of closing, $([math]::Floor($Times / 20)) of them by loading the lot again" -ForegroundColor Green; exit 0
