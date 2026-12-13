# Seasons Specification

**Status**: Phase 1 in progress · **Created**: 2026-12-11 · **Scope size**: Large

## Problem Statement

The Sims 1 has no seasons, weather or weekends. Two fan-made mods add them for the Legacy Collection:
*The Sims 1 Four Seasons* (TS1-Mod-Studio, beta 2) and *The Sims Seasons* (SimReMods, an expansion). Neither states a
licence. Their code cannot run here: it is injected into `sims.exe` (one build per exe hash), draws weather in a separate
overlay window and changes game data by binary patches against the original `.far` files. Simitone is a different engine,
so the features are rebuilt as Simitone modules, using the mods as the feature reference. Their files stay in `.local/`
(gitignored) and are never committed.

## Phases

| Phase | What | Needs |
|---|---|---|
| 1 | Calendar (weekday, season, season length), forecast, Options switch, kept per household | VM clock, mods.ini, `seasons.json` |
| 1b | Weekends off for school and work | reading the carpool/school-bus scripts |
| 2 | Weather drawn in the 2D world (rain, snow, fog, thunder), snow on lawns and roofs | a world render seam |
| 3 | Effects on Sims: wet, ill, shelter, winter clothes, puddles | VM hooks |
| 4 | Weather station, snowmen, two spells | objects |
| 5 | The SimReMods expansion: objects, careers, holidays | its data |

Out of scope: 3D modes; the Complete Collection's exe; the mods' installers and overlay apps.

## Phase 1 requirements

| ID | Requirement |
|---|---|
| SEAS-01 | WHEN a household's lot is first seen THEN its calendar SHALL start on a Monday in spring, day 1, and the weekday and season SHALL follow the game's own days from then on. |
| SEAS-02 | A season SHALL last 7, 14 or 28 game days (the player's choice); changing it SHALL keep the current season and clamp the day. Four seasons make a year. |
| SEAS-03 | WHEN the household is saved and the game restarted THEN the calendar and its weather seed SHALL be the same (`Documents\Simitone\seasons.json`, one entry per house). |
| SEAS-04 | The forecast for a day part (night, morning, afternoon, evening) SHALL be the same every time it is asked, and tomorrow's SHALL not change when today passes. |
| SEAS-05 | Snow and blizzards SHALL only be forecast at or below 1 °C; each season SHALL have its own mix of weather and temperature. |
| SEAS-06 | The module SHALL be a switch on the Options page and in mods.ini (`seasons=off`); off, it SHALL do nothing and write nothing. |
| SEAS-07 | Different houses SHALL keep separate calendars. |

## Phase 1b requirements (weekends off)

| ID | Requirement |
|---|---|
| SEAS-08 | WHEN it is Saturday or Sunday in the household's calendar THEN no carpool and no school bus SHALL come and nobody SHALL be warned, fired or marked absent for it; on other days they come as the game has them; with "Weekends off" switched off, every day is as in the game. |

How: the street portal object ("Portal - Car", GUID 865A6812) sends both from its `process` routine. A new engine hook,
`VMHooks.SubroutineSkipped`, lets a module skip routines of one object; on weekends the Seasons module skips
`warn/fire people who miss work` (4126), `process warnings car pools` (4125), `check for school bus schedule` (4115),
`lower all kids grades` (4117), `set car type` (4107) and `Create Car` (4106). Not done: Sims on a night shift that spans
the weekend boundary are treated by the clock like anyone else.

## Phase 3 requirements (effects on Sims)

| ID | Requirement |
|---|---|
| SEAS-10 | WHEN a Sim is outdoors in rain, storm, hail, snow, blizzard or fog THEN they SHALL get wet; indoors they dry. A soaked Sim (and one outdoors in freezing air, and an ill one) SHALL lose comfort; soaked to the skin below 12 °C they SHALL fall ill for a while and lose energy. Only motives change. A switch ("Weather affects Sims", `seasons.effects`) turns it off. |

Not yet: shelter seeking, winter outfits, puddles (need art or new interactions).

Later phases get their requirement IDs when they are designed.

## Reference notes (Four Seasons beta 2, from its README)

Seven-day seasons by default, 14 or 28 optional. Mon–Sun week, weekends off for school and work. Forecast panel: today's
weekday, season, temperature, weather; tomorrow in four parts. Weather: rain, thunderstorms, hail, snow, blizzards, fog.
Snow melts as it warms. Winter outfits below freezing. Weather station is a reward at 10 Logic + 10 Mechanical.

## Phase 2 requirements (the weather over the lot)

| ID | Requirement |
|---|---|
| SEAS-09 | The weather of the forecast SHALL be drawn over the lot, above the world and below the panels, taking no clicks: rain falls fast and leans with the wind, hail faster, snow drifts, fog thickens towards the ground, a storm flashes, and the day darkens; a change of weather SHALL fade. A switch on the Options page ("Show weather") and `weather=off` in mods.ini turn it off. |

Built in `Simitone.Mods/Sky`: `WeatherSim` (pure: what falls, how dark and foggy, when it flashes), `WeatherLayer` (the
drawing, a screen element put before the panels on entering a lot) and `WeatherModule`. `-testhook -weather<kind>`
(for example `-weatherrain`) forces a weather, so e2e can look at each. Not yet: snow lying on the ground, wet Sims
(phase 3), sound.

## Phase 4 (what was done, and what was not)

The weather station, snowmen and the two spells are objects. The mod ships them as binary deltas against the original
game files plus its own `.iff` (a 3 MB weather station for the Legacy build); Simitone has no way to add an object to the
catalog from a mod yet, and the mod's files cannot be committed. So phase 4 is cut down to its purpose, seeing the
forecast: the Seasons row of the Options page now shows today's and tomorrow's weather in four parts of the day. The
Options dialog is taller to fit. Objects (station, snowmen, spells) wait for a way to add objects.

## Phase 4b requirements (snow on the lawn)

| ID | Requirement |
|---|---|
| SEAS-11 | WHEN it snows (or blizzards) at or below 1 °C THEN snow SHALL build up on the lawn (about a minute of game time of snow to cover it, half that in a blizzard), stay while it freezes, and melt when warmer than 0 °C, three times as fast in rain. The lawn is drawn mixed towards white by that amount, through `TerrainComponent.SnowCover` in the FreeSO submodule. |

The snow is kept per house in `seasons.json` and is there again when the lot loads.

Not done: snow on roofs, paths and objects (roofs and objects are textured; the shader multiplies, so it cannot whiten them without new art); sound.

## Phase 3b: the weather must never trap a Sim (SEAS-12)

Found when the user could not leave Magic Town: the effects of phase 3 hit everyone on the lot (visitors, neighbours, the
folk of Magic Town) and on every kind of lot, and an ill Sim lost energy without end, so a Sim with no bed could pass out
again and again and stop answering (pie menu, Hole in the Ground).

| ID | Requirement |
|---|---|
| SEAS-12 | The weather effects SHALL touch only the members of the player's household, and only on home lots (not Downtown 21-31, Vacation 40-49, Studio Town 81-90, Magic Town 90-99). They SHALL never lower Energy below 25 or Comfort below -60. |

## Phase 3c: the sound of the weather (SEAS-13)

`Sky/WeatherSound.cs`: looping beds for rain, storms and wind that fade in and out, quieter when the Sim in control is indoors, and a chime when a spell is cast. Free CC0 sounds embedded in the mod (`Sounds/CREDITS.md`). Switched off in the Options ("Weather sound") or when the machine has no audio.

| ID | Requirement |
|---|---|
| SEAS-13 | A clear sky SHALL be silent, a lightning flash SHALL be followed by thunder after a moment (softer indoors); rain, storm, snow and blizzard SHALL each be heard (a storm louder than rain, a blizzard louder than snow), and quieter indoors than outdoors. |

A thunder clap follows each lightning flash after 0.4 to 2.5 seconds (softer indoors). The storm bed is the steady rain of the same recording; the clap is cut from its loud part.

Not done: hail, footsteps in snow, night crickets.
