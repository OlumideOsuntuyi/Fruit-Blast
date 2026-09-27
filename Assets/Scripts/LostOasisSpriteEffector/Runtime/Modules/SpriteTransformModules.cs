// LostOasis.SpriteEffector — SpriteTransformModules.cs
// Per-cell placement: the modules that move, rotate and scale the sprite (or its cells) without
// bending the artwork itself. With Per Cell Offset at 0 they all move the whole sprite as one,
// which is the common case; raise it and the grid starts to travel.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    // ------------------------------------------------------------------ Wave

    [Serializable]
    [SpriteEffectMenu("Animate/Wave", "Sine motion. With Per Cell Offset raised it becomes a travelling wave through the grid.")]
    public class SpriteWaveEffect : SpriteEffectorModule
    {
        public LOSpriteTimeSettings timing = LOSpriteTimeSettings.Spread(1f, 0f, LOSpriteSpread.PositionX);

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        [Tooltip("Displacement at the peak of the wave.")]
        public Vector2 amplitude = new Vector2(0f, 0.08f);

        [Tooltip("Degrees of rotation added at the peak.")]
        public float rotation = 0f;

        [Tooltip("Scale added at the peak, as a fraction. 0.1 = 10% bigger.")]
        public Vector2 scale = Vector2.zero;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wave" : m_Label;

        public override Vector2Int MinimumGrid =>
            Mathf.Abs(timing.perCellOffset) > 1e-4f ? GridForSpread(timing.spread, 24) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float s = timing.Sin(ctx, c);

                if (rotation != 0f || scale != Vector2.zero)
                {
                    Vector3 pivot = PivotFor(ctx, c, pivotMode);
                    var sc = new Vector2(1f + scale.x * s * m_Weight, 1f + scale.y * s * m_Weight);
                    ctx.TransformCell(c, pivot, rotation * s * m_Weight, sc, Vector2.zero);
                }

                if (amplitude != Vector2.zero)
                    ctx.OffsetCell(c, new Vector3(amplitude.x * s * k, amplitude.y * s * k, 0f));
            }
        }
    }

    // ------------------------------------------------------------------ Jitter

    [Serializable]
    [SpriteEffectMenu("Animate/Jitter", "Hard per-step shake. Chunky and retro at low frequencies, a rattle at high ones.")]
    public class SpriteJitterEffect : SpriteEffectorModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector2 amplitude = new Vector2(0.02f, 0.02f);
        public float rotation = 0f;

        [Tooltip("Scale wobble as a fraction.")]
        [Range(0f, 1f)] public float scale = 0f;

        [Tooltip("New random pose this many times per second.")]
        [Range(0.5f, 120f)] public float frequency = 18f;

        [Tooltip("Blends between poses instead of snapping. Off is the classic hard shake.")]
        public bool smooth = false;

        [Tooltip("Every cell shakes on its own. Off shakes the whole sprite as one piece.")]
        public bool perCell = false;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Jitter" : m_Label;
        public override Vector2Int MinimumGrid => perCell ? new Vector2Int(4, 4) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;
            float t = ctx.time * Mathf.Max(0.5f, frequency);
            int step = Mathf.FloorToInt(t);
            float blend = smooth ? LOMath.Ease(t - step, LOEase.Smoothstep) : 0f;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                int id = perCell ? c.index : 0;

                float rx = Sample(ctx.seed, id, step, blend, 0);
                float ry = Sample(ctx.seed, id, step, blend, 1);
                float rr = Sample(ctx.seed, id, step, blend, 2);
                float rs = Sample(ctx.seed, id, step, blend, 3);

                if (rotation != 0f || scale > 0f)
                {
                    Vector3 pivot = PivotFor(ctx, c, pivotMode);
                    float sc = 1f + rs * scale * m_Weight;
                    ctx.TransformCell(c, pivot, rr * rotation * m_Weight, new Vector2(sc, sc), Vector2.zero);
                }

                ctx.OffsetCell(c, new Vector3(rx * amplitude.x * k, ry * amplitude.y * k, 0f));
            }
        }

        static float Sample(int seed, int id, int step, float blend, int channel)
        {
            float a = LORandom.Signed(seed, id * 131 + step, channel);
            if (blend <= 0f) return a;
            float b = LORandom.Signed(seed, id * 131 + step + 1, channel);
            return Mathf.Lerp(a, b, blend);
        }
    }

    // ------------------------------------------------------------------ Wiggle

    [Serializable]
    [SpriteEffectMenu("Animate/Wiggle", "Smooth noise-driven drift. Softer and more organic than Jitter.")]
    public class SpriteWiggleEffect : SpriteEffectorModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector2 amplitude = new Vector2(0.03f, 0.03f);
        public float rotation = 4f;
        [Range(0f, 1f)] public float scale = 0f;

        [Tooltip("Noise speed in cycles per second.")]
        public float frequency = 0.7f;
        [Range(1, 4)] public int octaves = 2;

        [Tooltip("Every cell drifts on its own. Off drifts the whole sprite as one piece.")]
        public bool perCell = false;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wiggle" : m_Label;
        public override Vector2Int MinimumGrid => perCell ? new Vector2Int(6, 6) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;
            float t = ctx.time * frequency;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float id = (perCell ? c.index : 0) * 7.31f + ctx.seed * 0.017f;

                float nx = LONoise.Fbm2(t, id, octaves);
                float ny = LONoise.Fbm2(t + 31.7f, id, octaves);
                float nr = LONoise.Fbm2(t + 71.3f, id, octaves);
                float ns = LONoise.Fbm2(t + 113.9f, id, octaves);

                if (rotation != 0f || scale > 0f)
                {
                    Vector3 pivot = PivotFor(ctx, c, pivotMode);
                    float sc = 1f + ns * scale * m_Weight;
                    ctx.TransformCell(c, pivot, nr * rotation * m_Weight, new Vector2(sc, sc), Vector2.zero);
                }

                ctx.OffsetCell(c, new Vector3(nx * amplitude.x * k, ny * amplitude.y * k, 0f));
            }
        }
    }

    // ------------------------------------------------------------------ Swing

    [Serializable]
    [SpriteEffectMenu("Animate/Swing", "Pendulum rotation around a pivot. Anchor it at the bottom for a hanging sign.")]
    public class SpriteSwingEffect : SpriteEffectorModule
    {
        public LOSpriteTimeSettings timing = LOSpriteTimeSettings.Spread(0.6f, 0f, LOSpriteSpread.PositionY);

        [Tooltip("Peak swing angle in degrees.")]
        public float angle = 10f;

        [Tooltip("Pivot as a 0..1 position in the sprite bounds. (0.5, 1) hangs it from the top edge.")]
        public Vector2 pivot = new Vector2(0.5f, 1f);

        [Tooltip("Each cell swings around itself instead of around the shared pivot.")]
        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;

        [Tooltip("Extra sideways sway added to the rotation.")]
        public float sway = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Swing" : m_Label;

        public override Vector2Int MinimumGrid =>
            Mathf.Abs(timing.perCellOffset) > 1e-4f ? GridForSpread(timing.spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            Vector3 anchor = ctx.PointAt(pivot);
            float k = ctx.unitSize * m_Weight;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float s = timing.Sin(ctx, c);
                Vector3 p = pivotMode == LOSpritePivot.Sprite ? anchor : ctx.LiveCenter(c);
                ctx.TransformCell(c, p, s * angle * m_Weight, Vector2.one, Vector2.zero);
                if (sway != 0f) ctx.OffsetCell(c, new Vector3(s * sway * k, 0f, 0f));
            }
        }
    }

    // ------------------------------------------------------------------ Pulse

    [Serializable]
    [SpriteEffectMenu("Animate/Pulse", "Rhythmic scaling. Non-uniform axes give a heartbeat.")]
    public class SpritePulseEffect : SpriteEffectorModule
    {
        public LOSpriteTimeSettings timing = LOSpriteTimeSettings.Spread(1.2f, 0f, LOSpriteSpread.Radial);

        [Tooltip("Scale added at the peak, as a fraction. 0.1 = 10% bigger.")]
        public Vector2 amount = new Vector2(0.08f, 0.08f);

        [Tooltip("Sharpens the pulse into a beat instead of a smooth sine.")]
        [Range(1f, 8f)] public float sharpness = 1f;

        [Tooltip("Only ever grows, never shrinks below the rest pose.")]
        public bool positiveOnly = false;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;
        public Vector2 pivot = new Vector2(0.5f, 0.5f);

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Pulse" : m_Label;

        public override Vector2Int MinimumGrid =>
            Mathf.Abs(timing.perCellOffset) > 1e-4f ? GridForSpread(timing.spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            Vector3 anchor = ctx.PointAt(pivot);

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float s = timing.Sin(ctx, c);
                if (positiveOnly) s = s * 0.5f + 0.5f;
                if (sharpness > 1f) s = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), sharpness);

                Vector3 p = pivotMode == LOSpritePivot.Sprite ? anchor : ctx.LiveCenter(c);
                ctx.TransformCell(c, p, 0f,
                    new Vector2(1f + amount.x * s * m_Weight, 1f + amount.y * s * m_Weight), Vector2.zero);
            }
        }
    }

    // ------------------------------------------------------------------ Bounce

    [Serializable]
    [SpriteEffectMenu("Animate/Bounce", "Hops with a squash-and-stretch landing.")]
    public class SpriteBounceEffect : SpriteEffectorModule
    {
        public LOSpriteTimeSettings timing = LOSpriteTimeSettings.Spread(1f, 0f, LOSpriteSpread.PositionX);

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public float height = 0.18f;

        [Tooltip("How much the sprite flattens at the bottom of the hop.")]
        [Range(0f, 1f)] public float squash = 0.25f;

        [Tooltip("Fraction of the cycle spent on the ground.")]
        [Range(0f, 0.9f)] public float rest = 0.15f;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Bounce" : m_Label;

        public override Vector2Int MinimumGrid =>
            Mathf.Abs(timing.perCellOffset) > 1e-4f ? GridForSpread(timing.spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;
            float span = Mathf.Max(1e-3f, 1f - rest);
            // The pivot sits on the bottom edge so the squash reads as weight, not as a shrink.
            float floorY = ctx.bounds.min.y;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float phase = LOMath.Repeat01(timing.Phase(ctx, c));
                float u = Mathf.Clamp01(phase / span);
                float hop = phase > span ? 0f : Mathf.Sin(u * Mathf.PI);

                if (squash > 0f)
                {
                    // fully extended in the air, flattest the instant it lands
                    float flat = 1f - hop;
                    float sy = 1f - squash * flat * m_Weight;
                    float sx = 1f + squash * flat * 0.6f * m_Weight;
                    Vector3 pivot = pivotMode == LOSpritePivot.Sprite
                        ? new Vector3(ctx.bounds.center.x, floorY, 0f)
                        : new Vector3(ctx.LiveCenter(c).x, floorY, 0f);
                    ctx.TransformCell(c, pivot, 0f, new Vector2(sx, sy), Vector2.zero);
                }

                ctx.OffsetCell(c, new Vector3(0f, hop * height * k, 0f));
            }
        }
    }

    // ------------------------------------------------------------------ Float

    [Serializable]
    [SpriteEffectMenu("Animate/Float", "Slow drifting motion, like something suspended in water.")]
    public class SpriteFloatEffect : SpriteEffectorModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector2 amplitude = new Vector2(0.03f, 0.05f);
        public Vector2 speed = new Vector2(0.23f, 0.31f);
        public float rotation = 3f;
        public float rotationSpeed = 0.17f;

        [Tooltip("Spreads the drift across the grid so the sprite ripples instead of sliding.")]
        [Range(0f, 2f)] public float perCellOffset = 0f;
        public LOSpriteSpread spread = LOSpriteSpread.Radial;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Float" : m_Label;
        public override Vector2Int MinimumGrid =>
            perCellOffset > 1e-4f ? GridForSpread(spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float o = ctx.Spread(c, spread) * perCellOffset;

                float x = Mathf.Sin((ctx.time * speed.x + o) * LOMath.Tau);
                float y = Mathf.Sin((ctx.time * speed.y + o + 0.37f) * LOMath.Tau);
                float r = Mathf.Sin((ctx.time * rotationSpeed + o + 0.61f) * LOMath.Tau);

                if (rotation != 0f)
                    ctx.TransformCell(c, ctx.bounds.center, r * rotation * m_Weight, Vector2.one, Vector2.zero);

                ctx.OffsetCell(c, new Vector3(x * amplitude.x * k, y * amplitude.y * k, 0f));
            }
        }
    }

    // ------------------------------------------------------------------ Rotate

    [Serializable]
    [SpriteEffectMenu("Transform/Rotate", "Constant or spinning rotation, whole-sprite or per cell.")]
    public class SpriteRotateEffect : SpriteEffectorModule
    {
        public float angle = 0f;
        [Tooltip("Degrees per second added to the angle.")]
        public float speed = 45f;

        [Tooltip("Extra degrees spread across the cells, which twists the grid.")]
        public float perCellAngle = 0f;
        public LOSpriteSpread spread = LOSpriteSpread.Radial;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;
        public Vector2 pivot = new Vector2(0.5f, 0.5f);

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Rotate" : m_Label;
        public override Vector2Int MinimumGrid =>
            Mathf.Abs(perCellAngle) > 1e-4f ? GridForSpread(spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            Vector3 anchor = ctx.PointAt(pivot);
            float baseAngle = angle + speed * ctx.time;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float a = baseAngle + ctx.Spread(c, spread) * perCellAngle;
                Vector3 p = pivotMode == LOSpritePivot.Sprite ? anchor : ctx.LiveCenter(c);
                ctx.TransformCell(c, p, a * m_Weight, Vector2.one, Vector2.zero);
            }
        }
    }

    // ------------------------------------------------------------------ Scale

    [Serializable]
    [SpriteEffectMenu("Transform/Scale", "Static or spread-driven scaling.")]
    public class SpriteScaleEffect : SpriteEffectorModule
    {
        public Vector2 scale = Vector2.one;

        [Tooltip("Scale added at the far end of the spread.")]
        public Vector2 perCellScale = Vector2.zero;
        public LOSpriteSpread spread = LOSpriteSpread.PositionY;
        public LOEase easing = LOEase.Linear;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;
        public Vector2 pivot = new Vector2(0.5f, 0.5f);

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Scale" : m_Label;
        public override Vector2Int MinimumGrid =>
            perCellScale != Vector2.zero ? GridForSpread(spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            Vector3 anchor = ctx.PointAt(pivot);

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float d = LOMath.Ease(ctx.Spread(c, spread), easing);
                var s = new Vector2(
                    Mathf.Lerp(1f, scale.x + perCellScale.x * d, m_Weight),
                    Mathf.Lerp(1f, scale.y + perCellScale.y * d, m_Weight));

                Vector3 p = pivotMode == LOSpritePivot.Sprite ? anchor : ctx.LiveCenter(c);
                ctx.TransformCell(c, p, 0f, s, Vector2.zero);
            }
        }
    }

    // ------------------------------------------------------------------ Offset

    [Serializable]
    [SpriteEffectMenu("Transform/Offset", "Static or spread-driven position offset.")]
    public class SpriteOffsetEffect : SpriteEffectorModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector3 offset = Vector3.zero;

        [Tooltip("Offset added at the far end of the spread.")]
        public Vector3 perCellOffset = Vector3.zero;
        public LOSpriteSpread spread = LOSpriteSpread.PositionX;
        public LOEase easing = LOEase.Linear;

        public override LOSpriteStage Stage => LOSpriteStage.Layout;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Offset" : m_Label;
        public override Vector2Int MinimumGrid =>
            perCellOffset != Vector3.zero ? GridForSpread(spread, 16) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float d = LOMath.Ease(ctx.Spread(c, spread), easing);
                ctx.OffsetCell(c, (offset + perCellOffset * d) * k);
            }
        }
    }

    // ------------------------------------------------------------------ Skew

    [Serializable]
    [SpriteEffectMenu("Transform/Skew", "Shears the sprite. Animate it for a rubbery lean.")]
    public class SpriteSkewEffect : SpriteEffectorModule
    {
        [Tooltip("Horizontal shear. 0.2 leans the top a fifth of the height to the right.")]
        [Range(-2f, 2f)] public float skewX = 0.15f;
        [Range(-2f, 2f)] public float skewY = 0f;

        [Tooltip("Cycles per second. 0 leaves the skew static.")]
        public float speed = 0f;

        public LOSpritePivot pivotMode = LOSpritePivot.Sprite;
        public Vector2 pivot = new Vector2(0.5f, 0f);

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Skew" : m_Label;

        public override void Apply(SpriteEffectContext ctx)
        {
            float wave = speed > 0f ? Mathf.Sin(ctx.time * speed * LOMath.Tau) : 1f;
            var skew = new Vector2(skewX * wave * m_Weight, skewY * wave * m_Weight);
            if (skew == Vector2.zero) return;

            Vector3 anchor = ctx.PointAt(pivot);
            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                Vector3 p = pivotMode == LOSpritePivot.Sprite ? anchor : ctx.LiveCenter(c);
                ctx.TransformCell(c, p, 0f, Vector2.one, skew);
            }
        }
    }
}
