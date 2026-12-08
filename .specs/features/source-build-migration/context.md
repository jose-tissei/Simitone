# Source-Build Migration: Decisions (2026-12-07)

| ID | Decision | Consequence |
|---|---|---|
| G1 | Baseline branch is `fork/merged-laya-and-ui` | Work branch `source-build` is cut from it; career mini-games are in scope from day one |
| G2 | Upstream source behaviour wins unless it is worse than v0.8.12 | Every difference goes in `parity.md` with fix/accept; only "worse" ones get fixed |
| G3 | One module at a time | The patched install (`the-sims-play`) stays playable until RET; each module has its own flag and is deleted from the patch path only after its tests pass in the source build |
| G4 | Done = 3 consecutive clean 30-minute soaks | TEST-04 and Success Criteria use this bar |
