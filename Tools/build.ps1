# Builds the game from source into a self-contained folder (no .NET install needed to run it).
#   pwsh Tools/build.ps1                      -> out/game/Simitone.exe
#   pwsh Tools/build.ps1 -Reference <v0.8.12> -> also writes out/parity-files.txt (files the release has and we lack)
# Req: BLD-01
param(
    [string]$Out = (Join-Path (Split-Path $PSScriptRoot) 'out/game'),
    [string]$Configuration = 'Release',
    [string]$Reference
)
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot
$Proj = Join-Path $Root 'Client/Simitone/Simitone.Windows/Simitone.Windows.csproj'

if (-not (Test-Path (Join-Path $Root 'FreeSO/TSOClient'))) {
    Write-Host '=== fetching FreeSO submodule' -ForegroundColor Cyan
    git -C $Root submodule update --init --recursive
    if ($LASTEXITCODE -ne 0) { throw 'submodule update failed' }
}

if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
Write-Host "=== publishing to $Out" -ForegroundColor Cyan
# NU1605: package downgrades inside FreeSO's server projects only show up in a RID-specific restore.
# Duplicate outputs: server apphosts we never ship, and Content/3D/TEX_1.png (see parity.md).
dotnet publish $Proj -c $Configuration -r win-x64 --self-contained -o $Out --nologo -v q `
    -p:NoWarn=NU1605 -p:ErrorOnDuplicatePublishOutputFiles=false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

# server/tool executables come along through project references; they are not part of the game
foreach ($f in 'FSO.Server.Api.Core.exe', 'FreeSO.exe', 'watchdog.exe', 'apphost.exe') {
    $p = Join-Path $Out $f
    if (Test-Path $p) { Remove-Item -Force $p }
}

$exe = Join-Path $Out 'Simitone.exe'
if (-not (Test-Path $exe)) { throw "build produced no $exe" }

if ($Reference) {
    $ref = (Resolve-Path $Reference).Path
    $ours = @{}
    Get-ChildItem $Out -Recurse -File | ForEach-Object { $ours[$_.FullName.Substring($Out.Length + 1)] = $true }
    $missing = Get-ChildItem $ref -Recurse -File |
        Where-Object { $_.Extension -notin '.pdb', '.xml', '.config' } |
        ForEach-Object { $_.FullName.Substring($ref.Length + 1) } |
        Where-Object { -not $ours.ContainsKey($_) } | Sort-Object
    $list = Join-Path (Split-Path $Out) 'parity-files.txt'
    $missing | Set-Content -Encoding utf8 $list
    Write-Host "$($missing.Count) files in the release are not in the build -> $list"
}
Write-Host "built $exe" -ForegroundColor Green
