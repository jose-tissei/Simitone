# Source-Build Migration Design

**Spec**: `spec.md` · **Decisions**: `context.md` · **Status**: Approved

## Architecture Overview

Engine code gets a handful of small, typed hook points. Feature modules live in the same solution, reference the game
assemblies directly (so the compiler checks every name), and talk to the game only through `ModHost`. `ModHost` is the
only place allowed to catch a module's exception: it disables that module, logs it and shows a notice.

```mermaid
graph TD
  subgraph Engine["FreeSO submodule (our fork)"]
    VMH["FSO.SimAntics.Hooks.VMHooks<br/>Tick · SubroutineCalled · PieMenuBuilt"]
    WH["FSO.LotView.Hooks.WorldHooks<br/>ObjectRenderMode · BeforeLighting · AfterDraw"]
    IN["FSO.Common.Input.InputSource<br/>Real | Pipe"]
  end
  subgraph Client["Simitone.Client"]
    UH["UIHooks<br/>PieMenuRequested · OptionsRequested · ScreenChanged · LotEntered/Left"]
  end
  subgraph Mods["Simitone.Mods (new)"]
    HOST["ModHost<br/>registry · dispatch · fault isolation · notices"]
    PAGES["PageHost<br/>owns every page + the pie"]
    PIE["PieMenu module"]
    OPT["Options + HTML pages"]
    CONV["Conversations + social"]
    CAR["Careers"]
    MODE["Display modes + render"]
    TH["Test hook"]
  end
  VMH --> HOST
  WH --> HOST
  UH --> HOST
  HOST --> PIE & OPT & CONV & CAR & MODE & TH
  PIE --> PAGES
  OPT --> PAGES
  CAR --> PAGES
  TH --> IN
```

## Code Reuse Analysis

| Existing | Location | Use |
|---|---|---|
| Pure logic (mode table, pie filter/style, conversations, careers games, layouts) | `Tools/*/Logic`, `ModeLogic.cs` | Moved unchanged into module projects; their 459 unit tests move with them |
| HTML page engine (Yoga layout, painter, templates) | `Tools/HtmlUi` | Becomes project `Simitone.HtmlUi`, referenced by modules |
| simtool + pipe protocol | `Tools/SimTool`, `Tools/SimTestHook` | Kept; the game side becomes `PipeInputSource` |
| e2e runner, soak script | `Tools/e2e/Run-E2E.ps1`, `Tools/Soak-Menus.ps1` | Retargeted at the source build; soak generalised to all modules |
| Native pie geometry and rules | `Client/.../UIPieMenu.cs` | Reference for PIE-03 behaviour |
| Headless content | `Content.Init(path, ContentMode.SERVER)`, `new VMContext(null)` (used by `FSO.Server/.../LotContainer.cs:749`) | Base for the VM test fixture; TS1 support unproven, so spiked first (T4) |
| Patch points (what each feature needs) | `Tools/SpriteCardsPatch/Program.cs` | The list of hook points to create; each patch maps to one hook |

### Patch → hook mapping

| Today's patch target | New hook |
|---|---|
| `VM.InternalTick` → `Boot.OnTick` | `VMHooks.Tick(VM, uint)` |
| `VMThread.ExecuteSubRoutine` → `ConvoTalkPrimitive.OnSubRoutine` | `VMHooks.SubroutineCalled(VMStackFrame caller, ushort routine)`: observe only, which is all the patch did |
| `VMEntity.GetPieMenu` return → `Boot.FilterPieMenu` | `VMHooks.PieMenuBuilt(list, target, vm, caller) → list` |
| | Modules subscribe in `Start` through `ModContext.Hooks`; ModHost is the only subscriber of the engine events |
| `VMContext..ctor` → `Boot.OnContextReady` | `VMHooks.ContextReady(VMContext)` |
| `UILotControl.ShowPieMenu` (Ctrl+click) + native `new UIPieMenu` | `UIHooks.PieMenuRequested(PieRequest) → handled` |
| `UIMainPanel.Switcher_OnCategorySelect` / ctor (Options) | `UIHooks.OptionsRequested`, `UIHooks.MainPanelCreated` |
| `ObjectComponent` / `_2DWorldBatch.DrawImmediate` (modes) | `WorldHooks.ObjectRenderMode(obj) → mode` |
| `WorldState.PrepareLighting`, `WorldConfig.DirPassOffset`, `PPXDepthEngine.DrawBackbuffer`, `AbstractTextureRef.Get` (render fixes) | Direct source edits in FSO.LotView/FSO.Common behind `RenderSettings` flags (they are engine fixes, not features) |
| `Mouse/Keyboard.GetState`, `Game.IsActive` (test hook) | `InputSource.Current` used by `GameScreen` |
| FSO.UI default button hover colour | Direct source edit |
| `Program.Main` → `Startup` | `ModHost.Start()` called from `Program.Main` |

## Components

### Hook points (engine)
- **Purpose**: typed seams the engine calls; zero logic, zero allocation when nothing subscribed.
- **Location**: `FreeSO/TSOClient/tso.simantics/Hooks/VMHooks.cs`, `tso.world/Hooks/WorldHooks.cs`, `tso.common/Input/InputSource.cs`, `Client/Simitone/Simitone.Client/Hooks/UIHooks.cs`.
- **Interface**: static `event`s / single-handler delegates with explicit `Func<...>` signatures above.
- **Rule**: engine files only get the call line; anything more goes in a module.

### ModHost
- **Purpose**: register modules, wire hooks, isolate faults.
- **Location**: `Client/Simitone/Simitone.Mods/ModHost.cs`.
- **Interface**: `interface IModule { string Id; void Start(ModContext ctx); void Stop(); }`; `ModContext` exposes `Hooks`, `Pages`, `Config`, `Log`, `Notify`.
- `Dispatch(module, action)`: the one sanctioned try/catch: on exception → `Disable(module)`, log with stack, notice, close its pages.
- Config: `Documents/Simitone/mods.ini` (`[modules] pie=on …`).
- Log: `Documents/Simitone/mods.log`; a disabled module writes a line containing `ModHost fault` (the soak runner fails on it).

### PageHost
- **Purpose**: single owner of open UI (HTML pages, pie, mini-game UIs).
- **Location**: `Simitone.Mods/PageHost.cs`.
- **Interface**: modules use `context.Pages.Open/Close/IsOpen(IPage)`; `IPage` is `PausesGame`, `Attach()`, `Detach()`. State is the host's own set (never `Parent`). Closes all on `ScreenChanged` and `LotLeft`, closes a faulted module's pages, restores speed/mode when the last pausing page closes (OPT-04).

### PieMenu module
- **Purpose**: our pie menu as the only pie.
- **Location**: `Simitone.Mods/Pie/` (`PieMenu.cs` UI, `PieLayout.cs` pure geometry + hit-test, `PieTree.cs` pure menu tree/navigation).
- **Reuses**: `PieMenuLogic`, `PieStyle`, `HtmlSurface` painter; native `UIPieMenu` for rules (categories, back, sounds, head).
- **Key rule**: hit-test uses the same `PieLayout` rectangles that are drawn (PIE-02).

### Other modules
Each is a project under `Client/Simitone/Mods/<Name>/` (`Simitone.Mods.Conversations`, `.Careers`, `.Modes`, `.Pages`, `.TestHook`), with `Logic/` (pure, unit-tested) and `Game/` (hook subscribers + UI). Code moves from `Tools/` with namespace changes only, then reflection is replaced by direct calls.

## Test Architecture

| Level | Project / script | Needs Sims files | Runs in | Gate |
|---|---|---|---|---|
| quick | `*.Tests` xunit (logic, ModHost, PieLayout, rules check) | no | CI + pre-commit | < 2 min |
| vm | `Simitone.VmTests` xunit, fixture = headless content + TS1 + Newbie lot | yes (`SIMS_PATH`, else **skip with reason**) | pre-push | < 5 min |
| e2e | `Tools/e2e/Run-E2E.ps1` per-module scenario files, simtool against `out/game` | yes | pre-push | < 10 min |
| soak | `Tools/e2e/Soak.ps1 -Minutes N` loops all scenarios, fails on first failure or `ModHost` fault line | yes | before merge to master | 3 × 30 min |
| static | `ModRulesTests`: Roslyn parse of `Mods/**` – no reflection APIs, no catch without `ModHost`/rethrow | no | CI | part of quick |
| trace | `Tools/Check-Traceability.ps1`: every spec ID has a test (`[Trait("Req","PIE-02")]` in C#, `# Req: PIE-05` in e2e) | no | CI | part of quick |

## Error Handling Strategy

| Scenario | Handling | Player sees |
|---|---|---|
| Module throws in a hook | `ModHost` disables it, logs stack, closes its pages | Small notice "Pie menu turned off after an error (see log)"; native behaviour returns |
| Laya not running | Conversations use unshifted outcome, log once | Nothing |
| Sims files missing in tests | vm/e2e report SKIPPED with reason | — |
| Screen change with UI open | `PageHost` closes all | Pages close |

## Tech Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Engine changes | Fork FreeSO to the user's GitHub, point the submodule at it, branch `simitone-hooks` | Hooks must live in engine code; upstream stays mergeable because changes are one-line calls |
| Hook style | Static typed events in engine, wired once by ModHost | No engine → mod reference; compile-time checked |
| Render fixes | Plain source edits with flags | They are bug fixes to the engine, not features |
| Distribution | `build.ps1` → `dotnet publish -r win-x64 --self-contained` into `out/game`; `install.ps1` → new folder `the-sims-source` + "Simitone (Source)" shortcut | Old installs untouched (BLD-05, G3) |
| Static rules | Roslyn syntax check as an xunit test | Runs everywhere `dotnet test` runs; no analyzer packaging |

## Risks

| Risk | Mitigation |
|---|---|
| Headless TS1 content may not load in `ContentMode.SERVER` | Spike T4 first; fallback = hidden-window game instance for vm tests |
| Source build lacks release-only content (Content folder, fonts) | Spike T2 compares `out/game` with the v0.8.12 folder |
| Upstream source behaves differently | parity.md (G2) |
| Career code is large (31k lines) and tick-driven | Moved last among P2; each mini-game gets a vm test before its UI moves |
