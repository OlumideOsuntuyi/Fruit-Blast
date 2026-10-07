# New gameplay types to fight repetition

Fruit Blast has eight goals (Collect, Score, Thaw, Unchain, Clean, Demolish, Freedom, Liquid),
a gravity direction per level, a gravity shift modifier, and 1000 generated levels in 20-level
chapters over four worlds. That is a good base, but by level 100 or so the loop is still
"swap, match, look at the counter". This document proposes 16 additions that change what the
player is thinking about, each built on the existing engine where possible, and a pacing plan
that uses them.

For context on what other games do, see [Research/MATCH3_UI_RESEARCH.md](Research/MATCH3_UI_RESEARCH.md).

**Size key:** S is a few days (data, a counter, a re-skin); M is about one to two weeks (a new
rule in the engine plus art); L is several weeks (new board object, new UI, or live operations).

**Where things live today** (names used below): `GameMode` enum; `ObjectiveTracker` with its
`Notify*` methods (special released, slot filled, ice, chain, stain, blocker cleared and
spawned) and `ExtraGoal`; `TileTypes` (`ObstacleKind` honey, crate, stone, jam; `OverlayKind`
ice, chain; `FloorKind` juice; `TileDir` for gravity and streams); `TurnEffects` (streams and
jam, run after each settled move); `LiquidSystem`; `FreedomLockSystem`; the gravity shift
fields on `LevelInfo`; `GravityResolver`; `GameEvents` (pop, cascade and tile-hit broadcasts);
`LevelGenerator` (mechanic intro levels, `PlanModes`, `Pick` weights, `TargetWin` curve).

---

## Summary

| # | Proposal | Builds on | Size | First level |
|---|---|---|---|---|
| 1 | Harvest Basket | Collect | S | 14 |
| 2 | Mystery Crates | Crate, Demolish | S | 30 |
| 3 | Sprout & Water | Clean, stains | S-M | 22 |
| 4 | Feed the Animals | Collect, orders | M | 34 |
| 5 | Seed Drop | Gravity, streams | M | 44 |
| 6 | Beehive Honey | Jam, TurnEffects | M | 52 |
| 7 | Weather Days | Gravity shift, ice | S-M | 30 (rain, frost), 58 (wind) |
| 8 | Sheep Herding | Freedom pieces, streams | M-L | 68 |
| 9 | Egg Hatch | Freedom | S | 90 |
| 10 | Juice Press | Liquid | M | 100 |
| 11 | Barn Raising | Demolish, Score | M-L | 100 |
| 12 | Scarecrow Boss | Stone, Demolish, TurnEffects | L | 60, then each chapter end |
| 13 | Character Assist | Characters, pop events | M | 15 |
| 14 | Night Market | Timed boards, Fruit Frenzy | M | 30, then chapter ends |
| 15 | Daily Farm Chores | GameEvents | S-M | launch |
| 16 | Seasonal Fair Events | LevelGenerator, backdrops | L | launch + live ops |

Intro levels below are chosen to avoid the existing mechanic intros (6, 8, 12, 18, 25, 32, 40,
48, 56, 64, 72, 80, 90, 96).

---

## 1. Harvest Basket

**Pitch.** Fill the basket: collect several kinds of fruit at once.

**How it plays.** The goal shows two or three fruit icons with counts (for example 12 apples and
8 grapes). Every match feeds the matching counter, so the player chooses which matches to
favour. Early levels use two fruits, later ones three or four.

**Reuses.** `GameMode.Pieces` with a list of targets instead of one. `ObjectiveTracker` already
counts pops; it would keep one count per target. The HUD goal icon becomes a small stack.

**New work: S.** A list of target items in `LevelInfo`, a multi-icon goal widget, and the
generator choosing counts so the total is close to a single-target level's.

**Introduce:** level 14, two fruits. Three fruits from about level 60.

**Fatigue value.** Collect stops being "match the marked fruit" and becomes a small planning
choice every move. It is the cheapest change on this list.

---

## 2. Mystery Crates

**Pitch.** Every crate is a small gamble.

**How it plays.** Some crates are marked with a question mark. When one breaks it shows a
surprise: a striped fruit, a bomb, a coin, one extra move, or (rarely) a bit of jam. Good
surprises are far more common than bad ones. The surprise is shown as a short pop-up over the
cell.

**Reuses.** `ObstacleKind.Crate` and its hit points; `NotifyBlockerCleared`; striped and bomb
creation that already exists for matches; `LevelInfo.useSeed` so the outcome is reproducible.

**New work: S.** A flag on the crate cell, a reward table, a reveal effect. The Level Agent's
bot should treat the reward as its expected value so win rates stay honest.

**Introduce:** level 30 (crates arrive at 25). Appears in about one Demolish level in four.

**Fatigue value.** Breaking blockers is normally pure chore. A reveal gives it a payoff the
player wants to see.

---

## 3. Sprout & Water

**Pitch.** Water the seedlings until the garden is in bloom.

**How it plays.** Soil patches sit under some cells, each holding a seed. Every time fruit
pops on top of a patch, it grows one stage (seed, sprout, flower). The goal is to bring every
patch to full bloom. Rain from a weather day (proposal 7) waters a few patches for free.

**Reuses.** `FloorKind` (add `Soil` next to `Juice`), the same "pop on top of it" detection that
Clean mode uses, and a counter alongside `NotifyStainCleared` (for example `NotifyCropGrown`).
Board tile art already draws floor layers in `BoardTilesView`.

**New work: S-M.** It is Clean mode with growth instead of removal: a new floor kind, three
art stages, a new goal icon and a `GameMode` entry (`Grow`).

**Introduce:** level 22, after Clean has been taught at 18.

**Fatigue value.** The same spatial skill as Clean, but the player watches something come
alive. Rewards the fuller farm look.

---

## 4. Feed the Animals

**Pitch.** Hungry animals line up above the board with orders.

**How it plays.** Three animals each want a small order (for example 6 apples, or 5 grapes and
3 blueberries). The front animal is served first; matches feed it, and surplus of other fruit
is not wasted on it but still scores. When the animal is full it trots off happy and the next
steps up. Later orders ask for results, not only fruit: "make 2 striped fruit".

**Reuses.** `GameMode.Pieces` counters (as in Harvest Basket), `GameEvents` pop and special
creation broadcasts for the results orders, and the farm creature art and avatar loading that
came with this update.

**New work: M.** An order queue in `ObjectiveTracker`, an orders strip in the HUD, animal
enter/leave animations.

**Introduce:** level 34.

**Fatigue value.** The goal has a visible sequence and a cast. Finishing an order is a
mini-win inside the level, so progress feels more frequent.

---

## 5. Seed Drop

**Pitch.** Get the seed bags to the bottom of the field.

**How it plays.** Seed bags are pieces that don't match. They spawn at the top, fall like
fruit, and the player clears the fruit beneath them to lower them. A bag that reaches an exit
cell is delivered. The goal is N bags.

**Reuses.** `GravityResolver` spawns and falls; non-matchable pieces already exist as locked
specials in `FreedomLockSystem`; `TileDir` exits make it work with sideways and rising gravity
(the exit is wherever gravity ends); streams in `TurnEffects` can carry bags, so a conveyor
becomes part of the puzzle.

**New work: M.** A new piece type, an exit floor marker, delivery detection after each settle
(`NotifySeedDelivered`), and generator rules so bags are never stranded.

**Introduce:** level 44, right after streams (40), with straight gravity. Sideways gravity
and loops from about 70.

**Fatigue value.** The player stops hunting for matches anywhere and starts thinking about
columns. It plays differently from every current mode.

---

## 6. Beehive Honey

**Pitch.** A friendly version of jam: the bees spread honey, and honey is good.

**How it plays.** A hive blocker sits on the board. At the end of each move the bees land on
a fruit and coat it in honey. Match a honeyed fruit to collect honey drops. The goal is N drops.
A hive can be broken by nearby matches, but then the honey stops, so the player decides when.

**Reuses.** The spread step in `TurnEffects.SpreadJam` (same "pick a neighbouring fruit"
logic), `ObstacleKind` for the hive (hit points like crates), an overlay or floor flag for
honeyed fruit, and a counter like the existing `Notify*` ones.

**New work: M.** Hive piece and art, honeyed-fruit marker, bee flight effect, tuning so spread
speed is pleasant.

**Introduce:** level 52, after jam (48). Teach it with the bee character.

**Fatigue value.** Spreading blockers in the game so far are threats. This one is a resource,
which reverses the player's instinct.

---

## 7. Weather Days

**Pitch.** Today's weather changes the board a little.

**How it plays.** A level can carry one weather modifier, shown with an icon in the start
popup and particles on the backdrop.
- **Rain:** after some moves, a few random cells get wet. Wet cells count as watered for
  Sprout & Water and as half-washed for Clean stains.
- **Wind:** gravity shifts direction for one move, with an arrow warning one move ahead.
- **Frost:** every few moves a random plain fruit freezes (one ice layer).
- **Sunshine:** a small helper, such as one free cascade bonus or a chance of a striped fruit
  on the next refill.

**Reuses.** The gravity shift fields on `LevelInfo` (interval, trigger item, sequence) for wind;
`OverlayKind.Ice` placement from `TurnEffects` for frost; `FruitBackdrop` for weather
particles; the start popup's mode badge area for the icon.

**New work: S-M.** A weather field on `LevelInfo`, a hook in `TurnEffects`, backdrop particles
per world. Each weather type is small; together they are a steady supply of variation.

**Introduce:** rain and frost from level 30; wind from 58 (gravity arrives at 56).

**Fatigue value.** Weather multiplies every other mode. One Collect level with frost and one
with wind are very different, without a new engine rule per combination.

---

## 8. Sheep Herding

**Pitch.** Guide the lambs into the pen.

**How it plays.** Lambs are pieces that stay where they are (gravity doesn't move them).
Swapping a lamb with a neighbouring fruit always works and moves it one cell, so the player
steers lambs toward pen cells marked on the board, while still making matches to refill. Move
counts are tight, so these levels are puzzles.

**Reuses.** The rule that specials can swap without making a match; locked piece handling from
`FreedomLockSystem`; streams from `TurnEffects` (a stream can carry a lamb and help or get in
the way); `FloorKind` for the pen cells.

**New work: M-L.** An "anchored" flag in `GravityResolver`, swap validation for lambs, pen
floor, a puzzle-style generator (Candy Crush's "Puzzle" subtype is the nearest comparison) and
a solver check so each board is winnable.

**Introduce:** level 68, rarely (about once per chapter after that).

**Fatigue value.** Plans a route, not a match. A rare, pure puzzle level is a strong change of
pace.

---

## 9. Egg Hatch

**Pitch.** Keep the eggs warm until the chicks hatch.

**How it plays.** Eggs are locked pieces on the board. Each pop in the eight cells around an
egg warms it. When it has been warmed enough it cracks and a chick hatches, which gives a small
bonus (a striped effect, or a chick added to the player's collection on its first hatch).

**Reuses.** `GameMode.Freedom` and `FreedomLockSystem` exactly: lock levels become warmth
levels and `NotifySpecialReleased` counts hatched eggs. Nothing in the rules changes.

**New work: S.** Egg art and crack stages, a hatch animation, a reward hook. It is a farm
re-skin of Freedom with a payoff.

**Introduce:** level 90 (with Freedom), and as the Freedom look on all farm worlds.

**Fatigue value.** Little rule change, but a mode that is currently the least cute becomes the
most charming, and hatching ties into the characters collection.

---

## 10. Juice Press

**Pitch.** Fill the barrels with the right juice.

**How it plays.** Two fruit-coloured sources (orange and grape) flow into the board. Each
cell to fill is marked with a barrel colour. The player pops fruit to let each juice spread to
the right barrels. Cells filled with the wrong juice need to be drained by another pop before
they count.

**Reuses.** `LiquidSystem` (spread from a source into popped cells, `SlotFilled` and `Reset`
events, `FilledCount`), `NotifySlotFilled`, the Liquid renderer and `FluidSettings`.

**New work: M.** More than one liquid in `LiquidSystem` with a colour per source, a barrel
marker per target cell, and a fluid colour setting per liquid. It depends on the base Liquid
mode (finished: `LiquidBinder` draws the juice without scene wiring).

**Introduce:** level 100, after Liquid (96).

**Fatigue value.** Liquid is already one of the rarest modes. Two flows to direct makes the
second Liquid level feel new.

---

## 11. Barn Raising

**Pitch.** One level, three stages, and a barn that goes up as you play.

**How it plays.** A level has a list of goals played in order on the same board: for example
clear the crates (frame), collect planks (walls), reach a score (roof). Finishing a stage
raises the next part of the barn in the backdrop and adds a few moves. Stars depend on
finishing all stages.

**Reuses.** Demolish, Pieces and Target goals, with `ObjectiveTracker` holding a list instead
of one goal; `ExtraGoal` shows a precedent for modifying goals mid-level; `FruitBackdrop` for
the building art.

**New work: M-L.** A stage list on `LevelInfo`, tracker and HUD support for moving to the next
goal, and a result screen that accounts for all stages.

**Introduce:** level 100, then as a chapter centrepiece about every third chapter.

**Fatigue value.** A long level with its own story arc, unlike the standard single-goal level.

---

## 12. Scarecrow Boss (Crow Raid)

**Pitch.** A crow is raiding the field: drive it off before it eats the crop.

**How it plays.** A large crow sits on several cells at the top. It has hit points shown as a
health bar. Only special fruit and blasts hurt it (like stone). Every few moves it swoops and
drops a patch of jam or steals a few fruit. The goal is to beat it in the allowed moves.
Smaller "scarecrow" versions use a multi-cell blocker with no attack.

**Reuses.** `ObstacleKind.Stone` for the special-only damage rule, Demolish for the goal,
`TurnEffects` for the periodic attack (jam spread code already exists), `GameEvents` for
damage reactions, and the creature art for the crow.

**New work: L.** A multi-cell obstacle, a boss HP bar and attack schedule, attack and defeat
animations, and Level Agent support for evaluating boss levels.

**Introduce:** level 60, then the last level of every chapter (moving the boss one level if it
would land on an intro level such as 40 or 80).

**Fatigue value.** Gives every chapter a finale to aim for, and gives specials a clear job.

---

## 13. Character Assist

**Pitch.** Bring a friend: each creature has one helpful trick per level.

**How it plays.** The player picks one unlocked creature before the level. Matches charge it;
when the meter is full, tap it to use its ability once. Ideas: the bunny hops to reshuffle,
the bee pollinates a random fruit into a striped one, the hedgehog rolls across a row, the
puppy digs out a stain, the kitten swaps two fruit for free, the frog licks away all fruit of
a chosen colour, the chick pecks one blocker.

**Reuses.** The farm creature collection and avatar loading, `GameEvents` pop broadcasts to
charge the meter, and existing striped/bomb/line effects in `FruitFX` for the abilities.

**New work: M.** Meter and button in the HUD, eight to twelve small abilities, an unlock
path, and a Level Agent setting so levels can be tuned with and without assist.

**Introduce:** level 15, with the first creature. More unlock with area progress.

**Fatigue value.** It gives the player a decision before the level starts and a moment of
control inside it, and it makes the characters matter beyond decoration.

---

## 14. Night Market

**Pitch.** After the chapter's last level, the market opens for 30 seconds of free play.

**How it plays.** An optional bonus board with no move limit and a short timer. Swaps are
free and there is no fail state. The score becomes coins or star-chest progress. Players who
skip it lose nothing.

**Reuses.** Timed board support (levels can already be timed), the *Fruit Frenzy!* bonus round
effects, and the existing game-over and results flow.

**New work: M.** A distinct presentation (night backdrop, lanterns), reward mapping, and an
entry point from the chapter-end popup.

**Introduce:** level 30, then after every chapter's last level.

**Fatigue value.** A fast, low-pressure change of tempo after the hardest level of a chapter.

---

## 15. Daily Farm Chores

**Pitch.** Three small jobs a day, each a reason to open the game.

**How it plays.** Examples: pop 40 apples, make two striped fruit, win a Thaw level, finish a
level with moves to spare. Finishing all three opens a chest. Chores pick from modes the
player has unlocked.

**Reuses.** `GameEvents` already broadcasts pops, cascades and tile hits, so most chores are
counters on existing events.

**New work: S-M.** A chore list, daily reset, progress storage, and a small panel on the map.

**Introduce:** at launch.

**Fatigue value.** It steers players into modes they might skip and gives an easy daily goal.

---

## 16. Seasonal Fair Events

**Pitch.** The county fair comes to town for a week.

**How it plays.** A limited-time set of levels with a seasonal look (spring blossom, summer
fair, harvest festival, winter market), a special event fruit or goal, and a reward track.
Levels are generated from a fixed seed so every player sees the same ones.

**Reuses.** `LevelGenerator` with a seed and event-specific weights in `Pick`; `FruitBackdrop`
atlases for seasonal art; the cloud loading screen and map for the entry.

**New work: L.** Live operations: an event calendar, remote config or a downloadable level
pack, event art, reward tracks, and analytics.

**Introduce:** after the launch content is stable.

**Fatigue value.** New look and rules on a schedule. It gives lapsed players a reason to return.

---

## Pacing plan to avoid fatigue

### Per-chapter rhythm

Each chapter is 20 levels. The generator already targets a dip in win rate at levels ending
in 5 and 0, a small lift on levels ending in 1 and 6, and never picks the same mode three
times in a row. The plan builds on that:

| Levels in chapter | Role |
|---|---|
| 1 | Breather: easy, often a new backdrop and a short story beat. |
| 2-4 | Build: normal difficulty, different modes each. |
| 5 | First hard level of the chapter. |
| 6 | Breather after the hard one. |
| 7-9 | Build: introduce or revisit a mechanic. |
| 10 | Medium-hard. Good place for a Night Market invitation or a chest. |
| 11 | Breather. |
| 12-14 | Build: mix modifiers (weather, gravity). |
| 15 | The chapter's hard level: lowest target win rate. |
| 16 | Breather. |
| 17-19 | Build: a rare mode (Sheep, Barn Raising) fits here. |
| 20 | Boss or celebration, then Night Market. |

Rules to keep:
- Never three levels of the same mode in a row (already enforced by `PlanModes`). Extend it
  so the same modifier (for example frost) doesn't appear three times running.
- A breather level follows every hard level.
- New mechanic intro levels are easy. `TargetWin` already keeps them at 0.9 or above; the
  new intros in this document should use the same path.
- A boss or celebration ends each chapter. If it would land on an intro level, move one of
  them.
- Two rare modes never meet back to back.

### Meta layers

- **Area restoration.** Stars pay for repairs and decorations in each area (a fence, a pond,
  a windmill), so each world becomes the player's farm.
- **Character collection.** Creatures unlock with area progress (for example a new creature at
  each area milestone), and hatch through Egg Hatch levels. Each can be chosen for Character
  Assist.
- **Star chests.** Stars fill a bar that pays a chest; replaying for three stars has a point.
- **Daily chores** (proposal 15): a small daily habit.
- **Seasonal events** (proposal 16): a scheduled reason to return.

Order matters: area restoration and character collection give the long-term reason to play;
chests and chores give the daily one; events give the seasonal one.

### Mix by range

| Levels | Main diet | New flavour |
|---|---|---|
| 1-30 | Collect, Score, first blockers, Thaw, Clean | Harvest Basket, Sprout & Water, first Character Assist |
| 31-60 | Adds Unchain, streams, jam | Mystery Crates, Feed the Animals, Seed Drop, Beehive, rain and frost, first boss |
| 61-100 | Gravity variants, stone, loops, Freedom, Liquid | Wind, Sheep Herding, Egg Hatch look, Juice Press |
| 100+ | Everything mixed under the generator's feature budget | Barn Raising, bosses each chapter, events |

---

## Recommended next 3 to build

1. **Weather Days.** It has the best return for the work. It reuses the gravity shift and ice
   code, each type is small, and it changes every mode. The start popup already has room for
   an icon, and the backdrops already animate, so rain and wind are cheap to show. It also
   prepares Sprout & Water.
2. **Seed Drop.** It is the one proposal that changes how players read the board (columns
   and routes, not just matches), and the pieces it needs already exist: falling, spawners,
   streams and non-matching pieces. It slots straight after the stream levels.
3. **Scarecrow Boss.** It gives every chapter an ending and uses specials in a way the rest of
   the game doesn't demand. It is the largest of the three, so start the multi-cell obstacle
   early, and use the creature art the update just added.

Quick wins to slot in alongside, each about a few days: **Harvest Basket**, **Mystery Crates**,
the **Egg Hatch** re-skin of Freedom, and **Daily Farm Chores**.

Next after those: **Character Assist**, because the creature collection now exists and
this is what makes it part of play.
