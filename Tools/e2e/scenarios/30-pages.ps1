# The Sim Memory window and the Talk sheet open and close, every way, over and over; the speed comes back each time.
# Req: OPT-03, OPT-04
param([Parameter(Mandatory)][string]$Out, [int]$Opens = 10, [int]$House = 7)

function Assert-Open([string]$page, [int]$count, [string]$when) {
    if (-not (Sim until 5 "$page=$count$" uiopen $page)) { throw "${when}: $(Ask uiopen $page), expected $count" }
}
function Assert-Speed([int]$speed, [string]$when) {
    if (-not (Sim until 5 "`"speed`":$speed\b" state)) { throw "${when}: speed is not ${speed}: $(Ask state)" }
}
function Click-Control([string]$type, [string]$name) {
    if (-not (Sim until 5 "$name@" uiitems $type)) { throw "$type never showed '$name': $(Ask uiitems $type)" }
    if ((Ask uiitems $type) -notmatch "(?:^ok |;)$([regex]::Escape($name))@(-?\d+),(-?\d+)") { throw "$type has no '$name'" }
    $x = [int]$Matches[1]; $y = [int]$Matches[2]
    $null = Sim move $x $y; $null = Sim wait 1; $null = Sim click $x $y
}

# the soak game answers dialogs by itself, which would answer the sheet and keep setting the speed
$null = Sim autodialog off
try {
    $null = Sim focus Bob; $null = Sim wait 2
    # the windows hang off the Live panel, which is closed on a freshly loaded lot: the Live button opens it
    for ($try = 0; $try -lt 2 -and (Ask uiopen TabBadge) -notmatch 'TabBadge=1$'; $try++) {
        $null = Sim click 68 828; $null = Sim wait 20
    }
    $null = Sim key 1
    Assert-Speed 1 'before opening'
    $ways = 'close', 'Esc', 'never', 'say'
    for ($i = 0; $i -lt $Opens; $i++) {
        $way = $ways[$i % 4]
        $when = "open $($i + 1), $way"
        $page = if ($way -in 'close', 'Esc') { 'SimMemoryPage' } else { 'TalkSheetPage' }
        if (-not (Sim uicall TabBadge $(if ($page -eq 'SimMemoryPage') { 'TestMemory' } else { 'TestTalkSheet' }))) { throw "${when}: could not open" }
        Assert-Open $page 1 $when
        Assert-Speed $(if ($page -eq 'SimMemoryPage') { 0 } else { -2 }) $when
        if ($i -lt 2) { $null = Save-Shot (Join-Path $Out "$page.png") }
        if ($way -eq 'Esc') { $null = Sim key esc } else { Click-Control $page $way }
        Assert-Open $page 0 $when
        Assert-Speed 1 $when
    }
}
finally { $null = Sim autodialog on 0 }
# the Sims walked about while the game ran: the next scenario gets them back where it expects them
if (-not (Sim playhouse $House)) { throw "could not load the lot again: $(Ask lotinfo)" }
if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $House did not load again" }
$null = Sim speed 0; $null = Sim wait 5
