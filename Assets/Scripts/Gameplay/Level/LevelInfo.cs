using System.Collections.Generic;

using FruitBlast;

using UnityEngine;

[System.Serializable]
public class LevelInfo
{
    public int level;
    public int board;

    /// <summary>
    /// The level's own board, when it has one (Board Creator / Level Agent levels). Legacy
    /// levels leave this null and use the shared <see cref="BoardGroup"/> board at <see cref="board"/>.
    /// </summary>
    [System.Runtime.Serialization.OptionalField] public BoardInfo layout;

    public BoardInfo boardInfo =>
        layout != null && layout.rows != null && layout.rows.Count > 0 ? layout : BoardGroup.Instance.boards[board];

    /// <summary>Backdrop theme index (0 = automatic by chapter).</summary>
    [System.Runtime.Serialization.OptionalField] public int backdrop;

    /// <summary>
    /// Goal for the tile objectives (Thaw / Unchain / Clean / Demolish). 0 = everything of that
    /// kind on the board.
    /// </summary>
    [System.Runtime.Serialization.OptionalField] public int tileGoal;

    /// <summary>Win rate the Level Agent's bot achieved with <see cref="maxMoves"/> (0 = not simulated).</summary>
    [System.Runtime.Serialization.OptionalField] public float agentWinRate;

    /// <summary>Short label for the tools ("agent", "hand", …).</summary>
    [System.Runtime.Serialization.OptionalField] public string designer;
    public int maxMoves;
    public int maxTime;
    public int targetScore;
    public int targetTypeAmount;
    public int targetType;
    public Gravity gravity = Gravity.down;
    public List<int> acceptableTypes = new();

    [Header("Determinism")]
    /// <summary>When true, the board fill/generation uses <see cref="seed"/> so the layout repeats exactly.</summary>
    public bool useSeed = false;
    /// <summary>Seed applied to the RNG before the board is built (only used when <see cref="useSeed"/>).</summary>
    public int seed = 0;

    /// <summary>True for time-limited boards (resume is disabled for these).</summary>
    public bool IsTimed => maxTime > 0;

    // ── Mode & objective (additive; defaults reproduce the original behaviour) ──
    /// <summary>Win condition for this level. Defaults to <see cref="GameMode.Pieces"/>.</summary>
    public GameMode mode = GameMode.Pieces;

    [Header("Freedom mode")]
    /// <summary>How many locked specials must be released to win.</summary>
    public int freedomReleaseAmount = 6;
    /// <summary>Starting lock level of each freedom special (drops by 1 per adjacent break).</summary>
    public int freedomLockLevels = 3;

    [Header("Liquid mode")]
    /// <summary>How many slots the liquid must fill to win.</summary>
    public int liquidFillAmount = 20;
    /// <summary>How many slots the liquid starts in (0 or 1 = one; more makes the fill easier).</summary>
    [System.Runtime.Serialization.OptionalField] public int liquidSources;
    /// <summary>Juice flavour (colour) of the liquid: 1 orange, 2 berry, 3 apple, 4 grape; 0 = picked by level.</summary>
    [System.Runtime.Serialization.OptionalField] public int liquidFlavour;

    // ── Modifiers (stackable, independent of mode) ──────────────────────────────
    [Header("Gravity-shift modifier")]
    /// <summary>Enables periodic / triggered gravity direction changes.</summary>
    public bool gravityShiftEnabled = false;
    /// <summary>Seconds between automatic gravity shifts. 0 disables the timer.</summary>
    public float gravityShiftInterval = 0f;
    /// <summary>Item id whose clear triggers a gravity shift. -1 disables the trigger.</summary>
    public int gravityShiftTriggerItem = -1;
    /// <summary>Optional explicit gravity cycle. When empty a default ring is used.</summary>
    public List<Gravity> gravityShiftSequence = new();

    public float difficulty;
    public float Difficulty
    {
        get
        {
            difficulty = GetDifficulty();
            return difficulty;
        }
    }
    public const int SCORE_MULTIPLIER = 1000;
    public const int TIME_MULTIPLIER = 30;

    /// <summary>The numeric goal for the active mode (amount of pieces/specials/slots, or target score).</summary>
    public int ObjectiveGoal() => mode switch
    {
        GameMode.Target => targetScore,
        GameMode.Pieces => targetTypeAmount,
        GameMode.Freedom => freedomReleaseAmount,
        GameMode.Liquid => liquidFillAmount,
        GameMode.Thaw or GameMode.Unchain or GameMode.Clean or GameMode.Demolish => TileGoal(),
        _ => targetTypeAmount
    };

    /// <summary>Human-readable goal description for HUD/objective panels.</summary>
    public string GoalText() => mode switch
    {
        GameMode.Target => $"Score {targetScore:N0}",
        GameMode.Pieces => $"Collect {targetTypeAmount}",
        GameMode.Freedom => $"Free {freedomReleaseAmount}",
        GameMode.Liquid => $"Fill {liquidFillAmount} with juice",
        GameMode.Thaw => $"Thaw {TileGoal()}",
        GameMode.Unchain => $"Unchain {TileGoal()}",
        GameMode.Clean => $"Clean {TileGoal()}",
        GameMode.Demolish => $"Clear {TileGoal()}",
        _ => $"Collect {targetTypeAmount}"
    };

    /// <summary>The tile-objective goal: <see cref="tileGoal"/>, or every matching tile on the board.</summary>
    public int TileGoal()
    {
        if (tileGoal > 0) return tileGoal;
        var b = boardInfo;
        if (b == null || b.rows == null) return 0;
        int n = 0;
        foreach (var r in b.rows)
            foreach (var c in r.columns)
            {
                switch (mode)
                {
                    case GameMode.Thaw: if (c.Overlay == OverlayKind.Ice) n++; break;
                    case GameMode.Unchain: if (c.Overlay == OverlayKind.Chain) n++; break;
                    case GameMode.Clean: if (c.Floor != FloorKind.None) n++; break;
                    case GameMode.Demolish: if (c.Obstacle != ObstacleKind.None) n++; break;
                }
            }
        return n;
    }

    public float GetDifficulty()
    {
        float gravScore = 0;
        float targetScore = 0;
        float moveScore = Mathf.LerpUnclamped(5, 50, 1 - Mathf.InverseLerp(LevelGroup.MIN_MOVE + LevelGroup.MOVE_REDUCTION, LevelGroup.MAX_MOVE + LevelGroup.MOVE_INCREMENT, maxMoves));
        float typeScore = Mathf.Lerp(5, 20, Mathf.InverseLerp(3, 6, acceptableTypes.Count));
        switch (gravity)
        {
            case Gravity.down: gravScore += 10; break;
            case Gravity.up: gravScore += 12; break;
            case Gravity.right: gravScore += 14; break;
            case Gravity.left: gravScore += 14; break;
        }
        float range = Mathf.InverseLerp(LevelGroup.scoreMultipliers[0] * SCORE_MULTIPLIER, LevelGroup.scoreMultipliers[^1] * SCORE_MULTIPLIER, targetScore);
        targetScore = Mathf.LerpUnclamped(5, 40, range);

        float range2 = Mathf.InverseLerp(6, 15, targetTypeAmount);
        targetScore += Mathf.LerpUnclamped(5, 40, range2);

        return (targetScore * 1f) * (moveScore * 1.0f) * (typeScore * 1f) * (boardInfo.difficulty) * (gravScore * 1f);
    }

    public static int CalculateStars(float score, float targetScore)
    {
        float percentage = (score / targetScore) * 100;

        if (percentage >= 100) return 3;  // 100%+  → 3 stars
        else if (percentage >= 70) return 2;   // 70%+   → 2 stars
        else if (percentage >= 50) return 1;   // 50%+   → 1 star
        else return 0;                          // <50%   → 0 stars
    }

    public enum Gravity { down, up, left, right }
}

[System.Serializable]
public class TargetInfo
{
    public TargetType type;
    public Sprite icon;
    public List<Sprite> items;
    public bool affectedByGravity;
    public bool popsOnTop;
    public int[] range;
    public int GetRandomAmount()
    {
        return Random.Range(range[0], range[^1]);
    }
    public enum ObjectiveMode { }
}

[System.Serializable]
public class TargetType
{
    public int id;
    public string name;
    public string goalString;
}
