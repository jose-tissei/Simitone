# New objects from a folder

**Status**: Phase 1 and step 2 done · **Created**: 2026-12-12 · **Scope size**: Large

## Problem

The seasons work (`.specs/features/seasons`) stops at objects: the weather station, snowmen and the two spells need new
objects in the catalog. The Four Seasons mod brings them as binary deltas against the game's files plus its own `.iff`.
Simitone needs a way to take objects that are not in the game's archives, without touching the game install (Program Files
needs admin) and without patching.

## What the engine already does (found by reading `tso.content`)

- `Content.Init` lists every file under the Sims folder (`TS1AllFiles`). `TS1Provider` serves `.iff` files from
  `Downloads/` next to the archives, and `TS1ObjectProvider.Init` reads every `OBJD` in them into the object table
  (`Entries`) and the buy/build catalog (from `FunctionFlags` / `BuildModeType`, price, sorts).
- So an object file dropped in the game's own `Downloads/` already works. The gaps are only that this folder is in the
  install, and that nothing says what happens on a clash.

## Phase 1 requirements (done)

| ID | Requirement |
|---|---|
| OBJ-01 | WHEN a `.iff` object file is in `Documents\Simitone\Objects` (any subfolder) THEN its objects SHALL be in the buy catalog by their own flags, price and name, and can be created in a lot, exactly like objects from the game's `Downloads`. With no such folder or files, nothing changes. |
| OBJ-03 | A mod object whose GUID is already a game object's SHALL be skipped (and logged); the game's object stays. Mod files are read after the game's. |

How: `Content.ModObjectsDir` (a static the app sets at start) is scanned after the game folder; its files are listed as
`Downloads/SimitoneObjects/<relative path>`, and `Content.TS1Path` turns those names back into real paths in
`FileProvider`. `TS1ObjectProvider` treats them as stand-alone files and sorts them after the game's. Test: the VM
fixture writes two tiny object files (made with FSO's own IFF writer) and checks the catalog, creating the object, and
that a clash with the TV is skipped.

## Step 2 result: real object files from Four Seasons (tried locally, nothing committed)

The five `.iff` files of the mod were put in the folder (VM test fixture: `SIMITONE_EXTRA_OBJECTS=<folder>` copies the
`.iff` files of a folder into the mod objects folder). All five are read and can be created in a lot, with no change
to the engine:

| File | What it is |
|---|---|
| `TS1WeatherStation.iff` | A real buyable object: 176 graphics, price §10000, 240 BHAVs, a pie menu of 44 entries (rain, thunderstorm, snow, magic rain, hail, blizzard, fog and magic fog each with strengths and "Turn off"; "Seasons/Spring..Winter"; "Days of the week/Monday..Sunday"; "Check qualifications"). It is not in the buy catalog: its flags are 0, the mod hands it out as a reward. |
| `TS1AutomaticWeatherController.iff` | Invisible controller ("Weather station" SimType, 172 BHAVs); created fine, but running it raises "SimAntics Exception ... suppressed" dialogs: it calls things only the mod's hooks provide. |
| `TS1RainReactionRelay.iff`, `TS1WinterClothingToken.iff`, `TS1DryingPuddleMarker.iff` | Invisible logic objects (BHAVs only, no graphics). Created fine. |

Placed in house 5, the station shows all 44 entries; every one fails its test tree except "Check qualifications", which
passes (that is the reward check, and the others need what it grants). Running that entry for 1500 ticks raised no
dialog. So loading and showing real objects works; making them do something needs the mod's side of the interface
(the controller object and its flags), which is what the Seasons module is replacing. Two ways on:
 (a) drive the station's own BHAVs from the Seasons module (set the globals/attributes its tests read), or
 (b) build our own station with the object kit (step 3) and keep the mod's art out of it.
(a) uses the mod's files at run time on the user's PC only; (b) is what could be committed.

## What is still missing (the real work)

An object is more than an `OBJD`: it needs sprites (`SPR2`/`DGRP`), strings (`STR#`, `CTSS`), behaviour (`BHAV` trees,
`TTAB`/`TTAs` for the pie menu) and often globals it expects the engine to patch. Nothing here can author those yet.

| Step | What | Needs |
|---|---|---|
| 2 | Check a real object file end to end: the small ones from Four Seasons (`TS1DryingPuddleMarker.iff` 740 bytes, `TS1WinterClothingToken.iff`, `TS1RainReactionRelay.iff`) in the folder, bought and placed, to learn which chunks the engine needs | the local files in `.local/` (never committed) |
| 3 | An object kit: a small tool, in code, that builds an `IffFile` for a simple object from a description (name, price, sprite from a png, one interaction that runs an existing BHAV or a mod routine) | FSO's IFF writer, a way for a BHAV to call into a mod |
| 4 | Make the weather station with it: shows the forecast when clicked; reward at 10 Logic + 10 Mechanical | steps 2 and 3, a typed hook for "mod routine called from a BHAV" |
| 5 | Snowmen, then the two spells | step 3 |

The Four Seasons objects themselves cannot be used as shipped: their behaviour is written against the mod's own hooks and
patched globals (`.local` only, not committed, licence unstated).
