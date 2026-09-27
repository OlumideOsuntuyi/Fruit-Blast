// LostOasis.TextEffector — StylizeModules.cs
// Stylised shading that runs on vertex colours, so it works with ANY TMP material,
// including the plain mobile SDF shaders. If you use the LostOasis shader you get
// the higher quality per-pixel versions of these instead.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    // ------------------------------------------------------------------ Cel shading

    [Serializable]
    [EffectMenu("Style/Cel Shade", "Quantises brightness into flat bands and adds a rim. Cartoon shading with zero extra draw calls.")]
    public class CelShadeEffect : TextEffectorModule
    {
        [Tooltip("Number of flat bands. 2-4 reads as classic toon.")]
        [Range(2, 12)] public int bands = 3;

        [Tooltip("Direction the fake light comes from, in degrees. 90 = from above.")]
        [Range(-180f, 180f)] public float lightAngle = 115f;

        [Tooltip("How much the light darkens the unlit side.")]
        [Range(0f, 1f)] public float shadeDepth = 0.45f;

        [ColorUsage(true, true)] public Color lightColor = Color.white;
        [ColorUsage(true, true)] public Color shadowColor = new Color(0.25f, 0.28f, 0.45f, 1f);

        [Tooltip("Bias the banding so the lit area is bigger or smaller.")]
        [Range(-0.5f, 0.5f)] public float bandBias = 0f;

        [Tooltip("Softens the transition between bands. 0 = razor sharp.")]
        [Range(0f, 0.5f)] public float bandSoftness = 0.02f;

        [Tooltip("Adds a bright rim on the lit edge of each glyph.")]
        [Range(0f, 1f)] public float rimAmount = 0.25f;
        [ColorUsage(true, true)] public Color rimColor = Color.white;

        [Tooltip("Shade each glyph individually rather than across the whole block.")]
        public bool perCharacter = true;

        [Tooltip("Rotates the light over time, degrees per second.")]
        public float lightRotateSpeed = 0f;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Cel Shade" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Vector2 dir = LOMath.AngleToDir(lightAngle + lightRotateSpeed * ctx.time);
            Bounds b = ctx.bounds;
            int n = Mathf.Max(2, bands);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                float minP = float.MaxValue, maxP = float.MinValue;
                if (perCharacter)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float p = v[vi + k].x * dir.x + v[vi + k].y * dir.y;
                        minP = Mathf.Min(minP, p); maxP = Mathf.Max(maxP, p);
                    }
                }
                else
                {
                    minP = b.min.x * dir.x + b.min.y * dir.y;
                    maxP = b.max.x * dir.x + b.max.y * dir.y;
                    if (maxP < minP) { float tmp = minP; minP = maxP; maxP = tmp; }
                }

                float inv = (maxP - minP) > 1e-5f ? 1f / (maxP - minP) : 0f;

                for (int k = 0; k < 4; k++)
                {
                    float p = v[vi + k].x * dir.x + v[vi + k].y * dir.y;
                    float lit = Mathf.Clamp01((p - minP) * inv + bandBias);

                    float scaled = lit * n;
                    float band = Mathf.Floor(scaled);
                    float frac = scaled - band;
                    float q = band / (n - 1f);
                    if (bandSoftness > 1e-4f)
                    {
                        float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(frac / bandSoftness));
                        q = (band + edge) / (n - 1f);
                    }
                    q = Mathf.Clamp01(q);

                    Color src = col[vi + k];
                    Color shade = Color.Lerp(shadowColor, lightColor, q);
                    Color res = new Color(
                        Mathf.Lerp(src.r, src.r * shade.r, shadeDepth),
                        Mathf.Lerp(src.g, src.g * shade.g, shadeDepth),
                        Mathf.Lerp(src.b, src.b * shade.b, shadeDepth),
                        src.a);

                    if (rimAmount > 0f && lit > 0.82f)
                    {
                        float rim = Mathf.SmoothStep(0.82f, 1f, lit) * rimAmount;
                        res = Color.LerpUnclamped(res, new Color(rimColor.r, rimColor.g, rimColor.b, res.a), rim);
                    }

                    col[vi + k] = Color.LerpUnclamped(src, res, m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Posterize

    [Serializable]
    [EffectMenu("Style/Posterize", "Crushes the colour into a fixed number of levels per channel.")]
    public class PosterizeEffect : TextEffectorModule
    {
        [Range(2, 32)] public int levels = 5;
        [Tooltip("Posterize in HSV instead of RGB, which keeps hues cleaner.")]
        public bool hsv = true;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Posterize" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float n = Mathf.Max(2, levels) - 1f;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Color src = col[vi + k];
                    Color res;
                    if (hsv)
                    {
                        Color.RGBToHSV(src, out float h, out float s, out float v);
                        v = Mathf.Round(v * n) / n;
                        s = Mathf.Round(s * n) / n;
                        res = Color.HSVToRGB(h, s, v);
                    }
                    else
                    {
                        res = new Color(Mathf.Round(src.r * n) / n, Mathf.Round(src.g * n) / n, Mathf.Round(src.b * n) / n);
                    }
                    res.a = src.a;
                    col[vi + k] = Color.LerpUnclamped(src, res, m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Gradient map

    [Serializable]
    [EffectMenu("Style/Gradient Map", "Remaps the luminance of the current colour through a gradient.")]
    public class GradientMapEffect : TextEffectorModule
    {
        public Gradient gradient = Build();
        [Tooltip("Contrast applied to the luminance before the lookup.")]
        [Range(0.1f, 4f)] public float contrast = 1f;
        [Range(-0.5f, 0.5f)] public float offset = 0f;

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Gradient Map" : m_Label;

        static Gradient Build()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.09f, 0.05f, 0.25f), 0f),
                    new GradientColorKey(new Color(0.85f, 0.25f, 0.45f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.95f, 0.7f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        public override void Apply(TextEffectContext ctx)
        {
            if (gradient == null) return;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Color src = col[vi + k];
                    float lum = src.r * 0.299f + src.g * 0.587f + src.b * 0.114f;
                    lum = Mathf.Clamp01((lum - 0.5f) * contrast + 0.5f + offset);
                    Color g = gradient.Evaluate(lum);
                    g.a = src.a;
                    col[vi + k] = Color.LerpUnclamped(src, g, m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Emboss

    [Serializable]
    [EffectMenu("Style/Emboss", "Light-from-above shading across each glyph. Reads as engraved or raised.")]
    public class EmbossEffect : TextEffectorModule
    {
        [Tooltip("Positive = raised, negative = engraved.")]
        [Range(-1f, 1f)] public float depth = 0.6f;
        [Range(-180f, 180f)] public float lightAngle = 110f;
        [ColorUsage(true, true)] public Color highlight = Color.white;
        [ColorUsage(true, true)] public Color shade = new Color(0f, 0f, 0f, 1f);

        public override LOStage Stage => LOStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Emboss" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Vector2 dir = LOMath.AngleToDir(lightAngle);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                Vector3 center = (v[vi] + v[vi + 1] + v[vi + 2] + v[vi + 3]) * 0.25f;
                float radius = Mathf.Max(1e-4f, Mathf.Max(c.size.x, c.size.y) * 0.5f);

                for (int k = 0; k < 4; k++)
                {
                    Vector3 d = v[vi + k] - center;
                    float n = (d.x * dir.x + d.y * dir.y) / radius;
                    n = Mathf.Clamp(n * depth, -1f, 1f);

                    Color src = col[vi + k];
                    Color target = n >= 0f ? highlight : shade;
                    col[vi + k] = Color.LerpUnclamped(src, new Color(target.r, target.g, target.b, src.a),
                                                      Mathf.Abs(n) * m_Weight * 0.75f);
                }
            }
        }
    }
}
