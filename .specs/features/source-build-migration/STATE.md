# Source-Build Migration: State

Branch `source-build` (Simitone) · FreeSO submodule on `jose-tissei/FreeSO` branch `simitone-hooks`.

## Done

| Task | Result |
|---|---|
| T1 | FreeSO forked, `.gitmodules` points at it, build passes |
| T2 | `Tools/build.ps1` → self-contained `out/game/Simitone.exe`; starts to the neighbourhood. `Build.Tests` 22 checks. Release differences in `parity.md` |
| T4 | Headless VM works (see decision below). `Simitone.VmTests`: 3 pass, 1 known-gap skip |
| T5 | `-testhook` → `PipeInputSource`; `Simitone.Tests` 16 unit tests; `Tools/e2e/TestHook.ps1` 10/10 (no pipe without flag; ping, clicks into the lot, keys 3/P) |
| T3 | `Tools/e2e/Tour.ps1` → `reference/reference.json` (10 steps; 3 of 4 runs 10/10, 1 old-build OutOfMemory crash). Old `Run-E2E.ps1` is stale, see parity.md |
| T6 | Tour 10/10 on both builds, `RoundTrip.ps1` 9/9 both save directions; parity.md filled. Found and fixed: source build had no active Sim with a played save |
| T7 | `Tools/install.ps1` → `the-sims-source` + "Simitone (Source)" shortcut (old installs hash-identical); `Tools/test.ps1 -Level quick\|vm\|e2e\|soak` (exit 2 = SKIPPED). quick, vm, e2e pass; soak not yet run |

| T8 | `Simitone.Mods.Tests/ModRules`: no reflection, no patching libraries, catch must rethrow or call `ModHost` |
| T9 | `Tools/Check-Traceability.ps1` + `traceability-pending.txt`; runs in quick |
| T10 | `Tools/e2e/Soak.ps1` + `scenarios/` (modes, pie); 3 rounds clean; stops on an injected fault or failing scenario |
| T11 | `Tools/hooks/pre-push` (build, quick, vm, e2e; verified blocking and passing against a local repo); CI job `source` written, **not yet run** (needs a push) |

Phases 0 and 1 are complete apart from the first CI run. Next: Phase 2 (T12–T15, T17; T16 deferred).

## Decisions

- **D1 (T4): headless VM is viable, so no hidden-window fallback.** Recipe (in `VmFixture`): `VMContext.InitVMConfig(true)`, `VM.UseWorld = false`,
  `Content.Target = TS1`, `Content.Init(path, ContentMode.SERVER)`, user dir = fresh temp folder (pristine neighbourhood copy, saves untouched),
  house via `VMBlueprintRestoreCmd`, then the local client joins like `TS1GameScreen` does. Newbie lot = house 7 (2 Sims, not 3 as tasks.md said).
- **D2: engine changes so far** (FreeSO `simitone-hooks`):
  - `Content.cs`: create `TS1Provider` when there is no graphics device (headless TS1).
  - `VMAvatar.LoadCrossRef`: pad avatar slots to 3. TS1 house files store 1; deleting a loaded Sim (leaving the lot) read past the array.
    Real engine bug, also reachable in the game. Regression test `LoadedSimsHaveAllThreeSlots`.

- **D3 (T5): input seam.** `FSO.Common.Input.InputSource.Current` (Real by default) is read by `GameScreen` (mouse, keyboard, focus) and
  `UILayer` (focus). `PipeInputSource` speaks simtool's protocol on pipe `simitone-test` (current user only); game-control verbs come from
  `Tools/SimTestHook/GameControl.cs`, linked unchanged into Simitone.Windows until the TestHook module (P2) owns it.
  Setup lives in its own `Program.StartTestHook()`: referencing input types from `Main` made Main's JIT load MonoGame before
  `MonogameLinker` set its path, and the game crashed at start even without the flag.
  simtool: `SIMTOOL_ARGS=-testhook` adds game arguments on `launch`/`boot`. Speed 3 shows as `"speed":10` (multiplier) in `state`.

- **D4 (T3): reference = tour on a hooked copy** of the played build (`the-sims-ref`), driven by keys F1–F4 and the `locate` verb
  (screen point of a Sim/object via the game's own picking), so the same script runs on the source build for T6.
  The PC is short on commit memory (the user's `laya.serve` holds ~8.5 GB): check it before long game runs, never stop their process.

- **D5 (T6): TS1 local player persist ID is `VMTS1ActivatorNew.LocalPlayerPersistID` (65537)** everywhere. The loader gives the saved
  selected Sim that ID; joining as ID 1 overwrote it. Join now keeps the selected Sim, else the first family member.

- **D6: test runs stay in the background** (`-testhook`/`-background`, `-foreground` to see it). The window is sent behind all
  others and muted. Off-screen does not work (blank screenshots).
- **D7: pie state comes from the game** (`uiopen UIPieMenu`), not from pixels. Walls cut away around the pointer, so any
  screenshot comparison parks the pointer first.

## Open

- **B1 (known gap):** with the install's pristine `House07.iff` the Newbies become visitors (`PersonType` 1) at tick ~117 and leave via
  `process visitors > visitor leave`. **Data-dependent, not headless:** seeded with the player's own UserData
  (`SIMITONE_VM_USERDATA`, copied to the temp dir) they stay home headless too, and the windowed T5 run (player's save) kept them home.
  Neighbourhood person data for both Sims is identical in the two saves (only the family budget differs), so the trigger is in the lot file.
  Open question: does a fresh install hit this in the real game (a real bug for new players)? Needs the windowed build on pristine data,
  i.e. a user-folder override, which T6's save round-trip needs anyway. `FamilyStaysHomeForAnHour` runs only when seeded.
- `Content/3D/TEX_1.png` and Thai DX font: checked in T6.

## Phase 2 (2026-12-09)

Done: T12 ModHost + `mods.ini`, T13 fault isolation + notice, T14 VM hooks, T15 UI hooks, T17 PageHost. T16 deferred (G5).
quick, vm (1 data-dependent skip) and e2e pass. Not run: soak, CI. No feature module exists yet. Next: Phase 3 (T18-T22).

- **D8: `SubroutineCalled` only observes** (calling frame + routine number), which is all the old patch did.
- **D9: an unfocused test game gets no mouse buttons or keys.** MonoGame reports desktop-wide buttons and calls a window that
  opened behind the others active, so the player's clicks opened pie menus in test runs. The host now supplies the real focus.

## Phase 3: pie menu (2026-12-10)

Done: T18 layout/hit-test, T19 menu tree, T20 filter, T21 PieMenu + PieModule (`Simitone.Mods/Pie`). The source build shows
our pie; `mods.ini` `[modules] pie=off` gives back the game's. e2e `Pie.ps1` covers submenu, back, queueing and every way
of closing it. T22 done: 25 rounds of `scenarios/20-pie.ps1` = 500 opens on a Sim and an object, all acted, none
faulted (about 65 minutes; `Soak.ps1 -Only 20-pie -Rounds 25`). Phase 3 is complete. Next: Phase 4 (T24, T25).

- **D10: T23 came first** (the pie draws with it). `Simitone.HtmlUi` links the sources in `Tools/HtmlUi` instead of moving
  them, because the patched build still compiles them there; they move at T40.
- **D11: a closed page hides at once and leaves the screen on the next frame** (`PageElement`): removing a child while the
  screen is drawing its children would crash.
- The career and "MarkAsked" parts of the old pie are not in the module (careers deferred; asked topics belong to T27).

## Phase 4: pages (2026-12-10)

T24 done: `Simitone.Mods/Pages` shows `sims_options.html` on the Options button (button and F4), paused, with Save,
Neighborhood, Quit, pie menu style and day theme. 200 opens in `e2e/Options.ps1` (20 in `test.ps1`). `mods.ini`
`[modules] options=off` gives back the game's bar.

- **D12: the page shows only switches something listens to.** The conversation and gossip rows return with the
  conversations module (Phase 5, `hasAi`); view and graphics rows stay hidden (G5).
- **D13: the settings keep the patched build's files** (`conversations.menu`, `conversations.theme` in the user folder).
- **D14: T26-T28 before T25.** Sim Memory, the Talk sheet and the badge show what the conversation system records, so they
  would open empty without it. T26 done: `Simitone.Conversations` links `Tools/Conversations/Logic`, and
  `Tools/Conversations.Tests` runs against it.

## Phase 4: conversations on the VM hooks (2026-12-10)

- **T27 done.** `Simitone.Mods/Conversations`: the three-line choice (primitives 200/201), the Talk subject (202), balloons.
  VM tests CONV-01; checked in the running game (topic question, balloons, click closes the dialog).
- **Engine bug fixed (FreeSO `simitone-hooks`):** neighbour records and house files hold 88 or fewer person-data fields, the
  engine reads up to 101. Reading a later one threw, the game's check trees answered "no" and options such as
  "Talk > About Interests" were missing from the pie.
- **Also fixed:** `UIBigButton` text turned white on the light button under the mouse (every game dialog).
- Talk and the line choice use the engine dialog until T25. Balloons are a non-pausing page. Gossip recording moves to T29,
  starting the Laya server to T28.
- Testing by hand with simtool: run `autodialog off` after loading a lot, or the harness answers dialogs with the first button.
- **T28 done.** The game starts the bundled or installed Laya server when a lot first runs (seen here: about 2.8 GB, gone when the
  game exits). Without it one log line and the game keeps its own outcomes. e2e runs point at a dead address instead.
- **T25 done.** Sim Memory (a Live panel tab, or from the Talk sheet), the Talk sheet (replaces the engine dialog for
  topics and lines) and the unread-news badge. Windows share `Pages/HtmlPage`. `e2e/Memory.ps1` (200 opens each; 20 in
  `test.ps1`) and `scenarios/30-pages.ps1` in the soak. The pie Talk and a line choice were checked in the running game.
  News is read from `conversations.gossip.json`; recording it comes with T29.
- Two test fixes: `10-modes.ps1` pressed F1 after Options (since T24 that opens the Sim picker), and `test.ps1` now always
  rebuilds simtool, so a new verb is never missing.
- **T29 done.** `Conversations/ParallelSocialDriver` and `GossipDirector` on the Tick hook: Sims chat on their own, news is
  recorded and saved, and the Options page has the conversation and gossip switches back (D12 lifted). Test:
  `VmTests/AutonomousSocialTests` plays a day on house 5 (33 chats), since house 7's family walks off (B1). The test answers
  every message and resumes the game after the ones that leave it paused.
- **T34 done.** The hover colour is in `FSO.UI/UILayer.cs` (the big button already set its own in T28); `e2e/Fault.ps1`
  checks a hovered button's text. Next is T40 (delete the patch pipeline), then T41 and T42.

## T40: patch pipeline retired (2026-12-10)
- Removed the Cecil patchers, their tests, CI job and scripts. Logic, bank and HtmlUi sources moved under `Client/Simitone`.
- Kept on purpose: `Tools/HtmlUi` (pages and tools; the UI rules point there), `Tools/Conversations/{Game,Assets}`,
  `Tools/SpriteCards`, `Tools/Render` (sources of the deferred features, G5).
- For T41: `build.ps1` empties `out/game` and `install.ps1` mirrors it, so a `laya/` folder in an install would be deleted
  by the next install unless it is excluded.

## T41: installer brings the setup along (2026-12-10)
- Settings, profiles, user lists and saves are in `Documents\Simitone`, which every install reads, so nothing is
  converted; the first install keeps a copy of those files in `backup-before-source` there for going back.
- From the old install: `laya/` (about 1.7 GB, once) and `Content/spritecards.txt`. The mirror keeps both.
- Not copied: the community mesh pack in the old `Content/MeshReplace` (3D, deferred).
- "Old install still launches" is checked as "its files are unchanged" (`e2e/Install.ps1` and the real install);
  it was not started, so as not to write into it.
- Real install done into `the-sims-source`; the bundled Laya started from there and stopped with the game.

## T42: release gate (2026-12-10)
- Three soaks in a row, 30 min each, build `39edffd`, house 7: all passed, 6 rounds each, no ModHost fault, 48 autonomous
  chats in the log. Run without the Laya server (built-in rules); the bundled Laya was only checked to start and stop
  with the installed game.
- Traceability: 34 of 41 tested; the 7 pending are the deferred CAR-01..04 and MODE-01..03.
- Open: the player switching to the source build as the only install (last success criterion); B1 (the pristine house 7
  family walks off in headless runs).
