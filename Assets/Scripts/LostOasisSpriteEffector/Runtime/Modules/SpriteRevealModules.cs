// LostOasis.SpriteEffector — SpriteRevealModules.cs
// Entrance / exit animations. All of them are driven by a single 0..1 Progress value, so they can
// be scrubbed from a timeline, stepped from a coroutine, or left to auto-play.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    /// <summary>Shared progress plumbing for reveal style modules.</summary>
    [Serializable]
    public abstract class SpriteRevealModule : SpriteEffectorModule
    {
        [Tooltip("0 = fully hidden, 1 = fully shown. Drive this from script, a timeline, or let Auto Play run it.")]
        [Range(0f, 1f)] public float progress = 1f;

        [Tooltip("Automatically advances Progress at this many units per second. 0 = manual.")]
        public float autoPlaySpeed = 0f;

        public enum AutoMode { Once, Loop, PingPong }
        public AutoMode autoMode = AutoMode.Once;

        [Tooltip("Seconds to wait before Auto Play starts.")]
        public float autoDelay = 0f;

        [Tooltip("How much of the timeline is spent staggering between the first and last cell.")]
        [Range(0f, 0.99f)] public float stagger = 0.5f;
        public LOSpriteSpread staggerSpread = LOSpriteSpread.PositionX;
        public LOEase easing = LOEase.CubicOut;

        [Tooltip("Play the animation backwards, turning the reveal into an exit.")]
        public bool reverse = false;

        protected float m_Progress;

        public override LOSpriteStage Stage => LOSpriteStage.Reveal;

        public override void Prepare(SpriteEffectContext ctx)
        {
            m_Progress = progress;
            if (autoPlaySpeed > 1e-5f)
            {
                float t = Mathf.Max(0f, ctx.time - autoDelay) * autoPlaySpeed;
                switch (autoMode)
                {
                    case AutoMode.Loop: m_Progress = LOMath.Repeat01(t); break;
                    case AutoMode.PingPong: m_Progress = Mathf.PingPong(t, 1f); break;
                    default: m_Progress = Mathf.Clamp01(t); break;
                }
            }
            if (reverse) m_Progress = 1f - m_Progress;
        }

        /// <summary>Per-cell 0..1 with the stagger applied and the easing curve baked in.</summary>
        protected float CellProgress(SpriteEffectContext ctx, in LOCellInfo c)
        {
            float delay = stagger * ctx.Spread(c, staggerSpread);
            float span = Mathf.Max(1e-4f, 1f - stagger);
            float u = Mathf.Clamp01((m_Progress - delay) / span);
            return LOMath.Ease(u, easing);
        }
    }

    // ------------------------------------------------------------------ Animate In

    [Serializable]
    [SpriteEffectMenu("Reveal/Animate In", "Fade, slide, scale and spin the sprite into place.")]
    public class SpriteAnimateInEffect : SpriteRevealModule
    {
        [Header("From")]
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector3 offset = new Vector3(0f, -0.4f, 0f);
        public float rotation = 0f;
        public Vector2 scale = new Vector2(0.6f, 0.6f);
        [Range(0f, 1f)] public float fade = 1f;

        [Tooltip("Colour the cells start from. Fades out as they arrive.")]
        [ColorUsage(true, true)] public Color fromColor = Color.white;
        [Range(0f, 1f)] public float fromColorAmount = 0f;

        [Tooltip("Overshoot the target before settling. Needs an easing curve without its own overshoot.")]
        [Range(0f, 1f)] public float overshoot = 0f;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Animate In" : m_Label;
        public override Vector2Int MinimumGrid =>
            stagger > 1e-3f ? GridForSpread(staggerSpread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit);

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float a = CellProgress(ctx, c);

                if (a >= 1f && overshoot <= 0f) continue;

                float e = a;
                if (overshoot > 0f && a > 0f && a < 1f)
                    e = a + Mathf.Sin(a * Mathf.PI) * overshoot * (1f - a);

                float inv = 1f - e;

                Vector3 pivot = PivotFor(ctx, c, pivotMode);
                var s = new Vector2(Mathf.LerpUnclamped(scale.x, 1f, e), Mathf.LerpUnclamped(scale.y, 1f, e));
                s = new Vector2(Mathf.Lerp(1f, s.x, m_Weight), Mathf.Lerp(1f, s.y, m_Weight));

                ctx.TransformCell(c, pivot, rotation * inv * m_Weight, s, Vector2.zero);
                ctx.OffsetCell(c, offset * (inv * k * m_Weight));

                if (fade > 0f) ctx.MultiplyCellAlpha(c, Mathf.Lerp(1f, Mathf.Lerp(1f - fade, 1f, e), m_Weight));
                if (fromColorAmount > 0f) ctx.LerpCellColor(c, fromColor, inv * fromColorAmount * m_Weight);
            }
        }
    }

    // ------------------------------------------------------------------ Dissolve

    [Serializable]
    [SpriteEffectMenu("Reveal/Dissolve", "Noise-thresholded dissolve with a hot burning edge.")]
    public class SpriteDissolveEffect : SpriteRevealModule
    {
        [Tooltip("Noise features per sprite height. Higher is a finer crumble.")]
        [Range(0.5f, 32f)] public float frequency = 6f;
        [Range(1, 5)] public int octaves = 3;

        [Tooltip("Width of the transition band. 0 is a hard edge.")]
        [Range(0f, 0.5f)] public float softness = 0.12f;

        [Header("Burning edge")]
        [ColorUsage(true, true)] public Color edgeColor = new Color(1f, 0.55f, 0.15f, 1f);
        [Range(0f, 0.5f)] public float edgeWidth = 0.08f;
        [Range(0f, 4f)] public float edgeIntensity = 1.5f;

        [Tooltip("Blends a straight directional wipe into the noise, so the dissolve travels.")]
        [Range(0f, 1f)] public float directionalBias = 0.35f;
        public LOSpriteSpread direction = LOSpriteSpread.PositionX;

        [Tooltip("Shrinks cells as they disappear, so they crumble rather than blink out.")]
        [Range(0f, 1f)] public float shrink = 0f;

        [Tooltip("Animates the noise field, so the dissolve boils while it happens.")]
        public float noiseSpeed = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Dissolve" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(28, 28);

        public override void Apply(SpriteEffectContext ctx)
        {
            float p = m_Progress;
            if (p >= 1f && directionalBias <= 0f && edgeIntensity <= 0f) return;

            float t = ctx.time * noiseSpeed;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];

                float n = LONoise.Fbm3(c.tx * frequency + ctx.seed * 0.013f, c.ty * frequency, t, octaves);
                n = n * 0.5f + 0.5f;
                if (directionalBias > 0f) n = Mathf.Lerp(n, ctx.Spread(c, direction), directionalBias);

                // Threshold sweeps past every cell exactly once as progress runs 0..1.
                float threshold = 1f - p * (1f + softness + edgeWidth);
                float d = n - threshold;

                float alpha = softness <= 1e-4f ? (d > 0f ? 1f : 0f) : Mathf.Clamp01(d / softness);
                alpha = LOMath.Ease(alpha, easing);

                if (alpha <= 0f)
                {
                    ctx.MultiplyCellAlpha(c, Mathf.Lerp(1f, 0f, m_Weight));
                    continue;
                }

                if (shrink > 0f && alpha < 1f)
                {
                    float s = Mathf.Lerp(1f - shrink, 1f, alpha);
                    ctx.TransformCell(c, ctx.LiveCenter(c), 0f, new Vector2(s, s), Vector2.zero);
                }

                if (alpha < 1f) ctx.MultiplyCellAlpha(c, Mathf.Lerp(1f, alpha, m_Weight));

                if (edgeIntensity > 0f && edgeWidth > 1e-4f)
                {
                    float edge = 1f - Mathf.Clamp01((d - softness) / edgeWidth);
                    if (edge > 0f)
                        ctx.LerpCellColor(c, edgeColor, Mathf.Clamp01(edge * edgeIntensity) * m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Wipe

    [Serializable]
    [SpriteEffectMenu("Reveal/Wipe", "Straight-edge or radial wipe with a soft, optionally coloured leading edge.")]
    public class SpriteWipeEffect : SpriteRevealModule
    {
        public enum Shape { Linear, Radial, Angular, Box }

        public Shape shape = Shape.Linear;

        [Tooltip("Linear only: direction of the wipe in degrees. 0 sweeps left to right.")]
        [Range(-180f, 180f)] public float angle = 0f;

        [Tooltip("Radial, Angular and Box: centre as a 0..1 position in the sprite bounds.")]
        public Vector2 origin = new Vector2(0.5f, 0.5f);

        [Tooltip("Width of the soft edge, as a fraction of the sweep.")]
        [Range(0f, 0.5f)] public float softness = 0.08f;

        [ColorUsage(true, true)] public Color edgeColor = Color.white;
        [Range(0f, 1f)] public float edgeAmount = 0f;
        [Range(0f, 0.5f)] public float edgeWidth = 0.06f;

        [Tooltip("Wipes the sprite away instead of revealing it.")]
        public bool invert = false;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wipe" : m_Label;
        public override Vector2Int MinimumGrid => shape == Shape.Linear ? new Vector2Int(28, 28) : new Vector2Int(24, 24);

        public override void Apply(SpriteEffectContext ctx)
        {
            Vector2 dir = LOMath.AngleToDir(angle);
            float p = m_Progress;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector2 n = ctx.Normalize(ctx.vertices[i]);
                float u = Coordinate(n, dir);
                if (invert) u = 1f - u;

                float head = p * (1f + softness + edgeWidth);
                float d = head - u;

                float alpha = softness <= 1e-4f ? (d > 0f ? 1f : 0f) : Mathf.Clamp01(d / softness);
                alpha = LOMath.Ease(alpha, easing);

                Color c = ctx.colors[i];
                if (alpha < 1f)
                {
                    c.a *= Mathf.Lerp(1f, alpha, m_Weight);
                }

                if (edgeAmount > 0f && edgeWidth > 1e-4f && alpha > 0f)
                {
                    float edge = 1f - Mathf.Clamp01((d - softness) / edgeWidth);
                    if (edge > 0f)
                    {
                        float k = edge * edgeAmount * m_Weight;
                        c.r = Mathf.Lerp(c.r, edgeColor.r, k);
                        c.g = Mathf.Lerp(c.g, edgeColor.g, k);
                        c.b = Mathf.Lerp(c.b, edgeColor.b, k);
                    }
                }
                ctx.colors[i] = c;
            }
        }

        float Coordinate(Vector2 n, Vector2 dir)
        {
            switch (shape)
            {
                case Shape.Radial:
                {
                    Vector2 d = n - origin;
                    // 0.7072 is the half diagonal of the unit square, so the far corner lands on 1.
                    return Mathf.Clamp01(d.magnitude / 0.7072f);
                }
                case Shape.Angular:
                {
                    Vector2 d = n - origin;
                    return LOMath.Repeat01(Mathf.Atan2(d.y, d.x) / LOMath.Tau + 1f);
                }
                case Shape.Box:
                {
                    Vector2 d = n - origin;
                    return Mathf.Clamp01(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) * 2f);
                }
                default:
                {
                    // Project onto the wipe direction and remap the unit square onto 0..1.
                    float proj = (n.x - 0.5f) * dir.x + (n.y - 0.5f) * dir.y;
                    float half = (Mathf.Abs(dir.x) + Mathf.Abs(dir.y)) * 0.5f;
                    return Mathf.Clamp01(proj / Mathf.Max(1e-4f, half) * 0.5f + 0.5f);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Cascade

    [Serializable]
    [SpriteEffectMenu("Reveal/Cascade", "Brings the cells in one at a time. The sprite equivalent of a typewriter.")]
    public class SpriteCascadeEffect : SpriteRevealModule
    {
        [Tooltip("Cells per second when Auto Play is used. Overrides Auto Play Speed.")]
        public float cellsPerSecond = 60f;

        [Tooltip("Soft edge: how many cells fade in at once. 0 = hard cut.")]
        [Range(0f, 24f)] public float softness = 4f;

        [Tooltip("Cells pop in from this scale.")]
        [Range(0f, 3f)] public float popScale = 0.6f;

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        [Tooltip("Cells slide in from this offset.")]
        public Vector2 slideFrom = Vector2.zero;

        [Tooltip("Highlights the cells that just appeared.")]
        [ColorUsage(true, true)] public Color leadColor = Color.white;
        [Range(0f, 1f)] public float leadAmount = 0f;
        [Range(0f, 24f)] public float leadLength = 6f;

        [Tooltip("Which order the cells arrive in.")]
        public LOSpriteSpread order = LOSpriteSpread.PositionX;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Cascade" : m_Label;
        public override Vector2Int MinimumGrid => GridForSpread(order, 20);

        public override void Prepare(SpriteEffectContext ctx)
        {
            base.Prepare(ctx);
            if (cellsPerSecond > 0f && autoPlaySpeed > 1e-5f && ctx.cellCount > 0)
            {
                float total = ctx.cellCount / cellsPerSecond;
                float t = Mathf.Max(0f, ctx.time - autoDelay) / Mathf.Max(1e-4f, total);
                switch (autoMode)
                {
                    case AutoMode.Loop: m_Progress = LOMath.Repeat01(t); break;
                    case AutoMode.PingPong: m_Progress = Mathf.PingPong(t, 1f); break;
                    default: m_Progress = Mathf.Clamp01(t); break;
                }
                if (reverse) m_Progress = 1f - m_Progress;
            }
        }

        public override void Apply(SpriteEffectContext ctx)
        {
            if (ctx.cellCount == 0) return;

            float k = UnitScale(ctx, unit);
            int n = ctx.cellCount;
            float head = m_Progress * (n + softness);

            for (int i = 0; i < n; i++)
            {
                ref var c = ref ctx.cells[i];
                float rank = ctx.Spread(c, order) * (n - 1);

                float d = head - rank;
                float a = softness <= 1e-3f ? (d > 0f ? 1f : 0f) : Mathf.Clamp01(d / softness);
                a = LOMath.Ease(a, easing);

                if (a <= 0f) { ctx.MultiplyCellAlpha(c, 0f); continue; }

                if (a < 1f)
                {
                    if (popScale > 0f)
                    {
                        float s = Mathf.Lerp(popScale, 1f, a);
                        ctx.TransformCell(c, ctx.LiveCenter(c), 0f, new Vector2(s, s), Vector2.zero);
                    }
                    if (slideFrom != Vector2.zero)
                        ctx.OffsetCell(c, new Vector3(slideFrom.x, slideFrom.y, 0f) * ((1f - a) * k));
                }

                ctx.MultiplyCellAlpha(c, Mathf.Lerp(1f, a, m_Weight));

                if (leadAmount > 0f && leadLength > 0f)
                {
                    float lead = Mathf.Clamp01(1f - (d - softness) / leadLength);
                    if (lead > 0f) ctx.LerpCellColor(c, leadColor, lead * leadAmount * m_Weight);
                }
            }
        }
    }
}
