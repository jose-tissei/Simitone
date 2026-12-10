# Source-Build Migration Specification

**Status**: Approved · **Created**: 2026-12-07 · **Scope size**: Complex

## Problem Statement

Every change we made to Simitone works "sometimes". The cause is how it is installed, not the features themselves: the game we
play is the prebuilt Simitone v0.8.12 release (Jan 2025, .NET Framework), and our code is spliced into its DLLs with Mono.Cecil
(about 20 patch points in `Tools/SpriteCardsPatch/Program.cs`). The features then reach into the game's private state by
reflection (79 calls), draw overlays on top of native widgets instead of replacing them, re-attach themselves every tick
(11 `Ensure`/`OnTick` loops) and hide errors in 105 `catch` blocks. A wrong name or a changed widget fails silently at run time.
Measured examples: the redesigned pie menu draws 48 px buttons over 27 px native hit boxes, so a third of each button does not
click; `PieOverlay.Ensure` still has the "Parent is not cleared on Remove" bug fixed elsewhere in 5bb5e29.

The fork's own source (net9, FreeSO submodule) builds cleanly (`dotnet build`, 1 min 47 s, verified 2026-12-07), so the
features can become ordinary, compiler-checked code in the game itself.

## Goals

- [ ] The game we play is built from the fork's source; no Cecil patching and no reflection into game internals remain.
- [ ] Every feature is in the source behind a named extension point, and owns its UI (no overlays on native widgets).
- [ ] Every requirement below has an automated test; the full suite runs with one command and gates every push.
- [ ] A soak run (scripted, 30 min, every feature exercised repeatedly) finishes with zero feature failures, three runs in a row.

## Baseline

- Source baseline: branch `fork/merged-laya-and-ui` (the build installed as "Simitone (Modded)" in `the-sims-play`), which
  contains master plus the career mini-games and autonomous social work. (decided, G1)
- Behaviour baseline: the patched v0.8.12 build as it works today, recorded as reference screenshots and e2e results before
  migration starts.

## Features in scope (inventory, 2026-12-07)

| Area | Today | Code |
|---|---|---|
| Display modes, Options camera menu, Ctrl+click 2D/3D chooser, sprite cards | Cecil patches into FSO.LotView/Simitone.Client + `SpriteCards.dll` | `Tools/SpriteCards`, `Tools/SpriteCardsPatch` |
| Render fixes (lighting, normals pass, post-AA, vsync, texture placeholder) | Cecil patches + `Render.dll` | `Tools/Render` |
| Conversations (3-line choices, Talk subjects, Laya outcomes, speech panel) | Patches on `VMContext..ctor`, `VMThread.ExecuteSubRoutine`, `VM.InternalTick` | `Tools/Conversations` |
| Pie menu filter + redesigned pie | Patch on `VMEntity.GetPieMenu` + `PieOverlay` drawing over native `UIPieMenu` | `ConvoPieMenu.cs`, `PieOverlay.cs` |
| HTML UI pages: Options, Sim Memory, Talk sheet, tab badge | `HtmlUi.dll` pages added to the screen from the tick | `Tools/HtmlUi`, `Game/*Menu.cs` |
| Career mini-games (Law Enforcement 1–10: dispatch, patrol, cadet academy, crime scene, sting, security watch) | Drivers started from the tick, UI over the lot | `Tools/Conversations/{Game,Logic}` on the merged branch |
| Autonomous parallel social | Tick driver | `ParallelSocialDriver.cs` |
| Test hook (synthetic input over a named pipe), simtool | Patches on `Mouse/Keyboard.GetState`, `Game.IsActive` | `Tools/SimTestHook`, `Tools/InputHookPatch`, `Tools/SimTool` |
| Button hover colour | Patch on FSO.UI.dll | `Tools/ButtonHoverPatch` |

## Out of Scope

| Item | Reason |
|---|---|
| New gameplay features | This is a re-platform; features move as they are, bugs found are fixed |
| Decompiling Sims.exe / the Mac build | Optional reference for classic behaviour later; not needed for reliability |
| Running on stock Simitone releases | We ship our own build; patch-on-release support is retired |
| macOS/Linux/mobile builds | Windows only, as today |
| Upstreaming to Simitone/FreeSO | Possible later; not required |
| Running e2e tests on GitHub Actions | They need the user's Sims 1 files, which cannot go to CI (see TEST-06) |

---

## User Stories

### P1: Play a game built from source ⭐ MVP

**User Story**: As the player, I want the game I launch to be built from the fork's source, so changes are compiler-checked and nothing is patched at install.

**Acceptance Criteria**:
1. WHEN `build.ps1` runs on a clean clone THEN it SHALL produce a self-contained Windows build folder with no Cecil step. (BLD-01)
2. WHEN that build starts with the user's Sims 1 install THEN it SHALL reach the neighbourhood, load the Newbie lot, enter Buy/Build/Live mode, and save, with the same results as the v0.8.12 reference run. (BLD-02)
3. WHEN a save made by the v0.8.12 build is loaded THEN the source build SHALL load it, and a save written by the source build SHALL load in the v0.8.12 build. (BLD-03)
4. WHEN the parity run finds a difference from the reference THEN it SHALL be listed in `parity.md` with a decision (fix / accept). (BLD-04)
5. WHEN the build is installed THEN it SHALL use its own folder and leave `the-sims-run` and `the-sims-play` untouched until the user switches. (BLD-05)

**Independent Test**: run `build.ps1`, then the parity e2e suite against the new build; compare with the stored v0.8.12 reference.

### P1: Extension points instead of patches ⭐ MVP

**User Story**: As a developer, I want named hooks in the game for each thing a feature needs, so features never reach into private state.

**Acceptance Criteria**:
1. WHEN the game starts THEN it SHALL create one `ModHost` that registers every feature module in a fixed order, and log each module's name and enabled state. (HOST-01)
2. WHEN a feature needs to react to the game (lot entered/left, VM tick, pie menu built, subroutine called, Options opened, screen changed, frame drawn) THEN it SHALL subscribe to a typed event or interface on `ModHost`; feature code SHALL NOT use reflection on game types. (HOST-02)
3. WHEN a module throws THEN `ModHost` SHALL disable that module only, write the exception with stack to the log, and show a visible in-game notice; the game and other modules SHALL keep running. (HOST-03)
4. WHEN a module is disabled in config THEN the game SHALL behave exactly as unmodded for that area. (HOST-04)
5. WHEN the build runs THEN a static check SHALL fail it if feature code calls `GetField`/`GetProperty`/`GetMethod`/`Invoke` on game types, or contains an empty or swallow-and-continue `catch`. (HOST-05)

**Independent Test**: a test module that throws on tick is disabled, logged and shown; others keep ticking (unit + e2e).

### P1: Pie menu owned by our component ⭐ MVP

**User Story**: As the player, I want the redesigned pie menu to open and click every time.

**Acceptance Criteria**:
1. WHEN the player clicks a Sim or object THEN our `PieMenu` component SHALL be created through the `PieMenuRequested` extension point instead of the native `UIPieMenu`; no native pie buttons SHALL exist. (PIE-01)
2. WHEN a slot is drawn THEN its click area SHALL be exactly the drawn shape (including hover growth). (PIE-02)
3. WHEN the player opens a submenu, goes back, hovers, selects, or cancels (right click, Esc, clicking outside) THEN the behaviour SHALL match the current native menu's rules. (PIE-03)
4. WHEN the interaction list is filtered (Talk / Romance grouping for adult Sims) THEN the filter SHALL run inside the pie-menu pipeline, not a patched return value. (PIE-04)
5. WHEN the pie opens 500 times in a row across Sims, objects, submenus and screen changes THEN it SHALL open and act every time. (PIE-05)

**Independent Test**: unit tests for layout and hit-testing; headless VM test for the menu list; e2e soak of 500 opens.

### P1: Automated tests for everything ⭐ MVP

**User Story**: As the developer, I want every requirement covered by an automated test so "it works" is proven, not hoped.

**Acceptance Criteria**:
1. WHEN `test.ps1 -Level quick` runs THEN it SHALL build and run all unit tests (no game files needed) in under 2 minutes. (TEST-01)
2. WHEN `test.ps1 -Level vm` runs THEN it SHALL run headless VM tests that load the user's Sims files, a test lot and Sims, and check interactions, pie lists, conversation hooks and career state, with no window. (TEST-02)
3. WHEN `test.ps1 -Level e2e` runs THEN it SHALL launch the built game and drive every feature through simtool, with screenshots kept on failure. (TEST-03)
4. WHEN `test.ps1 -Level soak -Minutes N` runs THEN it SHALL loop all feature scenarios for N minutes and fail on the first feature failure or logged module exception. (TEST-04)
5. WHEN a push is made THEN the pre-push hook SHALL run quick + vm + e2e, and block the push on failure. (TEST-05)
6. WHEN CI runs on GitHub THEN it SHALL run the build, the static checks (HOST-05) and quick tests; vm/e2e stay local because they need the Sims files. (TEST-06)
7. WHEN the spec's traceability table is updated THEN every requirement ID SHALL list at least one test by name; a script SHALL fail if one has none. (TEST-07)

**Independent Test**: run each level; break one requirement on purpose and see the matching test fail.

### P2: Options menu and HTML pages owned by the game

**User Story**: As the player, I want Options, Sim Memory, the Talk sheet and the tab badge to open and close every time.

**Acceptance Criteria**:
1. WHEN the player presses the Options button THEN the HTML Options page SHALL open through the `OptionsRequested` extension point, and the native panel SHALL NOT also open. (OPT-01)
2. WHEN any page closes THEN it SHALL be removed by one `PageHost` that owns open/close state; no page SHALL track itself with `Parent`. (OPT-02)
3. WHEN a page is opened and closed 200 times, including across lot exit/enter and screen changes THEN it SHALL open every time. (OPT-03)
4. WHEN the game is paused by a page THEN closing it SHALL restore the previous speed and mode (Live/Buy/Build). (OPT-04)

### P2: Conversations and autonomous social as modules

**Acceptance Criteria**:
1. WHEN a social interaction with a 3-line choice runs THEN the Conversations module SHALL be called from a `SubroutineCalled` extension point in `VMThread`, not a patch. (CONV-01)
2. WHEN Laya is unavailable THEN conversations SHALL fall back to the unshifted outcome and log once. (CONV-02)
3. WHEN existing Conversations unit tests (148+) run THEN they SHALL pass unchanged against the moved logic. (CONV-03)
4. WHEN the autonomous social driver runs THEN it SHALL use the `VmTick` extension point and the same unit tests. (CONV-04)

### P2: Career mini-games as modules (DEFERRED, context.md G5)

**Acceptance Criteria**:
1. WHEN a Sim goes to work in a career with a mini-game THEN the Careers module SHALL start it through a `CareerShiftStarted` extension point. (CAR-01)
2. WHEN a mini-game ends (win, lose, quit, game closed mid-game) THEN the Sim's job performance/money SHALL change exactly once and the lot SHALL be restored. (CAR-02)
3. WHEN each Law Enforcement level (1–10) runs in the headless VM with scripted input THEN it SHALL reach an end state and apply its result. (CAR-03)
4. WHEN each mini-game UI opens in e2e THEN it SHALL show, accept input, and close. (CAR-04)

### P2: Display modes and render fixes in source (DEFERRED, context.md G5)

**Acceptance Criteria**:
1. WHEN the player switches 2D / 3D with 2D list / 3D arch + 2D objects / Full 3D THEN the mode SHALL apply through code in FSO.LotView, with `ModeLogic` unchanged and its tests passing. (MODE-01)
2. WHEN Ctrl+click picks 2D/3D for an object THEN it SHALL persist to `spritecards.user.txt` as today. (MODE-02)
3. WHEN render fixes run (lighting, normals pass, post-AA, vsync, texture placeholder) THEN they SHALL be source changes with screenshot tests matching the reference within a tolerance. (MODE-03)

### P2: Test hook built in

**Acceptance Criteria**:
1. WHEN the game starts with `-testhook` THEN the synthetic input pipe SHALL be available through an input-source interface, without patching `Mouse/Keyboard.GetState`. (HOOK-01)
2. WHEN started without the flag THEN the pipe SHALL NOT exist. (HOOK-02)

### P3: Retire the patch pipeline

**Acceptance Criteria**:
1. WHEN all modules pass their tests in the source build THEN `SpriteCardsPatch`, `InputHookPatch`, `ButtonHoverPatch`, `PieOverlay` and the per-tick `Ensure` loops SHALL be deleted. (RET-01)
2. WHEN the player switches to the new build THEN the installer SHALL copy the user's settings and leave the old install as a fallback. (RET-02)

---

## Edge Cases

- WHEN the Sims 1 install is missing or partial THEN the build SHALL show the existing locator error, and vm/e2e tests SHALL be reported as skipped with the reason, never as passed.
- WHEN a save contains objects from expansions not installed THEN loading SHALL behave as v0.8.12 does.
- WHEN two modules subscribe to the same pie event THEN they SHALL run in registration order, and each sees the previous one's output.
- WHEN a module is disabled at run time after an error THEN UI it owns SHALL be closed and the native behaviour restored.
- WHEN the screen changes while a page or pie is open (lot exit, CAS, load) THEN the host SHALL close it cleanly.
- WHEN Laya fails to start THEN features that need it SHALL degrade, not block the game.

---

## Gray areas (decided 2026-12-07, see context.md)

| ID | Question | Options | Recommendation |
|---|---|---|---|
| G1 | Which branch is the baseline? | `merged-laya-and-ui` (what you play) / `master` | `merged-laya-and-ui` |
| G2 | Parity target when upstream source differs from v0.8.12 | Match v0.8.12 exactly / accept upstream unless it is worse | Accept upstream unless worse, listed in parity.md |
| G3 | Migration order | All at once / one module at a time with the old patched build kept until the end | One at a time |
| G4 | Soak bar for "done" | 30 min × 3 clean runs / other | 30 min × 3 |

---

## Requirement Traceability

| ID | Story | Status | Tests (files carrying the `Req` tag) |
|---|---|---|---|
| BLD-01 | P1 Source build | Verified | OutputTests, build.ps1 |
| BLD-02 | P1 Source build | Verified | LotLoadTests, e2e/Tour.ps1 |
| BLD-03 | P1 Source build | Verified | e2e/RoundTrip.ps1 |
| BLD-04 | P1 Source build | Verified | e2e/Tour.ps1 |
| BLD-05 | P1 Source build | Verified | InstallTests, e2e/Install.ps1 |
| HOST-01 | P1 Extension points | Verified | ModHostTests |
| HOST-02 | P1 Extension points | Verified | HookDispatchTests, HookTests, e2e/Events.ps1 |
| HOST-03 | P1 Extension points | Verified | HookDispatchTests, HookTests, ModHostTests, PageHostTests, e2e/Fault.ps1 |
| HOST-04 | P1 Extension points | Verified | HookTests, ModHostTests |
| HOST-05 | P1 Extension points | Verified | ModRulesTests |
| PIE-01 | P1 Pie menu | Verified | e2e/Pie.ps1 |
| PIE-02 | P1 Pie menu | Verified | PieLayoutTests |
| PIE-03 | P1 Pie menu | Verified | PieTreeTests, e2e/Pie.ps1 |
| PIE-04 | P1 Pie menu | Verified | PieFilterTests |
| PIE-05 | P1 Pie menu | Verified | e2e/20-pie.ps1 |
| TEST-01 | P1 Tests | Verified | test.ps1 |
| TEST-02 | P1 Tests | Verified | LotLoadTests |
| TEST-03 | P1 Tests | Verified | e2e/Tour.ps1 |
| TEST-04 | P1 Tests | Verified | e2e/Soak.ps1 |
| TEST-05 | P1 Tests | Verified | PrePushHookTests |
| TEST-06 | P1 Tests | Verified | test.ps1 |
| TEST-07 | P1 Tests | Verified | Check-Traceability.ps1 |
| OPT-01 | P2 Options/HTML pages | Verified | ModSettingsTests, e2e/Options.ps1 |
| OPT-02 | P2 Options/HTML pages | Verified | PageHostTests, e2e/Memory.ps1, e2e/Pages.ps1 |
| OPT-03 | P2 Options/HTML pages | Verified | e2e/30-pages.ps1, e2e/Memory.ps1, e2e/Options.ps1 |
| OPT-04 | P2 Options/HTML pages | Verified | PageHostTests, e2e/30-pages.ps1, e2e/Memory.ps1, e2e/Options.ps1, e2e/Pages.ps1 |
| CONV-01 | P2 Conversations/social | Verified | ConversationTests |
| CONV-02 | P2 Conversations/social | Verified | ConversationTests, LayaFallbackTests |
| CONV-03 | P2 Conversations/social | Verified | LibraryTests |
| CONV-04 | P2 Conversations/social | Verified | AutonomousSocialTests, e2e/40-day.ps1 |
| CAR-01 | P2 Career mini-games | Deferred (G5) | — |
| CAR-02 | P2 Career mini-games | Deferred (G5) | — |
| CAR-03 | P2 Career mini-games | Deferred (G5) | — |
| CAR-04 | P2 Career mini-games | Deferred (G5) | — |
| MODE-01 | P2 Display modes/render | Deferred (G5) | — |
| MODE-02 | P2 Display modes/render | Deferred (G5) | — |
| MODE-03 | P2 Display modes/render | Deferred (G5) | — |
| HOOK-01 | P2 Test hook | Verified | InputSourceTests, e2e/TestHook.ps1 |
| HOOK-02 | P2 Test hook | Verified | InputSourceTests, e2e/TestHook.ps1 |
| RET-01 | P3 Retire patches | Verified | RetiredPipelineTests |
| RET-02 | P3 Retire patches | Verified | InstallTests, e2e/Install.ps1, install.ps1 |

**Coverage:** 41 requirements, 41 mapped to tasks (T1–T42), 0 unmapped.

## Success Criteria

- [x] Zero Cecil patches, zero reflection on game types in feature code (static check enforces it).
- [x] Every requirement ID has at least one named automated test (the deferred CAR and MODE ones aside).
- [x] Soak: 3 consecutive 30-minute runs with no feature failure and no module exception (2026-12-10, see STATE.md).
- [ ] The player uses the source build as their only install.
