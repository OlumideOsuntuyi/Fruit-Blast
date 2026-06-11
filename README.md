# FruitBlast

A match-3 puzzle game for Android, built in Unity. This repository contains the gameplay
engine, a modular game-mode system, an event-driven UI layer, and local save/resume support.

> **Engine status:** This is a working game that has been incrementally refactored. The match
> engine (`BoardContent`) and board orchestrator (`MatchBoard`) are the original systems; the
> data layer, item view, game modes, UI panels, and persistence were rewritten/added around
> them without changing existing public contracts.

---

## Requirements

- **Unity** 2021.3 LTS or newer (the code uses C# 9 features: target-typed `new`,
  switch expressions, `is not`, the `^1` index-from-end operator).
- **TextMeshPro** (UI panels).
- **Platform:** Android (touch input), with mouse fallback for the editor.

---

## Project layout

All scripts are flat (no folders). Key files:

**Data & level definition**
- `BoardInfo.cs` — board layout (slot grid) and difficulty scoring.
- `LevelInfo.cs` — a level: board, moves, objective fields, modifiers, optional seed.
- `GameMode.cs` — the four objective modes (`Pieces`, `Target`, `Freedom`, `Liquid`).
- `GameData.cs` — runtime per-game state (score, moves, objective, restore).
- `Slot.cs` — a single board cell's logical state (id, phase, lock level).

**Match engine (original)**
- `BoardContent.cs` — match detection, gravity, specials, shuffle.
- `MatchBoard.cs` — board orchestration, input, swap/pop flow.

**Item view**
- `Match.cs` — the tile MonoBehaviour: movement, resize, pop animations, pop callbacks.
- `ItemAnimator.cs` — selectable pop animations (shrink, curve-zoom, shake, stretch, stack, fall).
- `PopContext.cs` — the data struct broadcast on every pop.

**Modes & modifiers**
- `ObjectiveTracker.cs` — evaluates the active win condition.
- `LevelModeRunner.cs` — scene orchestrator that activates the right systems per level.
- `FreedomLockSystem.cs` — Freedom mode (locked specials released by adjacent breaks).
- `LiquidSystem.cs` — Liquid mode (background fill of empty/popped cells).
- `MatchRandom.cs` — seed application for reproducible boards.

**UI (event-driven)**
- `GameEvents.cs` — broadcast hub between engine and UI/systems.
- `GameHudPanel.cs` — score / moves / objective / stars.
- `GameResultPanel.cs` — win/lose result with score count-up.
- `GameLoadingPanel.cs` — loading overlay.

**Persistence**
- `SaveSystem.cs` — local storage under `persistentDataPath/local/`.
- `GameSnapshot.cs` — serializable in-progress game state (capture/restore).
- `Gameplay.cs` — top-level controller and entry points (`OnClickPlay`, `ResumeGame`).

---

## Game modes

Exactly one **objective** is active per level (`LevelInfo.mode`). **Modifiers** stack on top.

| Mode | Goal | Key fields |
|------|------|------------|
| **Pieces** *(default)* | Collect N tiles of a target type | `targetType`, `targetTypeAmount` |
| **Target** | Reach a target score | `targetScore` |
| **Freedom** | Release N locked specials by breaking pieces in their 8-neighbourhood | `freedomReleaseAmount`, `freedomLockLevels` |
| **Liquid** | Fill N slots with flowing liquid | `liquidFillAmount` |

**Gravity-shift modifier** (stacks with any mode): set `gravityShiftEnabled` and either
`gravityShiftInterval` (seconds) and/or `gravityShiftTriggerItem` (item id whose clear shifts
gravity). Provide an optional `gravityShiftSequence`, or the default ring
(down → left → up → right) is used.

`GameMode.Pieces` is value `0` on purpose, so levels serialized before the mode field existed
load and play identically.

---

## Scene setup

1. Add the **`LevelModeRunner`** component to a persistent gameplay object. It self-activates
   when a level enters the running state and tears down when it ends — no wiring required.
2. Add the UI panels (`GameHudPanel`, `GameResultPanel`, `GameLoadingPanel`) and assign their
   serialized references. They subscribe to `GameEvents` automatically.
3. Ensure a `Gameplay` controller is present (it owns the item registry and entry points).

---

## Item view: resize, animations, callbacks

```csharp
// Resize
match.SetWorldSize(0.9f);              // render at a target world size
match.SetScaleMultiplier(1.2f);        // layer on top of authored size
Match.SetAllItemSizes(0.9f);           // every live tile
Match.SetAllScaleMultipliers(1.2f);

// Pop with an explicit cause/animation
match.Pop(PopMethod.Bomb, ItemPopAnimation.Shake);

// Listen to pops anywhere (scoring, FX, objectives)
Match.AnyPopped += ctx =>
    Debug.Log($"{ctx.itemId} popped via {ctx.method} at {ctx.boardPosition}");
```

`PopContext` carries world position, board position, item id, phase, cause, animation, and combo.

---

## Save & resume

- The game autosaves on `OnApplicationPause(true)` and `OnApplicationQuit` while running/paused.
- Saves live at `persistentDataPath/local/game.save` (JSON).
- `Gameplay.ResumeGame()` restores the board, score, moves, gravity, and objective progress.
- **Timed boards cannot be resumed:** if the saved game is timed (`maxTime > 0`), `ResumeGame()`
  goes straight to the result panel instead.
- Wire a "Continue" button to `ResumeGame()` and gate its visibility on `Gameplay.HasResumableGame`.

---

## Deterministic boards (seeds)

Set `LevelInfo.useSeed = true` and a `seed` to make a board's fill reproducible. The seed is
applied via `MatchRandom.Resolve(level)` just before the board is built. Non-seeded levels still
record the generated seed so a specific board can be reproduced later.

---

## Required `MatchBoard` integration edits

The new systems are wired through `GameEvents`. Apply these small edits to `MatchBoard`:

**1. Mode-aware win check** — in `Update()`:
```csharp
// was: if (info.Popped() >= info.data.targetTypeAmount)
if (info.IsObjectiveComplete())
    info.state = GameData.GameState.target_reached;
```

**2. Fix `async void Update` re-entrancy** — guard the end-game await:
```csharp
private bool endingGame;
// inside Update, replace the end-game block with:
if (!endingGame && info.state is GameData.GameState.target_reached
                              or GameData.GameState.target_failed)
{
    endingGame = true;
    await HandleEndGame();
    endingGame = false;
}
```

**3. HUD/loading via events** — replace `UI.Update(info);` at the end of `Update()` with:
```csharp
GameEvents.RaiseTick(info);
```
and in `CreateBoard()` (once `state` becomes `running`) add:
```csharp
GameEvents.RaiseLevelStarted(info);
```
(You can delete the old `UI.targetItem.sprite = …` / `UI.loadingScreen.OnClose()` lines.)

**4. Liquid before-gravity hook** — in `OnClear()`, just before `await CheckGravity();`:
```csharp
if (checkGrav)
{
    GameEvents.RaiseBeforeGravity(matchedItems);
    await CheckGravity();
}
```

**5. Result panel via events** — where the game ends (in `HandleEndGame` / `UseRemainingMoves`),
keep your `Player`/`PlayerHistory` submission and add:
```csharp
bool won = info.IsObjectiveComplete();
int stars = LevelInfo.CalculateStars(info.CurrentScore, info.data.targetScore);
GameEvents.RaiseGameOver(new GameOverInfo(won, info.level, info.CurrentScore,
                                          info.data.targetScore, stars));
```

**6. (Optional) instant gravity reflow** for the gravity-shift modifier:
```csharp
public void ApplyGravityNow() => _ = CheckGravity();
```

---

## Building for Android

1. `File → Build Settings → Android`.
2. Set the package name and minimum API level in **Player Settings**.
3. Connect a device (USB debugging) or build an APK/AAB.

---

## License

Add your license here.
