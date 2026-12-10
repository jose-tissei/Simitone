# The pie menu on a Sim and on an object, over and over: every open has to do what the next click asks (close, open a
# submenu and come back, queue an action), and loading the lot again with a pie open has to leave none behind.
# One round is -Opens opens; 500 of them: pwsh Tools/e2e/Soak.ps1 -Only 20-pie -Rounds 25
# Req: PIE-05
param([Parameter(Mandatory)][string]$Out, [int]$Opens = 20, [int]$House = 7)

function Assert-Pie([int]$count, [string]$when) {
    if (-not (Sim until 5 "PieMenu=$count$" uiopen PieMenu)) { throw "${when}: $(Ask uiopen PieMenu), expected $count" }
}
function Items {
    $found = [ordered]@{}
    foreach ($part in ((Ask uiitems PieMenu) -replace '^ok ', '') -split ';') {
        if ($part -match '^(.*)@(-?\d+),(-?\d+)$') { $found[$Matches[1]] = @([int]$Matches[2], [int]$Matches[3]) }
    }
    return $found
}
function Click($pt) {
    $null = Sim move $pt[0] $pt[1]; $null = Sim wait 1
    $null = Sim click $pt[0] $pt[1]
}
function Queued {
    if ((Ask state) -notmatch '"active":true[^}]*?"queue":(\d+)') { throw "no active Sim: $(Ask state)" }
    return [int]$Matches[1]
}

# paused, or the Sims walk away from where the clicks go (loading the lot again unpauses it)
$null = Sim speed 0
$null = Sim focus Betty; $null = Sim wait 2
if ((Ask objs fountain) -notmatch '(\d+):') { throw 'no fountain on the lot' }
$fountain = $Matches[1]

$done = 0
foreach ($target in @('Betty', $fountain)) {
    if ($target -eq $fountain) { $null = Sim camera $fountain; $null = Sim wait 2 }
    $at = Locate $target
    if (-not $at) { throw "$target not found on screen" }
    for ($i = 0; $i -lt $Opens / 2; $i++) {
        $when = "$target open $($i + 1)"
        Assert-Pie 0 "before $when"
        Click $at
        Assert-Pie 1 $when
        if ($i -eq 0) { $null = Save-Shot (Join-Path $Out "$(if ($target -eq 'Betty') { 'sim' } else { 'object' })-open.png") }
        $items = Items
        if (-not $items.Count) { throw "${when}: the pie shows nothing" }
        $submenu = @($items.Keys | Where-Object { $_.EndsWith('+') })[0]
        $leaf = @($items.Keys | Where-Object { -not $_.EndsWith('+') -and $_ -ne 'back' })[0]
        $kind = $i % 4
        if ($kind -eq 1 -and $submenu) {
            Click $items[$submenu]
            $null = Sim wait 2
            $inner = Items
            if (-not $inner.Contains('back')) { throw "${when}: $submenu did not open ($($inner.Keys -join ' | '))" }
            Click $inner['back']
            $null = Sim wait 2
            if (((Items).Keys -join '|') -ne ($items.Keys -join '|')) { throw "${when}: back did not return" }
            Click @(1850, 120)
            Assert-Pie 0 "$when, click outside"
        } elseif ($kind -eq 2 -and $leaf) {
            $before = Queued
            Click $items[$leaf]
            Assert-Pie 0 "$when, picking $leaf"
            if (-not (Sim until 5 "`"active`":true[^}]*?`"queue`":$($before + 1)\b" state)) { throw "${when}: $leaf was not queued ($before before, $(Queued) after)" }
        } elseif ($kind -eq 3) {
            $null = Sim rclick 1850 120
            Assert-Pie 0 "$when, right button"
        } else {
            Click @(1850, 120)
            Assert-Pie 0 "$when, click outside"
        }
        $done++
    }
}

# leave the lot with a pie open
Click $at
Assert-Pie 1 'before loading the lot again'
if (-not (Sim playhouse $House)) { throw "could not load the lot again: $(Ask lotinfo)" }
if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $House did not load again" }
Assert-Pie 0 'after loading the lot again'
$null = Sim wait 5
Write-Host "  pie: $done opens acted, plus one closed by loading the lot again"
