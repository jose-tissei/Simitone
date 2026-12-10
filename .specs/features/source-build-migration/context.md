# Source-Build Migration: Decisions (2026-12-07)

| ID | Decision | Consequence |
|---|---|---|
| G1 | Baseline branch is `fork/merged-laya-and-ui` | Work branch `source-build` is cut from it; career mini-games are in scope from day one |
| G2 | Upstream source behaviour wins unless it is worse than v0.8.12 | Every difference goes in `parity.md` with fix/accept; only "worse" ones get fixed |
| G3 | One module at a time | The patched install (`the-sims-play`) stays playable until RET; each module has its own flag and is deleted from the patch path only after its tests pass in the source build |
| G4 | Done = 3 consecutive clean 30-minute soaks | TEST-04 and Success Criteria use this bar |

## Scope change (2026-12-09)

| ID | Decision | Consequence |
|---|---|---|
| G5 | The user: skip the career mini-games and any graphics configuration that includes 3D, for now | **Deferred:** CAR-01..04 (T35–T39), MODE-01..03 display modes and render fixes (T16, T30–T33). The source build is the 2D game. T34 (button colour) stays. T40 keeps the sources of deferred features |

Reading of "graphics configuration that includes 3D": the 3D view modes, the 2D/3D object chooser, and the render fixes made for them
(lighting, normals pass, post-AA). Deferred, not dropped: the task text stays in tasks.md.

