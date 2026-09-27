// LostOasis.TextEffector — TextEffectorModule.cs
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    /// <summary>
    /// Execution order buckets. Modules inside a bucket run in inspector order, buckets
    /// always run low-to-high so e.g. a perspective warp always sees the finished distortion.
    /// </summary>
    public enum LOStage
    {
        /// <summary>Per-character placement: typewriter offsets, layout tweaks.</summary>
        Layout = 0,
        /// <summary>Per-character transforms: wave, jitter, rotate, scale.</summary>
        Transform = 10,
        /// <summary>Per-vertex field deformation: ripple, twist, bulge, noise.</summary>
        Distort = 20,
        /// <summary>Whole-block projection: perspective warp, path warp, 3D rotation.</summary>
        Warp = 30,
        /// <summary>Vertex colour work.</summary>
        Color = 40,
        /// <summary>Reveal / dissolve / alpha work that must see the final colours.</summary>
        Reveal = 50,
        /// <summary>Anything that must run absolutely last.</summary>
        Post = 60
    }

    /// <summary>Puts a module under a submenu in the Add Effect dropdown.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class EffectMenuAttribute : Attribute
    {
        public string Path { get; }
        public string Tooltip { get; }
        public int Order { get; }
        public EffectMenuAttribute(string path, string tooltip = "", int order = 0)
        {
            Path = path; Tooltip = tooltip; Order = order;
        }
    }

    /// <summary>
    /// Base class for every effect. Stored on the component with [SerializeReference], so
    /// adding your own module is just: subclass this, tag it with [EffectMenu], done — it
    /// shows up in the inspector dropdown automatically.
    /// </summary>
    [Serializable]
    public abstract class TextEffectorModule
    {
        [SerializeField] internal bool m_Enabled = true;
        [SerializeField] internal bool m_Expanded = true;
        [SerializeField] internal string m_Label = string.Empty;
        [SerializeField, Range(0f, 1f)] internal float m_Weight = 1f;

        public bool Enabled { get => m_Enabled; set => m_Enabled = value; }
        public float Weight { get => m_Weight; set => m_Weight = Mathf.Clamp01(value); }

        /// <summary>Name shown in the inspector header. Override for a nicer default.</summary>
        public virtual string DisplayName => string.IsNullOrEmpty(m_Label) ? GetType().Name : m_Label;

        public virtual LOStage Stage => LOStage.Distort;

        /// <summary>True if this module adds extra draw calls (extrude / shadow / mirror / outline).</summary>
        public virtual bool UsesGeometryLayers => false;

        /// <summary>Called once per evaluation before Apply, after the context is populated.</summary>
        public virtual void Prepare(TextEffectContext ctx) { }

        /// <summary>Do the work. Called every evaluation for enabled modules.</summary>
        public abstract void Apply(TextEffectContext ctx);

        /// <summary>Called from the editor when values change.</summary>
        public virtual void OnValidateModule() { }

        /// <summary>Convenience: module weight folded into an amplitude.</summary>
        protected float W(float v) => v * m_Weight;
    }

    /// <summary>Shared block for anything that animates over time. Saves repeating six fields everywhere.</summary>
    [Serializable]
    public struct LOTimeSettings
    {
        [Tooltip("Cycles per second.")]
        public float speed;
        [Tooltip("How much of a full cycle is added per character, in cycles. 0 = every character moves together.")]
        public float perCharacterOffset;
        [Tooltip("Constant phase offset in cycles.")]
        public float phase;
        [Tooltip("Which property of the character drives the per-character offset.")]
        public LOSpread spread;

        public static LOTimeSettings Default => new LOTimeSettings
        {
            speed = 1f,
            perCharacterOffset = 0.12f,
            phase = 0f,
            spread = LOSpread.CharacterIndex
        };

        /// <summary>Returns the running phase for a character, in cycles (not radians).</summary>
        public float Phase(TextEffectContext ctx, in LOCharInfo c)
        {
            float driver = ctx.Spread(c, spread);
            return ctx.time * speed + driver * perCharacterOffset * Mathf.Max(1, ctx.visibleCount) * 0.05f + phase;
        }

        /// <summary>Sine of the running phase, -1..1.</summary>
        public float Sin(TextEffectContext ctx, in LOCharInfo c) => Mathf.Sin(Phase(ctx, c) * LOMath.Tau);

        /// <summary>Cosine of the running phase, -1..1.</summary>
        public float Cos(TextEffectContext ctx, in LOCharInfo c) => Mathf.Cos(Phase(ctx, c) * LOMath.Tau);
    }
}
