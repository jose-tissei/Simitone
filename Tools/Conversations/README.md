# Career mini-games: deferred sources

`Game/` and `Assets/` are the career mini-games of the retired patched build (CAR-01..04, deferred: see
`.specs/features/source-build-migration/context.md` G5). Nothing builds them. Their rules are already in the game's
library (`Client/Simitone/Simitone.Conversations/Logic`) and tested; porting a mini-game means turning its UI into a page
and its driver into a module in `Simitone.Mods`. The code it called (`Boot`, `ModalHost`, ...) is in git history before
the commit "retire Cecil patch pipeline".
