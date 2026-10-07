# Fruit Blast: gameplay guide

Everything a player meets, and the exact rules behind it. The level-design notes at the end
describe how the 1000 levels are built and tuned.

<p align="center">
  <img src="Marketing/raw/02_farm_board.jpg" width="24%">
  <img src="Marketing/raw/03_beach_action_12.jpg" width="24%">
  <img src="Marketing/raw/04_orchard_board.jpg" width="24%">
  <img src="Marketing/raw/05_sunset_action_03.jpg" width="24%">
</p>

---

## 1. The goal

Every level has **one goal** (shown top-right in the HUD with its icon and count) and a number of
**moves** (the number in the middle). Reach the goal before the moves run out to win. Your
**score** (the bar top-left) decides your **stars**:

| Stars | Score |
|---|---|
| ★★★ | the level's star score or more |
| ★★ | 70% of it |
| ★ | 50% of it |

Win with moves to spare and the **bonus round** (*Fruit Frenzy!*) turns every leftover move into a
striped fruit or bomb somewhere on the board, then fires them all for extra points.

## 2. Controls

- **Swipe** a fruit toward a neighbour to swap them. A swipe counts once your finger has moved
  about a third of a cell, so small taps don't swap by accident.
- **Tap** a fruit to select it (it pulses), then tap a neighbour to swap. Tap it again to deselect.
- A swap only happens if it makes a match (or involves a special; see below). Otherwise the fruit
  bump toward each other and back. Fruit that can't move (frozen, chained, blockers) shake "no".
- Stuck? After 5 seconds without a move, a possible swap glows. If no move exists at all, the
  board reshuffles.

## 3. Matching

- **Three or more** fruit of the same kind in a row or column pop.
- **A 2 × 2 square** of the same fruit also pops.
- Popped fruit fall away; fruit above slide down (or along the cell's gravity) and new fruit
  drop in. New matches formed this way pop too: **cascades** multiply the score, and from the
  third chain a combo word bursts on screen (*Juicy! Fresh! Delicious! Fruitastic! Tutti Frutti!*).

## 4. Special fruit

| Make it by matching | You get | When it pops |
|---|---|---|
| **4 in a row** (horizontal) | **Striped** fruit with vertical stripes | Clears its whole **column** |
| **4 in a column** (vertical) | **Striped** fruit with horizontal stripes | Clears its whole **row** |
| **2 × 2 square** | **Bomb** (fruit wrapped in candy paper) | Blasts a big diamond around it (up to 4 cells away) |
| **5 in a line** | **Colour bomb** (sprinkled berry ball) | Swap it with any fruit to clear every fruit of that kind |

**Swapping specials together:**
- **Striped or bomb + striped or bomb:** both fire at once.
- **Colour bomb + any fruit or special:** every fruit of that kind pops; specials among them fire too.
- **Colour bomb + colour bomb:** the whole board pops.

Specials can be swapped with each other even when the swap makes no match. A special swapped
with a plain fruit still needs a match.

*Fish* (a fruit shaped like a little fish that swims to a fruit of its own kind and pops it) have
art and effects in the game, but no rule creates them yet. They're reserved for boosters.

## 5. Obstacles

### Blockers: take a fruit's place

| | Hit points | What breaks it |
|---|---|---|
| **Honey** (dripping honeycomb) | 1–3 | A match next to it, or a special's blast. One layer per move at most. |
| **Crate** (wooden fruit crate) | 1–3 | The same as honey; it splinters as it breaks. |
| **Stone** (mossy boulder) | 1–3 | **Only** striped, bomb and colour-bomb blasts. |
| **Jam** (glossy berry jam) | 1 | A match next to it or a blast. **Jam spreads:** at the end of every move in which no jam was cleared, it swallows one neighbouring fruit. |

When a blocker breaks, its cell becomes playable and refills. Cells under a blocker refill by
fruit sliding in diagonally.

### Overlays: sit on top of a fruit

| | Layers | Rule |
|---|---|---|
| **Ice** | 1–3 | A frozen fruit can't be moved **or matched**. A match next to it chips one layer (once per cascade step), and blasts chip it too. The fruit is freed when the ice is gone. |
| **Chains** | 1–2 | A chained fruit can't be moved but **can still match**. Each match or blast that hits it breaks one link instead of popping it. |

### Floor

| | Layers | Rule |
|---|---|---|
| **Juice stain** | 1–2 | Anything popping on top of it washes one layer away. |

## 6. Board features

- **Holes:** boards come in many shapes (donuts, hearts, towers, islands and more). Holes show
  the world behind the board. Fruit never fall into holes.
- **Streams** (flowing water with chevrons on the cell edges). After every move, each free fruit
  on a stream moves one cell downstream.
  - A stream that runs **off the board or into a hole** washes the fruit at its end away (a splash),
    and new fruit refill the gap. Specials and goal fruit are never washed away.
  - A stream that **loops** turns like a conveyor belt, carrying every fruit one step around.
  - Frozen or chained fruit and blockers **dam** a stream: nothing behind them moves.
- **Gravity:** normally fruit fall down. Some levels fall **up** or **sideways**, and some boards mix
  directions in zones: splitting outward, gathering to the middle, a fountain (top half rising),
  or a crosswind band. White chevrons at the cell edges show the direction wherever it differs.
- **Spawners:** green bars mark the cells new fruit enter from on boards with unusual gravity.

## 7. Game modes

| Mode (HUD icon) | Goal | Notes |
|---|---|---|
| **Collect** (the fruit) | Pop the marked goal fruit (golden medallion) | They're placed at the start; match them like normal fruit. |
| **Score** | Reach the target score | Big cascades and special combos score most. |
| **Thaw** (ice cube) | Break every ice layer | Match next to the frozen fruit; blasts reach far ones. |
| **Unchain** (padlock) | Break every chain | Match the chained fruit themselves, or blast them. |
| **Clean** (juice splash) | Wash every stain | Pop fruit on top of the stains; two-layer stains need two pops. |
| **Demolish** (crate) | Clear every blocker | Jam that spreads adds to the goal, so clear jam early. Stone needs specials. |
| **Freedom** | Release the locked fruit | Each pop in the 8 cells around a locked fruit loosens it. Locked fruit can't be matched or blasted. |
| **Liquid** | Fill the shown number of cells with juice | Juice starts in one cell (two on some levels) and flows into cleared cells next to it. See below. |

### Liquid

- Juice starts in one random cell (some levels start it in two) and **flows into cells that were
  just cleared** next to it, then on through any cleared cells connected to those. Each move, every
  cascade step lets the juice spread before new fruit fall in.
- A filled cell **stays filled** even when fruit fall back in. The goal counts filled cells,
  including the starting ones ("Fill 30 with juice").
- Only normal cells take juice: holes and blockers don't. Frozen or chained fruit don't pop, so
  they hold the juice back until they are cleared. Clear the fruit next to the juice.
- Juice keeps flowing through the bonus round. When gravity shifts, the surface re-forms for the
  new direction. A saved game keeps every filled cell.
- Every Liquid level picks a **flavour** (orange, berry, apple, grape) that only changes the colour.
- The pack's Liquid levels start at level 96 (a gentle intro that fills about a third of the
  board) and then come up roughly once in ten Collect/Score slots, asking for 45 to 70 percent of
  the fruit cells, a little more on later levels. They get two extra moves over the level they
  replaced, and their bot win rate is tuned against the same curve as every other mode.

**Tuning the look.** `Assets/Resources/Liquid/FluidSettings.asset` (create it with
**Tools ▸ Fruit Blast ▸ Liquid ▸ Create Fluid Settings**; the editor also makes it on load) holds
every visual setting, and is loaded by `LiquidBinder` at run time:

| Group | What it does |
|---|---|
| Shader | The fluid shader. Keep it assigned: the asset is what puts the shader into a build. |
| Colour | `Depth Gradient` is the orange juice (surface to deep colour); `Alpha` is the opacity. Berry, apple and grape use built-in gradients in `FluidSettings.GradientFor`. |
| Surface / Waves | Wave height, length, speed and octaves along the free surface. Keep octaves at 1 on low-end phones. |
| Noise | Soft colour variation and its drift speed. |
| Bubbles | Rate, size range, rise speed, wobble, lifetime and pool size. Ambient bubbles rise from filled cells. |
| Flow | `Viscosity` slows waves, noise and bubbles (0 watery, 1 syrupy). |
| Edge / Meniscus | The bright glossy rim where juice meets an empty cell. |
| Fill Animation | How long a newly filled cell takes to fade in. |

Per level, `liquidSources` (how many starting cells; more is easier) and `liquidFlavour`
(1 orange, 2 berry, 3 apple, 4 grape; 0 picks one from the level number) are set in the Board
Creator's Liquid panel, or as `liquidSources` / `liquidFlavour` in `FruitLevels.json` (both optional).

**Variants not built yet.** Two juices with their own colour per source (see the Juice Press idea in
`GAMEPLAY_IDEAS.md`); named target cells (barrels) to fill instead of a count; juice that drains
away on a timer; a special fruit that pours juice into a chosen row or column; a rising tide
that fills from the bottom each move regardless of matches.

## 8. Worlds, loading and feel

- **Four worlds** follow the chapters (20 levels each, repeating): **Sunny Farm** (windmill,
  balloon, sunflowers), **Tropical Beach** (palms, surf, a sailing boat), **Fruit Orchard**
  (orange blossom drifting down) and **Sunset Bay** (stars, a lighthouse, lanterns, fireflies).
- **Loading:** clouds rush in to cover the screen with a tip and a progress bar, then part as
  the board pops in fruit by fruit.
- **Feedback:** pressed fruit squash, selected fruit pulse, swaps arc, falling fruit accelerate
  and bounce on landing, neighbours flinch from a pop, idle fruit hop. Ice cracks and
  shatters, chains snap with sparks, stains splash, jam oozes, washed-away fruit splash.

## 9. Tips

- Work from the **bottom**: matches low on the board cause more cascades.
- **Save specials for combos.** A colour bomb swapped into a striped fruit clears a whole colour
  and fires every stripe of it.
- In **Demolish**, clear **jam** first. It grows every move you leave it.
- **Stone** only breaks to specials: build stripes and bombs near it.
- **Streams** move fruit after your move. Look one step ahead to line up a match that the
  current will complete.
- On **sideways** or **rising** boards, "down" is where the chevrons point: build your matches
  where fruit pile up.

---

## 10. How the levels are made (for designers)

The 1000 levels are generated procedurally by the **Level Agent** (`Assets/Scripts/Editor/Levels/Agent`).
Nothing is authored level by level; each level is a combination of:

1. **Mode:** chosen from a weighted pool that grows as modes unlock, never three in a row.
2. **Board shape:** one of 16 mirror-symmetric shapes (rect, corners, diamond, plus, donut,
   hourglass, towers, arch, heart, slits, islands, blob, zigzag, frame, sieve, steps), 7 × 7
   early on and up to 9 × 9 later.
3. **Mechanics:** introduced one at a time with an easy intro level, then mixed under a feature
   budget that grows with the level number:

   | Level | New | | Level | New |
   |---|---|---|---|---|
   | 1–3 | Collect, Score | | 48 | Jam |
   | 6 | Honey | | 56 | Sideways / rising gravity |
   | 8 | Demolish | | 64 | Gravity zones |
   | 12 | Ice, Thaw | | 72 | Stone |
   | 18 | Stains, Clean | | 80 | Conveyor loops |
   | 25 | Crates | | 90 | Freedom |
   | 32 | Chains, Unchain | | | |
   | 40 | Rivers | | 96 | Liquid |

4. **Settings and targets:** colours (4 early, then mostly 5, sometimes 4 or 6), goal amounts,
   hit points, lock levels, patterns for each tile type (rows, rings, checkers, clusters, walls,
   pillars, scattered), gravity, backdrop.
5. **Tuning:** a headless copy of the engine plays each level 32 times with a bot that tries
   every swap. The move count (or score target) is set so the bot wins at the level's target
   rate, a curve that eases from 92% down to 60% by level 420, with a harder level every 5th
   and a much harder one every 10th, each followed by a breather. Levels the bot can't finish are
   redesigned lighter; levels it breezes through are redesigned heavier.

The current pack: 165 Collect, 88 Score, 187 Thaw, 112 Unchain, 193 Clean, 181 Demolish,
54 Freedom and 20 Liquid levels, 14 to 23 moves on average depending on the mode. The Liquid
levels were made by converting about one in ten Collect/Score levels from level 96 on (the
board and its tiles, such as ice or blockers, stay as they were), then tuning the amount against
the bot. Tweak the curve, the
seed or the settings in **FruitBlast ▸ Level Agent** and regenerate in about 15 seconds, or
hand-edit any level in **FruitBlast ▸ Board Creator**.
