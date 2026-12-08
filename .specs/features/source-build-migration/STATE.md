# Source-Build Migration: State

Branch `source-build` (Simitone) · FreeSO submodule on `jose-tissei/FreeSO` branch `simitone-hooks`.

## Done

| Task | Result |
|---|---|
| T1 | FreeSO forked, `.gitmodules` points at it, build passes |
| T2 | `Tools/build.ps1` → self-contained `out/game/Simitone.exe`; starts to the neighbourhood. `Build.Tests` 22 checks. Release differences in `parity.md` |
| T4 | Headless VM works (see decision below). `Simitone.VmTests`: 3 pass, 1 known-gap skip |

## Decisions

- **D1 (T4): headless VM is viable, so no hidden-window fallback.** Recipe (in `VmFixture`): `VMContext.InitVMConfig(true)`, `VM.UseWorld = false`,
  `Content.Target = TS1`, `Content.Init(path, ContentMode.SERVER)`, user dir = fresh temp folder (pristine neighbourhood copy, saves untouched),
  house via `VMBlueprintRestoreCmd`, then the local client joins like `TS1GameScreen` does. Newbie lot = house 7 (2 Sims, not 3 as tasks.md said).
- **D2: engine changes so far** (FreeSO `simitone-hooks`):
  - `Content.cs`: create `TS1Provider` when there is no graphics device (headless TS1).
  - `VMAvatar.LoadCrossRef`: pad avatar slots to 3. TS1 house files store 1; deleting a loaded Sim (leaving the lot) read past the array.
    Real engine bug, also reachable in the game. Regression test `LoadedSimsHaveAllThreeSlots`.

## Open

- **B1 (known gap):** headless, the Newbies become visitors (`PersonType` 1) at tick ~117 and leave via `process visitors > visitor leave`.
  `SetPersonData` is never called for `PersonType`, so the value changes by another route (whole-array replace or aliasing); not found yet.
  Test `FamilyStaysHomeForAnHour` is skipped with this reason. Must be fixed before T27/T36–T38 vm tests rely on Sims staying home;
  next step: compare with the windowed source build at the same tick (T5 makes that scriptable).
- `Content/3D/TEX_1.png` and Thai DX font: checked in T6.
