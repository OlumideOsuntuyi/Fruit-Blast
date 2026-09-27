// LostOasis.SpriteEffector — SpriteStylizeModules.cs
// Looks rather than motion: fake lighting, scanlines, posterisation, gradient mapping and the
// per-cell randomiser. All of it works through vertex colour and per-cell transforms, so it runs
// on the stock sprite shaders with no material work at all.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    // ------------------------------------------------------------------ Shade

    [Serializable]
    [SpriteEffectMenu("Style/Shade", "Directional shading plus a rim. Gives a flat sprite a sense of volume for free.")]
    public class SpriteShadeEffect : SpriteEffectorModule
    {
        [Tooltip("Light direction in degrees. 90 lights the sprite from above.")]
        [Range(-180f, 180f)] public float lightAngle = 115f;

        [ColorUsage(true, true)] public Color lightColor = Color.white;
        [ColorUsage(true, true)] public Color shadowColor = new Color(0.35f, 0.38f, 0.55f, 1f);

        [Range(0f, 1f)] public float strength = 0.5f;

        [Tooltip("Softens the ramp towards the middle, which reads as a rounder surface.")]
        [Range(0f, 1f)] public float roundness = 0.5f;

        [Tooltip("Brightens the edge facing away from the light.")]
        [Range(0f, 1f)] public float rim = 0f;
        [ColorUsage(true, true)] public Color rimColor = new Color(0.6f, 0.85f, 1f, 1f);
        [Range(1f, 12f)] public float rimPower = 3f;

        [Tooltip("Orbits the light, degrees per second.")]
        public float orbitSpeed = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Shade" : m_Label;

        // A flat ramp fits on one quad; roundness and rim are curves and need cells.
        public override Vector2Int MinimumGrid =>
            (roundness > 1e-3f || rim > 1e-3f) ? new Vector2Int(20, 20) : Vector2Int.one;

        public override void Apply(SpriteEffectContext ctx)
        {
            if (strength <= 0f && rim <= 0f) return;

            Vector2 dir = LOMath.AngleToDir(lightAngle + orbitSpeed * ctx.time);

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector2 n = ctx.Normalize(ctx.vertices[i]) - new Vector2(0.5f, 0.5f);

                // Treat the sprite as a shallow dome: the further from the centre, the more the
                // surface is considered to tilt, so the ramp curves instead of being a flat wash.
                float lit = Mathf.Clamp01((n.x * dir.x + n.y * dir.y) + 0.5f);
                if (roundness > 0f)
                {
                    float r = Mathf.Clamp01(n.magnitude * 2f);
                    float dome = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r));
                    lit = Mathf.Lerp(lit, lit * dome + (1f - dome) * 0.25f, roundness);
                }

                Color src = ctx.colors[i];
                Color light = Color.Lerp(shadowColor, lightColor, lit);
                Color res = Color.Lerp(src, new Color(src.r * light.r, src.g * light.g, src.b * light.b, src.a),
                                       strength * m_Weight);

                if (rim > 0f)
                {
                    float edge = Mathf.Clamp01(n.magnitude * 2f);
                    float k = Mathf.Pow(edge, rimPower) * rim * m_Weight;
                    res.r += rimColor.r * k;
                    res.g += rimColor.g * k;
                    res.b += rimColor.b * k;
                }

                ctx.colors[i] = res;
            }
        }
    }

    // ------------------------------------------------------------------ Scanlines

    [Serializable]
    [SpriteEffectMenu("Style/Scanlines", "CRT style banding across the sprite. Scroll it for a hologram.")]
    public class SpriteScanlinesEffect : SpriteEffectorModule
    {
        [Tooltip("Number of dark bands across the sprite.")]
        [Range(2, 64)] public int lines = 12;

        [Range(0f, 1f)] public float darkness = 0.4f;
        [ColorUsage(true, true)] public Color lineColor = Color.black;

        [Tooltip("Fraction of each band that is dark.")]
        [Range(0.05f, 0.95f)] public float thickness = 0.5f;

        [Tooltip("Softens the band edges. 0 is a hard stripe.")]
        [Range(0f, 1f)] public float softness = 0.6f;

        [Tooltip("Bands per second. Negative scrolls the other way.")]
        public float scrollSpeed = 0.5f;

        public bool vertical = false;

        [Tooltip("Fades the whole effect in and out, for a flickering transmission.")]
        public float flickerSpeed = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Scanlines" : m_Label;

        public override Vector2Int MinimumGrid
        {
            get
            {
                // Two cells per band is the coarsest grid that can still show one on and one off.
                int need = Mathf.Clamp(lines * 3, 4, 64);
                return vertical ? new Vector2Int(need, 1) : new Vector2Int(1, need);
            }
        }

        public override void Apply(SpriteEffectContext ctx)
        {
            float flicker = flickerSpeed > 0f
                ? 0.5f + 0.5f * Mathf.Sin(ctx.time * flickerSpeed * LOMath.Tau)
                : 1f;
            float amount = darkness * m_Weight * flicker;
            if (amount <= 0f) return;

            float scroll = scrollSpeed * ctx.time;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector2 n = ctx.Normalize(ctx.vertices[i]);
                float along = (vertical ? n.x : n.y) * lines + scroll;
                float f = LOMath.Repeat01(along);

                float band;
                if (softness <= 1e-4f) band = f < thickness ? 1f : 0f;
                else
                {
                    float edge = thickness * softness * 0.5f + 1e-4f;
                    band = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, (thickness - f) / edge)) *
                           Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, f / edge));
                }
                if (band <= 0f) continue;

                Color src = ctx.colors[i];
                ctx.colors[i] = Color.Lerp(src, new Color(lineColor.r, lineColor.g, lineColor.b, src.a), band * amount);
            }
        }
    }

    // ------------------------------------------------------------------ Posterize

    [Serializable]
    [SpriteEffectMenu("Style/Posterize", "Crushes the vertex colour into a fixed number of levels per channel.")]
    public class SpritePosterizeEffect : SpriteEffectorModule
    {
        [Range(2, 16)] public int levels = 4;
        [Range(0f, 1f)] public float amount = 1f;

        [Tooltip("Also steps the alpha, which turns a soft fade into a hard cut-off.")]
        public bool includeAlpha = false;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Posterize" : m_Label;

        public override void Apply(SpriteEffectContext ctx)
        {
            float w = amount * m_Weight;
            if (w <= 0f) return;
            float n = Mathf.Max(1, levels - 1);

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Color c = ctx.colors[i];
                Color q = new Color(
                    Mathf.Round(c.r * n) / n,
                    Mathf.Round(c.g * n) / n,
                    Mathf.Round(c.b * n) / n,
                    includeAlpha ? Mathf.Round(c.a * n) / n : c.a);
                ctx.colors[i] = Color.Lerp(c, q, w);
            }
        }
    }

    // ------------------------------------------------------------------ Gradient map

    [Serializable]
    [SpriteEffectMenu("Style/Gradient Map", "Remaps the brightness of the current colour through a gradient. Duotones and heat maps.")]
    public class SpriteGradientMapEffect : SpriteEffectorModule
    {
        public Gradient gradient = DefaultGradient();
        [Range(0f, 1f)] public float amount = 1f;

        [Tooltip("Shifts what counts as mid grey.")]
        [Range(-1f, 1f)] public float bias = 0f;
        [Range(0f, 4f)] public float contrast = 1f;

        [Tooltip("Scrolls the map, so a repeating gradient cycles through the sprite.")]
        public float scrollSpeed = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Color;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Gradient Map" : m_Label;

        static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.08f, 0.05f, 0.25f), 0f),
                    new GradientColorKey(new Color(0.85f, 0.25f, 0.35f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.95f, 0.7f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        public override void Apply(SpriteEffectContext ctx)
        {
            if (gradient == null) return;
            float w = amount * m_Weight;
            if (w <= 0f) return;

            float scroll = scrollSpeed * ctx.time;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Color c = ctx.colors[i];
                float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                lum = (lum - 0.5f) * contrast + 0.5f + bias;
                Color mapped = gradient.Evaluate(LOMath.Repeat01(Mathf.Clamp01(lum) + scroll));
                mapped.a = c.a;
                ctx.colors[i] = Color.Lerp(c, mapped, w);
            }
        }
    }

    // ------------------------------------------------------------------ Randomize

    [Serializable]
    [SpriteEffectMenu("Style/Randomize", "Scatters position, rotation, scale, colour and opacity per cell. The confetti maker.", -10)]
    public class SpriteRandomizeEffect : SpriteEffectorModule
    {
        [Tooltip("Extra seed on top of the component seed, so two Randomize modules differ.")]
        public int seedOffset = 0;

        [Header("Transform")]
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector2 positionJitter = new Vector2(0.05f, 0.05f);
        public float rotationJitter = 12f;
        [Range(0f, 1f)] public float scaleJitter = 0.15f;
        [Tooltip("Keeps the scale jitter uniform instead of squashing cells.")]
        public bool uniformScale = true;

        [Header("Colour")]
        [Range(0f, 1f)] public float hueJitter = 0f;
        [Range(0f, 1f)] public float saturationJitter = 0f;
        [Range(0f, 1f)] public float valueJitter = 0f;
        [Range(0f, 1f)] public float alphaJitter = 0f;

        [Header("Dropout")]
        [Tooltip("Chance a cell is hidden entirely.")]
        [Range(0f, 1f)] public float dropoutChance = 0f;

        [Tooltip("Rerolls this many times per second. 0 keeps the scatter frozen.")]
        [Range(0f, 60f)] public float rerollRate = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Randomize" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(8, 8);

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;
            int step = rerollRate > 0f ? Mathf.FloorToInt(ctx.time * rerollRate) : 0;
            int seed = ctx.seed + seedOffset + step * 7919;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];

                if (dropoutChance > 0f && LORandom.Chance(seed, c.index, 9, dropoutChance))
                {
                    ctx.MultiplyCellAlpha(c, 0f);
                    continue;
                }

                float sx = 1f + LORandom.Signed(seed, c.index, 3) * scaleJitter * m_Weight;
                float sy = uniformScale ? sx : 1f + LORandom.Signed(seed, c.index, 4) * scaleJitter * m_Weight;

                if (rotationJitter != 0f || scaleJitter > 0f)
                {
                    ctx.TransformCell(c, ctx.LiveCenter(c),
                        LORandom.Signed(seed, c.index, 2) * rotationJitter * m_Weight,
                        new Vector2(sx, sy), Vector2.zero);
                }

                if (positionJitter != Vector2.zero)
                {
                    ctx.OffsetCell(c, new Vector3(
                        LORandom.Signed(seed, c.index, 0) * positionJitter.x * k,
                        LORandom.Signed(seed, c.index, 1) * positionJitter.y * k, 0f));
                }

                if (hueJitter > 0f || saturationJitter > 0f || valueJitter > 0f)
                {
                    int vi = c.vertexIndex;
                    float dh = LORandom.Signed(seed, c.index, 5) * hueJitter * m_Weight;
                    float ds = LORandom.Signed(seed, c.index, 6) * saturationJitter * m_Weight;
                    float dv = LORandom.Signed(seed, c.index, 7) * valueJitter * m_Weight;

                    for (int j = 0; j < 4; j++)
                    {
                        Color src = ctx.colors[vi + j];
                        Color.RGBToHSV(src, out float h, out float s, out float v);
                        Color res = Color.HSVToRGB(Mathf.Repeat(h + dh, 1f),
                                                   Mathf.Clamp01(s + ds),
                                                   Mathf.Max(0f, v + dv), true);
                        res.a = src.a;
                        ctx.colors[vi + j] = res;
                    }
                }

                if (alphaJitter > 0f)
                {
                    float a = 1f - LORandom.Value01(seed, c.index, 8) * alphaJitter * m_Weight;
                    ctx.MultiplyCellAlpha(c, a);
                }
            }
        }
    }
}
