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

        // Tile state (v2). Empty lists on older saves mean "board as designed".
        public List<int> overlays = new();     // overlay | hp << 4
        public List<int> cells = new();        // slot type | obstacle << 4 | floor << 8 | floorHp << 12
        public int iceCleared, chainsCleared, stainsCleared, blockersCleared, extraGoal;

        // Liquid mode (v3): the filled slots, packed x * 1000 + y. Empty on older saves.
        public List<int> liquidCells = new();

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
                    s.overlays.Add(slot.overlay | (slot.overlayHp << 4));
                    var c = game.boardInfo[x, y];
                    s.cells.Add((int)c.type | (c.obstacle << 4) | (c.floor << 8) | (c.floorHp << 12));
                }

            var o = game.objective;
            if (o != null)
            {
                s.iceCleared = o.IceCleared;
                s.chainsCleared = o.ChainsCleared;
                s.stainsCleared = o.StainsCleared;
                s.blockersCleared = o.BlockersCleared;
                s.extraGoal = o.ExtraGoal;
            }

            var liquid = LevelModeRunner.Instance != null ? LevelModeRunner.Instance.ActiveLiquid : null;
            if (liquid != null && game.data.mode == GameMode.Liquid)
                foreach (var cell in liquid.Cells)
                    s.liquidCells.Add(cell.x * 1000 + cell.y);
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

            bool tiles = overlays.Count == expected && cells.Count == expected;
            var game = MatchBoard.Instance._info;
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    int i = Index(x, y);
                    var slot = board.Get(x, y);
                    slot.id = ids[i];
                    slot.phase = (MatchItem.Phase)phases[i];
                    slot.lockLevel = lockLevels[i];
                    slot.pos = new Vector2Int(x, y);
                    if (tiles)
                    {
                        slot.overlay = overlays[i] & 15;
                        slot.overlayHp = (overlays[i] >> 4) & 15;
                        var c = game.boardInfo[x, y];
                        c.type = (SlotType)(cells[i] & 15);
                        c.obstacle = (byte)((cells[i] >> 4) & 15);
                        c.floor = (byte)((cells[i] >> 8) & 15);
                        c.floorHp = (byte)((cells[i] >> 12) & 15);
                    }
                    board.boardItems[x, y]?.Set(slot);
                }
            if (tiles && game.objective != null)
            {
                game.objective.RestoreTiles(iceCleared, chainsCleared, stainsCleared, blockersCleared);
                game.objective.ExtraGoal = extraGoal;
            }
            if ((GameMode)mode == GameMode.Liquid && liquidCells.Count > 0)
            {
                var cellList = new List<Vector2Int>(liquidCells.Count);
                foreach (int packed in liquidCells)
                    cellList.Add(new Vector2Int(packed / 1000, packed % 1000));
                LevelModeRunner.RestoreLiquid(cellList);
            }
            GameEvents.RaiseBoardRestored();
        }
    }
}