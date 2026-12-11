# One entry point for the tests (TEST-01..03).
#   pwsh Tools/test.ps1 -Level quick|vm|e2e|soak [-Minutes 30]
# quick  unit tests, no Sims files            vm   headless game tests (SIMS_PATH or the default Maxis install)
# e2e    drives out\game with simtool         soak loops tools\e2e\scenarios for -Minutes, stops at the first failure
# (the CI job "source" runs the build and the quick level: TEST-06)
# Req: TEST-01, TEST-06
# Exit code: 0 passed, 1 failed, 2 SKIPPED (something needed is missing; never counted as a pass).
param(
    [Parameter(Mandatory)][ValidateSet('quick', 'vm', 'e2e', 'soak')][string]$Level,
    [int]$Minutes = 30
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repo

function Skip([string]$why) { Write-Host "SKIPPED ($Level): $why" -ForegroundColor Yellow; exit 2 }
function Need-Game {
    $sims = if ($env:SIMS_PATH) { $env:SIMS_PATH } else { 'C:\Program Files (x86)\Maxis\The Sims' }
    if (-not (Test-Path (Join-Path $sims 'UserData\Neighborhood.iff'))) { Skip "no Sims install at '$sims' (set SIMS_PATH)" }
    if (-not (Test-Path 'out\game\Simitone.exe')) { Skip 'no build in out\game (run pwsh Tools/build.ps1)' }
}
function Test-Project([string]$project) {
    $out = & dotnet test $project --nologo -v q 2>&1
    $code = $LASTEXITCODE
    $summary = $out | Where-Object { $_ -match '^(Passed|Failed|Skipped)!' } | Select-Object -Last 1
    if ($code -ne 0) { $out | Where-Object { $_ -match 'error|\[FAIL\]|Assert' } | Select-Object -First 30 | ForEach-Object { Write-Host $_ } }
    Write-Host ($(if ($summary) { $summary } else { "$project : exit $code" }))
    return $code -eq 0
}
# always: an older simtool does not know the newer verbs
function Build-SimTool {
    & dotnet build Tools/SimTool -c Release -o Tools/SimTool/out --nologo -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host 'simtool did not build' -ForegroundColor Red; return $false }
    return $true
}
function E2E {
    if (-not (Build-SimTool)) { return $false }
    & pwsh -NoProfile -File Tools/e2e/TestHook.ps1 | Out-Host
    if ($LASTEXITCODE -eq 2) { Skip 'the test-input check could not run' }
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Fault.ps1 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Events.ps1 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Pages.ps1 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Pie.ps1 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Options.ps1 -Times 20 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Memory.ps1 -Times 20 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Weather.ps1 -Kinds clear,rain,snow | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    & pwsh -NoProfile -File Tools/e2e/Install.ps1 | Out-Host
    if ($LASTEXITCODE -ne 0) { return $false }
    # -Command: the game argument starts with a dash, which -File would read as a parameter name
    $shots = Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-tour'
    & pwsh -NoProfile -Command "& Tools/e2e/Tour.ps1 -App out/game -Proc Simitone -GameArgs ' -testhook' -Out '$shots' -Name source -SaveClick 524,986; exit `$LASTEXITCODE" | Out-Host
    return $LASTEXITCODE -eq 0
}

switch ($Level) {
    'quick' {
        $ok = $true; $watch = [Diagnostics.Stopwatch]::StartNew()
        foreach ($p in 'Client/Simitone/Simitone.Tests', 'Client/Simitone/Simitone.Mods.Tests', 'Tools/Build.Tests', 'Tools/SpriteCards.Tests', 'Tools/Conversations.Tests') { if (-not (Test-Project $p)) { $ok = $false } }
        # the simulator's web host is in no test project: it must at least build
        & dotnet build Tools/ConversationSim --nologo -v q | Out-Null; if ($LASTEXITCODE -ne 0) { Write-Host 'the conversation simulator did not build' -ForegroundColor Red; $ok = $false }
        & pwsh -NoProfile -File Tools/Check-Traceability.ps1 -SelfTest | Out-Host; if ($LASTEXITCODE -ne 0) { $ok = $false }
        & pwsh -NoProfile -File Tools/Check-Traceability.ps1 | Out-Host; if ($LASTEXITCODE -ne 0) { $ok = $false }
        $seconds = [int]$watch.Elapsed.TotalSeconds
        Write-Host "quick took $seconds s"
        # not on CI: a hosted runner restores and compiles everything from nothing first
        if ($seconds -ge 120 -and -not $env:CI) { Write-Host 'quick must finish in under 2 minutes (TEST-01)' -ForegroundColor Red; $ok = $false }
    }
    'vm' { Need-Game; $ok = Test-Project 'Client/Simitone/Simitone.VmTests' }
    'e2e' { Need-Game; $ok = E2E }
    'soak' {
        Need-Game
        if (Build-SimTool) {
            & pwsh -NoProfile -File Tools/e2e/Soak.ps1 -Minutes $Minutes | Out-Host
            $ok = $LASTEXITCODE -eq 0
        } else { $ok = $false }
    }
}
if ($ok) { Write-Host "PASSED ($Level)" -ForegroundColor Green; exit 0 }
Write-Host "FAILED ($Level)" -ForegroundColor Red; exit 1
