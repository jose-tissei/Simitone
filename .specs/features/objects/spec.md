# New objects from a folder

**Status**: Phase 1 done (steps 2 to 5b), Phase 2 (SimReMods pack) started · **Created**: 2026-12-12 · **Scope size**: Large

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

## Step 3: the object kit (done)

`Simitone.Mods/Objects/ObjectKit.cs` builds the bytes of an object file from an `ObjectSpec` (GUID, name, price, a picture as
RGBA, a placement, and a list of interactions). No art tool and no FSO internals needed by the mod author.

| ID | Requirement |
|---|---|
| OBJ-04 | WHEN a mod builds an object with `ObjectKit` and drops the bytes in `Documents\Simitone\Objects` THEN it SHALL be placeable, SHALL show each interaction in its pie menu, and picking one SHALL run the C# routine the module registered for it, with the Sim as caller and the object as callee. |

How it works:
- The file is an ordinary TS1 object: `OBJD`, `PALT`, `SPR2` (three zooms, one frame each, written by our own small encoder
  because the engine's sprite writer needs a decoded palette), `DGRP` (4 directions x 3 zooms), `TTAB` + `TTAs` (the menu),
  one `BHAV` per interaction, and an Init `BHAV` that sets the object's placement flags and "allowed heights".
- Each interaction's `BHAV` is a single call to routine number 4000..4095 (`ModRoutines`). Nobody defines those numbers;
  the host's `SubroutineSkipped` hook sees the call before the engine looks it up, runs the handler registered with
  `ModHooks.Routine(number, frame => ...)` and ends the call as true. No reflection, no patching.
- Found the hard way: a new object is unplaceable until its Init sets placement flags (`NotAllowedOnTerrain`, then
  `CantPlaceOnSlope`) and allowed heights (`HeightNotAllowed`). The kit does that, default floor + lawn + slope.

Tests: `ObjectKitTests` (read the file back: object, menu strings, one BHAV per interaction, the picture pixel for pixel at
every zoom, refusal of a bad description, a picture with more than 255 colours) and `ObjectKitVmTests` (place it in a lot,
see "Look" and "Poke", queue "Poke", the right routine runs once).

Still to do: a routine cannot answer false (the call always ends true); graphics are one flat sprite (no z depth or shadow);
the kit objects have no autonomy (nothing makes Sims use them by themselves). Step 4, the weather station, is next.

## Step 4: the weather station (done, first version)

`Seasons/WeatherStation.cs`: a buyable object (§250, decorative) made with the kit, no file of the Four Seasons mod.
At start the app writes `simitone-weather-station.iff` into `Documents\Simitone\Objects` (before the content loads), so it
shows in the buy catalog. Its pie menu has "Forecast: today" and "Forecast: tomorrow"; each runs a module routine that
shows the home's forecast in a message box (`Notice`), the same text as the Options page (`ForecastText`).

| ID | Requirement |
|---|---|
| OBJ-05 | The weather station SHALL be in the buy catalog and, when a Sim picks a forecast entry, SHALL show that day's forecast (four parts of the day, as on the Options page), or say there is none when seasons are off. |

Test: `WeatherStationTests` (catalog entry; both entries queued and answered with the right text).

Seen in the real game (`simtool put 5E570100 <sim>`, a new test-hook verb that puts an object next to a Sim): the object
stands on the lawn as a post with a white dome and a blue band. Things learned from looking:
- In a DGRP, zoom 3 is the near view, so frame 0 (the biggest) belongs to zoom 3 and the quarter-size frame to zoom 1.
  The first version had it the other way round and showed a 12 px speck.
- The game's own sprites have z between about 120 and 210; the kit uses 150 flat.

Not done: the reward at 10 Logic + 10 Mechanical (the station is simply for sale), and the station does not change the
weather (the Four Seasons one does; here the forecast is the calendar's, so there is nothing to set).

## Step 5a: the snowman (done)

`Seasons/Snowman.cs`, written to `Documents\Simitone\Objects` at start like the station. Free (§0), three white balls.
"Admire" raises the Sim's Fun by 20, "Knock down" removes it, and a snowman melts (is removed, logged) when the lot's snow
cover (`WeatherModule.Snow`) falls below 2 %, checked every 150 ticks.

| ID | Requirement |
|---|---|
| OBJ-06 | A snowman SHALL melt when the lot has no snow, SHALL stay while snow lies, "Admire" SHALL raise a Sim's Fun, and "Knock down" SHALL remove it. |

Not done: Sims do not build snowmen themselves (it is bought like any object).

## Step 5b: the weather stone (done)

`Seasons/WeatherStone.cs`, §400. The two Four Seasons spells in a simpler form: no wand charger or ingredients. "Call magic mist" and "Call magic rain" make `WeatherModule.Cast` set fog or rain over the lot for three Sim hours (`SpellTicks`, 30 ticks a Sim minute); the forecast comes back afterwards.

| ID | Requirement |
|---|---|
| OBJ-07 | "Call magic mist" SHALL make the lot foggy and "Call magic rain" rainy for three Sim hours, after which the forecast SHALL return. |

The magic shows: the mist turns a rosy violet, the rain falls in drops of six colours and a faint violet tint lies over the lot, easing in and out (`Sky/MagicLook.cs`).

Not done: rainbow puddles, the ability crystals, natural magical weather in Magic Town.

## Phase 2: the SimReMods Seasons pack (started)

The Sims: Seasons of SimReMods ships 257 real object files (`ExpansionPack8.far`: furniture, appliances, vendors, cars,
holiday items), careers, clothes and animations, plus a mod loader DLL. The files live in `.local/seasons/simseasons`
(never committed). The DLLs cannot be ported; the objects are ordinary TS1 files and load through OBJ-01.

What they need to start (found by reading their `Init` trees):
- Every Init first calls a local BHAV "..ons_ok" that tests `Global[20] FlagSet 9`. Global 20 is the game edition (which
  expansions run); the engine set it to 255. `IsFlagSet n` tests `1 << (n-1)`, so flag 9 is 0x100. Without it the Init
  returns at once, leaving the placement flags 0 and the object unplaceable ("not allowed on floor / terrain").
- The pack's `Global.iff` changes six BHAVs (497, 498, 502, 504, 505, 506) and adds six (520 to 525) next to the game's global.

| ID | Requirement |
|---|---|
| OBJ-08 | WHEN `VM.ExtraGameEdition` has bits set THEN a lot's game edition global (20) SHALL carry them on top of the game's 255, however the lot was started (new, saved state or TS1 activator). The app sets 0x100 when `Documents\Simitone\Overrides\Global.iff` exists. |

Also: chunks of `Documents\Simitone\Overrides\Global.iff` replace or add to the game's global (same type and id) when it loads
(`WorldGlobalProvider.ApplyOverride`); nothing in the install changes.

Seen in the real game (257 files in `Documents\Simitone\Objects\seasons-test`, the pack's `Global.iff` in Overrides): 149 of
the 257 can be placed on the floor of a room or the lawn (beds, sofas, tables, kitchen, vendors, cars...). The rest: wall
objects need a wall, counter-top ones a counter, and about 70 stay unplaceable (outdoor items such as the apple tree,
birdbath, sled, snow items, the Seasons controller and test pages) because their Init depends on the pack's own DLL.
Pie menus and behaviour of these objects are not yet checked.
