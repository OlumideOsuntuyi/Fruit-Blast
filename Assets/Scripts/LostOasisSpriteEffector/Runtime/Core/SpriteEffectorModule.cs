// LostOasis.SpriteEffector — SpriteEffectorModule.cs
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    /// <summary>
    /// Execution order buckets. Modules inside a bucket run in inspector order, buckets always
    /// run low-to-high so e.g. a perspective warp always sees the finished distortion.
    /// </summary>
    public enum LOSpriteStage
    {
        /// <summary>Whole-sprite placement that everything else builds on.</summary>
        Layout = 0,
        /// <summary>Per-cell transforms: wave, jitter, rotate, scale.</summary>
        Transform = 10,
        /// <summary>Per-vertex field deformation: ripple, twist, bulge, noise.</summary>
        Distort = 20,
        /// <summary>Whole-sprite projection: perspective warp, arc, fold, 3D rotation.</summary>
        Warp = 30,
        /// <summary>Vertex colour work.</summary>
        Color = 40,
        /// <summary>Reveal / dissolve / alpha work that must see the final colours.</summary>
        Reveal = 50,
        /// <summary>Anything that must run absolutely last.</summary>
        Post = 60
    }

    /// <summary>Which point a per-cell transform pivots around.</summary>
    public enum LOSpritePivot
    {
        /// <summary>Each cell rotates and scales around itself. Reads as the sprite breaking up.</summary>
        Cell,
        /// <summary>Every cell shares the sprite centre. Reads as the whole sprite moving as one.</summary>
        Sprite
    }

    /// <summary>Puts a module under a submenu in the Add Effect dropdown.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SpriteEffectMenuAttribute : Attribute
    {
        public string Path { get; }
        public string Tooltip { get; }
        public int Order { get; }
        public SpriteEffectMenuAttribute(string path, string tooltip = "", int order = 0)
        {
            Path = path; Tooltip = tooltip; Order = order;
        }
    }

    /// <summary>
    /// Base class for every sprite effect. Stored on the component with [SerializeReference], so
    /// adding your own module is just: subclass this, tag it with [SpriteEffectMenu], done — it
    /// shows up in the inspector dropdown automatically.
    /// </summary>
    [Serializable]
    public abstract class SpriteEffectorModule
    {
        [SerializeField] internal bool m_Enabled = true;
        [SerializeField] internal bool m_Expanded = true;
        [SerializeField] internal string m_Label = string.Empty;
        [SerializeField, Range(0f, 1f)] internal float m_Weight = 1f;

        public bool Enabled { get => m_Enabled; set => m_Enabled = value; }
        public float Weight { get => m_Weight; set => m_Weight = Mathf.Clamp01(value); }

        /// <summary>Name shown in the inspector header. Override for a nicer default.</summary>
        public virtual string DisplayName => string.IsNullOrEmpty(m_Label) ? GetType().Name : m_Label;

        public virtual LOSpriteStage Stage => LOSpriteStage.Distort;

        /// <summary>
        /// Smallest grid this module needs to look right. The driver raises the grid to at least
        /// this when Auto Grid is on, so dropping a Ripple onto a 1x1 sprite still bends it.
        /// </summary>
        public virtual Vector2Int MinimumGrid => Vector2Int.one;

        /// <summary>Called once per evaluation before Apply, after the context is populated.</summary>
        public virtual void Prepare(SpriteEffectContext ctx) { }

        /// <summary>Do the work. Called every evaluation for enabled modules.</summary>
        public abstract void Apply(SpriteEffectContext ctx);

        /// <summary>Called from the editor when values change.</summary>
        public virtual void OnValidateModule() { }

        /// <summary>Convenience: module weight folded into an amplitude.</summary>
        protected float W(float v) => v * m_Weight;

        /// <summary>Resolves the pivot for a per-cell transform.</summary>
        protected Vector3 PivotFor(SpriteEffectContext ctx, in LOCellInfo c, LOSpritePivot mode)
            => mode == LOSpritePivot.Sprite ? ctx.bounds.center : ctx.LiveCenter(c);

        /// <summary>
        /// Turns a size field into local units. This is what lets one preset look the same on a
        /// 200 px canvas Image and on a 2 unit world sprite: Fraction sizes are relative to the
        /// sprite height, Units are whatever space the driver happens to work in.
        /// </summary>
        protected static float UnitScale(SpriteEffectContext ctx, LOSpriteSizeUnit unit)
            => unit == LOSpriteSizeUnit.Fraction ? Mathf.Max(1e-4f, ctx.unitSize) : 1f;

        /// <summary>
        /// The grid a spread-driven effect needs to read smoothly: rows only when it varies
        /// vertically, columns only when it varies horizontally, both otherwise.
        /// </summary>
        protected static Vector2Int GridForSpread(LOSpriteSpread spread, int resolution)
        {
            resolution = Mathf.Max(1, resolution);
            switch (spread)
            {
                case LOSpriteSpread.PositionX:
                case LOSpriteSpread.ColumnIndex:
                    return new Vector2Int(resolution, 1);
                case LOSpriteSpread.PositionY:
                case LOSpriteSpread.RowIndex:
                    return new Vector2Int(1, resolution);
                default:
                {
                    int half = Mathf.Max(2, Mathf.CeilToInt(resolution * 0.5f));
                    return new Vector2Int(half, half);
                }
            }
        }
    }

    /// <summary>Shared block for anything that animates over time. Saves repeating four fields everywhere.</summary>
    [Serializable]
    public struct LOSpriteTimeSettings
    {
        [Tooltip("Cycles per second.")]
        public float speed;

        [Tooltip("How much of a full cycle is added per cell, in cycles. 0 = the whole sprite moves together.")]
        public float perCellOffset;

        [Tooltip("Constant phase offset in cycles.")]
        public float phase;

        [Tooltip("Which property of the cell drives the per-cell offset.")]
        public LOSpriteSpread spread;

        public static LOSpriteTimeSettings Default => new LOSpriteTimeSettings
        {
            speed = 1f,
            perCellOffset = 0f,
            phase = 0f,
            spread = LOSpriteSpread.PositionX
        };

        public static LOSpriteTimeSettings Spread(float speed, float perCell, LOSpriteSpread spread)
            => new LOSpriteTimeSettings { speed = speed, perCellOffset = perCell, phase = 0f, spread = spread };

        /// <summary>Returns the running phase for a cell, in cycles (not radians).</summary>
        public float Phase(SpriteEffectContext ctx, in LOCellInfo c)
            => ctx.time * speed + ctx.Spread(c, spread) * perCellOffset + phase;

        /// <summary>Sine of the running phase, -1..1.</summary>
        public float Sin(SpriteEffectContext ctx, in LOCellInfo c) => Mathf.Sin(Phase(ctx, c) * LOMath.Tau);

        /// <summary>Cosine of the running phase, -1..1.</summary>
        public float Cos(SpriteEffectContext ctx, in LOCellInfo c) => Mathf.Cos(Phase(ctx, c) * LOMath.Tau);
    }
}
