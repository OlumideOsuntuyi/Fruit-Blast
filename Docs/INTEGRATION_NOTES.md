# Integration notes (from the previous README)

These sections are kept verbatim from the README that shipped before the level, backdrop and
tooling work. Some of the `MatchBoard` edits listed below may already be applied in the current
code; check before re-applying. The current overview lives in the [README](../README.md).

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

**4. Liquid before-gravity hook (applied)** — in `OnClear()`, just before `popping = false;` and
`await CheckGravity();`:
```csharp
if (checkGrav)
{
    GameEvents.RaiseBeforeGravity(matchedItems);
    popping = false;
    await CheckGravity();
}
```
`LevelModeRunner` passes it on to `LiquidSystem.OnBeforeGravity`. The liquid is drawn by
`LiquidBinder` / `LiquidRenderer` with no scene setup.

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
