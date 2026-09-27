// LostOasis.TextEffector — RandomizeModule.cs
// One module that scatters every character's style: position, rotation, scale, skew,
// colour, opacity, and per-vertex noise. All deterministic from the seed, so the same
// seed always produces the same ransom-note look — and it re-rolls on demand.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    public enum LORandomColorMode
    {
        None,
        /// <summary>Pick a colour from the palette array.</summary>
        Palette,
        /// <summary>Sample the gradient at a random position.</summary>
        Gradient,
        /// <summary>Jitter the existing colour in HSV.</summary>
        HsvJitter,
        /// <summary>Fully random hue at fixed saturation and value.</summary>
        RandomHue
    }

    public enum LORandomGrouping
    {
        /// <summary>Every character gets its own values.</summary>
        Character,
        /// <summary>Characters in the same word share values.</summary>
        Word,
        /// <summary>Characters on the same line share values.</summary>
        Line
    }

    [Serializable]
    [EffectMenu("Style/Randomize", "Scatters position, rotation, scale, colour, opacity and noise per character. The ransom-note maker.", -10)]
    public class RandomizeEffect : TextEffectorModule
    {
        [Header("Source")]
        [Tooltip("Added to the component seed. Change it to re-roll the whole look.")]
        public int seedOffset = 0;

        public LORandomGrouping grouping = LORandomGrouping.Character;

        [Tooltip("Fraction of characters affected. 1 = all of them.")]
        [Range(0f, 1f)] public float coverage = 1f;

        [Tooltip("Re-rolls the random values this many times per second. 0 = static.")]
        [Range(0f, 30f)] public float reshuffleRate = 0f;

        [Header("Transform")]
        public Vector2 positionRange = new Vector2(3f, 3f);
        [Range(0f, 180f)] public float rotationRange = 8f;

        [Tooltip("Uniform scale variation. 0.2 means 0.8x to 1.2x.")]
        [Range(0f, 1f)] public float scaleRange = 0.12f;

        [Tooltip("Extra independent variation on X and Y, on top of the uniform scale.")]
        [Range(0f, 1f)] public float nonUniformScaleRange = 0f;

        [Range(0f, 1f)] public float skewRange = 0f;

        [Tooltip("Randomly mirrors characters horizontally.")]
        [Range(0f, 1f)] public float flipChance = 0f;

        [Tooltip("Pivot used for rotation and scale. 0 = glyph bottom.")]
        [Range(0f, 1f)] public float pivotY = 0.5f;

        [Header("Color")]
        public LORandomColorMode colorMode = LORandomColorMode.Palette;

        [ColorUsage(true, true)]
        public Color[] palette = new[]
        {
            new Color(1f, 0.35f, 0.42f), new Color(1f, 0.78f, 0.30f),
            new Color(0.42f, 0.88f, 0.66f), new Color(0.40f, 0.62f, 1f),
            new Color(0.78f, 0.52f, 1f)
        };

        public Gradient gradient = MakeGradient();

        [Tooltip("HSV Jitter mode: how far the hue can move, 0..1 of the wheel.")]
        [Range(0f, 1f)] public float hueJitter = 0.08f;
        [Range(0f, 1f)] public float saturationJitter = 0.15f;
        [Range(0f, 1f)] public float valueJitter = 0.15f;

        [Range(0f, 1f)] public float randomHueSaturation = 0.85f;
        [Range(0f, 2f)] public float randomHueValue = 1f;

        [Tooltip("How strongly the random colour replaces the original.")]
        [Range(0f, 1f)] public float colorAmount = 1f;
        public LOColorBlend colorBlend = LOColorBlend.Replace;

        [Tooltip("Random alpha variation. 0.3 means alpha lands somewhere in 0.7 to 1.")]
        [Range(0f, 1f)] public float alphaRange = 0f;

        [Header("Per-vertex noise")]
        [Tooltip("Random per-vertex wobble, so glyph outlines get roughed up too.")]
        public Vector2 vertexNoise = Vector2.zero;
        [Tooltip("Randomises how much each character is affected by the vertex noise.")]
        [Range(0f, 1f)] public float vertexNoiseVariation = 0.5f;

        [Header("Timing")]
        [Tooltip("Random phase offset handed to animated modules further down the stack, in seconds. Only used by modules that read character time offsets.")]
        public float timeOffsetRange = 0f;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Randomize" : m_Label;

        static Gradient MakeGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.35f, 0.85f, 1f), 0f),
                    new GradientColorKey(new Color(0.85f, 0.4f, 1f), 0.5f),
                    new GradientColorKey(new Color(1f, 0.65f, 0.3f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        int GroupKey(in LOCharInfo c)
        {
            switch (grouping)
            {
                case LORandomGrouping.Word: return 100000 + c.wordIndex;
                case LORandomGrouping.Line: return 200000 + c.lineIndex;
                default: return c.charIndex;
            }
        }

        public override void Apply(TextEffectContext ctx)
        {
            int seed = ctx.seed + seedOffset;
            int shuffle = reshuffleRate > 0f ? Mathf.FloorToInt(ctx.time * reshuffleRate) : 0;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                int key = GroupKey(c) + shuffle * 65537;

                if (coverage < 1f && LORandom.Value01(seed, key, 99) > coverage) continue;

                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                // ---- transform ----
                float ox = LORandom.Signed(seed, key, 0) * positionRange.x;
                float oy = LORandom.Signed(seed, key, 1) * positionRange.y;
                if (ox != 0f || oy != 0f) ctx.OffsetChar(c, new Vector3(W(ox), W(oy), 0f));

                float rot = LORandom.Signed(seed, key, 2) * rotationRange;
                float su = 1f + LORandom.Signed(seed, key, 3) * scaleRange;
                float sx = su * (1f + LORandom.Signed(seed, key, 4) * nonUniformScaleRange);
                float sy = su * (1f + LORandom.Signed(seed, key, 5) * nonUniformScaleRange);
                if (flipChance > 0f && LORandom.Value01(seed, key, 6) < flipChance) sx = -sx;

                Vector2 skew = skewRange > 0f
                    ? new Vector2(LORandom.Signed(seed, key, 7) * skewRange, LORandom.Signed(seed, key, 8) * skewRange * 0.4f)
                    : Vector2.zero;

                Vector3 bl = v[vi], tr = v[vi + 2];
                Vector3 pivot = new Vector3((bl.x + tr.x) * 0.5f, Mathf.Lerp(bl.y, tr.y, pivotY), 0f);

                ctx.TransformChar(c, pivot,
                                  W(rot),
                                  new Vector2(Mathf.LerpUnclamped(1f, sx, m_Weight), Mathf.LerpUnclamped(1f, sy, m_Weight)),
                                  skew * m_Weight);

                // ---- per-vertex noise ----
                if (vertexNoise != Vector2.zero)
                {
                    float k = Mathf.Lerp(1f, LORandom.Value01(seed, key, 9), vertexNoiseVariation);
                    for (int q = 0; q < 4; q++)
                    {
                        float nx = LORandom.Signed(seed, key * 4 + q, 10) * vertexNoise.x * k;
                        float ny = LORandom.Signed(seed, key * 4 + q, 11) * vertexNoise.y * k;
                        v[vi + q] += new Vector3(W(nx), W(ny), 0f);
                    }
                }

                // ---- colour ----
                if (colorMode != LORandomColorMode.None && colorAmount > 0f)
                {
                    Color target = PickColor(seed, key, col[vi]);
                    float amt = colorAmount * m_Weight;
                    for (int q = 0; q < 4; q++)
                        col[vi + q] = LOColorOps.Blend(col[vi + q], target, colorBlend, amt);
                }

                if (alphaRange > 0f)
                {
                    float a = 1f - LORandom.Value01(seed, key, 12) * alphaRange;
                    ctx.MultiplyCharAlpha(c, Mathf.Lerp(1f, a, m_Weight));
                }
            }
        }

        Color PickColor(int seed, int key, Color src)
        {
            switch (colorMode)
            {
                case LORandomColorMode.Palette:
                {
                    if (palette == null || palette.Length == 0) return src;
                    return palette[LORandom.Pick(seed, key, 13, palette.Length)];
                }
                case LORandomColorMode.Gradient:
                {
                    if (gradient == null) return src;
                    return gradient.Evaluate(LORandom.Value01(seed, key, 14));
                }
                case LORandomColorMode.HsvJitter:
                {
                    Color.RGBToHSV(src, out float h, out float s, out float v);
                    h = Mathf.Repeat(h + LORandom.Signed(seed, key, 15) * hueJitter, 1f);
                    s = Mathf.Clamp01(s + LORandom.Signed(seed, key, 16) * saturationJitter);
                    v = Mathf.Clamp01(v + LORandom.Signed(seed, key, 17) * valueJitter);
                    return Color.HSVToRGB(h, s, v);
                }
                case LORandomColorMode.RandomHue:
                    return LOColorOps.HSV(LORandom.Value01(seed, key, 18), randomHueSaturation, randomHueValue);
                default:
                    return src;
            }
        }
    }

    // ------------------------------------------------------------------ Per-character time offset

    [Serializable]
    [EffectMenu("Style/Scramble", "Swaps glyph UVs between characters for a decoding / scramble effect.")]
    public class ScrambleEffect : TextEffectorModule
    {
        [Tooltip("0 = fully scrambled, 1 = fully settled.")]
        [Range(0f, 1f)] public float progress = 1f;
        public float autoPlaySpeed = 0f;

        [Tooltip("How violently unsettled characters jump around.")]
        public Vector2 chaosOffset = new Vector2(6f, 6f);
        [Range(0f, 180f)] public float chaosRotation = 25f;
        [Range(0f, 1f)] public float chaosScale = 0.3f;

        [Tooltip("Scrambled characters are tinted towards this.")]
        [ColorUsage(true, true)] public Color chaosColor = new Color(0.35f, 1f, 0.6f, 1f);
        [Range(0f, 1f)] public float chaosColorAmount = 0.8f;

        [Range(1f, 60f)] public float updateRate = 20f;
        [Range(0f, 0.99f)] public float stagger = 0.5f;
        public LOSpread staggerSpread = LOSpread.Random;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Scramble" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float p = progress;
            if (autoPlaySpeed > 1e-5f) p = Mathf.Clamp01(ctx.time * autoPlaySpeed);

            int frame = Mathf.FloorToInt(ctx.time * updateRate);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float delay = stagger * ctx.Spread(c, staggerSpread);
                float span = Mathf.Max(1e-4f, 1f - stagger);
                float settled = Mathf.Clamp01((p - delay) / span);
                float chaos = (1f - settled) * m_Weight;
                if (chaos <= 0f) continue;

                int key = frame * 977 + c.charIndex;
                ctx.OffsetChar(c, new Vector3(LORandom.Signed(ctx.seed, key, 0) * chaosOffset.x * chaos,
                                              LORandom.Signed(ctx.seed, key, 1) * chaosOffset.y * chaos, 0f));

                Vector3 pivot = ctx.LiveCenter(c);
                float s = 1f + LORandom.Signed(ctx.seed, key, 2) * chaosScale * chaos;
                ctx.TransformChar(c, pivot, LORandom.Signed(ctx.seed, key, 3) * chaosRotation * chaos,
                                  new Vector2(s, s), Vector2.zero);

                if (chaosColorAmount > 0f) ctx.LerpCharColor(c, chaosColor, chaos * chaosColorAmount);
            }
        }
    }
}
