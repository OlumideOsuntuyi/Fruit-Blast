// LostOasis.TextEffector — TransformModules.cs
// Per-character transform effects. These move / rotate / scale whole glyphs.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    // ------------------------------------------------------------------ Wave

    [Serializable]
    [EffectMenu("Animate/Wave", "Classic sine wave running through the characters.")]
    public class WaveEffect : TextEffectorModule
    {
        public LOTimeSettings timing = LOTimeSettings.Default;

        [Tooltip("Peak displacement, in text local units.")]
        public Vector2 amplitude = new Vector2(0f, 10f);

        [Tooltip("Rotate each character to follow the slope of the wave.")]
        [Range(0f, 90f)] public float bankAngle = 0f;

        [Tooltip("Squash/stretch driven by the wave. 0 = off.")]
        [Range(0f, 1f)] public float squash = 0f;

        [Tooltip("Clamps the wave to positive values only, so text hops instead of oscillating.")]
        public bool positiveOnly = false;

        public LOEase shaping = LOEase.Linear;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wave" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float s = timing.Sin(ctx, c);
                if (positiveOnly) s = Mathf.Abs(s);
                if (shaping != LOEase.Linear)
                {
                    float sign = Mathf.Sign(s);
                    s = LOMath.Ease(Mathf.Abs(s), shaping) * sign;
                }

                ctx.OffsetChar(c, new Vector3(W(amplitude.x) * s, W(amplitude.y) * s, 0f));

                if (bankAngle > 0.01f || squash > 0.001f)
                {
                    float slope = timing.Cos(ctx, c);
                    Vector3 pivot = ctx.LiveCenter(c);
                    Vector2 scale = squash > 0.001f
                        ? new Vector2(1f - W(squash) * s * 0.5f, 1f + W(squash) * s * 0.5f)
                        : Vector2.one;
                    ctx.TransformChar(c, pivot, W(bankAngle) * slope, scale, Vector2.zero);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Jitter

    [Serializable]
    [EffectMenu("Animate/Jitter", "Hard per-frame shake. Use Stepped for a chunky retro feel.")]
    public class JitterEffect : TextEffectorModule
    {
        [Tooltip("Maximum offset in text local units.")]
        public Vector2 positionAmount = new Vector2(2f, 2f);
        [Range(0f, 45f)] public float rotationAmount = 0f;
        [Range(0f, 1f)] public float scaleAmount = 0f;

        [Tooltip("Shakes per second. 0 = every frame (noisiest).")]
        [Range(0f, 60f)] public float frequency = 18f;

        [Tooltip("Keeps every character in lockstep instead of shaking independently.")]
        public bool uniform = false;

        [Tooltip("Only shake characters whose spread value falls inside the range.")]
        public LOSpread maskSpread = LOSpread.CharacterIndex;
        public Vector2 maskRange = new Vector2(0f, 1f);

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Jitter" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            int step = frequency <= 0f ? Mathf.RoundToInt(ctx.time * 1000f) : Mathf.FloorToInt(ctx.time * frequency);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float d = ctx.Spread(c, maskSpread);
                if (d < maskRange.x || d > maskRange.y) continue;

                int key = uniform ? step : step * 8191 + c.charIndex;
                float rx = LORandom.Signed(ctx.seed, key, 0);
                float ry = LORandom.Signed(ctx.seed, key, 1);
                float rr = LORandom.Signed(ctx.seed, key, 2);
                float rs = LORandom.Signed(ctx.seed, key, 3);

                ctx.OffsetChar(c, new Vector3(rx * W(positionAmount.x), ry * W(positionAmount.y), 0f));

                if (rotationAmount > 0.001f || scaleAmount > 0.001f)
                {
                    Vector3 pivot = ctx.LiveCenter(c);
                    float sc = 1f + rs * W(scaleAmount);
                    ctx.TransformChar(c, pivot, rr * W(rotationAmount), new Vector2(sc, sc), Vector2.zero);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Wiggle

    [Serializable]
    [EffectMenu("Animate/Wiggle", "Smooth noise-driven drift. Softer and more organic than Jitter.")]
    public class WiggleEffect : TextEffectorModule
    {
        public Vector2 positionAmount = new Vector2(4f, 4f);
        [Range(0f, 90f)] public float rotationAmount = 6f;
        [Range(0f, 1f)] public float scaleAmount = 0f;

        [Tooltip("Noise speed.")]
        public float speed = 1.2f;
        [Tooltip("How different neighbouring characters look. 0 = they all move together.")]
        public float variation = 3.7f;
        [Range(1, 4)] public int octaves = 1;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wiggle" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float t = ctx.time * speed;
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float seedX = c.charIndex * variation;
                float nx = LONoise.Fbm2(t, seedX + 11.7f, octaves);
                float ny = LONoise.Fbm2(t, seedX + 57.3f, octaves);
                float nr = LONoise.Fbm2(t, seedX + 91.1f, octaves);
                float ns = LONoise.Fbm2(t, seedX + 143.9f, octaves);

                ctx.OffsetChar(c, new Vector3(nx * W(positionAmount.x), ny * W(positionAmount.y), 0f));

                if (rotationAmount > 0.001f || scaleAmount > 0.001f)
                {
                    Vector3 pivot = ctx.LiveCenter(c);
                    float sc = 1f + ns * W(scaleAmount);
                    ctx.TransformChar(c, pivot, nr * W(rotationAmount), new Vector2(sc, sc), Vector2.zero);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Swing

    [Serializable]
    [EffectMenu("Animate/Swing", "Pendulum rotation around a pivot on the glyph.")]
    public class SwingEffect : TextEffectorModule
    {
        public LOTimeSettings timing = LOTimeSettings.Default;
        [Range(0f, 180f)] public float angle = 15f;

        [Tooltip("0 = bottom of the glyph, 0.5 = centre, 1 = top.")]
        [Range(0f, 1f)] public float pivotY = 1f;
        [Range(0f, 1f)] public float pivotX = 0.5f;

        public LOEase shaping = LOEase.SineInOut;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Swing" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float s = timing.Sin(ctx, c);
                float sign = Mathf.Sign(s);
                if (shaping != LOEase.Linear) s = LOMath.Ease(Mathf.Abs(s), shaping) * sign;

                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                Vector3 bl = v[vi], tr = v[vi + 2];
                Vector3 pivot = new Vector3(Mathf.Lerp(bl.x, tr.x, pivotX), Mathf.Lerp(bl.y, tr.y, pivotY), 0f);

                ctx.TransformChar(c, pivot, W(angle) * s, Vector2.one, Vector2.zero);
            }
        }
    }

    // ------------------------------------------------------------------ Pulse

    [Serializable]
    [EffectMenu("Animate/Pulse", "Rhythmic scaling. Non-uniform axes give a heartbeat.")]
    public class PulseEffect : TextEffectorModule
    {
        public LOTimeSettings timing = LOTimeSettings.Default;
        public Vector2 amount = new Vector2(0.15f, 0.15f);
        [Tooltip("0 = glyph bottom, 0.5 = glyph centre.")]
        [Range(0f, 1f)] public float pivotY = 0.5f;
        public bool positiveOnly = false;
        public LOEase shaping = LOEase.SineInOut;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Pulse" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float s = timing.Sin(ctx, c);
                if (positiveOnly) s = Mathf.Abs(s);
                float sign = Mathf.Sign(s);
                if (shaping != LOEase.Linear) s = LOMath.Ease(Mathf.Abs(s), shaping) * sign;

                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                Vector3 bl = v[vi], tr = v[vi + 2];
                Vector3 pivot = new Vector3((bl.x + tr.x) * 0.5f, Mathf.Lerp(bl.y, tr.y, pivotY), 0f);

                ctx.TransformChar(c, pivot, 0f, new Vector2(1f + W(amount.x) * s, 1f + W(amount.y) * s), Vector2.zero);
            }
        }
    }

    // ------------------------------------------------------------------ Bounce

    [Serializable]
    [EffectMenu("Animate/Bounce", "Characters hop with a squash-and-stretch landing.")]
    public class BounceEffect : TextEffectorModule
    {
        public LOTimeSettings timing = LOTimeSettings.Default;
        public float height = 14f;
        [Range(0f, 1f)] public float squash = 0.25f;
        [Tooltip("Fraction of the cycle spent in the air.")]
        [Range(0.1f, 1f)] public float airTime = 0.6f;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Bounce" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float p = LOMath.Repeat01(timing.Phase(ctx, c));
                float lift, sq;

                if (p < airTime)
                {
                    float u = p / airTime;
                    lift = Mathf.Sin(u * Mathf.PI);
                    sq = -0.25f * Mathf.Sin(u * Mathf.PI);   // slight stretch in the air
                }
                else
                {
                    float u = (p - airTime) / Mathf.Max(1e-4f, 1f - airTime);
                    lift = 0f;
                    sq = Mathf.Sin(u * Mathf.PI);            // squash on the ground
                }

                ctx.OffsetChar(c, new Vector3(0f, W(height) * lift, 0f));

                if (squash > 0.001f)
                {
                    var v = ctx.vertices[c.materialIndex];
                    int vi = c.vertexIndex;
                    Vector3 bl = v[vi], tr = v[vi + 2];
                    Vector3 pivot = new Vector3((bl.x + tr.x) * 0.5f, bl.y, 0f);
                    float k = W(squash) * sq;
                    ctx.TransformChar(c, pivot, 0f, new Vector2(1f + k, 1f - k), Vector2.zero);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Float

    [Serializable]
    [EffectMenu("Animate/Float", "Slow drifting motion, like text under water.")]
    public class FloatEffect : TextEffectorModule
    {
        public Vector2 radius = new Vector2(5f, 5f);
        public float speed = 0.35f;
        public float variation = 2.3f;
        [Tooltip("Adds a slow roll to the drift.")]
        [Range(0f, 45f)] public float roll = 3f;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Float" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float t = ctx.time * speed;
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float ph = c.charIndex * variation;
                float ox = Mathf.Sin((t + ph) * LOMath.Tau) * W(radius.x);
                float oy = Mathf.Cos((t * 0.83f + ph * 1.31f) * LOMath.Tau) * W(radius.y);
                ctx.OffsetChar(c, new Vector3(ox, oy, 0f));

                if (roll > 0.01f)
                {
                    Vector3 pivot = ctx.LiveCenter(c);
                    ctx.TransformChar(c, pivot, Mathf.Sin((t * 0.61f + ph * 0.77f) * LOMath.Tau) * W(roll), Vector2.one, Vector2.zero);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Spin / static transform

    [Serializable]
    [EffectMenu("Transform/Rotate", "Constant or spinning rotation per character.")]
    public class RotateEffect : TextEffectorModule
    {
        [Tooltip("Fixed rotation applied to every character.")]
        public float angle = 0f;
        [Tooltip("Degrees per second. Combine with Angle for an offset spin.")]
        public float spinSpeed = 0f;
        [Tooltip("Extra rotation spread across the characters.")]
        public float angleAcrossText = 0f;
        public LOSpread spread = LOSpread.CharacterIndex;
        [Range(0f, 1f)] public float pivotX = 0.5f;
        [Range(0f, 1f)] public float pivotY = 0.5f;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Rotate" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float a = angle + spinSpeed * ctx.time + angleAcrossText * ctx.Spread(c, spread);
                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                Vector3 bl = v[vi], tr = v[vi + 2];
                Vector3 pivot = new Vector3(Mathf.Lerp(bl.x, tr.x, pivotX), Mathf.Lerp(bl.y, tr.y, pivotY), 0f);
                ctx.TransformChar(c, pivot, W(a), Vector2.one, Vector2.zero);
            }
        }
    }

    [Serializable]
    [EffectMenu("Transform/Scale", "Static or spread-driven scaling per character.")]
    public class ScaleEffect : TextEffectorModule
    {
        public Vector2 scale = Vector2.one;
        public Vector2 scaleAtEnd = Vector2.one;
        public LOSpread spread = LOSpread.CharacterIndex;
        public LOEase shaping = LOEase.Linear;
        [Range(0f, 1f)] public float pivotX = 0.5f;
        [Range(0f, 1f)] public float pivotY = 0f;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Scale" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float d = LOMath.Ease(ctx.Spread(c, spread), shaping);
                Vector2 s = Vector2.Lerp(scale, scaleAtEnd, d);
                s = Vector2.LerpUnclamped(Vector2.one, s, m_Weight);

                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                Vector3 bl = v[vi], tr = v[vi + 2];
                Vector3 pivot = new Vector3(Mathf.Lerp(bl.x, tr.x, pivotX), Mathf.Lerp(bl.y, tr.y, pivotY), 0f);
                ctx.TransformChar(c, pivot, 0f, s, Vector2.zero);
            }
        }
    }

    [Serializable]
    [EffectMenu("Transform/Offset", "Static or spread-driven position offset. Also does per-line indenting.")]
    public class OffsetEffect : TextEffectorModule
    {
        public Vector2 offset = Vector2.zero;
        public Vector2 offsetAtEnd = Vector2.zero;
        public LOSpread spread = LOSpread.CharacterIndex;
        public LOEase shaping = LOEase.Linear;

        public override LOStage Stage => LOStage.Layout;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Offset" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                float d = LOMath.Ease(ctx.Spread(c, spread), shaping);
                Vector2 o = Vector2.Lerp(offset, offsetAtEnd, d) * m_Weight;
                ctx.OffsetChar(c, new Vector3(o.x, o.y, 0f));
            }
        }
    }

    [Serializable]
    [EffectMenu("Transform/Skew", "Italicises or shears the text without a fake-italic font.")]
    public class SkewEffect : TextEffectorModule
    {
        [Tooltip("Horizontal shear. 0.25 is roughly a standard italic.")]
        [Range(-2f, 2f)] public float skewX = 0.2f;
        [Range(-2f, 2f)] public float skewY = 0f;

        [Tooltip("Shear the whole block around its centre instead of each glyph individually.")]
        public bool wholeBlock = true;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Skew" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Vector2 s = new Vector2(W(skewX), W(skewY));
            if (wholeBlock)
            {
                Vector3 pivot = new Vector3(ctx.bounds.center.x, ctx.bounds.min.y, 0f);
                for (int m = 0; m < ctx.vertices.Length; m++)
                {
                    var v = ctx.vertices[m];
                    if (v == null) continue;
                    for (int i = 0; i < v.Length; i++)
                        v[i] = LOMath.TransformAround(v[i], pivot, 0f, Vector2.one, s);
                }
                return;
            }

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                Vector3 pivot = new Vector3((v[vi].x + v[vi + 2].x) * 0.5f, v[vi].y, 0f);
                ctx.TransformChar(c, pivot, 0f, Vector2.one, s);
            }
        }
    }

    // ------------------------------------------------------------------ Marquee

    [Serializable]
    [EffectMenu("Animate/Marquee", "Scrolls the whole block and wraps it inside the text bounds.")]
    public class MarqueeEffect : TextEffectorModule
    {
        public Vector2 velocity = new Vector2(-60f, 0f);
        [Tooltip("Wraps characters back to the other side when they leave the bounds.")]
        public bool wrap = true;
        [Tooltip("Extra padding added to the wrap distance.")]
        public float padding = 20f;

        public override LOStage Stage => LOStage.Layout;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Marquee" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Vector2 d = velocity * ctx.time * m_Weight;
            float w = ctx.bounds.size.x + padding;
            float h = ctx.bounds.size.y + padding;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                Vector2 o = d;
                if (wrap)
                {
                    if (w > 1e-3f && Mathf.Abs(velocity.x) > 1e-5f)
                    {
                        float x = c.center.x + d.x;
                        float rel = Mathf.Repeat(x - (ctx.bounds.min.x - padding * 0.5f), w);
                        o.x = (ctx.bounds.min.x - padding * 0.5f) + rel - c.center.x;
                    }
                    if (h > 1e-3f && Mathf.Abs(velocity.y) > 1e-5f)
                    {
                        float y = c.center.y + d.y;
                        float rel = Mathf.Repeat(y - (ctx.bounds.min.y - padding * 0.5f), h);
                        o.y = (ctx.bounds.min.y - padding * 0.5f) + rel - c.center.y;
                    }
                }
                ctx.OffsetChar(c, new Vector3(o.x, o.y, 0f));
            }
        }
    }
}
