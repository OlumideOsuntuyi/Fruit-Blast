using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Serializable snapshot of an in-progress game, sized for fast save/restore and
    /// JsonUtility (flat int lists only — no dictionaries or multidimensional arrays).
    /// </summary>
    [System.Serializable]
    public class GameSnapshot
    {
        public bool valid;
        public int level;
        public int mode;          // (int)GameMode
        public int score;
        public int movesLeft;
        public int maxTime;       // > 0 => timed (resume not allowed)
        public int gravity;       // (int)LevelInfo.Gravity
        public int targetScore;
        public int collected;     // Pieces-mode progress
        public int freedomReleased;
        public int liquidFilled;
        public int seed;

        public int width;
        public int height;
        public List<int> ids = new();
        public List<int> phases = new();
        public List<int> lockLevels = new();

        int Index(int x, int y) => x * height + y;

        /// <summary>Captures the current game and board into a fresh snapshot.</summary>
        public static GameSnapshot Capture(GameData game, GameBoard board)
        {
            var size = game.size;
            var s = new GameSnapshot
            {
                valid = true,
                level = game.level,
                mode = (int)game.data.mode,
                score = game.CurrentScore,
                movesLeft = game.MovesLeft,
                maxTime = game.data.maxTime,
                gravity = (int)game.data.gravity,
                targetScore = game.data.targetScore,
                collected = game.Popped(),
                freedomReleased = game.objective?.SpecialsReleased ?? 0,
                liquidFilled = game.objective?.SlotsFilled ?? 0,
                seed = game.data.seed,
                width = size.x,
                height = size.y
            };

            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var slot = board.Get(x, y);
                    s.ids.Add(slot.id);
                    s.phases.Add((int)slot.phase);
                    s.lockLevels.Add(slot.lockLevel);
                }

            return s;
        }

        /// <summary>Writes this snapshot's tile data back onto a freshly-built board and refreshes views.</summary>
        public void ApplyTo(GameBoard board)
        {
            if (!valid) return;
            int expected = width * height;
            if (ids.Count != expected || phases.Count != expected || lockLevels.Count != expected)
            {
                Debug.LogWarning("GameSnapshot size mismatch; skipping board restore.");
                return;
            }

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    int i = Index(x, y);
                    var slot = board.Get(x, y);
                    slot.id = ids[i];
                    slot.phase = (MatchItem.Phase)phases[i];
                    slot.lockLevel = lockLevels[i];
                    slot.pos = new Vector2Int(x, y);
                    board.boardItems[x, y]?.Set(slot);
                }
        }
    }
}