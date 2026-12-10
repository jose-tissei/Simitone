# Simitone (fork) — How it works

*Generated 2026-11-21, updated 2026-12-10. Diagrams: `diagrams/` (PNG), `src/` (editable sources). `architecture.pdf` is the 2026-11-21 snapshot, from before the game was built from source.*

## What is this app?

It lets you play your own copy of The Sims 1 in a modern program. The original game looks and behaves badly on today's computers (tiny window, odd buttons, no widescreen). Simitone replaces the game's "front end" with a new one that works at any resolution, keeps the original game's rules, characters and objects, and can show the world in 3D. You still need your own Sims 1 files on disk; Simitone only reads them.

This repository is a **fork** (our own copy) of Simitone with extra features we built into it: a new pie menu, an Options page and AI conversations, plus automated tests for them.

**Built with:** C# on .NET (the platform the code runs on), MonoGame (a toolkit for drawing graphics and handling input), and FreeSO (an open-source project from the same author whose engine Simitone reuses). The game itself runs on Windows.

## The big picture

![System overview](diagrams/01-system-overview.png)

**What you're looking at:** You play through *Simitone.Client*, the part with the screens, menus and buttons. *Simitone.Windows* is just the ignition key that starts it. Everything the game needs to know (what a fridge does, what a house looks like, what a sound is) comes from the *FreeSO engine libraries*, which read your Sims 1 install on disk. Your settings and saved neighborhoods go to a `Simitone` folder in your Documents. Nothing here uses the internet while you play. The *mod layer* is our addition: modules in `Simitone.Mods` that the game calls at fixed points.

## House tour — what each folder is for

![Module map](diagrams/02-module-map.png)

- **`Client/Simitone/Simitone.Windows/`** — the ignition. It works out where The Sims is installed and starts everything (`Program.cs`, `GameLocator/`).
- **`Client/Simitone/Simitone.Client/`** — the dashboard and the rooms you walk through: the loading screen, create-a-Sim screen and the lot screen (`UI/Screens/`), plus every panel and button (`UI/Panels/`, `UI/Controls/`).
- **`FreeSO/TSOClient/tso.simantics/`** — the brain. Every Sims object carries a tiny program ("when a Sim uses me, do this"); this folder runs them.
- **`FreeSO/TSOClient/tso.world/`** — the stage crew. It draws the lot, walls, floors, objects and weather, either as flat pictures or 3D models.
- **`FreeSO/TSOClient/tso.content/`** — the librarian. It fetches objects, neighborhoods and sounds out of the original game's files.
- **`FreeSO/TSOClient/tso.files/`** — the translator. It understands the original game's file formats (IFF, FAR and others).
- **`FreeSO/TSOClient/tso.vitaboy.*`** — the wardrobe department. The 3D people and their clothes.
- **`FreeSO/TSOClient/tso.sound/`** and **`FSO.UI/`** — the sound booth, and the shared buttons and dialog boxes.
- **`FreeSO/TSOClient/FSO.IDE/`** — "Volcanic", a workshop for editing game objects.
- **`FreeSO/TSOClient/FSO.Server*`** — the online servers of FreeSO. Simitone doesn't use them (its projects don't reference them).
- **`Client/Simitone/Simitone.Mods/`** — our features, one module each.
- **`Tools/`** — our workshop: the build and test scripts and a screenshot-and-clicking helper.

Note: on disk the folders are named `tso.*`, but they build into blocks called `FSO.*`. For example `tso.world` builds `FSO.LotView`.

## Following one action through the app

![Data flow](diagrams/03-data-flow.png)

**What you're looking at:** (1) You start the game. (2) It asks the "game locator" where The Sims 1 lives, checking the Windows registry and falling back to the usual `Program Files (x86)\Maxis\The Sims`. (3) It loads objects, neighborhoods and sounds from that folder. (4) You pick a house and press *Enter Lot*. (5) The game builds that house and its people inside the rules engine, and the stage crew draws it. (6) From then on, every frame, each object runs its little program and the picture is refreshed. Steps 3 and 4 are inferred from the class names rather than traced line by line.

## What the app remembers (the data)

![ERD](diagrams/04-erd.png)

**What you're looking at:** There is no database. The "tables" are the pieces stored in the original game's files. A *neighborhood* contains *houses*; a house is lived in by a *family* made of *Sims*, and is furnished with *placed objects*. Every placed object is a copy of an *object kind*, which has a *behavior* (what it does) and a *draw group* (how it looks), made of *sprites*, the original flat pictures. Simitone adds an optional *mesh*, a 3D version. These relationships are inferred from the file-format names in `FSO.Files`, not read from a schema.

## How our changes get into the game

```mermaid
flowchart LR
  SRC["Source<br/>Simitone + FreeSO fork"] -->|Tools/build.ps1| APP["out/game/Simitone.exe"]
  MODS["Simitone.Mods<br/>modules"] -->|typed hooks| SRC
  TEST["Tools/test.ps1<br/>quick, vm, e2e, soak"] -->|checks| APP
```

We build the whole game from source. The game and the engine raise typed events at fixed points (a Sim is about to do a social, the player opens a pie menu, the Options button is pressed) and each feature is a module that listens. If a module fails it is switched off and the game carries on.

## Where to look when…

| You want to… | Go to |
|---|---|
| Change what a menu button looks like or does | `Client/Simitone/Simitone.Client/UI/Panels/` (the Options buttons are in `UIMainPanel.cs`) |
| Change what happens when you click a lot | `Client/Simitone/Simitone.Client/UI/Panels/UILotControl.cs` |
| Change how the game saves | `Client/Simitone/Simitone.Client/UI/Screens/TS1GameScreen.cs` (`Save()`) |
| Change the starting window size or settings | `config.ini` in `Documents\Simitone`, read by `FreeSO/TSOClient/FSO.UI/GlobalSettings.cs` |
| Change the pie menu, Options page or conversations | `Client/Simitone/Simitone.Mods/` |
| Change how a window looks | `Tools/HtmlUi/ui/` |
| Understand how a Sims object behaves | `FreeSO/TSOClient/tso.simantics/` |
| Fix "game can't find The Sims" | `Client/Simitone/Simitone.Windows/GameLocator/WindowsLocator.cs` |
| Run the checks | `Tools/test.ps1 -Level quick`, `vm`, `e2e` or `soak` |

## Things to be careful with

- **Older installs** made with the retired patchers may still exist on a PC; they are not built from this code.
- **The end-to-end tests use fixed click positions** for a 1920×1080 window, so they break if the layout changes.
- **Your saves** live in `Documents\Simitone\UserData`. Back them up before experimenting with anything that touches saving.
- **Parts of the repo were not examined:** `FreeSO/Other`, `FreeSO/Charvatia`, `FreeSO/Documentation`, `FSOInstaller`, and the FreeSO server projects. They are not part of the Simitone game path as far as the project references show.

## Words used in this codebase

- **Lot** — one plot of land with its house and objects.
- **IFF / FAR** — the original game's container file formats (objects, houses, graphics).
- **Sprite** — a flat, pre-drawn picture of an object, the original look of The Sims 1.
- **Mesh** — a 3D model. Simitone builds one from each sprite unless a hand-made one exists.
- **Hybrid mode** — drawing some objects as sprites and some as meshes in the same scene.
- **Hook / module** — a point where the game calls out / the feature that listens there.
- **SimAntics (VM)** — the rules engine that runs each object's behavior.
- **Volcanic** — the built-in editor for game objects.

---

*To give any AI coding agent instant understanding of this project, paste `AI-CONTEXT.md` (same folder) at the start of a session.*

## AI conversations

Before a social plays, the player picks one of three lines; the other Sim's reaction depends on their character; both lines show as balloons. A small local program (**Laya**, started by the game) labels the other Sim's temperament and may move the game's own result by at most one step. The lines are written by hand (`Client/Simitone/Simitone.Conversations/bank/lines`). Sims also chat and pass on news by themselves. Each part has a switch in the Options page. The rules the game uses for relationships: `RELATIONSHIPS.md`.
