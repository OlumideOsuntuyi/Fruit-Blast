# Fruit Blast

A juicy match-3 puzzle game for mobile, built in Unity 6 (URP). Swap fruit, build striped
fruit, bombs and colour bombs, and clear 1000 levels of ice, chains, jam, crates, stone,
juice stains, rivers, conveyors and shifting gravity, across four animated worlds.

<p align="center">
  <img src="Docs/Marketing/01_worlds.png" width="19%">
  <img src="Docs/Marketing/02_combos.png" width="19%">
  <img src="Docs/Marketing/03_obstacles.png" width="19%">
  <img src="Docs/Marketing/05_sunset.png" width="19%">
  <img src="Docs/Marketing/06_clouds.png" width="19%">
</p>

- **How to play, every rule, piece and mode:** [Docs/GAMEPLAY.md](Docs/GAMEPLAY.md)
- **Art, effects and tools reference:** [Assets/Content/FruitArt/README.md](Assets/Content/FruitArt/README.md)
- **Marketing screenshots (1080 × 1920):** [Docs/Marketing](Docs/Marketing) (captioned store images, plus raw captures in `raw/`)
- **Older integration notes:** [Docs/INTEGRATION_NOTES.md](Docs/INTEGRATION_NOTES.md)
- **Farm UI, farm friends, audio cues and the board reset:** [Docs/FARM_UI.md](Docs/FARM_UI.md)
- **Audio cue list (where to place clips):** [Docs/AUDIO_CUES.md](Docs/AUDIO_CUES.md)
- **Match-3 UI and flow research:** [Docs/Research/MATCH3_UI_RESEARCH.md](Docs/Research/MATCH3_UI_RESEARCH.md)
- **New gameplay ideas and pacing plan:** [Docs/GAMEPLAY_IDEAS.md](Docs/GAMEPLAY_IDEAS.md)

---

## Features

| | |
|---|---|
| **Fruit pieces** | Blueberry, cucumber, orange, grapes, apple and pineapple, each with striped (horizontal and vertical), wrapped-bomb, fish, target and frozen variants, plus a sprinkled colour bomb. |
| **Specials and combos** | Lines of 4 make striped fruit, 2×2 squares make bombs, lines of 5 make colour bombs; any two specials swapped together fire at once. |
| **Board tiles** | Honey, crates, stone and spreading jam (blockers), ice and chains (overlays), juice stains (floor), streams that carry fruit or wash it off the board, per-cell gravity with spawners, holes in any shape. |
| **Modes** | Collect, Score, Thaw, Unchain, Clean, Demolish, Freedom and Liquid (juice that flows into cleared cells). |
| **1000 levels** | Designed and play-tested by the procedural Level Agent: mechanics arrive one at a time, then mix; every level's moves are tuned against a difficulty curve. |
| **Four animated worlds** | Sunny Farm, Tropical Beach, Fruit Orchard, Sunset Bay: swaying trees and grass, drifting clouds, a turning windmill, rolling surf, a lighthouse beam, lanterns, fireflies. |
| **Cloud loading screen** | Clouds sweep in, cover the screen with the title, hopping fruit, a tip and a progress bar, then part as the board pops in. |
| **Game feel** | Squash-and-stretch fruit, arced swaps, bouncy landings, idle hops, hints, juice pops, line blasts, shockwaves, colour-bomb lightning, combo words, HUD flourishes. Everything is budgeted for mobile. |
| **Tools** | **Board Creator** (paint and tune levels, simulate, playtest) and **Level Agent** (generate and tune whole level packs in seconds). |

---

## Requirements

- **Unity 6000.6.0f1** (the project version) with the **Universal Render Pipeline** (17.6).
- Packages from `Packages/manifest.json`: TextMeshPro / uGUI, Addressables, the 2D feature
  set, `com.coffee.ui-effect` and `com.tlabaltoh.sdf-ui-toolkit` (both from Git), and
  `com.arkplay.avatars` (the ArkPlay avatar SDK, installed from a local tarball: `npm run unity:pack` in
  the ArkPlay repository writes it to `dist/unity/`).
- **Target:** Android (touch), with mouse input in the editor. ASTC texture compression.
- To regenerate the art: Python 3.9+ with `numpy scipy opencv-python pillow` (see *Content pipeline*).

## Getting started

1. Open the project in Unity 6000.6.0f1 and open `Assets/Main.unity`.
2. Press **Play**. The farm map shows the 1000 levels from `Assets/Resources/Levels/FruitLevels.json`, one
   20-level area at a time (arrows or a sideways swipe change area). See [Docs/FARM_UI.md](Docs/FARM_UI.md).
3. To edit a level: **FruitBlast ▸ Board Creator**, pick it in the list, paint, then **▶ Playtest**.
4. To regenerate the pack: **FruitBlast ▸ Level Agent ▸ Generate 1000 levels ▸ Write to level pack**.

Nothing needs wiring in the scene. The new runtime systems add themselves when the game starts:
`FruitFX` (effects), `FruitBackdrop` (worlds), `CloudLoadingScreen`, `BoardFeedback` and
`BoardTilesView` (added to the `MatchBoard`), and a `LevelModeRunner` if the scene has none.

---

## Project layout

```
Assets/
  Main.unity                         the game
  Resources/
    Levels/FruitLevels.json          the level pack (1000 levels, one per line)
    TileArt/                         blocker / ice / chain / stain / marker atlas, stream water + shader
    Backdrops/                       one atlas per world, clouds, sky and sway shaders
    FruitFXSettings.asset            effect quality, budgets, juice colours, combo words
  Content/FruitArt/                  fruit pieces + effect atlases, art & tools reference (README.md)
  Scripts/
    Gameplay/
      Match/                         MatchBoard (flow, input, pops), GameBoard (matching, specials), Slot, GameData
      Level/                         LevelInfo, LevelGroup, BoardInfo, ObjectiveTracker, LevelModeRunner
        Tiles/                       tile model, gravity resolver, streams & jam, tile art, tile layer, level pack
      Interaction/                   BoardFeedback: press/select/hint/intro/nudge animation
      Backdrops/                     FruitBackdrop (worlds), CloudLoadingScreen
      CellSlotItem.cs                the fruit view: movement, juice animation, overlays, pops
      Liquid/, Player/, UX/, ...     existing systems (liquid, player data, menus, loading screen)
    VFX/FruitFX/                     batched effects, combo text, HUD effects
    LostOasisTextEffector/, LostOasisSpriteEffector/
    Editor/
      Levels/                        Board Creator, Level Agent window, board painter, older level tools
        Agent/                       SimBoard (headless engine), LevelGenerator, LevelAgent (bot + tuning)
      FruitArt/                      art installer, effect preview
Tools/FruitArtGenerator/             Python generators for every sprite and atlas
Docs/                                gameplay guide, marketing images, older notes
```

---

## How the game fits together

**Match engine.** `MatchBoard` owns the flow: input (swipe, or tap then tap a neighbour), swap
validation, cascades, scoring, the end-of-move effects and the end game. `GameBoard` finds
matches and special shapes (a port of the original rules). `GravityResolver` refills with
per-cell gravity: straight falls, spawns at spawner cells, and diagonal slides under blockers.
After a move settles, `TurnEffects` advances streams and spreads jam.

**Levels.** `LevelInfo` holds a level's mode, goal, moves, colours, gravity, backdrop and its own
board (`BoardInfo`, one `Column` per cell). `LevelGroup` loads `Resources/Levels/FruitLevels.json`
(`LevelPack`: 8 hex characters per cell) in play mode, and falls back to the older `levels.bin` if
the pack is missing. Every new field defaults to "nothing", so older boards play exactly as before.

**Objectives.** `ObjectiveTracker` counts progress for every mode (pieces, score, locks released,
cells filled, ice, chains, stains, blockers, including jam that spreads in Demolish).
`GameEvents` broadcasts pops, cascades, tile hits, streams and game over to the UI and effects.

**Presentation.** `CellSlotItem` animates each fruit through a "juice" transform (squash,
arcs, landings, hops) and draws its ice or chain overlay. `BoardTilesView` draws stains, stream
water and direction markers under and around the fruit. `FruitFX` draws all board effects through
two batched meshes. `FruitBackdrop` draws the world behind the board through the main camera.
`CloudLoadingScreen` re-skins `LostOasis.LoadingScreen`.

---

## Tools

| Menu | What it does |
|---|---|
| **FruitBlast ▸ Board Creator** | Edit any level in the pack: paint holes, blockers (with hit points), ice, chains, stains, streams (drag a path), gravity, spawners and preset fruit, with mirror symmetry and undo. Set mode, goal, moves, colours, gravity and backdrop. Let the agent *Simulate* it, *Tune moves* for a target win rate, or propose an *Agent design*. **▶ Playtest** starts the level in play mode. |
| **FruitBlast ▸ Level Agent** | Generate and tune a run of levels on worker threads, compare the result with the difficulty curve, and write them into the pack (whole pack, or a range). |
| **FruitBlast ▸ Level Designer / Board Template Maker** | The earlier level-set and `.board` template tools (still work for legacy boards). |
| **Tools ▸ Fruit Blast ▸ Art** | Apply or restore the fruit art on the `MatchItem` assets. |
| **Tools ▸ Fruit Blast ▸ FX / UI FX** | Effect preview and one-click UI polish components. |

### The Level Agent (procedural levels)

Levels are generated in code, not written one by one. For each level number the generator
combines a mode, a board shape (16 mirror-symmetric shapes), the mechanics unlocked so far
(honey, crates, stone, jam, ice, chains, stains, rivers, conveyors, gravity variants) under a
feature budget that grows with the level, goals and targets, colour count, gravity and backdrop.
A headless copy of the engine (`SimBoard`) then plays each level 32 times with a bot that scores
every legal swap. The move count is set so the bot wins as often as the difficulty curve asks.
Too-hard levels are redesigned lighter and too-easy ones heavier. 1000 levels take about 15
seconds, and the same seed rebuilds the same pack. Command line:

```
Unity -batchmode -quit -projectPath . -executeMethod FruitBlast.EditorTools.Agent.LevelAgentBatch.Generate -levelCount 1000
```

It writes the pack and `Logs/LevelAgentReport.csv` (level, mode, size, moves, score target,
the bot's win rate, the target, redesigns, label).

---

## Content pipeline

All art is generated by Python scripts in `Tools/FruitArtGenerator` (signed-distance shapes, soft
3D shading, supersampled anti-aliasing), exported as atlases with stable GUIDs and sprite IDs:

```
cd Tools/FruitArtGenerator
python build_all.py         # fruit pieces + effect sprites
python build_tiles.py       # board tiles + stream water
python build_backdrops.py   # the four worlds + clouds
```

Details of every atlas, effect and shader: [Assets/Content/FruitArt/README.md](Assets/Content/FruitArt/README.md).

---

## Mobile performance

- Board effects: two dynamic meshes, one material, pooled particles, no per-frame garbage;
  quality scales automatically (Low / Medium / High).
- Backdrops: one atlas per world loaded on demand (the previous one unloaded), tight sprite
  meshes, no mipmaps, a vertex-coloured sky mesh, grass and trees swayed in the vertex shader,
  about 40 transform updates a frame.
- Cloud screen: one overlay canvas, disabled whenever the sky is clear.
- Tile layer: a handful of shared materials; the stream water scrolls in its shader.
- Level list: 1000 buttons built 60 per frame instead of all at once.

## Save, resume and seeds

- The game autosaves on pause and quit while a level is running (`persistentDataPath/local/game.save`).
  `Gameplay.ResumeGame()` restores the board, including ice, chains, stains, blockers and jam, plus
  score, moves, gravity and objective progress. Timed boards can't be resumed.
- `LevelInfo.useSeed` + `seed` make a board's fill reproducible (`MatchRandom.Resolve`).

## Building for Android

1. **File ▸ Build Profiles ▸ Android**, then switch platform.
2. Set the package name and minimum API level in **Player Settings**.
3. Build an APK/AAB or *Build And Run* on a device with USB debugging.

---

## Known limits

- **Liquid levels** are drawn by `LiquidBinder` (no scene wiring). It loads
  `Resources/Liquid/FluidSettings`, which the editor creates the first time it opens (or on demand
  with **Tools ▸ Fruit Blast ▸ Liquid ▸ Create Fluid Settings**); without the asset the juice still
  shows with built-in defaults, but the fluid shader is only guaranteed to be in a build when the
  asset exists. The pack has 20 Liquid levels (the first is level 96); the Level Agent adds more
  when *Liquid levels* is ticked in its window. See the Liquid section of
  [Docs/GAMEPLAY.md](Docs/GAMEPLAY.md).
- **Fish** have art and effects but no rule creates them yet (a hook for boosters).
- Levels from the older `levels.bin` keep working, but they don't use the new tiles or backdrops
  unless they're edited in the Board Creator.

## License

Add your license here.
