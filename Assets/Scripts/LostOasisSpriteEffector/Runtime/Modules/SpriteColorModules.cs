// LostOasis.SpriteEffector — SpriteColorModules.cs
// Vertex colour work: gradients, rainbows, sweeping highlights, tints and fades. All of it rides
// on the vertex colour the sprite already sends, so it costs nothing extra at draw time and needs
// no special shader — it works on Sprites/Default and on UI/Default alike.
//
// LOColorBlend and LOColorOps are shared with the Text Effector so a blend mode means the same
// thing in both components.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    // ------------------------------------------------------------------ Gradient

    [Serializable]
    [SpriteEffectMenu("Color/Gradient", "Maps a gradient across the sprite, across each cell, or along a spread.")]
    public class SpriteGradientTint : SpriteEffectorModule
    {
        public enum Space
        {
            /// <summary>One gradient stretched across the whole sprite.</summary>
            WholeSprite,
            /// <summary>The gradient repeats inside every cell.</summary>
            PerCell,
            /// <summary>Driven by the spread setting rather than by position.</summary>
            BySpread
        }

        public Gradient gradient = DefaultGradient();
        public Space space = Space.WholeSprite;

        [Tooltip("Direction of the gradient in degrees. 90 = bottom to top.")]
        [Range(-180f, 180f)] public float angle = 90f;

        public LOSpriteSpread spread = LOSpriteSpread.PositionY;
        public LOColorBlend blend = LOColorBlend.Multiply;

        [Tooltip("Scrolls the gradient. Combine with a repeating gradient for a flowing look.")]
        public float scrollSpeed = 0f;

        [Tooltip("Number of gradient repeats across the mapped range.")]
        [Range(0.1f, 16f)] public float tiling = 1f;
        public bool pingPong = false;

        [Tooltip("Multiply the gradient's alpha into the vertex alpha as well as its colour.")]
        public bool useGradientAlpha = false;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Gradient" : m_Label;

        public override Vector2Int MinimumGrid
        {
            get
            {
                if (space == Space.BySpread) return GridForSpread(spread, 16);
                // A two-stop linear gradient interpolates perfectly across one quad, but anything
                // with a middle key or tiling needs cells along the gradient direction.
                bool simple = tiling <= 1f && !pingPong && KeyCount <= 2;
                if (space == Space.WholeSprite && simple) return Vector2Int.one;

                float a = Mathf.Abs(Mathf.DeltaAngle(angle, 0f));
                if (a < 20f || a > 160f) return new Vector2Int(24, 1);
                if (a > 70f && a < 110f) return new Vector2Int(1, 24);
                return new Vector2Int(14, 14);
            }
        }

        // Gradient.colorKeys allocates a fresh array on every read, and MinimumGrid is polled
        // once per frame, so the key count is cached and invalidated from OnValidateModule.
        [NonSerialized] int m_KeyCount = -1;

        int KeyCount
        {
            get
            {
                if (m_KeyCount < 0) m_KeyCount = gradient != null ? gradient.colorKeys.Length : 2;
                return m_KeyCount;
            }
        }

        public override void OnValidateModule() => m_KeyCount = -1;

        static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.55f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        public override void Apply(SpriteEffectContext ctx)
        {
            if (gradient == null) return;

            Bounds b = ctx.bounds;
            Vector2 dir = LOMath.AngleToDir(angle);
            float scroll = scrollSpeed * ctx.time;

            float projMin = float.MaxValue, projMax = float.MinValue;
            if (space == Space.WholeSprite)
            {
                for (int k = 0; k < 4; k++)
                {
                    float x = (k == 0 || k == 3) ? b.min.x : b.max.x;
                    float y = (k < 2) ? b.min.y : b.max.y;
                    float p = x * dir.x + y * dir.y;
                    projMin = Mathf.Min(projMin, p);
                    projMax = Mathf.Max(projMax, p);
                }
            }
            float span = Mathf.Max(1e-5f, projMax - projMin);

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                int vi = c.vertexIndex;

                float cellMin = 0f, cellSpan = 1f;
                if (space == Space.PerCell)
                {
                    cellMin = float.MaxValue;
                    float cellMax = float.MinValue;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 v = ctx.vertices[vi + k];
                        float p = v.x * dir.x + v.y * dir.y;
                        cellMin = Mathf.Min(cellMin, p);
                        cellMax = Mathf.Max(cellMax, p);
                    }
                    cellSpan = Mathf.Max(1e-5f, cellMax - cellMin);
                }

                float bySpread = space == Space.BySpread ? ctx.Spread(c, spread) : 0f;

                for (int k = 0; k < 4; k++)
                {
                    float u;
                    switch (space)
                    {
                        case Space.PerCell:
                        {
                            Vector3 v = ctx.vertices[vi + k];
                            u = (v.x * dir.x + v.y * dir.y - cellMin) / cellSpan;
                            break;
                        }
                        case Space.BySpread:
                            u = bySpread;
                            break;
                        default:
                        {
                            Vector3 v = ctx.vertices[vi + k];
                            u = (v.x * dir.x + v.y * dir.y - projMin) / span;
                            break;
                        }
                    }

                    u = u * tiling + scroll;
                    u = pingPong ? Mathf.PingPong(u, 1f) : LOMath.Repeat01(u);

                    Color g = gradient.Evaluate(Mathf.Clamp01(u));
                    Color src = ctx.colors[vi + k];
                    Color target = new Color(g.r, g.g, g.b, src.a);

                    Color res = LOColorOps.Blend(src, target, blend, m_Weight);
                    if (useGradientAlpha) res.a = src.a * g.a;
                    ctx.colors[vi + k] = res;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Rainbow

    [Serializable]
    [SpriteEffectMenu("Color/Rainbow", "Animated hue cycling. Cheap and always a crowd pleaser.")]
    public class SpriteRainbowEffect : SpriteEffectorModule
    {
        [Tooltip("Hue turns per second.")]
        public float speed = 0.3f;

        [Tooltip("Hue spread across the sprite, in turns. 1 = a full rainbow.")]
        [Range(0f, 4f)] public float spreadAmount = 0.6f;
        public LOSpriteSpread spread = LOSpriteSpread.PositionX;

        [Range(0f, 1f)] public float saturation = 0.85f;
        [Range(0f, 2f)] public float value = 1f;
        [Range(0f, 1f)] public float hueOffset = 0f;

        public LOColorBlend blend = LOColorBlend.Multiply;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Rainbow" : m_Label;
        public override Vector2Int MinimumGrid => spreadAmount > 1e-4f ? GridForSpread(spread, 20) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            float t = ctx.time * speed + hueOffset;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float h = t + ctx.Spread(c, spread) * spreadAmount;
                Color target = LOColorOps.HSV(h, saturation, value);

                int vi = c.vertexIndex;
                for (int k = 0; k < 4; k++)
                {
                    Color src = ctx.colors[vi + k];
                    ctx.colors[vi + k] = LOColorOps.Blend(src, new Color(target.r, target.g, target.b, src.a), blend, m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Glint

    [Serializable]
    [SpriteEffectMenu("Color/Glint", "A specular band sweeping across the sprite. Vertex-based, so it needs no special shader.")]
    public class SpriteGlintEffect : SpriteEffectorModule
    {
        [ColorUsage(true, true)] public Color color = Color.white;

        [Tooltip("Angle of the glint band in degrees. 60-75 reads as a light sweep.")]
        [Range(-180f, 180f)] public float angle = 70f;

        [Tooltip("Width of the band as a fraction of the sweep distance.")]
        [Range(0.01f, 1f)] public float width = 0.16f;

        [Tooltip("Softness of the band edges.")]
        [Range(0f, 1f)] public float softness = 0.6f;

        [Tooltip("Sweeps per second.")]
        public float speed = 0.5f;

        [Tooltip("Dead time between sweeps, as a fraction of the cycle. 0 = continuous.")]
        [Range(0f, 0.95f)] public float interval = 0.5f;

        [Range(1, 4)] public int bands = 1;
        [Range(0f, 1f)] public float bandSpacing = 0.08f;

        [Range(0f, 4f)] public float intensity = 1f;
        public LOColorBlend blend = LOColorBlend.Add;

        [Tooltip("Also boosts alpha, so the glint shows through on a faded sprite.")]
        public bool affectAlpha = false;

        [Tooltip("Phase offset, so several Glint modules can be staggered.")]
        [Range(0f, 1f)] public float phase = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Glint" : m_Label;

        // The band is a narrow ramp, so it needs cells across the sweep direction to exist at all.
        public override Vector2Int MinimumGrid => new Vector2Int(28, 28);

        public override void Apply(SpriteEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            Vector2 dir = LOMath.AngleToDir(angle);

            float projMin = float.MaxValue, projMax = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                float x = (k == 0 || k == 3) ? b.min.x : b.max.x;
                float y = (k < 2) ? b.min.y : b.max.y;
                float p = x * dir.x + y * dir.y;
                projMin = Mathf.Min(projMin, p);
                projMax = Mathf.Max(projMax, p);
            }
            float span = projMax - projMin;
            if (span < 1e-5f) return;
            float inv = 1f / span;

            float cycle = LOMath.Repeat01(ctx.time * speed + phase);
            float active = 1f - interval;
            if (active <= 1e-4f) return;
            float head = cycle / active;               // 0..1 during the sweep, >1 during the gap
            if (head > 1f + width) return;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector3 v = ctx.vertices[i];
                float u = (v.x * dir.x + v.y * dir.y - projMin) * inv;

                float g = 0f;
                for (int band = 0; band < bands; band++)
                {
                    float centerPos = head * (1f + width * 2f) - width - band * bandSpacing;
                    float d = Mathf.Abs(u - centerPos) / Mathf.Max(1e-4f, width);
                    if (d >= 1f) continue;
                    float e = 1f - d;
                    g += softness > 0f ? Mathf.Pow(e, Mathf.Lerp(6f, 1.2f, softness)) : (d < 0.5f ? 1f : 0f);
                }
                if (g <= 0f) continue;
                g = Mathf.Clamp01(g) * intensity * m_Weight;

                Color src = ctx.colors[i];
                Color res = LOColorOps.Blend(src, new Color(color.r, color.g, color.b, src.a), blend, g);
                if (affectAlpha) res.a = Mathf.Clamp01(res.a + g * color.a);
                ctx.colors[i] = res;
            }
        }
    }

    // ------------------------------------------------------------------ Flash

    [Serializable]
    [SpriteEffectMenu("Color/Flash", "Blinks between the sprite colour and a flash colour. Hit reactions in one module.")]
    public class SpriteFlashEffect : SpriteEffectorModule
    {
        [ColorUsage(true, true)] public Color color = Color.white;

        [Tooltip("Flashes per second.")]
        public float speed = 6f;

        [Tooltip("Fraction of each cycle the flash is on.")]
        [Range(0.01f, 1f)] public float duty = 0.3f;

        [Tooltip("Softens the on / off edges into a pulse.")]
        [Range(0f, 1f)] public float softness = 0.5f;

        [Range(0f, 1f)] public float amount = 1f;
        public LOColorBlend blend = LOColorBlend.Lerp;

        [Tooltip("Staggers the flash across the cells.")]
        [Range(0f, 2f)] public float perCellOffset = 0f;
        public LOSpriteSpread spread = LOSpriteSpread.Random;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Flash" : m_Label;
        public override Vector2Int MinimumGrid => perCellOffset > 1e-4f ? GridForSpread(spread, 12) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float t = LOMath.Repeat01(ctx.time * speed + ctx.Spread(c, spread) * perCellOffset);

                float on;
                if (softness <= 1e-4f) on = t < duty ? 1f : 0f;
                else
                {
                    float u = Mathf.Clamp01(t / Mathf.Max(1e-4f, duty));
                    on = t < duty ? LOMath.Bell(u) : 0f;
                    on = Mathf.Lerp(t < duty ? 1f : 0f, on, softness);
                }
                if (on <= 0f) continue;

                float k = on * amount * m_Weight;
                int vi = c.vertexIndex;
                for (int j = 0; j < 4; j++)
                {
                    Color src = ctx.colors[vi + j];
                    ctx.colors[vi + j] = LOColorOps.Blend(src, new Color(color.r, color.g, color.b, src.a), blend, k);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Tint

    [Serializable]
    [SpriteEffectMenu("Color/Tint", "Hue, saturation, brightness and contrast on the vertex colour. The workhorse for state changes.", -20)]
    public class SpriteTintEffect : SpriteEffectorModule
    {
        [ColorUsage(true, true)] public Color color = Color.white;
        public LOColorBlend blend = LOColorBlend.Multiply;
        [Range(0f, 1f)] public float amount = 1f;

        [Header("Adjust")]
        [Tooltip("Hue rotation in turns. 0.5 is the opposite hue.")]
        [Range(-1f, 1f)] public float hueShift = 0f;
        [Range(0f, 3f)] public float saturation = 1f;
        [Range(0f, 3f)] public float brightness = 1f;
        [Range(0f, 3f)] public float contrast = 1f;

        [Tooltip("Pulses the whole adjustment. 0 holds it steady.")]
        public float pulseSpeed = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Tint" : m_Label;

        public override void Apply(SpriteEffectContext ctx)
        {
            float pulse = pulseSpeed > 0f ? Mathf.Sin(ctx.time * pulseSpeed * LOMath.Tau) * 0.5f + 0.5f : 1f;
            float w = amount * m_Weight * pulse;
            if (w <= 0f) return;

            bool adjust = Mathf.Abs(hueShift) > 1e-4f || !Mathf.Approximately(saturation, 1f) ||
                          !Mathf.Approximately(brightness, 1f) || !Mathf.Approximately(contrast, 1f);

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Color src = ctx.colors[i];
                Color res = LOColorOps.Blend(src, new Color(color.r, color.g, color.b, src.a), blend, w);

                if (adjust)
                {
                    Color.RGBToHSV(res, out float h, out float s, out float v);
                    h = Mathf.Repeat(h + hueShift * w, 1f);
                    s = Mathf.Clamp01(Mathf.Lerp(s, s * saturation, w));
                    v = Mathf.Max(0f, Mathf.Lerp(v, v * brightness, w));
                    Color hsv = Color.HSVToRGB(h, s, v, true);

                    if (!Mathf.Approximately(contrast, 1f))
                    {
                        float k = Mathf.Lerp(1f, contrast, w);
                        hsv.r = (hsv.r - 0.5f) * k + 0.5f;
                        hsv.g = (hsv.g - 0.5f) * k + 0.5f;
                        hsv.b = (hsv.b - 0.5f) * k + 0.5f;
                    }
                    hsv.a = res.a;
                    res = hsv;
                }

                ctx.colors[i] = res;
            }
        }
    }

    // ------------------------------------------------------------------ Colour noise

    [Serializable]
    [SpriteEffectMenu("Color/Noise", "Fractal noise over hue, saturation and value. Great for fire, toxic and holo looks.")]
    public class SpriteColorNoise : SpriteEffectorModule
    {
        [Range(0f, 1f)] public float hue = 0.1f;
        [Range(0f, 1f)] public float saturation = 0f;
        [Range(0f, 1f)] public float value = 0.25f;
        [Range(0f, 1f)] public float alpha = 0f;

        [Tooltip("Noise features per sprite height. Higher is finer.")]
        [Range(0.2f, 24f)] public float frequency = 4f;
        public float speed = 0.8f;
        [Range(1, 5)] public int octaves = 2;

        [Tooltip("Quantises the noise into bands, for a stepped retro look.")]
        [Range(0, 12)] public int posterize = 0;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Color Noise" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(24, 24);

        public override void Apply(SpriteEffectContext ctx)
        {
            float t = ctx.time * speed;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector2 n = ctx.Normalize(ctx.vertices[i]);
                float fx = n.x * frequency + ctx.seed * 0.011f;
                float fy = n.y * frequency;

                float noise = LONoise.Fbm3(fx, fy, t, octaves);
                if (posterize > 0) noise = Mathf.Round(noise * posterize) / posterize;

                Color src = ctx.colors[i];
                Color.RGBToHSV(src, out float h, out float s, out float v);

                h = Mathf.Repeat(h + noise * hue * m_Weight, 1f);
                s = Mathf.Clamp01(s + noise * saturation * m_Weight);
                v = Mathf.Max(0f, v + noise * value * m_Weight);

                Color res = Color.HSVToRGB(h, s, v, true);
                res.a = Mathf.Clamp01(src.a * (1f + noise * alpha * m_Weight));
                ctx.colors[i] = res;
            }
        }
    }

    // ------------------------------------------------------------------ Corner tint

    [Serializable]
    [SpriteEffectMenu("Color/Corner Tint", "Sets the four corners of the sprite independently. The cheapest way to fake lighting.")]
    public class SpriteCornerTint : SpriteEffectorModule
    {
        [ColorUsage(true, true)] public Color bottomLeft = Color.white;
        [ColorUsage(true, true)] public Color topLeft = Color.white;
        [ColorUsage(true, true)] public Color topRight = new Color(0.75f, 0.8f, 1f, 1f);
        [ColorUsage(true, true)] public Color bottomRight = new Color(0.6f, 0.62f, 0.8f, 1f);

        [Tooltip("Applies the four colours inside every cell instead of across the whole sprite.")]
        public bool perCell = false;

        public LOColorBlend blend = LOColorBlend.Multiply;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Corner Tint" : m_Label;

        public override void Apply(SpriteEffectContext ctx)
        {
            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Color target;
                    if (perCell)
                    {
                        target = CornerColor(k);
                    }
                    else
                    {
                        Vector2 n = ctx.Normalize(ctx.vertices[vi + k]);
                        Color bottom = Color.Lerp(bottomLeft, bottomRight, n.x);
                        Color top = Color.Lerp(topLeft, topRight, n.x);
                        target = Color.Lerp(bottom, top, n.y);
                    }

                    Color src = ctx.colors[vi + k];
                    ctx.colors[vi + k] = LOColorOps.Blend(src, new Color(target.r, target.g, target.b, src.a), blend, m_Weight);
                }
            }
        }

        Color CornerColor(int corner)
        {
            switch (corner)
            {
                case SpriteEffectContext.TL: return topLeft;
                case SpriteEffectContext.TR: return topRight;
                case SpriteEffectContext.BR: return bottomRight;
                default: return bottomLeft;
            }
        }
    }

    // ------------------------------------------------------------------ Alpha

    [Serializable]
    [SpriteEffectMenu("Color/Alpha", "Spread-driven or animated opacity.")]
    public class SpriteAlphaEffect : SpriteEffectorModule
    {
        [Range(0f, 1f)] public float alpha = 1f;

        [Tooltip("Alpha at the far end of the spread.")]
        [Range(0f, 1f)] public float perCellAlpha = 1f;
        public LOSpriteSpread spread = LOSpriteSpread.PositionY;
        public LOEase easing = LOEase.Linear;

        [Tooltip("Fades in and out at this many cycles per second. 0 holds it steady.")]
        public float pulseSpeed = 0f;
        [Range(0f, 1f)] public float pulseDepth = 0.5f;

        public override LOSpriteStage Stage => LOSpriteStage.Reveal;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Alpha" : m_Label;
        public override Vector2Int MinimumGrid =>
            Mathf.Approximately(perCellAlpha, alpha) ? Vector2Int.one : GridForSpread(spread, 16);

        public override void Apply(SpriteEffectContext ctx)
        {
            float pulse = 1f;
            if (pulseSpeed > 0f)
                pulse = 1f - pulseDepth * (0.5f - 0.5f * Mathf.Cos(ctx.time * pulseSpeed * LOMath.Tau));

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float d = LOMath.Ease(ctx.Spread(c, spread), easing);
                float a = Mathf.Lerp(alpha, perCellAlpha, d) * pulse;
                ctx.MultiplyCellAlpha(c, Mathf.Lerp(1f, a, m_Weight));
            }
        }
    }
}
