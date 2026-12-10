# Buy and build modes and the Options window each open, and live mode comes back.
param([Parameter(Mandatory)][string]$Out)
# walls cut away around the pointer: every live picture is taken with it parked in the same place
function Shot-Parked([string]$name) {
    $null = Sim move 1850 120; $null = Sim wait 2
    return Save-Shot (Join-Path $Out "$name.png")
}
# F1 from another mode shows live mode with its panel; take that as the picture every mode has to come back to
$null = Sim key f2; $null = Sim wait 3; $null = Sim key f1; $null = Sim wait 3
$live = Shot-Parked 'live'
foreach ($m in @(@('buy', 'f2'), @('build', 'f3'), @('options', 'f4'))) {
    $null = Sim key $m[1]; $null = Sim wait 3
    $d = PixelDiff $live (Save-Shot (Join-Path $Out "$($m[0]).png"))
    if ($d -le 0.01) { throw "$($m[0]) mode did not open (screen changed $([math]::Round($d * 100, 2))%)" }
    # Options is a window over live mode: closing it is enough, and F1 on top would switch to the Sim picker
    $null = Sim key $(if ($m[0] -eq 'options') { 'esc' } else { 'f1' }); $null = Sim wait 3
    $d = PixelDiff $live (Shot-Parked "after-$($m[0])")
    if ($d -gt 0.01) { throw "live mode did not come back after $($m[0]) (screen differs $([math]::Round($d * 100, 2))%)" }
}
