# Fruit Blast art, levels & effects

Fruit-style replacements for every board piece, a mobile-first effects system, HUD / text
effects built on LostOasis TextEffector and SpriteEffector, board tiles (blockers, ice,
chains, juice stains, streams, gravity zones), a Board Creator, a Level Agent that designs and
play-tests levels, animated backdrops and a cloud loading screen.

Sections: [pieces & effects](#what-is-where) · [board tiles](#board-tiles) ·
[Board Creator](#board-creator) · [Level Agent](#level-agent) · [backdrops](#animated-backdrops) ·
[cloud loading screen](#cloud-loading-screen) · [interaction](#board-interaction) ·
[regenerating the art](#regenerating-the-art)

## What is where

| Path | What |
|---|---|
| `Content/FruitArt/FruitPieces.png` | Every board piece, 2048² atlas, 256 px cells. Rows are fruits (blueberry, cucumber, orange, grapes, apple, pineapple), columns are `normal, stripeH, stripeV, bomb, fish, target, locked`; `colorbomb` sits top-right. Sprites are named `<fruit>_<variant>`. |
| `Content/FruitArt/FruitFX.png` | 32 effect sprites in one 1024² atlas: glows, sparks, rings, juice droplets and splat, smoke, flash, rays, comic burst, beams, bolt, bubbles, confetti, and a pre-coloured debris bit per fruit. |
| `Content/FruitArt/Shaders/FruitFXParticle.shader` | The single effect shader (premultiplied, additive-in-alpha). |
| `Scripts/Gameplay/Match/Effects/CellSlotItemShader.shader` | Piece shader, reworked for the new art (see *Piece animation*). |
| `Resources/FruitFXSettings.asset` | Every tunable: quality, particle budget, shake, combo words, juice colours, sorting orders. |
| `Scripts/VFX/FruitFX/` | The effects runtime. |
| `Scripts/LostOasisTextEffector/`, `Scripts/LostOasisSpriteEffector/` | Ported from Endless Runner unchanged. |
| `Tools/FruitArtGenerator/` (project root, outside Assets) | The Python generator that drew all of the above. |

## Applying the piece art

The first time the editor opens after this lands, a dialog offers to apply the art. Or run
**Tools ▸ Fruit Blast ▸ Art ▸ Apply Fruit Art** with `Main.unity` open. It:

- points the six fruit `MatchItem` assets (ids 1–6) at the new sprites for `normal`,
  `horizontalStriped`, `verticalStriped`, `bomb`, `search` (fish), `target` and `locked`;
- sets `MatchBoard.colorBombPhase.icon` in the open scene (save the scene afterwards);
- saves the previous references to `ProjectSettings/FruitArtBackup.json` first, so
  **Tools ▸ Fruit Blast ▸ Art ▸ Restore Previous Art** can put them back.

The sprites are 256 px at 46.08 pixels per unit, so a cell fills one board cell with the
item prefab's 0.3 × 0.6 scale chain.

## What plays when

`FruitFX` boots itself after the first scene loads (no scene edits) and listens to
`CellSlotItem.AnyPopped`, `CellSlotItem.SpecialFormed`, `CellSlotItem.SearchLaunched` and
`GameEvents`.

| Moment | Effect |
|---|---|
| Fruit pops | Flash, ring, juice droplets in the fruit's colour, fruit-specific debris, a leaf, twinkles, a juice splat under the pieces |
| Striped fires | Two comet heads race to both board edges leaving a coloured beam and sparks, light shake |
| Wrapped bomb fires | Starburst flash, shockwave sized to the blast radius, smoke, debris, streak sparks, shake |
| Colour bomb fires | Swirl, rainbow rings, staggered crackling bolts to every piece of the chosen colour with impacts |
| Special forms | Glow, spinning rays, spark ring, springy scale punch on the new piece |
| Fish swims | Bubbles and droplets trail it, it faces its heading and wiggles; splash on arrival |
| Obstacle breaks | Stone chips and dust |
| Cascades | Score popup at the matched pieces; from the 3rd chain a combo word (*Juicy! Fresh! Delicious! Fruitastic! Tutti Frutti!*) on a comic burst with rays and confetti |
| Two specials swapped together | Big flash and triple shockwave |
| Level won | *Fruit Frenzy!* banner as the leftover moves turn into specials |
| HUD | Collected targets fly into the objective icon (which pulses), star-earned bursts, score bump, red pulsing moves counter at 5 or fewer, idle float + glint on the objective icon |

Combo words use **TextEffector**: staggered pop-in with overshoot, wave, gradient, glint,
and an outline + extrude + shadow layer pass. The moves warning is a TextEffector
pulse + flash; the objective icon idles with **SpriteEffector** float + glint.

For more UI polish, select objects and use **Tools ▸ Fruit Blast ▸ UI FX**:
*Juicy Button*, *Floating Icon* (SpriteEffector) and *Candy Title* (TextEffector).
**Tools ▸ Fruit Blast ▸ FX ▸ Effect Preview** fires any effect in Play Mode for tuning.

## Piece animation

The special looks are baked into the art; `CellSlotItemShader` adds motion on the GPU:
a rare glint on normal pieces, a shine running along stripes, a nervous throb and warm
glow on wrapped bombs, a tail wag and bob on fish, wobble, glitter and a chasing rainbow
rim on the colour bomb, a gold glint on targets and frost sparkles on locked pieces.
`_SpriteUV` (set by `CellSlotItemStateController`) keeps every effect centred on its own
sprite inside the atlas.

## Mobile budget

- **Draw calls:** all board effects render through two dynamic meshes (behind and in
  front of the pieces), one material, one texture. Additive and alpha-blended particles
  share that draw call through premultiplied blending. HUD sparkles are one extra UI
  batch on their own nested canvas; a combo word is one text mesh plus one layer mesh.
- **CPU / GC:** fixed-size particle pools (struct arrays, swap-remove), pooled actions and
  text, mesh upload through `SetVertexBufferData` with bounds and validation skipped.
  Nothing is instantiated per pop, and there is no per-frame garbage.
- **Degradation:** `Quality` Auto picks Low / Medium / High from device memory and cores
  (50 / 75 / 100% of particles and pool size). When many pieces pop in one frame, per-pop
  detail falls to 25% past `popDetailFalloff` pops, and a full pool recycles slots.
- **GPU:** one texture sample, no `clip`/alpha test (costly on tile-based GPUs), half
  precision, short-lived large sprites. The piece shader lost its `clip()` as well.
- **Textures:** automatic ASTC on Android (the project default). Pieces get mipmaps,
  trilinear filtering and a −0.5 mip bias, since a 256 px cell draws at roughly 100–160 px
  on phones. Effects have no mipmaps.
- **Legacy effects:** while FruitFX runs, the per-pop `ParticleManager` prefab
  instantiation and `SpecialEffectPrefab` trail objects are skipped
  (`replaceLegacyEffects`).

Worth knowing: `CellSlotItemStateController` gives every tile its own
`MaterialPropertyBlock` (per-tile sway seed), which stops Unity batching the pieces, so
the board costs about one draw call per piece. That predates this pack.

## Board tiles

Every cell of a level can carry, on top of the old *empty / normal / honey* types:

| Tile | Rule | Art (`Resources/TileArt/FruitTiles.png`) |
|---|---|---|
| **Honey** (blocker, 1–3 hp) | Takes a fruit's place. Each adjacent pop or special blast removes a layer, at most one per move. | `honey_1..3`, redrawn honeycomb with dripping honey |
| **Crate** (blocker, 1–3 hp) | As honey. | `crate_1..3`, splintering as it breaks |
| **Stone** (blocker, 1–3 hp) | Only striped, bomb and colour-bomb blasts crack it. | `stone_1..3`, mossy boulder |
| **Jam** (blocker, 1 hp) | Spreads onto a neighbouring fruit at the end of every move in which no jam was cleared. | `jam_1` |
| **Ice** (overlay, 1–3 hp) | Frozen fruit can't move or match. Adjacent pops (once per cascade pass) and blasts chip it. | `ice_1..3` over the fruit |
| **Chains** (overlay, 1–2 hp) | Chained fruit can't move but still matches; a match or blast breaks a link, the fruit survives. | `chain_1..2` |
| **Juice stain** (floor, 1–2 hp) | Anything popping on it washes a layer off. | `stain_1..2` under the fruit |
| **Stream** (per cell direction) | After every move, free fruit ride one cell downstream. A stream that leaves the board or runs into a hole washes the fruit at its mouth away; a closed loop turns like a conveyor. Ice, chains and blockers dam it. | `StreamWater.png`, scrolled in `StreamTile.shader`, chevrons at cell edges |
| **Gravity** (per cell direction) | Fruit fall along their cell's direction (level gravity otherwise), so boards can split, gather, rise or drift sideways. Cells nothing flows into spawn new fruit; cells under blockers refill diagonally. | chevrons at cell edges |
| **Spawner** | Marks where new fruit enter (drawn; the engine also finds unfed cells itself). | `spawner` |

New goals: **Thaw** (break all ice), **Unchain**, **Clean** (wash every stain) and
**Demolish** (clear every blocker, jam that spreads adds to the goal); `tileGoal` 0 means
"all of them". Old levels and `levels.bin` behave exactly as before: every new field
defaults to "nothing". Code: `Scripts/Gameplay/Level/Tiles/` (`TileTypes`, `GravityResolver`,
`TurnEffects`, `TileArt`, `BoardTilesView`, `LevelPack`).

## Level pack

Levels now live in `Resources/Levels/FruitLevels.json`, one level per line, each with its
own board (8 hex characters per cell). `LevelGroup` loads it in play mode (`useLevelPack`,
on by default) and falls back to the old `levels.bin` + `BoardGroup` boards if the pack is
missing. The level list builds its 1000 buttons 60 per frame, and the level-entry panel shows
each mode's own goal and icon.

## Board Creator

**FruitBlast ▸ Board Creator** edits the pack.

- **Level list** (left): search by number or label, filter by mode; PgUp/PgDn to step.
- **Paint** (right): cell / hole / erase, preset fruit, honey, crate, stone, jam (with hit
  points), ice, chains, stains, **streams** (drag across cells to draw a river: each cell flows
  into the next), per-cell **gravity**, **spawners**. Mirror symmetry (X, Y or both) and undo
  (Ctrl+Z). Right-click picks a cell's settings; Ctrl+S saves.
- **Level**: mode, moves, score target / 3-star score, the mode's goal, colours (3–6), level
  gravity, backdrop, label. **Board**: resize (4–9), shape presets (the generator's 16
  shapes), clear, stain all, mark spawners. **Check** warns about impossible goals.
- **Level Agent** box: *Simulate* (the bot plays it with its moves), *Tune moves* (sets
  moves or the score target for a chosen win rate), *Agent design* (a fresh layout for this
  level number and mode).
- **▶ Playtest** saves and starts that level in play mode.

## Level Agent

**FruitBlast ▸ Level Agent** designs, play-tests and tunes levels, on worker threads.

1. **Design** (`Editor/Levels/Agent/LevelGenerator.cs`): mechanics arrive one at a time with
   a gentle intro level each - honey 6, Demolish 8, ice 12, stains 18, crates 25, chains 32,
   rivers 40, jam 48, sideways gravity 56, gravity zones 64, stone 72, conveyors 80,
   Freedom 90, Liquid 96 - then mix with a feature budget that grows with the level.
   Boards use 16 mirror-symmetric shapes; the mode sequence never repeats three times; the
   backdrop changes every 20 levels.
2. **Play-test** (`SimBoard.cs`): a headless, thread-safe port of the match engine (matches
   and specials exactly as `GameBoard.Check`, blasts, blockers, overlays, stains, per-cell
   gravity with spawners and diagonal refills, streams, jam, Freedom, Liquid). The bot
   (`AgentBot`) tries every legal swap, scores what it does for sure plus the specials it
   makes, adds a little noise, and plays the best - a quick human, not a solver.
3. **Tune** (`LevelAgent.cs`): 32 games per level; the move count is the quantile of "moves
   the bot needed" that gives the level's target win rate (a slow ramp from 92% to 60% by
   level 420, with a harder level every 5th and 10th). Target levels get a score target the
   same way. Levels the bot can't finish get redesigned lighter; levels it breezes through
   get redesigned heavier.

The shipped pack: 1000 levels in about 15 seconds (seed 20260927). Command line:
`-executeMethod FruitBlast.EditorTools.Agent.LevelAgentBatch.Generate -levelCount 1000`
(writes the pack and `Logs/LevelAgentReport.csv`).

## Animated backdrops

`FruitBackdrop` boots itself and draws a themed scene behind the board through the main
camera: **Sunny Farm** (turning windmill, drifting hot-air balloon, swaying sunflowers and
grass, butterflies), **Tropical Beach** (swaying palms, rolling foam, a boat bobbing on the
water, glints, seagulls), **Fruit Orchard** (falling blossom, butterflies, laden branches)
and **Sunset Bay** (twinkling stars, moon, a lighthouse beam, swinging lanterns, fireflies).
All four have a rotating-ray sun or moon, drifting clouds and birds. The theme is
`LevelInfo.backdrop` (1–4) or, at 0, one per 20-level chapter; it swaps while the loading
screen covers the view. `FruitBackdrop.Forced` overrides it.

Mobile budget: one atlas per theme (`Resources/Backdrops/*.png`, loaded when needed and the
previous one unloaded), no mipmaps, tight sprite meshes; the sky is a vertex-coloured mesh;
grass and canopies sway in the vertex shader (`BackdropSway.shader`); everything else is
~40 transform updates a frame with no allocations. Sorting orders -1000…-950 keep it
behind every board layer.

## Cloud loading screen

`CloudLoadingScreen` re-skins `LostOasis.LoadingScreen` without touching the scene: as it
opens, clouds rush in from the edges and cover the screen; while it is open the title, a row
of hopping fruit, the current tip and the progress bar sit on the clouds; as it closes the
clouds part from the middle while the board's pop-in intro plays. The original panel keeps
running (and blocking input) behind an invisible `CanvasGroup`; set
`CloudLoadingScreen.Enabled = false` to show it instead. The overlay canvas is disabled when
the sky is clear.

## Board interaction

Tap a fruit and tap a neighbour, or swipe (a swipe counts after ~30% of a cell). Pieces
squash when pressed, pulse when selected, arc over each other when swapped, accelerate as
they fall and land with a squash, nudge away from nearby pops, hop now and then when idle,
shake "no" when frozen, chained or blocked, and show a glowing hint after 5 seconds without a
move. The board pops in with a wave when the loading screen lifts. Ice cracks and shatters,
chains snap with sparks, stains splash, jam oozes, and fruit washed off by a stream splash
away.

## Regenerating the art

```
cd Tools/FruitArtGenerator
python build_all.py         # pieces + effects
python build_tiles.py       # board tiles + stream water
python build_backdrops.py   # the four backdrops + clouds
```

Needs Python 3.9+ with `numpy scipy opencv-python pillow`. Colours are the `Pal(...)`
palettes at the top of `fruits.py`, `tiles.py` and `build_backdrops.py`. Shapes and variants
are in `fruits.py`, `specials.py`, `fx.py`, `tiles.py` and `backdrop_parts.py`. GUIDs and
sprite IDs are derived from names, so regenerating keeps every reference intact.
