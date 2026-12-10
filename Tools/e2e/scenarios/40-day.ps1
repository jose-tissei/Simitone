# Game time runs, so what the mods do on their own (autonomous chats, gossip, the badge) runs too: the other scenarios
# keep the game paused. House 5 stays at home. The clock has to move; the soak runner checks for faults afterwards.
# Req: CONV-04
param([Parameter(Mandatory)][string]$Out, [int]$Seconds = 60, [int]$House = 7)

function Clock { if ((Ask state) -match '"time":"([^"]*)","day":(\d+)') { return "$($Matches[2]) $($Matches[1])" }; throw "no clock: $(Ask state)" }
function Load([int]$number) {
    if (-not (Sim playhouse $number)) { throw "could not load house ${number}: $(Ask lotinfo)" }
    if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $number did not load" }
}

Load 5
$null = Sim autodialog on 3; $null = Sim speed 3
$start = Clock
Start-Sleep $Seconds
$end = Clock
if ($end -eq $start) { throw "the clock did not move from ${start}: $(Ask state)" }
$null = Sim shot (Join-Path $Out 'day.png')
Write-Host "        time ran from day $start to day $end"
# back to what the other scenarios expect
Load $House
$null = Sim autodialog on 0; $null = Sim speed 0; $null = Sim wait 5
