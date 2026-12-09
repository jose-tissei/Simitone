# Parity: source build vs v0.8.12 release

Reference release: `the-sims-ci-release/app` (pristine v0.8.12). Rule (G2): upstream source behaviour wins unless it is worse.
Regenerate the file list with `pwsh Tools/build.ps1 -Reference <release>` → `out/parity-files.txt`.

## Files (T2, 2026-12-07)

| Item | Release | Source build | Decision |
|---|---|---|---|
| Runtime | .NET Framework exe `Simitone.Windows.exe` | self-contained .NET 9 `Simitone.exe` | Accept (by design) |
| MonoGame | 3.8.0 era, SharpDX DLLs under `Monogame/Windows` | 3.8.4 in `Monogame/Windows` + `WindowsGL`, SharpDX in root | Accept; `PublishMonoGameDLLs` target added, `OutputTests` guard it |
| Compiled shaders/fonts (`Content/DX/Effects/*.xnb`, `Content/*/Fonts/*.xnb`, `Content/iOS/*`) | built for old MonoGame | rebuilt for 3.8.4 | Accept; T6 screenshot tour checks rendering |
| `Content/3D/TEX_1.png` | FreeSO's copy | Simitone's copy (publish order differs from build) | Open → T6 compares visually |
| `Content/DX/Fonts/Fallbacks/thai.xnb` | present | only `Content/Fonts/Fallbacks/thai.xnb` | Open → only matters for Thai text; check in T6 |
| `Content/UI/hints/images/hint_city/help/moneytrio.png` | present | missing | Accept: The Sims Online hints, not used in TS1 |
| ~111 text content files | CRLF | LF/CRLF from git checkout | Accept (line endings only) |
| FreeSO online/archive content (`ArchiveCities`, `uigraphics/archive`, …) | absent | present | Accept (unused in TS1 mode) |
| macOS/Linux natives, `update.exe`, `FSO.Debug.exe`, Lidgren, OpenTK, SciLexer | present | absent | Accept (not used by the Windows .NET 9 build) |

## Startup smoke (T2)

Source build launches to the neighbourhood view with the user's existing config and Sims path (screenshot checked).

## Reference capture (T3, 2026-12-09)

Reference build: a copy of the played build (`the-sims-play`, merged-laya-and-ui + careers) with the SimTestHook input hook,
in `the-sims-refpp` (its bundled Laya folder renamed to `laya.off` to save memory). The player's installs are untouched.
`Tools/e2e/Tour.ps1` → `Tools/e2e/reference/reference.json` + local screenshots: neighbourhood, lot 7 Live/Buy/Build/Options,
pie on an object and on a Sim, save. 3 of 4 runs 10/10; 1 run crashed with `System.OutOfMemoryException` on the neighbourhood screen.

| Item | Release / played build | Source build | Decision |
|---|---|---|---|
| Process bitness | `Requires32Bit` (2 GB address space) | 64-bit | Accept (improvement); a candidate cause of past "stops working" reports, not proven |

Old e2e suite (`Run-E2E.ps1`) on the reference copy, same day: **not a usable baseline**.
- 10/10 pass: launch, lot display, saved mode, Ctrl+click chooser.
- 12 mode checks fail because the suite is stale: its click at (277, 970) now opens the needs panel, not the Options menu.
- AI conversations, anti-aliasing and lighting did not run: the PC ran out of commit memory ("paging file is too small")
  and the suite aborted. Its cleanup was skipped too (fixed); settings were restored from backup, the save was untouched.
- So the reference for parity is the tour. Conversations and render behaviour get their baseline from the per-module e2e files.

## Behaviour (T6)

_Filled by the T6 parity run._
