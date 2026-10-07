# The Fruit Stand look

This is the upgrade planned in [../UI_UPGRADE_PLAN.html](../UI_UPGRADE_PLAN.html). Dry things (paper, kraft, felt, wood, ink) are printed and matte. Wet, glass or sugary things (juice, jam, honey, jars, the one primary button, the fruit) keep the glossy look. The fonts are unchanged: fFeelingSoon and October Night.

![Before and after](before_after.jpg)

*Top: the round-3 farm UI. Bottom: the Fruit Stand. Both are headless captures at 1080×1920.*

**Switching looks:** `FarmTheme.style` (in `Resources/FarmUI/FarmTheme`) is `Stand` by default. `Classic` restores the round-3 look. Most screens and all board changes check it.

## A bug fix that changes every colour

LostOasisSDF sent colours to the shader with `SetVector`. Unlike `SetColor`, that skips the gamma-to-linear conversion. The project uses linear colour space, so every SDF colour rendered lighter and greyer than authored. That is why the round-3 buttons looked washed-out pink with near-invisible white labels.

`SDFPropertyWriter.Color` now converts once for everything, so colours render as designed in both looks. The pre-build SDF bake regenerates the stored materials automatically.

## What changed

### Quality

The code is in `Scripts/Quality`.

**`FarmQuality`** offers four presets (Saver, Balanced, Juicy and Max) plus Auto. The default is Auto, which picks a starting tier from memory, cores and GPU, never lower than Balanced on an unknown device.

**`QualityGovernor`** measures the 90th-percentile frame time over about 2 seconds:
- 3 seconds over budget drops a tier.
- 30 seconds of headroom raises one.
- It never changes tier within 1.5 seconds of a pop, and it caps at Balanced on a low, discharging battery.
- Press F9 in the editor for an on-screen readout.

**Player switches** override the preset: juice and splashes, moving backgrounds, screen shake, tilt effects (off by default), and the frame rate (tier, 30, 60 or 120).

**Accessibility:** calm motion and fewer flashes always win over any preset.

**What listens to it:**
- FruitFX: particle budget and shake
- the piece idle shader: `_FB_IdleReduce`
- the backdrop sway: `_FB_BackdropStill`
- SDF boil: `_FB_EdgeStill`
- UI liquids: `_FB_LiquidReduce`
- URP render scale (players only)
- bloom, frame rate, swings and sloshes

**Optional overrides:** create `Resources/Quality/QualityProfiles` from the Create menu.

### SDF building blocks

The code is in `Scripts/LostOasisSDF`. Each block is its own local keyword and costs nothing when unused.

| Setting | What it does |
|---|---|
| `Wobble` (`_EDGE_WOBBLE`) | Hand-cut edges. Optional boil at about 6 fps. |
| `Stitch` (`_STITCH_ON`) | Running stitch along the rounded-rect path, with arcs at the corners. `FarmUi.Rule` is the same stitch with no gaps. |
| `Print` (`_PRINT_OFFSET`) | Draws the outline slightly off register. |
| `Fill.textureTile` (`_TEXTURE_TILED`) | Paper, kraft or felt grain in pixel space. |
| `SDFPatternType.Gingham` | Three-tone weave in pixel space. |

A per-graphic seed travels in `uv1.z`, so neighbouring graphics wobble differently and still batch.

### UI

| Part | Where |
|---|---|
| Inks, stocks, hand-made settings, textures | `FarmTheme` (Fruit Stand headers). The textures come from `Tools/FruitArtGenerator/ui_textures.py`. |
| Area brands: a crate label per area, with world inks and pattern | `FarmBrands` |
| Recipes | `FarmUi.Stand.cs`. `Card` → paper sheet, `Button` → felt patch or jam drop, `Chip` → kraft tag on twine, `Meter` → juice tube, `Ribbon` → crate label, `Star` → ink stamp, `Bubble` → taped note. New pieces: `Jar`, `HangTag`, `Twine`, `Stamp`, `Rosette`, `Bunting`, `Sticker`, `Tape`. |
| Liquids for the UI | `Scripts/UI/Liquid`: `LiquidGraphic` and the `FruitBlast/Liquid UI` shader. They share one material and support slosh springs, tilt, bubbles and glass. |
| Widgets | `UiSwing` (tags on twine) and `UiStamp`. `FarmButton` now tips jam toward the finger. Toggles and sliders use sewing-button knobs. |
| Touch | `FarmInteract.cs`: flick tags, squash that follows the finger, poke jars, peel the area label, long-press a level lid for its goal, pet a friend, drag a popup down to dismiss it, sweep the coins. |

**Screens:**
- **HUD:** tags on twine and a jam-jar score.
- **Map:** a crate-label sign that flips when you change area, gingham jar-lid nodes on a stitched path, and a jar for the area's stars.
- **Level start:** a crate label with a sunburst and a HARD or FINALE stamp.
- **Results:** county-fair judging with rosettes and a Good, Choice or Fancy stamp.
- **Pause** and **Friends:** the Friends screen is a patch album.
- **Shop:** an honesty stand with a chalkboard.
- **Settings:** a seed packet, with the quality glasses.
- **Area complete:** the label flips over.
- **Toasts:** labels lowered on strings.
- **Juice pour:** between the map and a level (`JuicePour`).

### Board

**Surface** (`Scripts/Gameplay/Board`): `BoardCloth` lays a gingham picnic cloth in a wooden crate.
- The cloth has a stitched hem, a frayed edge and a soft shadow, and is tinted per world.
- The crate's bottom slat is stencilled with the brand.
- A juice trough on the slat fills with cascades and tips out. **It is cosmetic.** It does not grant a free special, because that would need balancing.
- The cloth unfurls at level start.
- Juice floods the board in the bonus round.

**Specials** keep the same sprite names and atlas cells. They are drawn by `Tools/FruitArtGenerator/farm_specials.py`.

| Special | Look | How it's made (rules) |
|---|---|---|
| Stitched fruit (line) | A seam across the fruit | Four in a row |
| Jam jar | Fruit in its own jam, gingham lid | L or T shape (new check) |
| Bee | Striped in the fruit's colours | 2×2 square (previously made the bomb) |
| Harvest basket | Woven basket of fruit, rainbow ribbon | Five in a row |

- The bee flies to a goal tile (goal fruit, iced or tied fruit) before falling back to a fruit of its colour.
- `SimBoard` mirrors all of these rules.
- The 1000-level pack was regenerated with the same seed (20260927): bot win rates are 68–73% per mode, with no fallbacks.
- The first time each special forms, the friend explains it.

**Blockers:**
- Chains and padlocks became twine ties with a bow.
- Ice is matte frost.
- Every hit gets its own reaction through the new `Slot.ObstacleHit` event: splinters, honey drips, a jam wobble, stone chips, twine fibres.

**Effects:**
- The seam unzips along the line.
- The jam jar pops its lid.
- The bee leaves pollen.
- Juice stains fade on the cloth (Juicy tier and up).
- Combo words fill with sloshing juice (Juicy tier and up).

**Motion:**
- Falls stagger by column and row and overshoot by 6%.
- Pops swell first and chain along the match, then shrink with an ease-in-back curve.
- Sideways single-cell moves glide.
- A shuffle tosses the fruit like a basket.
- The dragged fruit follows the finger on a rubber band.
- Calm motion turns all of these off.

**Groundwork:**
- Pieces are pooled (`CellSlotItemPool`).
- The piece shader needs no per-renderer data, so the board batches: the phase comes from the sprite's atlas column and the idle seed from the board position.
- Trails appear on Juicy tier and up only.
- Piece sounds go through the shared `Sfx` voices.
- Board timing runs on `GameClock`, Unity's time-scaled waits.
- The layers under the fruit have distinct sorting orders (`BoardLayers`).
- The board texture leak is fixed.
- The legacy PostProcessLayer is removed from the Main camera.

### Sound

New cues:
- `ui.paper_in`, `ui.paper_out`, `ui.stamp`, `ui.tag_swing`, `ui.peg`, `ui.sticker_peel`, `ui.jar_fill`, `ui.rosette`
- `fx.pour`, `fx.slosh`
- `board.seam_unzip`, `board.jar_pop`, `board.bee`, `board.basket`

The clips are synthesized by `Tools/SoundSynth/fruit_stand_sfx.py` into `Assets/Content/Audio/FruitStand`, so there are no samples and no licences. Auto-assign fills the cues. The special pops use the farm cues when the bank has them.

## Checked, and not checked

**Checked:**
- Both assemblies compile.
- Every changed shader compiles across its keyword combinations, in a sandbox copy of Unity 6000.6.
- Headless captures of every screen show the look working, with no runtime exceptions in the logs.
- Text contrast:
  - body ink on paper: 13:1
  - captions (darkened to `#6B4A2E`): 6.3:1
  - cream on crate blue: 10.5:1
  - white on the jam button: 4.5:1 (large text)
  - the low-moves warning (`#A8261A` on kraft): 3.4:1 (large numerals)

**Not checked:**
- Real devices, frame times and draw counts. The profiler reads 0 in batch mode.
- Playing through levels with the new specials.
- Touch interactions with a real finger.
- The Classic look since these changes.

The first time the project is opened, play a few levels to check:
- falls, pops and shuffles
- the bee and jam-jar specials (L/T shapes and squares)
- the quality picker in Settings
- the juice pour

## Follow-ups (October)

**Text always fits its box.** Every farm UI text, made by `FarmUi.Text`, now carries a `FarmTextFit`.
- Text keeps an inner padding: 0.3× its size across and 0.12× down, clamped.
- If the words don't fit at the design size, the text steps down to fit, never below 55% of that size. Ellipsis is only the last resort.
- Speech notes (`FarmUi.Bubble`) first grow taller, up to 1.8×, before their text shrinks.
- Setting `fontSize` later still sets the design size.

Two layouts overlapped and are fixed:
- **The Stand level-start card.** It is now 1440 tall instead of 1300, because the goal lines ran under the friend's note.
- **The shop's lives line.** It ran under the Buy button.

**Icons8 icons.** The generic Gear, Paw (friends), Basket, Lock, Crown, Shuffle and Snow glyphs are replaced with Icons8 "3D Fluency" art.
- The art lives in `Resources/FarmUI/Icons8`. `FarmIcons.Build` uses a PNG when one exists for that icon, so deleting a PNG brings the drawn glyph back.
- The free Icons8 licence needs an "Icons by Icons8" credit (see the README in that folder).

**Cel-shaded friends with no outline.** The 12 farm friends were re-encoded with ArkPlay style `outline: 0`, `shading: cel` and `detail: medium`.
- The new share codes are in `FarmCharacters.cs`. The animated rigs follow automatically, because they are fetched by code.
- `Resources/Characters/*_full.png` and `*_portrait.png` were re-rendered offline with the local engine and resvg. The portraits were masked to circles as before.
- Antennae, whiskers and eye lines remain: they are features, not outlines.

**Trailer kit.** See `Marketing/Trailer/README.md`.
