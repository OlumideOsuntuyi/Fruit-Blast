using UnityEngine;

namespace FruitBlast
{
    /// <summary>A board direction. <see cref="None"/> means "use the level default" (gravity) or "no stream".</summary>
    public enum TileDir : byte { None = 0, Down = 1, Up = 2, Left = 3, Right = 4 }

    /// <summary>
    /// Blockers that occupy a cell instead of a fruit. Each maps to a negative item id
    /// (Honey keeps the original -1). Hit points live in the slot phase (breakable_1..3).
    /// </summary>
    public enum ObstacleKind : byte
    {
        None = 0,
        /// <summary>Honeycomb block. Chipped by adjacent matches (the original obstacle).</summary>
        Honey = 1,
        /// <summary>Wooden fruit crate. Chipped by adjacent matches.</summary>
        Crate = 2,
        /// <summary>Boulder. Only special pieces (stripes, bombs, fish) can crack it.</summary>
        Stone = 3,
        /// <summary>Jam blob. Dies to one adjacent match, but spreads onto a fruit on any turn no jam was cleared.</summary>
        Jam = 4
    }

    /// <summary>Layers wrapped around a fruit.</summary>
    public enum OverlayKind : byte
    {
        None = 0,
        /// <summary>Frozen: the fruit can't move or match; adjacent pops and specials chip the ice.</summary>
        Ice = 1,
        /// <summary>Chained: the fruit can't move but can match; each match (or special hit) breaks a link.</summary>
        Chain = 2
    }

    /// <summary>Stains painted on the cell floor under the fruit; matches on top wash them away.</summary>
    public enum FloorKind : byte { None = 0, Juice = 1 }

    public static class TileDirs
    {
        public static Vector2Int ToVector(this TileDir d) => d switch
        {
            TileDir.Down => new Vector2Int(0, -1),
            TileDir.Up => new Vector2Int(0, 1),
            TileDir.Left => new Vector2Int(-1, 0),
            TileDir.Right => new Vector2Int(1, 0),
            _ => Vector2Int.zero
        };

        public static TileDir FromGravity(LevelInfo.Gravity g) => g switch
        {
            LevelInfo.Gravity.up => TileDir.Up,
            LevelInfo.Gravity.left => TileDir.Left,
            LevelInfo.Gravity.right => TileDir.Right,
            _ => TileDir.Down
        };

        public static TileDir Opposite(this TileDir d) => d switch
        {
            TileDir.Down => TileDir.Up,
            TileDir.Up => TileDir.Down,
            TileDir.Left => TileDir.Right,
            TileDir.Right => TileDir.Left,
            _ => TileDir.None
        };

        /// <summary>Rotation (degrees, counter-clockwise from "right") that points a +x sprite along the direction.</summary>
        public static float Angle(this TileDir d) => d switch
        {
            TileDir.Up => 90f,
            TileDir.Left => 180f,
            TileDir.Down => 270f,
            _ => 0f
        };
    }

    /// <summary>Behaviour rules for obstacles, shared by the engine, the Level Agent and the Board Creator.</summary>
    public static class ObstacleRules
    {
        public const int KindCount = 5;

        public static int ItemId(ObstacleKind kind) => kind == ObstacleKind.None ? 0 : -(int)kind;

        public static ObstacleKind KindOf(int itemId) =>
            itemId < 0 && itemId > -KindCount ? (ObstacleKind)(-itemId) : ObstacleKind.None;

        /// <summary>Stone only takes damage from special pieces.</summary>
        public static bool NeedsSpecial(int itemId) => KindOf(itemId) == ObstacleKind.Stone;

        public static int MaxHp(ObstacleKind kind) => kind == ObstacleKind.Jam ? 1 : 3;

        public static int ClampHp(ObstacleKind kind, int hp) => Mathf.Clamp(hp <= 0 ? MaxHp(kind) : hp, 1, MaxHp(kind));

        public static MatchItem.Phase PhaseForHp(int hp) => hp switch
        {
            1 => MatchItem.Phase.breakable_1,
            2 => MatchItem.Phase.breakable_2,
            _ => MatchItem.Phase.breakable_3
        };

        public static int HpOf(MatchItem.Phase phase) => phase switch
        {
            MatchItem.Phase.breakable_1 => 1,
            MatchItem.Phase.breakable_2 => 2,
            MatchItem.Phase.breakable_3 => 3,
            _ => 0
        };

        public static int MaxOverlayHp(OverlayKind kind) => kind == OverlayKind.Chain ? 2 : 3;

        public static string Name(ObstacleKind kind) => kind switch
        {
            ObstacleKind.Honey => "Honey",
            ObstacleKind.Crate => "Crate",
            ObstacleKind.Stone => "Stone",
            ObstacleKind.Jam => "Jam",
            _ => "None"
        };
    }
}
