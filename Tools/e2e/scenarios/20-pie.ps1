# The pie menu opens on a Sim and on an object, and closes on a click elsewhere.
param([Parameter(Mandatory)][string]$Out)
function Assert-Pie([string]$count, [string]$when) {
    if (-not (Sim until 5 "UIPieMenu=$count$" uiopen UIPieMenu)) { throw "${when}: $(Ask uiopen UIPieMenu), expected $count" }
}
function Pie([string]$name, [string]$what) {
    $pt = Locate $what
    if (-not $pt) { throw "$what not found on screen" }
    Assert-Pie 0 "before clicking $name"
    $null = Sim move $pt[0] $pt[1]; $null = Sim wait 1
    $null = Sim click $pt[0] $pt[1]
    Assert-Pie 1 "after clicking $name"
    $null = Save-Shot (Join-Path $Out "$name-open.png")
    $null = Sim click 1850 120
    Assert-Pie 0 "after clicking away from $name"
}
Pie 'sim' 'Betty'
if ((Ask objs fountain) -notmatch '(\d+):') { throw 'no fountain on the lot' }
$id = $Matches[1]
$null = Sim camera $id; $null = Sim wait 2
Pie 'object' $id
