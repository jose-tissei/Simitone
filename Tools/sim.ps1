# The conversation simulator: a local page that runs the game's conversation logic without the game.
#   pwsh Tools/sim.ps1 [-Port 5123] [-Open]
# Saving a .cs file rebuilds and restarts it; the page then replays the same turns with the new logic. Ctrl+C stops it.
# -Open shows it in the browser (never done by default: a window must not come up over what you are doing).
# SIMITONE_LAYA_URL / SIMITONE_LAYA_KEY point it at a running Laya.
param([int]$Port = 5123, [switch]$Open)
$ErrorActionPreference = 'Stop'
$url = "http://127.0.0.1:$Port"
if ($Open) { Start-Process $url }
Write-Host "Conversation simulator: $url"
dotnet watch --no-hot-reload --non-interactive --project (Join-Path $PSScriptRoot 'ConversationSim') run -- --urls $url
