using System;
using System.Collections.Generic;
using System.Text;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Compact, self-contained level storage. Every level carries its own board, encoded as
    /// 8 hex characters per cell, so a pack of 1000 levels is a ~1 MB JSON TextAsset instead of
    /// a scene full of serialized lists. Loaded from <c>Resources/Levels/FruitLevels.json</c>.
    /// </summary>
    public static class LevelPack
    {
        public const string ResourcePath = "Levels/FruitLevels";
        public const string AssetPath = "Assets/Resources/Levels/FruitLevels.json";

        static List<LevelInfo> cache;

        /// <summary>Loads the pack (cached). Returns false when no pack is present.</summary>
        public static bool TryLoad(out List<LevelInfo> levels)
        {
            if (cache != null)
            {
                levels = cache;
                return true;
            }
            levels = null;
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text)) return false;
            try
            {
                var file = JsonUtility.FromJson<LevelPackFile>(asset.text);
                if (file?.levels == null || file.levels.Count == 0) return false;
                levels = new List<LevelInfo>(file.levels.Count);
                for (int i = 0; i < file.levels.Count; i++)
                    levels.Add(file.levels[i].ToLevel(i));
                cache = levels;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[LevelPack] Could not read " + ResourcePath + ": " + e.Message);
                return false;
            }
        }

        public static void ClearCache() => cache = null;

        // ─────────────────────────────────────────────────────────── cell codec

        /// <summary>Packs one cell into 32 bits (see <see cref="UnpackCell"/>).</summary>
        public static uint PackCell(BoardInfo.Row.Column c)
        {
            if (c == null || c.IsHole) return 0u;
            uint b0 = 1u | (c.spawner ? 2u : 0u) | ((uint)(c.gravity & 7) << 2) | ((uint)(c.current & 7) << 5);
            uint obstacle = c.type == SlotType.twoBreak ? (uint)(c.obstacle == 0 ? 1 : c.obstacle) : 0u;
            uint b1 = (obstacle & 15) | ((uint)(c.obstacleHp & 15) << 4);
            uint b2 = (uint)(c.overlay & 3) | ((uint)(c.overlayHp & 3) << 2) | ((uint)(c.floor & 3) << 4) | ((uint)(c.floorHp & 3) << 6);
            uint b3 = (byte)c.piece;
            return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
        }

        public static BoardInfo.Row.Column UnpackCell(uint v)
        {
            if ((v & 1u) == 0) return new BoardInfo.Row.Column(SlotType.empty);
            uint b0 = v & 0xFF, b1 = (v >> 8) & 0xFF, b2 = (v >> 16) & 0xFF, b3 = (v >> 24) & 0xFF;
            byte obstacle = (byte)(b1 & 15);
            var c = new BoardInfo.Row.Column(obstacle != 0 ? SlotType.twoBreak : SlotType.normal)
            {
                spawner = (b0 & 2u) != 0,
                gravity = (byte)((b0 >> 2) & 7),
                current = (byte)((b0 >> 5) & 7),
                obstacle = obstacle,
                obstacleHp = (byte)((b1 >> 4) & 15),
                overlay = (byte)(b2 & 3),
                overlayHp = (byte)((b2 >> 2) & 3),
                floor = (byte)((b2 >> 4) & 3),
                floorHp = (byte)((b2 >> 6) & 3),
                piece = (sbyte)(byte)b3,
            };
            return c;
        }

        /// <summary>Encodes a board x-major (rows[x][y]), 8 hex chars per cell.</summary>
        public static string EncodeCells(BoardInfo b)
        {
            var sb = new StringBuilder(b.x * b.y * 8);
            for (int x = 0; x < b.x; x++)
                for (int y = 0; y < b.y; y++)
                    sb.Append(PackCell(b.rows[x].columns[y]).ToString("x8"));
            return sb.ToString();
        }

        public static BoardInfo DecodeCells(int w, int h, string cells, string name = "")
        {
            var rows = new List<BoardInfo.Row>(w);
            int i = 0;
            for (int x = 0; x < w; x++)
            {
                var cols = new List<BoardInfo.Row.Column>(h);
                for (int y = 0; y < h; y++, i++)
                {
                    uint v = 0;
                    if (cells != null && (i + 1) * 8 <= cells.Length)
                        v = Convert.ToUInt32(cells.Substring(i * 8, 8), 16);
                    cols.Add(UnpackCell(v));
                }
                rows.Add(new BoardInfo.Row(cols));
            }
            return new BoardInfo(rows, 6, 10, new List<LevelInfo.Gravity>()) { name = name };
        }

        /// <summary>Creates an empty (all playable) board.</summary>
        public static BoardInfo NewBoard(int w, int h, string name = "")
        {
            var rows = new List<BoardInfo.Row>(w);
            for (int x = 0; x < w; x++)
            {
                var cols = new List<BoardInfo.Row.Column>(h);
                for (int y = 0; y < h; y++) cols.Add(new BoardInfo.Row.Column(SlotType.normal));
                rows.Add(new BoardInfo.Row(cols));
            }
            return new BoardInfo(rows, 6, 10, new List<LevelInfo.Gravity>()) { name = name };
        }
    }

    /// <summary>JSON root of a level pack.</summary>
    [Serializable]
    public class LevelPackFile
    {
        public int version = 1;
        public string generator;
        public List<LevelRecord> levels = new List<LevelRecord>();
    }

    /// <summary>One level in a pack. Flat fields only, so JsonUtility stays fast and compact.</summary>
    [Serializable]
    public class LevelRecord
    {
        public int w, h;
        public string cells;
        public int mode;
        public int moves;
        public int time;
        public int score;
        public int targetType;
        public int targetAmount;
        public int tileGoal;
        public int freedomAmount;
        public int freedomLock;
        public int liquidAmount;
        public string types;
        public int gravity;
        public int backdrop;
        public float winRate;
        public int seed;
        public bool useSeed;
        public bool gravityShift;
        public float gravityShiftInterval;
        public int gravityShiftTrigger = -1;
        public string designer;
        /// <summary>Liquid levels: slots the liquid starts in (0 = one). Absent in older packs.</summary>
        public int liquidSources;
        /// <summary>Liquid levels: juice flavour 1 orange, 2 berry, 3 apple, 4 grape (0 = by level). Absent in older packs.</summary>
        public int liquidFlavour;

        public LevelInfo ToLevel(int index)
        {
            var info = new LevelInfo
            {
                level = index,
                board = 0,
                layout = LevelPack.DecodeCells(w, h, cells, "L" + (index + 1)),
                mode = (GameMode)mode,
                maxMoves = moves,
                maxTime = time,
                targetScore = Mathf.Max(1, score),
                targetType = targetType,
                targetTypeAmount = targetAmount,
                tileGoal = tileGoal,
                freedomReleaseAmount = freedomAmount,
                freedomLockLevels = freedomLock,
                liquidFillAmount = liquidAmount,
                liquidSources = liquidSources,
                liquidFlavour = liquidFlavour,
                gravity = (LevelInfo.Gravity)gravity,
                backdrop = backdrop,
                agentWinRate = winRate,
                seed = seed,
                useSeed = useSeed,
                gravityShiftEnabled = gravityShift,
                gravityShiftInterval = gravityShiftInterval,
                gravityShiftTriggerItem = gravityShiftTrigger,
                designer = designer,
                acceptableTypes = new List<int>(),
            };
            if (!string.IsNullOrEmpty(types))
                foreach (char ch in types)
                    if (ch >= '1' && ch <= '9') info.acceptableTypes.Add(ch - '0');
            if (info.acceptableTypes.Count == 0) info.acceptableTypes.AddRange(new[] { 1, 2, 3, 4, 5 });
            if (info.targetType <= 0) info.targetType = info.acceptableTypes[0];
            return info;
        }

        public static LevelRecord From(LevelInfo info)
        {
            var b = info.boardInfo;
            var sb = new StringBuilder();
            foreach (int t in info.acceptableTypes) sb.Append((char)('0' + Mathf.Clamp(t, 0, 9)));
            return new LevelRecord
            {
                w = b.x,
                h = b.y,
                cells = LevelPack.EncodeCells(b),
                mode = (int)info.mode,
                moves = info.maxMoves,
                time = info.maxTime,
                score = info.targetScore,
                targetType = info.targetType,
                targetAmount = info.targetTypeAmount,
                tileGoal = info.tileGoal,
                freedomAmount = info.freedomReleaseAmount,
                freedomLock = info.freedomLockLevels,
                liquidAmount = info.liquidFillAmount,
                liquidSources = info.liquidSources,
                liquidFlavour = info.liquidFlavour,
                types = sb.ToString(),
                gravity = (int)info.gravity,
                backdrop = info.backdrop,
                winRate = info.agentWinRate,
                seed = info.seed,
                useSeed = info.useSeed,
                gravityShift = info.gravityShiftEnabled,
                gravityShiftInterval = info.gravityShiftInterval,
                gravityShiftTrigger = info.gravityShiftTriggerItem,
                designer = info.designer,
            };
        }
    }
}
