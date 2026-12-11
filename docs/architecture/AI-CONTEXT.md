# AI Context: Simitone (fork: jose-tissei/Simitone)

> Machine-oriented project brief. Rewritten 2026-12-10 after the patch pipeline was retired. `RELATIONSHIPS.md` has the
> Sims 1 relationship rules. The `.mmd` sources in `src/` are the diagrams; `architecture.pdf` is an old snapshot.

## Purpose
Windows frontend for The Sims 1 (Complete/Legacy Collection) on FreeSO's engine; needs the user's own game files.
This fork adds, **built from source**: a redesigned pie menu, an Options page, AI conversations (balloons, a Talk sheet,
Sim Memory, autonomous chats and gossip). Deferred (not in the build): career mini-games and the 2D/3D display modes.
Their sources are kept in `Tools/Conversations` and `Tools/SpriteCards`.

## Stack
C#, net9.0 (win-x64, self-contained), MonoGame WindowsDX, FreeSO as git submodule `FreeSO/` (fork branch
`simitone-hooks`; push only to the `fork` remote, `origin` is upstream). Work branch: `source-build`.

## Commands
```bash
pwsh Tools/build.ps1                     # -> out/game/Simitone.exe
pwsh Tools/test.ps1 -Level quick         # unit tests + traceability, < 2 min, no game files
pwsh Tools/test.ps1 -Level vm            # headless game tests (SIMS_PATH or the Maxis install)
pwsh Tools/test.ps1 -Level e2e           # drives out/game with simtool, in the background
pwsh Tools/test.ps1 -Level soak -Minutes 30
pwsh Tools/sim.ps1                       # conversation simulator (http://127.0.0.1:5123): the logic without the game
pwsh Tools/install.ps1                   # beside the old installs (the-sims-source); brings Laya and settings along
git config core.hooksPath Tools/hooks    # once: pre-commit unit tests; pre-push build + quick + vm + e2e (> 10 min)
```
Launch flags (`Program.cs`): `-testhook` (test pipe, opens behind other windows), `-background`, `-foreground`,
`-path<dir>`, `-dx`, `-ogl`, `-nosound`, `-lang<N>`.

## Layout
| Path | Role |
|---|---|
| `Client/Simitone/Simitone.Windows` | launcher (`Program.cs` registers the modules), game locator, `TestHook/GameControl.cs` |
| `Client/Simitone/Simitone.Client` | screens, panels, lot control |
| `Client/Simitone/Simitone.Mods` | `ModHost` (modules, fault isolation, typed hooks), `PageHost`; `Pie/`, `Pages/`, `Conversations/`, `Devices/` (Sims switch off TV and radio), `Seasons/` (calendar, forecast, weekends off; spec in `.specs/features/seasons`), `Sky/` (weather drawn over the lot) |
| `Client/Simitone/Simitone.Conversations` | pure logic (no game types) in `Logic/`, the line bank in `bank/` |
| `Client/Simitone/Simitone.HtmlUi` | HTML + CSS engine; the pages are in `Tools/HtmlUi/ui` and are copied into `Content/ui` |
| `Client/Simitone/Simitone.{Tests,Mods.Tests,VmTests}`, `Tools/{Build,Conversations,SpriteCards}.Tests` | tests |
| `Tools/e2e`, `Tools/SimTool` | end-to-end scripts and the CLI that drives the game |
| `FreeSO/TSOClient/{tso.simantics,tso.world,tso.content,tso.files,tso.common,FSO.UI}` | engine (assemblies are `FSO.*`) |

## Rules for mod code
- A feature is an `IModule` in `Simitone.Mods`; it reaches the game only through `ModContext` and the typed hooks
  (`VMHooks`, `UIHooks`). Need a new seam: add a typed hook to the game or FreeSO source.
- No reflection and no binary patching. Every `catch` rethrows or reports through `ModHost` (a test checks this).
- Windows are HTML pages shown by `PageHost` (a pausing page closes the non-pausing ones). Nothing else draws shapes.
- Switches: `Documents\Simitone\mods.ini` (`[modules] pie=off`). Log: `Documents\Simitone\mods.log`.
- Every requirement of `.specs/features/source-build-migration/spec.md` has a test tagged `[Trait("Req","ID")]` or
  `# Req: ID` (`Tools/Check-Traceability.ps1`). Progress and open items: `STATE.md` in that folder.

## Conversations at run time
Laya (a local classifier) is started by the game from `<game>/laya` on 127.0.0.1 when present
(`Tools/Package-Laya.ps1`); `SIMITONE_LAYA_URL`/`SIMITONE_LAYA_KEY` point at a running one. Without it the built-in
rules are used. No language model at play time; the lines are hand-written (`bank/lines`, `bank/Build-Bank.ps1`).

## Testing gotchas
- A dialog the VM waits on freezes everything: `simtool autodialog on N` (also keeps setting speed N: turn it `off` for
  pause or conversation tests).
- Lot 7 is the Newbies (on a pristine neighbourhood they walk off headless); VM day tests use house 5.
- Loading a lot again unpauses it. A fresh lot has the Live panel closed.
- `Program.Main` must not mention MonoGame types before `MonogameLinker.Link`.
- Real mouse input is not needed: simtool uses the pipe; screenshots use Windows Graphics Capture.
