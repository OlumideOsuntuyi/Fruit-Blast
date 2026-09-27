using System.Collections.Generic;
using System.IO;

using Level.Creator;

using UnityEngine;

/// <summary>
/// Authoring/runtime description of a board's slot layout plus the tuning knobs the
/// procedural generator reads. Difficulty is derived from the mix of slot types present.
/// </summary>
[System.Serializable]
public class BoardInfo
{
    public string name;

    /// <summary>Normalised difficulty derived from the board's slot-type composition.</summary>
    public float difficulty => Difficulty();

    public int x;
    public int y;
    public int maxItemType = 6;
    public int maxTargetAmount = 10;

    public Vector2Int Size
    {
        get
        {
            return new(rows.Count, rows[0].columns.Count);
        }
    }

    public List<Row> rows = new();
    public List<LevelInfo.Gravity> excludeGravityTypes = new();

    public string SavePath => Path.Combine(BoardEditorList.SavePath, $"{name.Trim()}.board");

    /// <summary>Indexes a slot by grid coordinate.</summary>
    public Row.Column this[int x, int y] => rows[x][y];

    public BoardInfo(List<Row> rows, int maxItemType, int maxTargetAmount,
                     List<LevelInfo.Gravity> excludeGravityTypes)
    {
        this.rows = rows;
        this.excludeGravityTypes = excludeGravityTypes;
        x = rows.Count;
        y = rows[0].Length;
        this.maxItemType = maxItemType;
        this.maxTargetAmount = maxTargetAmount;
    }

    /// <summary>Relative "weight" of each slot type when scoring board difficulty.</summary>
    public static readonly Dictionary<SlotType, float> typeScore = new()
    {
        { SlotType.empty, 1.5f },
        { SlotType.normal, 1f },
        { SlotType.twoBreak, 12f },
        { SlotType.permanent, 24f }
    }; // ← was missing this semicolon (compile error in the original).

    public int Normal() => Count(SlotType.normal);
    public int Breakable() => Count(SlotType.twoBreak);
    public int Permanent() => Count(SlotType.permanent);

    /// <summary>Counts how many slots are of a given type.</summary>
    public int Count(SlotType type)
    {
        int count = 0;
        foreach (var r in rows)
            foreach (var c in r.columns)
                if (c.type == type)
                    count++;
        return count;
    }

    /// <summary>
    /// Difficulty as the per-cell weighted sum of all slot types.
    /// (Original summed only the constant weights of empty/normal/breakable and divided
    /// by a hard-coded 9×9, so every board scored the same — fixed here.)
    /// </summary>
    public float Difficulty()
    {
        float score = 0f;
        foreach (var pair in typeScore)
            score += pair.Value * Count(pair.Key);

        float cells = Mathf.Max(1, x * y);
        return score / cells;
    }

    /// <summary>
    /// Returns the slot type that dominates the board (weight × count).
    /// (Original never assigned the result, so it always returned <see cref="SlotType.empty"/>.)
    /// </summary>
    public SlotType Heaviest()
    {
        SlotType heaviest = SlotType.normal;
        float maxScore = float.MinValue;
        for (int i = 0; i <= (int)SlotType.permanent; i++)
        {
            var type = (SlotType)i;
            float score = typeScore[type] * Count(type);
            if (score > maxScore)
            {
                maxScore = score;
                heaviest = type;
            }
        }
        return heaviest;
    }

    /// <summary>Fraction of the board occupied by a slot type, 0..1.</summary>
    public float Weight(SlotType type) => Count(type) / (x * y * 1f);

    [System.Serializable]
    public class Row
    {
        public List<Column> columns = new();

        public Column this[int x] => columns[x];
        public int Length => columns.Count;

        public Row(List<Column> columns) => this.columns = columns;

        [System.Serializable]
        public class Column
        {
            public SlotType Type => type;
            public SlotType type = SlotType.normal;

            // ── Tile features (v2). Zero means "nothing", so every older board behaves as before. ──
            /// <summary><see cref="FruitBlast.ObstacleKind"/> for twoBreak cells (0 = legacy honey).</summary>
            [System.Runtime.Serialization.OptionalField] public byte obstacle;
            /// <summary>Obstacle hit points, 1..3 (0 = kind default).</summary>
            [System.Runtime.Serialization.OptionalField] public byte obstacleHp;
            /// <summary><see cref="FruitBlast.OverlayKind"/> wrapped around the opening fruit.</summary>
            [System.Runtime.Serialization.OptionalField] public byte overlay;
            [System.Runtime.Serialization.OptionalField] public byte overlayHp;
            /// <summary><see cref="FruitBlast.FloorKind"/> stain under the fruit.</summary>
            [System.Runtime.Serialization.OptionalField] public byte floor;
            [System.Runtime.Serialization.OptionalField] public byte floorHp;
            /// <summary><see cref="FruitBlast.TileDir"/> gravity for this cell (None = level gravity).</summary>
            [System.Runtime.Serialization.OptionalField] public byte gravity;
            /// <summary><see cref="FruitBlast.TileDir"/> of the stream flowing through this cell (None = dry).</summary>
            [System.Runtime.Serialization.OptionalField] public byte current;
            /// <summary>New fruit enters the board here.</summary>
            [System.Runtime.Serialization.OptionalField] public bool spawner;
            /// <summary>Preset fruit id for the opening board (0 = random).</summary>
            [System.Runtime.Serialization.OptionalField] public sbyte piece;

            public Column(SlotType type) => this.type = type;

            public FruitBlast.ObstacleKind Obstacle =>
                type == SlotType.twoBreak
                    ? (obstacle == 0 ? FruitBlast.ObstacleKind.Honey : (FruitBlast.ObstacleKind)obstacle)
                    : FruitBlast.ObstacleKind.None;

            public FruitBlast.TileDir Gravity => (FruitBlast.TileDir)gravity;
            public FruitBlast.TileDir Current => (FruitBlast.TileDir)current;
            public FruitBlast.OverlayKind Overlay => (FruitBlast.OverlayKind)overlay;
            public FruitBlast.FloorKind Floor => (FruitBlast.FloorKind)floor;

            public bool IsHole => type == SlotType.empty || type == SlotType.permanent;
        }
    }
}
