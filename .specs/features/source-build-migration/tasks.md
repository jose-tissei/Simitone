# Source-Build Migration Tasks

**Design**: `design.md` · **Status**: Approved · **Work branch**: `source-build` (cut from `fork/merged-laya-and-ui`)

## Test Coverage Matrix (stands in for TESTING.md)

| Code layer | Required test | Parallel-safe |
|---|---|---|
| Pure logic (`*/Logic`, PieLayout, PieTree, ModeLogic) | unit | Yes |
| ModHost / PageHost / rules check / scripts' pure parts | unit | Yes |
| Engine VM hook + module code subscribed to it | vm | No (shares Sims files + content cache) |
| UI hook, UI component, render change | e2e (+unit for its pure part) | No (one game window) |
| Build/install scripts | e2e smoke | No |

## Gate commands

| Gate | Command |
|---|---|
| quick | `pwsh Tools/test.ps1 -Level quick` (until T7 exists: `dotnet test` on the touched test project) |
| vm | `pwsh Tools/test.ps1 -Level vm` |
| e2e | `pwsh Tools/test.ps1 -Level e2e` |
| soak | `pwsh Tools/test.ps1 -Level soak -Minutes 30` |

Every task: test count printed by the gate must be ≥ the previous count (no silent deletions). Every new test carries its requirement ID (`[Trait("Req","…")]` or `# Req:`).

---

## Execution Plan

```
Phase 0  Foundation (sequential, with T3 alongside)
  T1 → T2 → T4 → T5 → T6 → T7
  T3 (reference capture on the OLD build) ─────────┘ (T6 needs T3, T5)

Phase 1  Test harness (after T7)
  T7 ─┬→ T8  [P]
      ├→ T9  [P]
      ├→ T10
      └→ T11 (after T8, T9, T10)

Phase 2  Host (after T11)
  T11 → T12 → T13 ─┬→ T14
                   ├→ T15
                   ├→ T16
                   └→ T17 (after T15)

Phase 3  Pie menu, P1 (after Phase 2)
  T12 ─┬→ T18 [P]
       └→ T19 [P]
  T14 → T20
  T15, T17, T18, T19 → T21 → T22 (also after T20)

Phase 4  Pages            T17 → T23 → T24 → T25
Phase 5  Conversations    T12 → T26 [P];  T14, T26 → T27 → T28;  T27 → T29
Phase 6  Modes/render     T12 → T30 [P];  T16, T30 → T31;  T21 → T32;  T6 → T33 → T34
Phase 7  Careers          T12 → T35 [P];  T14, T35 → T36 → T37 → T38;  T17, T38 → T39
Phase 8  Retire           T22, T25, T28, T29, T31, T32, T34, T39 → T40 → T41 → T42
```

**Scope change (context.md G5):** Phase 7 and Phase 6 except T34 are deferred. T34 depends on T6 instead of T33; T40 depends on
T22, T25, T28, T29, T34 and keeps the sources of deferred features; T42 counts CAR-* and MODE-* as deferred.

Phases 4–7 are independent of each other once their dependencies are done; per G3 each module lands, passes its tests and is switched to the source build on its own.

---

## Task Breakdown

### Phase 0: Foundation

#### T1: Fork FreeSO and point the submodule at it
- **What**: create the user's FreeSO fork, branch `simitone-hooks`, update `.gitmodules`; cut branch `source-build` from `fork/merged-laya-and-ui`.
- **Where**: `.gitmodules`, GitHub. **Depends on**: none. **Req**: BLD-01.
- **Note**: outward action on GitHub, so confirm with the user first.
- **Done when**: `git submodule update` pulls from the fork; `dotnet build Client/Simitone/Simitone.Windows` passes.
- **Tests**: build only (no code layer). **Gate**: build. **Commit**: `build: point FreeSO submodule at fork`

#### T2: `build.ps1` self-contained build
- **What**: `dotnet publish -r win-x64 --self-contained -c Release` into `out/game`, plus a content check listing files the v0.8.12 release has and `out/game` lacks.
- **Where**: `Tools/build.ps1`, `Tools/Build.Tests/OutputTests.cs`. **Depends on**: T1. **Req**: BLD-01.
- **Done when**: clean clone → `build.ps1` → `out/game/Simitone.exe`; `OutputTests` checks the required files/folders (Content, fonts, runtimes) exist; missing-vs-release list written to `parity.md`.
- **Tests**: unit (output check). **Gate**: quick. **Commit**: `build: self-contained build script`

#### T3: Reference capture on the old build
- **What**: run the current e2e suite and a scripted screenshot tour on the patched v0.8.12 install (`the-sims-run`), store results as the parity reference.
- **Where**: `Tools/e2e/reference/` (screens + `reference.json`). **Depends on**: none. **Req**: BLD-02, BLD-04.
- **Done when**: reference has neighbourhood, Newbie lot Live/Buy/Build, Options, pie on Sim and object, save; re-running it reproduces the same pass list.
- **Tests**: e2e. **Gate**: e2e (old build). **Commit**: `test: v0.8.12 parity reference`

#### T4: Headless VM test fixture (spike)
- **What**: `Simitone.VmTests` with a fixture that inits content in `ContentMode.SERVER` + TS1 mode and loads the Newbie lot with `new VMContext(null)`; skips with reason when `SIMS_PATH` is unset or invalid.
- **Where**: `Client/Simitone/Simitone.VmTests/`. **Depends on**: T2. **Req**: TEST-02.
- **Done when**: `LotLoads` test: lot loads, Sims count = 3 (Newbie family), 10 000 ticks run without exception. If TS1 headless fails: write the blocker to `STATE`, switch to the fallback (hidden-window instance) and record the decision.
- **Tests**: vm. **Gate**: vm. **Commit**: `test: headless VM fixture`

#### T5: Built-in test input (input source)
- **What**: `InputSource` in FSO.Common (Real/Pipe) used by `GameScreen`; the pipe server (from `Tools/SimTestHook`) starts only with `-testhook`.
- **Where**: `FreeSO/TSOClient/tso.common/Input/`, `Simitone.Windows/Program.cs`. **Depends on**: T2. **Req**: HOOK-01, HOOK-02.
- **Done when**: with `-testhook`, `simtool ping/mouse/key` drive the source build; without it the pipe does not exist (e2e checks both).
- **Tests**: e2e + unit for command parsing. **Gate**: e2e. **Commit**: `feat(input): built-in test input source`

#### T6: Parity run + save round-trip
- **What**: run the T3 tour on `out/game`; save round-trip v0.8.12 ↔ source; fill `parity.md` with every difference and a fix/accept decision (G2).
- **Where**: `Tools/e2e/Parity.ps1`, `.specs/features/source-build-migration/parity.md`. **Depends on**: T3, T5. **Req**: BLD-02, BLD-03, BLD-04.
- **Done when**: tour passes on the source build or each failure is in parity.md; both save directions load; "worse" items have follow-up tasks.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `test: parity run and save round-trip`

#### T7: `install.ps1` + `test.ps1`
- **What**: install `out/game` to `the-sims-source` with a "Simitone (Source)" shortcut (old installs untouched); `test.ps1 -Level quick|vm|e2e|soak` runner with SKIPPED-with-reason semantics.
- **Where**: `Tools/install.ps1`, `Tools/test.ps1`. **Depends on**: T6. **Req**: BLD-05, TEST-01, TEST-02, TEST-03.
- **Done when**: install leaves `the-sims-run`/`the-sims-play` byte-identical (hash check); each level runs; missing Sims files → SKIPPED, exit code ≠ pass.
- **Tests**: e2e smoke. **Gate**: e2e. **Commit**: `build: install and test runners`

### Phase 1: Test harness

#### T8: Static rules check [P]
- **What**: `ModRulesTests`: Roslyn parse of `Client/Simitone/Mods/**`; fail on reflection APIs on any type and on `catch` blocks that neither rethrow nor call `ModHost`.
- **Where**: `Client/Simitone/Simitone.Mods.Tests/ModRulesTests.cs`. **Depends on**: T7. **Req**: HOST-05.
- **Done when**: fixtures with a `GetField` call and an empty catch fail; clean fixture passes.
- **Tests**: unit. **Gate**: quick. **Commit**: `test: mod rules check`

#### T9: Traceability check [P]
- **What**: script reads the spec table IDs and finds tests tagged with each; fails listing untested IDs; `-Report` prints the matrix.
- **Where**: `Tools/Check-Traceability.ps1`. **Depends on**: T7. **Req**: TEST-07.
- **Done when**: removing a tag makes it fail naming that ID. Allowed-pending list for IDs whose phase hasn't started.
- **Tests**: unit (Pester-free self-test mode `-SelfTest`). **Gate**: quick. **Commit**: `test: requirement traceability check`

#### T10: General soak runner
- **What**: `Soak.ps1 -Minutes N` loops registered scenario files (from `Soak-Menus.ps1`), fails on first scenario failure or a `ModHost fault` log line; keeps screenshots and log on failure.
- **Where**: `Tools/e2e/Soak.ps1`, `Tools/e2e/scenarios/`. **Depends on**: T7. **Req**: TEST-04.
- **Done when**: a 2-minute soak with the parity scenarios passes; an injected failure stops it with the artefacts saved.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `test: general soak runner`

#### T11: Pre-push hook + CI
- **What**: pre-push runs quick+vm+e2e; GitHub Actions runs build + quick (rules + traceability).
- **Where**: `Tools/hooks/pre-push`, `.github/workflows/tools-ci.yml`. **Depends on**: T8, T9, T10. **Req**: TEST-05, TEST-06.
- **Done when**: a failing test blocks a local push; CI is green on the branch.
- **Tests**: e2e smoke of the hook. **Gate**: quick. **Commit**: `ci: pre-push gate and source-build CI`

### Phase 2: Host

#### T12: `Simitone.Mods` project, `IModule`, `ModHost` registry + config
- **Where**: `Client/Simitone/Simitone.Mods/{IModule,ModContext,ModHost,ModsConfig}.cs`. **Depends on**: T11. **Req**: HOST-01, HOST-04.
- **Done when**: modules start in registration order, `mods.ini` disables one, log lists each module + state.
- **Tests**: unit. **Gate**: quick. **Commit**: `feat(mods): module host and config`

#### T13: Fault isolation + notice
- **What**: `ModHost.Dispatch` sole try/catch → disable module, log stack, notice, close its pages.
- **Where**: `Simitone.Mods/ModHost.cs`, `Simitone.Mods/FaultNotice.cs`. **Depends on**: T12. **Req**: HOST-03.
- **Done when**: unit: throwing module disabled, others keep dispatching; e2e: `-testmodule throw` shows the notice and the game keeps running.
- **Tests**: unit + e2e. **Gate**: e2e. **Commit**: `feat(mods): fault isolation`

#### T14: VM hooks
- **What**: `VMHooks.{Tick, ContextReady, SubroutineCalled, PieMenuBuilt}` call lines in `VM.InternalTick`, `VMContext..ctor`, `VMThread.ExecuteSubRoutine`, `VMEntity.GetPieMenu`; wired by ModHost.
- **Where**: `FreeSO/TSOClient/tso.simantics/Hooks/VMHooks.cs` + 4 call sites. **Depends on**: T13. **Req**: HOST-02.
- **Done when**: vm tests: each hook fires with correct args on the Newbie lot; no subscriber → identical tick results to before (determinism test).
- **Tests**: vm. **Gate**: vm. **Commit**: `feat(engine): VM hook points`

#### T15: UI hooks
- **What**: `UIHooks.{PieMenuRequested, OptionsRequested, MainPanelCreated, ScreenChanged, LotEntered, LotLeft}` in `UILotControl.ShowPieMenu`, `UIMainPanel`, screen switching.
- **Where**: `Client/Simitone/Simitone.Client/Hooks/UIHooks.cs` + call sites. **Depends on**: T13. **Req**: HOST-02.
- **Done when**: e2e with a probe module logging each event: every event fires once per action across lot exit/enter.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(client): UI hook points`

#### T16: World hooks
- **What**: `WorldHooks.{ObjectRenderMode, AfterDraw}` in FSO.LotView where SpriteCards patches today.
- **Where**: `FreeSO/TSOClient/tso.world/Hooks/WorldHooks.cs` + call sites. **Depends on**: T13. **Req**: HOST-02, MODE-01.
- **Done when**: e2e probe forcing 2D for one object shows it as sprite (screenshot diff), no subscriber = unchanged screenshot.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(engine): world render hooks`

#### T17: PageHost
- **Where**: `Simitone.Mods/PageHost.cs`. **Depends on**: T15. **Req**: OPT-02, OPT-04.
- **Done when**: unit: open/close/IsOpen from own set, close-all on ScreenChanged, speed/mode restored; e2e: probe page opens 50× across lot exit/enter.
- **Tests**: unit + e2e. **Gate**: e2e. **Commit**: `feat(mods): page host`

### Phase 3: Pie menu (P1)

#### T18: `PieLayout` geometry + hit-test [P]
- **Where**: `Simitone.Mods/Pie/PieLayout.cs`. **Depends on**: T12. **Reuses**: `PieStyle.Orbit`, `SlotWidth`. **Req**: PIE-02.
- **Done when**: unit: for 1–10 items with/without back, every drawn rect (incl. hover growth) equals its hit rect; points just inside/outside each edge hit/miss.
- **Tests**: unit. **Gate**: quick. **Commit**: `feat(pie): layout and hit-test`

#### T19: `PieTree` navigation [P]
- **Where**: `Simitone.Mods/Pie/PieTree.cs`. **Depends on**: T12. **Reuses**: native `UIPieMenu` category rules. **Req**: PIE-03.
- **Done when**: unit: categories from `/` names, enter/back, select returns the interaction, cancel paths (right click, Esc, outside).
- **Tests**: unit. **Gate**: quick. **Commit**: `feat(pie): menu tree`

#### T20: Pie filter on `PieMenuBuilt`
- **What**: move `ConvoPieMenu.Filter` + `MarkAsked` + career pie entries to a `PieMenuBuilt` subscriber.
- **Where**: `Mods/Pie/PieFilter.cs`. **Depends on**: T14. **Req**: PIE-04.
- **Done when**: vm: adult Sim→Sim list shows Talk/Romance grouping; child/pet/self unchanged. (Career entries: deferred with the mini-games.)
- **Tests**: vm. **Gate**: vm. **Commit**: `feat(pie): filter as VM hook`

#### T21: `PieMenu` component replaces the native pie
- **What**: draw + input from `PieLayout`/`PieTree`, head render, sounds, sending the interaction; opened via `PieMenuRequested` through `PageHost`.
- **Where**: `Mods/Pie/PieMenu.cs`, `Mods/Pie/PieModule.cs`. **Depends on**: T15, T17, T18, T19, T20. **Req**: PIE-01, PIE-03.
- **Done when**: e2e: no native `UIPieMenu` created (probe), open on Sim/object, submenu, back, select queues the action, every cancel path.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(pie): our pie menu replaces the native one`

#### T22: Pie soak
- **What**: scenario file opening the pie 500× across Sims, objects, submenus and lot exit/enter.
- **Where**: `Tools/e2e/scenarios/pie.ps1`. **Depends on**: T21. **Req**: PIE-05.
- **Done when**: 500/500 opens act; included in `Soak.ps1`.
- **Tests**: e2e/soak. **Gate**: soak (10 min). **Commit**: `test(pie): 500-open soak`

### Phase 4: Pages (P2)

#### T23: `Simitone.HtmlUi` project
- **What**: move `Tools/HtmlUi` into the solution; tests move with it. **Depends on**: T17. **Req**: OPT-02.
- **Done when**: same unit-test count passes; ui-redesign-check passes.
- **Tests**: unit. **Gate**: quick. **Commit**: `refactor(ui): HtmlUi into the solution`

#### T24: Options page via `OptionsRequested`
- **Where**: `Mods/Pages/OptionsPage.cs`. **Depends on**: T23. **Req**: OPT-01, OPT-04.
- **Done when**: e2e: Options button opens our page only; closing returns to Live mode at the previous speed; 200× open/close.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(pages): options page`

#### T25: Sim Memory, Talk sheet, tab badge on PageHost
- **Where**: `Mods/Pages/{SimMemoryPage,TalkSheetPage,TabBadge}.cs`. **Depends on**: T24. **Req**: OPT-02, OPT-03.
- **Done when**: e2e: each opens 200× incl. across lot exit/enter; added to soak.
- **Tests**: e2e/soak. **Gate**: e2e. **Commit**: `feat(pages): memory, talk sheet, badge`

### Phase 5: Conversations (P2)

#### T26: Move Conversations logic + tests [P]
- **Where**: `Mods/Conversations/Logic`, `Mods/Conversations.Tests`. **Depends on**: T12. **Req**: CONV-03.
- **Done when**: all existing Conversations unit tests pass (count ≥ today's).
- **Tests**: unit. **Gate**: quick. **Commit**: `refactor(convo): logic into Mods`

#### T27: Conversations on VM hooks
- **What**: `ConvoTalkPrimitive`/`Boot` → `SubroutineCalled` + `ContextReady` subscribers; no reflection.
- **Where**: `Mods/Conversations/Game/`. **Depends on**: T14, T26. **Req**: CONV-01.
- **Done when**: vm: scripted social on the Newbie lot triggers the 3-line choice hook, chosen line applied, outcome shifted at most one step.
- **Tests**: vm. **Gate**: vm. **Commit**: `feat(convo): VM hook subscribers`

#### T28: Laya fallback
- **Where**: `Mods/Conversations/Logic/LayaClient.cs`. **Depends on**: T27. **Req**: CONV-02.
- **Done when**: unit: unreachable Laya → unshifted outcome, one log line; vm: social completes with Laya off.
- **Tests**: unit + vm. **Gate**: vm. **Commit**: `fix(convo): Laya-down fallback`

#### T29: Autonomous social on `Tick`
- **Where**: `Mods/Conversations/Game/ParallelSocialDriver.cs`. **Depends on**: T27. **Req**: CONV-04.
- **Done when**: vm: 1 sim-day on the lot produces autonomous socials per planner rules; unit tests unchanged.
- **Tests**: vm. **Gate**: vm. **Commit**: `feat(social): driver on tick hook`

### Phase 6: Display modes and render (P2): deferred except T34

#### T30: Move `ModeLogic` + tests [P]
- **Where**: `Mods/Modes/Logic`. **Depends on**: T12. **Req**: MODE-01. **Tests**: unit. **Gate**: quick. **Commit**: `refactor(modes): logic into Mods`
- **Done when**: SpriteCards unit tests pass unchanged.

#### T31: Modes on `WorldHooks` + Options camera menu
- **Where**: `Mods/Modes/Game/`. **Depends on**: T16, T30. **Req**: MODE-01.
- **Done when**: e2e: each of the 4 modes matches the T3 reference screenshot within tolerance.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(modes): display modes on world hooks`

#### T32: Ctrl+click 2D/3D chooser
- **Where**: `Mods/Modes/Game/ObjectChooser.cs`. **Depends on**: T21. **Req**: MODE-02.
- **Done when**: e2e: Ctrl+click → choose 2D → persisted in `spritecards.user.txt` → survives restart.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(modes): object chooser via pie hook`

#### T33: Render fixes as source edits
- **What**: lighting, normals pass offset, post-AA, vsync, texture placeholder from `Tools/Render` into FSO.LotView/FSO.Common behind `RenderSettings`.
- **Where**: FreeSO `tso.world`, `tso.common`. **Depends on**: T6. **Req**: MODE-03.
- **Done when**: e2e screenshots match the patched reference within tolerance with each flag on; flag off = upstream look.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(render): fixes as engine source`

#### T34: Button hover colour
- **Where**: FreeSO `FSO.UI` button. **Depends on**: T33. **Req**: MODE-03.
- **Done when**: e2e pixel check of a hovered button colour.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(ui): button hover colour in source`

### Phase 7: Career mini-games (P2): deferred

#### T35: Move career logic + tests [P]
- **Where**: `Mods/Careers/Logic`. **Depends on**: T12. **Req**: CAR-03.
- **Done when**: all career unit tests pass unchanged.
- **Tests**: unit. **Gate**: quick. **Commit**: `refactor(careers): logic into Mods`

#### T36: `CareerShiftStarted` detection
- **What**: subscriber on `Tick` that detects a Sim leaving for work in a mini-game career and raises `CareerShiftStarted` once.
- **Where**: `Mods/Careers/Game/ShiftWatcher.cs`. **Depends on**: T14, T35. **Req**: CAR-01.
- **Done when**: vm: Sim with Law Enforcement job raises it exactly once per shift; unemployed Sim never.
- **Tests**: vm. **Gate**: vm. **Commit**: `feat(careers): shift detection`

#### T37: Apply result exactly once
- **Where**: `Mods/Careers/Game/ShiftResult.cs`. **Depends on**: T36. **Req**: CAR-02.
- **Done when**: vm: win/lose/quit/aborted each change performance and money once; lot state restored.
- **Tests**: vm. **Gate**: vm. **Commit**: `feat(careers): single result application`

#### T38: Headless runs of levels 1–10
- **Where**: `Simitone.VmTests/CareerLevelsTests.cs`. **Depends on**: T37. **Req**: CAR-03.
- **Done when**: each level, driven by scripted input, reaches an end state and applies its result.
- **Tests**: vm. **Gate**: vm. **Commit**: `test(careers): all levels headless`

#### T39: Career UIs on PageHost
- **What**: dispatch, patrol, cadet, crime scene, sting, security watch UIs opened via PageHost (no tick-driven attach).
- **Where**: `Mods/Careers/Game/*UI.cs`. **Depends on**: T17, T38. **Req**: CAR-04.
- **Done when**: e2e: each UI shows, takes input, closes; career scenario added to soak.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `feat(careers): UIs on page host`

### Phase 8: Retire (P3)

#### T40: Delete the patch pipeline
- **What**: remove `SpriteCardsPatch`, `InputHookPatch`, `ButtonHoverPatch`, `PatchTests`, `PieOverlay`, `Ensure` loops, `Tools/{SpriteCards,Render,Conversations,HtmlUi}` old copies.
- **Depends on**: T22, T25, T28, T29, T31, T32, T34, T39. **Req**: RET-01.
- **Done when**: build + quick + vm + e2e pass; rules check reports zero exceptions-list entries.
- **Tests**: quick+vm+e2e. **Gate**: e2e. **Commit**: `chore: retire Cecil patch pipeline`

#### T41: Settings migration in installer
- **Where**: `Tools/install.ps1`. **Depends on**: T40. **Req**: RET-02.
- **Done when**: e2e: install copies config, profiles and user lists; old install still launches.
- **Tests**: e2e. **Gate**: e2e. **Commit**: `build: migrate settings on install`

#### T42: Release gate
- **What**: 3 consecutive 30-min soaks + traceability 100%; update spec statuses.
- **Depends on**: T41. **Req**: all (Success Criteria, G4).
- **Done when**: three soak reports with zero failures and zero ModHost faults; `Check-Traceability.ps1` lists no untested IDs.
- **Tests**: soak. **Gate**: soak. **Commit**: `docs: migration verified`

---

## Validation

### Granularity

| Task | Scope | Status |
|---|---|---|
| T1–T7 | one script / one fixture / one capture each | ✅ |
| T8–T11 | one check or hook each | ✅ |
| T12–T17 | one host class or one hook family | ✅ (hook families are cohesive: one static class + its call lines) |
| T18–T22 | layout, tree, filter, component, soak | ✅ |
| T23–T25 | project move, one page, three small pages on the same host | ⚠️ T25 touches 3 files, cohesive (same pattern) |
| T26–T29, T30–T34, T35–T39 | one move / one subscriber / one test file each | ⚠️ T39 moves 6 UIs with one pattern; split per mini-game at execution if any UI needs more than wiring |
| T40–T42 | deletion / script / gate | ✅ |

### Diagram ↔ definition cross-check

| Task | Depends on (body) | Diagram | Status |
|---|---|---|---|
| T1 | none | start | ✅ |
| T2 | T1 | T1→T2 | ✅ |
| T3 | none | standalone | ✅ |
| T4 | T2 | T2→T4 | ✅ |
| T5 | T2 | T4→T5 shown in chain; body says T2 | ⚠️ diagram chain is stricter than needed (runs after T4 to keep Phase 0 sequential): acceptable |
| T6 | T3, T5 | T5→T6, T3→T6 | ✅ |
| T7 | T6 | T6→T7 | ✅ |
| T8, T9, T10 | T7 | T7→each | ✅ |
| T11 | T8, T9, T10 | ✅ | ✅ |
| T12 | T11 | ✅ | ✅ |
| T13 | T12 | ✅ | ✅ |
| T14, T15, T16 | T13 | ✅ | ✅ |
| T17 | T15 | ✅ | ✅ |
| T18, T19 | T12 | ✅ | ✅ |
| T20 | T14 | ✅ | ✅ |
| T21 | T15, T17, T18, T19, T20 | ✅ | ✅ |
| T22 | T21 | ✅ | ✅ |
| T23→T24→T25 | T17 / T23 / T24 | ✅ | ✅ |
| T26 | T12 | ✅ | ✅ |
| T27 | T14, T26 | ✅ | ✅ |
| T28, T29 | T27 | ✅ | ✅ |
| T30 | T12 | ✅ | ✅ |
| T31 | T16, T30 | ✅ | ✅ |
| T32 | T21 | ✅ | ✅ |
| T33 | T6 | T6→T33 | ✅ |
| T34 | T33 | ✅ | ✅ |
| T35 | T12 | ✅ | ✅ |
| T36 | T14, T35 | ✅ | ✅ |
| T37, T38 | chain | ✅ | ✅ |
| T39 | T17, T38 | ✅ | ✅ |
| T40 | T22, T25, T28, T29, T31, T32, T34, T39 | ✅ | ✅ |
| T41, T42 | chain | ✅ | ✅ |

### Test co-location

| Task | Layer | Matrix requires | Task says | Status |
|---|---|---|---|---|
| T1 | none (config) | build | build | ✅ |
| T2 | script pure part | unit | unit | ✅ |
| T3, T6 | e2e capture | e2e | e2e | ✅ |
| T4 | VM fixture | vm | vm | ✅ |
| T5 | engine input + UI | e2e + unit | e2e + unit | ✅ |
| T7 | scripts | e2e smoke | e2e smoke | ✅ |
| T8, T9 | checks | unit | unit | ✅ |
| T10, T11 | scripts | e2e | e2e / e2e smoke | ✅ |
| T12 | ModHost | unit | unit | ✅ |
| T13 | ModHost + UI notice | unit + e2e | unit + e2e | ✅ |
| T14 | VM hook | vm | vm | ✅ |
| T15, T16 | UI/render hook | e2e | e2e | ✅ |
| T17 | PageHost | unit + e2e | unit + e2e | ✅ |
| T18, T19 | pure | unit | unit | ✅ |
| T20 | VM subscriber | vm | vm | ✅ |
| T21, T22 | UI component | e2e | e2e | ✅ |
| T23, T26, T30, T35 | pure logic move | unit | unit | ✅ |
| T24, T25, T31, T32, T33, T34, T39 | UI/render | e2e | e2e | ✅ |
| T27, T29, T36, T37, T38 | VM subscriber | vm | vm | ✅ |
| T28 | logic + VM | unit + vm | unit + vm | ✅ |
| T40–T42 | all | all | quick+vm+e2e / soak | ✅ |

All three checks pass.
