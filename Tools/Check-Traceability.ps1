# Every requirement ID in the spec needs a test tagged with it (TEST-07).
#   pwsh Tools/Check-Traceability.ps1 [-Report] [-SelfTest]
# A tag is [Trait("Req", "ID")] in a test project, or a "# Req: ID, ID" line in an e2e script or build script.
# IDs whose work has not been done yet are listed in traceability-pending.txt; an ID that gains a test must leave
# that list, so it cannot hide a later removal. Exit code 0 = ok.
# Req: TEST-07
param([string]$Root = (Join-Path $PSScriptRoot '..'), [switch]$Report, [switch]$SelfTest)
$ErrorActionPreference = 'Stop'

if ($SelfTest) {
    $tmp = Join-Path ([IO.Path]::GetTempPath()) ('trace-' + [Guid]::NewGuid().ToString('N'))
    $spec = Join-Path $tmp '.specs/features/source-build-migration'
    New-Item -ItemType Directory -Force $spec, "$tmp/Client", "$tmp/Tools/e2e" | Out-Null
    Set-Content "$spec/spec.md" "## Requirement Traceability`n| ID | Story |`n|---|---|`n| AB-01..02 | x |"
    Set-Content "$spec/traceability-pending.txt" ''
    function Run { & pwsh -NoProfile -File $PSCommandPath -Root $tmp *>&1 | Out-String }
    $ok = $true
    function Expect([string]$name, [bool]$cond) { if (-not $cond) { $script:ok = $false; Write-Host "  FAIL $name" -ForegroundColor Red } }
    Set-Content "$tmp/Client/ATests.cs" '[Fact, Trait("Req", "AB-01")]'
    Set-Content "$tmp/Tools/e2e/a.ps1" '# Req: AB-02'
    $out = Run; Expect 'all tagged passes' ($LASTEXITCODE -eq 0)
    Set-Content "$tmp/Tools/e2e/a.ps1" '# nothing'
    $out = Run; Expect 'removed tag fails naming the ID' ($LASTEXITCODE -eq 1 -and $out -match 'AB-02')
    Set-Content "$spec/traceability-pending.txt" 'AB-02  later'
    $out = Run; Expect 'pending ID is allowed' ($LASTEXITCODE -eq 0)
    Set-Content "$spec/traceability-pending.txt" "AB-01  later`nAB-02  later"
    $out = Run; Expect 'tested ID still listed as pending fails' ($LASTEXITCODE -eq 1 -and $out -match 'AB-01')
    Remove-Item $tmp -Recurse -Force
    if ($ok) { Write-Host 'traceability self-test passed'; exit 0 }
    exit 1
}

$Root = (Resolve-Path $Root).Path
$dir = Join-Path $Root '.specs/features/source-build-migration'

# IDs from the traceability table: "| AB-01..03 | ..."
$table = (Get-Content (Join-Path $dir 'spec.md') -Raw) -split '## Requirement Traceability' | Select-Object -Last 1
$ids = foreach ($m in [regex]::Matches($table, '(?m)^\|\s*([A-Z]+)-(\d+)(?:\.\.(\d+))?\s*\|')) {
    $first = [int]$m.Groups[2].Value
    $last = if ($m.Groups[3].Success) { [int]$m.Groups[3].Value } else { $first }
    $first..$last | ForEach-Object { '{0}-{1:00}' -f $m.Groups[1].Value, $_ }
}
if (-not $ids) { Write-Host 'no requirement IDs found in spec.md' -ForegroundColor Red; exit 1 }

$tests = @{}
function Add-Tag([string]$id, [string]$file) {
    if (-not $tests.ContainsKey($id)) { $tests[$id] = [Collections.Generic.SortedSet[string]]::new() }
    $null = $tests[$id].Add($file)
}
$files = Get-ChildItem (Join-Path $Root 'Client'), (Join-Path $Root 'Tools') -Recurse -File -Include *.cs, *.ps1 |
    Where-Object { $_.FullName -notmatch '[\/](bin|obj|out)[\/]' }
foreach ($f in $files) {
    $name = $f.FullName.Substring($Root.Length + 1).Replace([IO.Path]::DirectorySeparatorChar, '/')
    $text = Get-Content $f.FullName -Raw
    if (-not $text) { continue }
    if ($f.Extension -eq '.cs') {
        foreach ($m in [regex]::Matches($text, 'Trait\("Req",\s*"([A-Z]+-\d+)"\)')) { Add-Tag $m.Groups[1].Value $name }
    } else {
        foreach ($m in [regex]::Matches($text, '(?m)^# Req: (.+?)\s*$')) {
            foreach ($id in [regex]::Matches($m.Groups[1].Value, '[A-Z]+-\d+')) { Add-Tag $id.Value $name }
        }
    }
}

$pending = @{}
foreach ($line in Get-Content (Join-Path $dir 'traceability-pending.txt')) {
    if ($line -match '^\s*([A-Z]+-\d+)\s+(.*)$') { $pending[$Matches[1]] = $Matches[2] }
}

if ($Report) {
    foreach ($id in $ids) {
        $what = if ($tests[$id]) { $tests[$id] -join ', ' } elseif ($pending[$id]) { "pending: $($pending[$id])" } else { 'NO TEST' }
        Write-Host ('{0,-9} {1}' -f $id, $what)
    }
}
$problems = @()
foreach ($id in $ids) {
    if (-not $tests[$id] -and -not $pending[$id]) { $problems += "$id has no test" }
    if ($tests[$id] -and $pending[$id]) { $problems += "$id has a test now: remove it from traceability-pending.txt" }
}
foreach ($id in $pending.Keys) { if ($ids -notcontains $id) { $problems += "$id is in the pending list but not in the spec" } }
$problems | ForEach-Object { Write-Host $_ -ForegroundColor Red }
$covered = @($ids | Where-Object { $tests[$_] }).Count
Write-Host "traceability: $covered of $($ids.Count) requirements tested, $($pending.Count) pending, $($problems.Count) problem(s)"
exit ([int]($problems.Count -gt 0))
