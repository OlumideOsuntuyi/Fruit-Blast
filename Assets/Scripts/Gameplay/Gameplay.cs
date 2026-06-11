using System.Collections;
using System.Collections.Generic;

using FruitBlast;

using LostOasis;

using UnityEngine;

/// <summary>
/// Top-level gameplay controller and entry point. Owns the match-item registry and the
/// level start / resume flows. UI is handled by separate panels listening to
/// <see cref="GameEvents"/>; this class only drives the board and persistence.
/// <para>Class name and the <see cref="items"/>/<see cref="Instance"/>/<see cref="board"/>
/// surface are preserved so existing references keep working.</para>
/// </summary>
public class Gameplay : Singleton<Gameplay>
{
    private static MatchBoard board => MatchBoard.Instance;
    internal static Dictionary<int, MatchItem> items = new();
    [SerializeField] private List<MatchItem> _allMatchItems = new();

    /// <summary>True while a level is actively in play.</summary>
    public bool isPlaying =>
        board._info != null &&
        board._info.state is not (GameData.GameState.none or GameData.GameState.quit);

    /// <summary>True if a saved in-progress game exists to resume.</summary>
    public bool HasResumableGame => SaveSystem.HasSavedGame();

    private void Awake()
    {
        foreach (var item in _allMatchItems)
        {
            // add list item to dict
            if (!items.ContainsKey(item.itemID))
            {
                items.Add(item.itemID, item);
            }
        }
    }

    private void OnEnable() => GameEvents.GameOver += OnAnyGameOver;
    private void OnDisable() => GameEvents.GameOver -= OnAnyGameOver;

    // ── Entry points ────────────────────────────────────────────────────────────
    /// <summary>Starts the currently-selected level fresh. (Level-select "Play" button.)</summary>
    public void OnClickPlay()
    {
        if (isPlaying) return;

        SaveSystem.ClearGame(); // a fresh start invalidates any previous resume point
        var level = DeepCopyHelper.DeepCopy(LevelGroup.Instance.Levels[LevelSelector.Instance.currentLevel]);
        level.seed = MatchRandom.Resolve(level); // deterministic if the level opted in; recorded either way
        board.StartMatchBoard(new GameData(level));
    }

    /// <summary>
    /// Resumes a saved in-progress game. Timed boards cannot be resumed — instead the result
    /// panel is shown for the saved score (per design). Place this alongside the other entry
    /// points (level select / main menu "Continue" button).
    /// </summary>
    public void ResumeGame()
    {
        if (isPlaying) return;

        var snap = SaveSystem.LoadGame();
        if (snap == null || !snap.valid) return;

        // Timed boards: no mid-game resume → go straight to the result panel.
        if (snap.maxTime > 0)
        {
            SaveSystem.ClearGame();
            int stars = LevelInfo.CalculateStars(snap.score, snap.targetScore);
            GameEvents.RaiseGameOver(new GameOverInfo(
                won: false, level: snap.level, score: snap.score,
                targetScore: snap.targetScore, stars: stars, fromExpiredResume: true));
            return;
        }

        if (snap.level < 0 || snap.level >= LevelGroup.Instance.Levels.Count)
        {
            SaveSystem.ClearGame();
            return;
        }

        var level = DeepCopyHelper.DeepCopy(LevelGroup.Instance.Levels[snap.level]);
        var info = new GameData(level);
        info.RestoreProgress(snap.movesLeft, snap.score, snap.gravity, snap.collected,
                             snap.freedomReleased, snap.liquidFilled);

        board.StartMatchBoard(info);
        StartCoroutine(RestoreWhenReady(snap));
    }

    /// <summary>Waits for the board to finish building, then stamps the saved tiles onto it.</summary>
    IEnumerator RestoreWhenReady(GameSnapshot snap)
    {
        float timeout = 10f;
        while (board._info == null || board._info.state != GameData.GameState.running)
        {
            timeout -= Time.deltaTime;
            if (timeout <= 0f) yield break;
            yield return null;
        }
        snap.ApplyTo(board.board);
        SaveSystem.ClearGame(); // consumed
    }

    // ── Persistence lifecycle ────────────────────────────────────────────────────
    private void OnApplicationPause(bool paused)
    {
        if (paused) AutoSave();
    }

    private void OnApplicationQuit() => AutoSave();

    /// <summary>Snapshots a running/paused game so it can be resumed on next launch.</summary>
    void AutoSave()
    {
        if (board == null) return;
        var info = board._info;
        if (info == null) return;

        if (info.state is GameData.GameState.running or GameData.GameState.paused)
            SaveSystem.SaveGame(GameSnapshot.Capture(info, board.board));
    }

    void OnAnyGameOver(GameOverInfo _) => SaveSystem.ClearGame();

    /// <summary>Legacy hook retained for compatibility.</summary>
    public void OnGameOver() 
    { 

    }
}