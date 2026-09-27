// LostOasis.TextEffector — ColorModules.cs
// Vertex colour work: gradients, rainbows, sweeping highlights, glints and fake speculars.
// Everything here is free at draw time because it rides on the vertex colour that TMP
// already sends, so it costs nothing extra on mobile.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    public enum LOColorBlend
    {
        Replace,
        Multiply,
        Add,
        Screen,
        Overlay,
        Lerp
    }

    public static class LOColorOps
    {
        public static Color Blend(Color src, Color dst, LOColorBlend mode, float amount)
        {
            Color res;
            switch (mode)
            {
                case LOColorBlend.Multiply: res = new Color(src.r * dst.r, src.g * dst.g, src.b * dst.b, src.a); break;
                case LOColorBlend.Add: res = new Color(src.r + dst.r, src.g + dst.g, src.b + dst.b, src.a); break;
                case LOColorBlend.Screen:
                    res = new Color(1f - (1f - src.r) * (1f - dst.r),
                                    1f - (1f - src.g) * (1f - dst.g),
                                    1f - (1f - src.b) * (1f - dst.b), src.a);
                    break;
                case LOColorBlend.Overlay:
                    res = new Color(Ov(src.r, dst.r), Ov(src.g, dst.g), Ov(src.b, dst.b), src.a);
                    break;
                case LOColorBlend.Lerp: res = new Color(dst.r, dst.g, dst.b, src.a); break;
                default: res = new Color(dst.r, dst.g, dst.b, src.a * dst.a); break;
            }
            return Color.LerpUnclamped(src, res, amount);
        }

        static float Ov(float a, float b) => a < 0.5f ? 2f * a * b : 1f - 2f * (1f - a) * (1f - b);

        public static Color HSV(float h, float s, float v, float a = 1f)
        {
            Color c = Color.HSVToRGB(Mathf.Repeat(h, 1f), Mathf.Clamp01(s), Mathf.Clamp01(v));
            c.a = a;
            return c;
        }
    }

    // ------------------------------------------------------------------ Gradient

    [Serializable]
    [EffectMenu("Color/Gradient", "Maps a gradient across the text or across each character.")]
    public class GradientTint : TextEffectorModule
    {
        public enum Space
        {
            /// <summary>One gradient stretched across the whole block.</summary>
            WholeText,
            /// <summary>The gradient repeats inside every character.</summary>
            PerCharacter,
            /// <summary>Driven by the spread setting rather than by position.</summary>
            BySpread
        }

        public Gradient gradient = DefaultGradient();
        public Space space = Space.WholeText;

        [Tooltip("Direction of the gradient in degrees. 90 = bottom to top.")]
        [Range(-180f, 180f)] public float angle = 90f;

        public LOSpread spread = LOSpread.CharacterIndex;
        public LOColorBlend blend = LOColorBlend.Replace;

        [Tooltip("Scrolls the gradient. Combine with a repeating gradient for a flowing look.")]
        public float scrollSpeed = 0f;
        [Tooltip("Number of gradient repeats across the mapped range.")]
        [Range(0.1f, 16f)] public float tiling = 1f;
        public bool pingPong = false;

        [Tooltip("Multiply the gradient's alpha into the vertex alpha as well as its colour.")]
        public bool useGradientAlpha = false;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Gradient" : m_Label;

        static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.55f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        public override void Apply(TextEffectContext ctx)
        {
            if (gradient == null) return;
            Bounds b = ctx.bounds;
            Vector2 dir = LOMath.AngleToDir(angle);
            float scroll = scrollSpeed * ctx.time;

            float projMin = float.MaxValue, projMax = float.MinValue;
            if (space == Space.WholeText)
            {
                // project the four bounds corners to find the range
                for (int k = 0; k < 4; k++)
                {
                    float x = (k == 0 || k == 3) ? b.min.x : b.max.x;
                    float y = (k < 2) ? b.min.y : b.max.y;
                    float p = x * dir.x + y * dir.y;
                    projMin = Mathf.Min(projMin, p);
                    projMax = Mathf.Max(projMax, p);
                }
            }

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                if (space == Space.BySpread)
                {
                    float t = Wrap(ctx.Spread(c, spread) * tiling + scroll);
                    Color g = gradient.Evaluate(t);
                    for (int k = 0; k < 4; k++) col[vi + k] = Mix(col[vi + k], g);
                    continue;
                }

                float cMin = projMin, cMax = projMax;
                if (space == Space.PerCharacter)
                {
                    cMin = float.MaxValue; cMax = float.MinValue;
                    for (int k = 0; k < 4; k++)
                    {
                        float p = v[vi + k].x * dir.x + v[vi + k].y * dir.y;
                        cMin = Mathf.Min(cMin, p); cMax = Mathf.Max(cMax, p);
                    }
                }

                float inv = (cMax - cMin) > 1e-5f ? 1f / (cMax - cMin) : 0f;
                for (int k = 0; k < 4; k++)
                {
                    float p = v[vi + k].x * dir.x + v[vi + k].y * dir.y;
                    float t = Wrap(((p - cMin) * inv) * tiling + scroll);
                    col[vi + k] = Mix(col[vi + k], gradient.Evaluate(t));
                }
            }
        }

        float Wrap(float t) => pingPong ? Mathf.PingPong(t, 1f) : LOMath.Repeat01(t);

        Color Mix(Color src, Color g)
        {
            Color res = LOColorOps.Blend(src, g, blend, m_Weight);
            if (useGradientAlpha) res.a = src.a * Mathf.Lerp(1f, g.a, m_Weight);
            else res.a = src.a;
            return res;
        }
    }

    // ------------------------------------------------------------------ Rainbow

    [Serializable]
    [EffectMenu("Color/Rainbow", "Animated hue cycling. Cheap and always a crowd pleaser.")]
    public class RainbowEffect : TextEffectorModule
    {
        public float speed = 0.35f;
        [Tooltip("Hue offset added per character, as a fraction of the full wheel.")]
        public float hueSpread = 0.08f;
        public LOSpread spread = LOSpread.CharacterIndex;
        [Range(0f, 1f)] public float saturation = 0.9f;
        [Range(0f, 2f)] public float brightness = 1f;
        [Tooltip("Also vary the hue inside each glyph, top to bottom.")]
        [Range(0f, 0.5f)] public float verticalHueShift = 0f;
        public LOColorBlend blend = LOColorBlend.Replace;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Rainbow" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float baseHue = ctx.time * speed + ctx.Spread(c, spread) * hueSpread * Mathf.Max(1, ctx.visibleCount);
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    bool top = k == 1 || k == 2;
                    float h = baseHue + (top ? verticalHueShift : 0f);
                    Color target = LOColorOps.HSV(h, saturation, brightness);
                    col[vi + k] = LOColorOps.Blend(col[vi + k], target, blend, m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Glint / sweep

    [Serializable]
    [EffectMenu("Color/Glint", "A specular band sweeping across the text. Vertex-based, so it needs no special shader.")]
    public class GlintEffect : TextEffectorModule
    {
        [ColorUsage(true, true)] public Color color = new Color(1f, 1f, 1f, 1f);

        [Tooltip("Angle of the glint band in degrees. 60-75 reads as a light sweep.")]
        [Range(-180f, 180f)] public float angle = 70f;

        [Tooltip("Width of the band as a fraction of the sweep distance.")]
        [Range(0.01f, 1f)] public float width = 0.14f;

        [Tooltip("Softness of the band edges.")]
        [Range(0f, 1f)] public float softness = 0.6f;

        [Tooltip("Sweeps per second.")]
        public float speed = 0.5f;

        [Tooltip("Dead time between sweeps, as a fraction of the cycle. 0 = continuous.")]
        [Range(0f, 0.95f)] public float interval = 0.5f;

        [Tooltip("Number of bands travelling at once.")]
        [Range(1, 4)] public int bands = 1;
        [Tooltip("Spacing between multiple bands, in cycles.")]
        [Range(0f, 1f)] public float bandSpacing = 0.08f;

        [Range(0f, 4f)] public float intensity = 1f;
        public LOColorBlend blend = LOColorBlend.Add;

        [Tooltip("Also boosts alpha, so the glint shows through on faded text.")]
        public bool affectAlpha = false;

        [Tooltip("Phase offset, so several Glint modules can be staggered.")]
        [Range(0f, 1f)] public float phase = 0f;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Glint" : m_Label;

        public override void Apply(TextEffectContext ctx)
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

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    float u = (v[vi + k].x * dir.x + v[vi + k].y * dir.y - projMin) * inv;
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

                    Color src = col[vi + k];
                    Color target = new Color(color.r, color.g, color.b, src.a);
                    Color res = LOColorOps.Blend(src, target, blend, g);
                    if (affectAlpha) res.a = Mathf.Clamp01(src.a + g * color.a);
                    else res.a = src.a;
                    col[vi + k] = res;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Specular points

    [Serializable]
    public struct LOSpecularPoint
    {
        [Tooltip("Position inside the text bounds, 0..1.")]
        public Vector2 position;
        [Range(0.01f, 2f)] public float radius;
        [Range(0f, 4f)] public float intensity;
        [ColorUsage(true, true)] public Color color;
        [Tooltip("Higher = tighter, glassier highlight.")]
        [Range(1f, 32f)] public float falloff;
        [Tooltip("Orbits the highlight around its position.")]
        public float orbitSpeed;
        [Range(0f, 1f)] public float orbitRadius;

        public static LOSpecularPoint Default(Vector2 pos, Color c) => new LOSpecularPoint
        {
            position = pos,
            radius = 0.45f,
            intensity = 1f,
            color = c,
            falloff = 4f,
            orbitSpeed = 0f,
            orbitRadius = 0.1f
        };
    }

    [Serializable]
    [EffectMenu("Color/Specular Points", "Multiple soft highlights placed anywhere over the text. Fake studio lighting for free.")]
    public class SpecularPointsEffect : TextEffectorModule
    {
        public LOSpecularPoint[] points = new[]
        {
            LOSpecularPoint.Default(new Vector2(0.25f, 0.8f), Color.white),
            LOSpecularPoint.Default(new Vector2(0.75f, 0.25f), new Color(0.6f, 0.8f, 1f, 1f))
        };

        public LOColorBlend blend = LOColorBlend.Screen;

        [Tooltip("Also lifts alpha where the highlights land.")]
        public bool affectAlpha = false;

        [Tooltip("Highlights are stronger on the upper half of each glyph, which reads as a top light.")]
        [Range(0f, 1f)] public float topBias = 0.25f;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Specular Points" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            if (points == null || points.Length == 0) return;
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-4f || b.size.y < 1e-4f) return;

            float invW = 1f / b.size.x, invH = 1f / b.size.y;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = v[vi + k];
                    float u = (p.x - b.min.x) * invW;
                    float t = (p.y - b.min.y) * invH;

                    Color src = col[vi + k];
                    Color accum = Color.clear;
                    float total = 0f;

                    for (int s = 0; s < points.Length; s++)
                    {
                        var sp = points[s];
                        if (sp.intensity <= 0f || sp.radius <= 0f) continue;

                        Vector2 pos = sp.position;
                        if (Mathf.Abs(sp.orbitSpeed) > 1e-5f)
                        {
                            float a = ctx.time * sp.orbitSpeed * LOMath.Tau + s * 1.7f;
                            pos += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp.orbitRadius;
                        }

                        float dx = (u - pos.x), dy = (t - pos.y);
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / sp.radius;
                        if (d >= 1f) continue;

                        float g = Mathf.Pow(1f - d, sp.falloff) * sp.intensity;
                        bool top = k == 1 || k == 2;
                        if (topBias > 0f) g *= top ? 1f : (1f - topBias);

                        accum.r += sp.color.r * g;
                        accum.g += sp.color.g * g;
                        accum.b += sp.color.b * g;
                        total += g;
                    }

                    if (total <= 1e-4f) continue;
                    float amt = Mathf.Clamp01(total) * m_Weight;
                    accum.r /= total; accum.g /= total; accum.b /= total;
                    accum.a = src.a;

                    Color res = LOColorOps.Blend(src, accum, blend, amt);
                    res.a = affectAlpha ? Mathf.Clamp01(src.a + amt * 0.5f) : src.a;
                    col[vi + k] = res;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Flash

    [Serializable]
    [EffectMenu("Color/Flash", "Blinks between the base colour and a flash colour.")]
    public class FlashEffect : TextEffectorModule
    {
        [ColorUsage(true, true)] public Color color = Color.white;
        public LOTimeSettings timing = LOTimeSettings.Default;
        [Tooltip("Fraction of the cycle spent lit.")]
        [Range(0.01f, 1f)] public float duty = 0.5f;
        [Tooltip("0 = hard square blink, 1 = smooth fade.")]
        [Range(0f, 1f)] public float smoothness = 1f;
        public LOColorBlend blend = LOColorBlend.Lerp;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Flash" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float p = LOMath.Repeat01(timing.Phase(ctx, c));
                float g;
                if (smoothness <= 1e-3f) g = p < duty ? 1f : 0f;
                else
                {
                    float u = p / Mathf.Max(1e-4f, duty);
                    g = u > 1f ? 0f : Mathf.Lerp(u < 0.5f ? 1f : 0f, Mathf.Sin(u * Mathf.PI), smoothness);
                }
                if (g <= 0f) continue;

                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;
                for (int k = 0; k < 4; k++)
                    col[vi + k] = LOColorOps.Blend(col[vi + k], color, blend, g * m_Weight);
            }
        }
    }

    // ------------------------------------------------------------------ Colour noise

    [Serializable]
    [EffectMenu("Color/Noise", "Fractal noise over hue, saturation and value. Great for fire, toxic and holo looks.")]
    public class ColorNoiseEffect : TextEffectorModule
    {
        public float frequency = 0.02f;
        public float speed = 0.5f;
        [Range(1, 4)] public int octaves = 2;

        [Range(0f, 1f)] public float hueAmount = 0.1f;
        [Range(0f, 1f)] public float saturationAmount = 0f;
        [Range(0f, 1f)] public float valueAmount = 0.25f;
        [Range(0f, 1f)] public float alphaAmount = 0f;

        [Tooltip("Evaluate the noise once per character instead of per vertex.")]
        public bool perCharacter = false;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Color Noise" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float t = ctx.time * speed;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                float charN = perCharacter ? LONoise.Fbm3(c.charIndex * 1.7f, 0f, t, octaves) : 0f;

                for (int k = 0; k < 4; k++)
                {
                    float n = perCharacter ? charN : LONoise.Fbm3(v[vi + k].x * frequency, v[vi + k].y * frequency, t, octaves);
                    Color src = col[vi + k];
                    Color.RGBToHSV(src, out float h, out float s, out float val);

                    h = Mathf.Repeat(h + n * hueAmount * m_Weight, 1f);
                    s = Mathf.Clamp01(s + n * saturationAmount * m_Weight);
                    val = Mathf.Clamp01(val * (1f + n * valueAmount * m_Weight));

                    Color res = Color.HSVToRGB(h, s, val);
                    res.a = Mathf.Clamp01(src.a * (1f + n * alphaAmount * m_Weight));
                    col[vi + k] = res;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Per-corner gradient

    [Serializable]
    [EffectMenu("Color/Corner Tint", "Sets the four corners of every glyph independently. The cheapest way to fake a bevel.")]
    public class CornerTintEffect : TextEffectorModule
    {
        [ColorUsage(true, true)] public Color bottomLeft = new Color(0.55f, 0.55f, 0.6f, 1f);
        [ColorUsage(true, true)] public Color topLeft = Color.white;
        [ColorUsage(true, true)] public Color topRight = Color.white;
        [ColorUsage(true, true)] public Color bottomRight = new Color(0.55f, 0.55f, 0.6f, 1f);
        public LOColorBlend blend = LOColorBlend.Multiply;

        [Tooltip("Apply across the whole block instead of per glyph.")]
        public bool wholeBlock = false;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Corner Tint" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            float invW = b.size.x > 1e-4f ? 1f / b.size.x : 0f;
            float invH = b.size.y > 1e-4f ? 1f / b.size.y : 0f;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Color target;
                    if (wholeBlock)
                    {
                        float u = (v[vi + k].x - b.min.x) * invW;
                        float t = (v[vi + k].y - b.min.y) * invH;
                        target = Color.Lerp(Color.Lerp(bottomLeft, bottomRight, u), Color.Lerp(topLeft, topRight, u), t);
                    }
                    else
                    {
                        // TMP quad order: 0 = BL, 1 = TL, 2 = TR, 3 = BR
                        target = k == 0 ? bottomLeft : k == 1 ? topLeft : k == 2 ? topRight : bottomRight;
                    }
                    col[vi + k] = LOColorOps.Blend(col[vi + k], target, blend, m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Alpha

    [Serializable]
    [EffectMenu("Color/Alpha", "Spread-driven or animated opacity.")]
    public class AlphaEffect : TextEffectorModule
    {
        [Range(0f, 1f)] public float alphaStart = 1f;
        [Range(0f, 1f)] public float alphaEnd = 0f;
        public LOSpread spread = LOSpread.CharacterIndex;
        public LOEase shaping = LOEase.Linear;
        [Tooltip("Adds an animated sine on top.")]
        public LOTimeSettings timing = LOTimeSettings.Default;
        [Range(0f, 1f)] public float pulseAmount = 0f;

        public override LOStage Stage => LOStage.Reveal;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Alpha" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float d = LOMath.Ease(ctx.Spread(c, spread), shaping);
                float a = Mathf.Lerp(alphaStart, alphaEnd, d);
                if (pulseAmount > 0f) a *= 1f - pulseAmount * (0.5f + 0.5f * timing.Sin(ctx, c));
                ctx.MultiplyCharAlpha(c, Mathf.Lerp(1f, Mathf.Clamp01(a), m_Weight));
            }
        }
    }
}
