using System.Collections.Generic;

using LostOasis;

using UnityEngine;

namespace FruitBlast
{
    [System.Serializable]
    public class GameData
    {
        public int level;
        [SerializeField] private int moves = 30;
        [SerializeField] private LevelInfo levelData = new();
        [SerializeField] private int _curr_score = 0;
        public GameState state = GameState.none;
        public BoardInfo boardInfo;

        private float startTime, endTime;
        public Vector2Int size => new Vector2Int(levelData.boardInfo.x, levelData.boardInfo.y);

        public int CurrentScore => _curr_score;
        public int MovesLeft => moves;
        public int TargetScore => data.targetScore;
        public int TimeSpent => Mathf.RoundToInt(Time.time - startTime);
        public float TimeLeft => (endTime > startTime) ? endTime - startTime : 9999999;

        public LevelInfo data => levelData;

        /// <summary>Evaluates the active level's mode/objective.</summary>
        public ObjectiveTracker objective;

        private Dictionary<int, float> PoppedAmount = new Dictionary<int, float>();

        public GameData(LevelInfo levelData)
        {
            level = levelData.level;
            this.levelData = levelData;
            moves = levelData.maxMoves;
            startTime = Time.time;
            endTime = startTime + levelData.maxTime;
            PoppedAmount = new();
            state = GameState.begin;
            boardInfo = DeepCopyHelper.DeepCopy(levelData.boardInfo);
            objective = new ObjectiveTracker(this);
        }

        public void OnPop(Slot pop, int combo)
        {
            if (moves < data.maxMoves)
            {
                int id = pop.item.itemID;
                if (pop.phase is MatchItem.Phase.target)
                {
                    if (!PoppedAmount.ContainsKey(id))
                        PoppedAmount.Add(id, 0);
                    PoppedAmount[id] += 1;
                    _curr_score += Mathf.RoundToInt(pop.details.reward * Mathf.Pow(combo, 0.85f));
                }
                else
                {
                    _curr_score += Mathf.RoundToInt(pop.details.reward * Mathf.Pow(combo, 0.65f));
                }
            }
        }

        public void UseMove() => moves -= 1;

        public float GetScoreProgress() => (CurrentScore * 1f) / data.targetScore;

        public int Popped()
        {
            float amount = 0;
            _ = PoppedAmount.TryGetValue(data.targetType, out amount);
            return (int)amount;
        }

        // ── Objective surface (mode-aware) ──────────────────────────────────────
        /// <summary>True when the active mode's win condition is met. Replaces the hard-coded
        /// "Popped() >= targetTypeAmount" win check in MatchBoard.</summary>
        public bool IsObjectiveComplete() => objective != null && objective.IsComplete;

        /// <summary>Objective progress, 0..1.</summary>
        public float ObjectiveProgress() => objective?.Progress ?? 0f;

        /// <summary>Current objective value in mode units.</summary>
        public int ObjectiveCurrent() => objective?.Current ?? 0;

        /// <summary>Objective goal value in mode units.</summary>
        public int ObjectiveGoal() => objective?.Goal ?? 0;

        /// <summary>HUD-ready objective text, e.g. "12 / 20".</summary>
        public string ObjectiveText() => objective?.Text ?? string.Empty;

        // ── Save / resume ────────────────────────────────────────────────────────
        /// <summary>
        /// Restores in-progress state from a saved snapshot. The board grid is restored
        /// separately (see BoardRestore); this restores moves, score, gravity and objective
        /// progress for every mode.
        /// </summary>
        internal void RestoreProgress(int movesLeft, int score, int gravity, int collected,
                                      int freedomReleased, int liquidFilled)
        {
            moves = movesLeft;
            _curr_score = score;
            data.gravity = (LevelInfo.Gravity)gravity;
            PoppedAmount[data.targetType] = collected;
            objective?.Restore(freedomReleased, liquidFilled);
        }

        public enum GameState { none, begin, beginning, running, paused, target_failed, target_reached, using_last_moves, quit };
    }
}