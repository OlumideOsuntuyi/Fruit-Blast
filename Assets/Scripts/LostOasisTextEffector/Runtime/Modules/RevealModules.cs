// LostOasis.TextEffector — RevealModules.cs
// Entrance / exit animations. All of them are driven by a single 0..1 Progress value so you
// can scrub them from a timeline, a coroutine, or let them auto-play.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    /// <summary>Shared progress plumbing for reveal style modules.</summary>
    [Serializable]
    public abstract class RevealModuleBase : TextEffectorModule
    {
        [Tooltip("0 = fully hidden, 1 = fully shown. Drive this from script, a timeline, or let Auto Play run it.")]
        [Range(0f, 1f)] public float progress = 1f;

        [Tooltip("Automatically advances Progress at this many units per second. 0 = manual.")]
        public float autoPlaySpeed = 0f;

        public enum AutoMode { Once, Loop, PingPong }
        public AutoMode autoMode = AutoMode.Once;

        [Tooltip("Seconds to wait before Auto Play starts.")]
        public float autoDelay = 0f;

        [Tooltip("How much of the timeline is spent staggering between the first and last character.")]
        [Range(0f, 0.99f)] public float stagger = 0.6f;
        public LOSpread staggerSpread = LOSpread.CharacterIndex;
        public LOEase easing = LOEase.CubicOut;

        [Tooltip("Play the animation backwards, turning the reveal into an exit.")]
        public bool reverse = false;

        protected float m_Progress;

        public override void Prepare(TextEffectContext ctx)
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

        /// <summary>Per-character 0..1 with the stagger applied and easing curve baked in.</summary>
        protected float CharProgress(TextEffectContext ctx, in LOCharInfo c)
        {
            float delay = stagger * ctx.Spread(c, staggerSpread);
            float span = Mathf.Max(1e-4f, 1f - stagger);
            float u = Mathf.Clamp01((m_Progress - delay) / span);
            return LOMath.Ease(u, easing);
        }
    }

    // ------------------------------------------------------------------ Typewriter

    [Serializable]
    [EffectMenu("Reveal/Typewriter", "Reveals characters one at a time, with an optional blinking caret.")]
    public class TypewriterEffect : RevealModuleBase
    {
        [Tooltip("Characters per second when Auto Play is used. Overrides Auto Play Speed.")]
        public float charactersPerSecond = 24f;

        [Tooltip("Soft edge: how many characters fade in at once. 0 = hard cut.")]
        [Range(0f, 12f)] public float softness = 1.5f;

        [Tooltip("Characters pop in from this scale.")]
        [Range(0f, 3f)] public float popScale = 1f;

        [Tooltip("Characters slide in from this offset.")]
        public Vector2 slideFrom = Vector2.zero;

        [Tooltip("Highlights the few characters that just appeared.")]
        [ColorUsage(true, true)] public Color leadColor = Color.white;
        [Range(0f, 1f)] public float leadAmount = 0f;
        [Range(0f, 12f)] public float leadLength = 3f;

        [Tooltip("Blinks the character at the write head.")]
        public bool caret = false;
        public float caretBlinkRate = 3f;

        public override LOStage Stage => LOStage.Reveal;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Typewriter" : m_Label;

        public override void Prepare(TextEffectContext ctx)
        {
            base.Prepare(ctx);
            if (charactersPerSecond > 0f && autoPlaySpeed > 1e-5f && ctx.visibleCount > 0)
            {
                float total = ctx.visibleCount / charactersPerSecond;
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

        public override void Apply(TextEffectContext ctx)
        {
            if (ctx.visibleCount == 0) return;
            float head = m_Progress * (ctx.visibleCount + softness);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float d = head - c.visibleIndex;
                float a = softness <= 1e-3f ? (d > 0f ? 1f : 0f) : Mathf.Clamp01(d / softness);
                a = LOMath.Ease(a, easing);

                if (a <= 0f) { ctx.MultiplyCharAlpha(c, 0f); continue; }

                if (a < 1f)
                {
                    if (popScale > 0f)
                    {
                        float s = Mathf.Lerp(1f - popScale, 1f, a);
                        Vector3 pivot = ctx.LiveCenter(c);
                        ctx.TransformChar(c, pivot, 0f, new Vector2(s, s), Vector2.zero);
                    }
                    if (slideFrom != Vector2.zero)
                        ctx.OffsetChar(c, new Vector3(slideFrom.x, slideFrom.y, 0f) * (1f - a));
                }

                ctx.MultiplyCharAlpha(c, Mathf.Lerp(1f, a, m_Weight));

                if (leadAmount > 0f && leadLength > 0f)
                {
                    float lead = Mathf.Clamp01(1f - (d - softness) / leadLength);
                    if (lead > 0f) ctx.LerpCharColor(c, leadColor, lead * leadAmount * m_Weight);
                }

                if (caret && d > 0f && d <= 1f + softness)
                {
                    float blink = Mathf.Repeat(ctx.time * caretBlinkRate, 1f) < 0.5f ? 1f : 0.25f;
                    ctx.MultiplyCharAlpha(c, blink);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Generic reveal

    [Serializable]
    [EffectMenu("Reveal/Animate In", "Fade, slide, scale, rotate and blur characters into place.")]
    public class AnimateInEffect : RevealModuleBase
    {
        [Header("From")]
        public Vector2 offset = new Vector2(0f, -40f);
        [Range(0f, 4f)] public float scale = 0.5f;
        public float rotation = -25f;
        [Range(0f, 1f)] public float startAlpha = 0f;

        [Tooltip("Random per-character variation added to the start pose.")]
        public Vector2 randomOffset = Vector2.zero;
        public float randomRotation = 0f;
        [Range(0f, 1f)] public float randomScale = 0f;

        [Tooltip("Tints the characters while they animate in.")]
        [ColorUsage(true, true)] public Color enterColor = Color.white;
        [Range(0f, 1f)] public float enterColorAmount = 0f;

        [Tooltip("Overshoot on the scale for a springy pop.")]
        [Range(0f, 1f)] public float overshoot = 0f;

        public override LOStage Stage => LOStage.Reveal;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Animate In" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float u = CharProgress(ctx, c);
                if (u >= 1f) continue;
                float inv = (1f - u) * m_Weight;

                Vector2 ro = new Vector2(LORandom.Signed(ctx.seed, i, 20) * randomOffset.x,
                                         LORandom.Signed(ctx.seed, i, 21) * randomOffset.y);
                float rr = LORandom.Signed(ctx.seed, i, 22) * randomRotation;
                float rs = LORandom.Signed(ctx.seed, i, 23) * randomScale;

                ctx.OffsetChar(c, new Vector3((offset.x + ro.x) * inv, (offset.y + ro.y) * inv, 0f));

                float targetScale = Mathf.Lerp(scale + rs, 1f, u);
                if (overshoot > 0f)
                    targetScale += Mathf.Sin(u * Mathf.PI) * overshoot * 0.35f;

                Vector3 pivot = ctx.LiveCenter(c);
                ctx.TransformChar(c, pivot, (rotation + rr) * inv,
                                  new Vector2(Mathf.LerpUnclamped(1f, targetScale, m_Weight),
                                              Mathf.LerpUnclamped(1f, targetScale, m_Weight)), Vector2.zero);

                ctx.MultiplyCharAlpha(c, Mathf.Lerp(1f, Mathf.Lerp(startAlpha, 1f, u), m_Weight));

                if (enterColorAmount > 0f)
                    ctx.LerpCharColor(c, enterColor, inv * enterColorAmount);
            }
        }
    }

    // ------------------------------------------------------------------ Dissolve

    [Serializable]
    [EffectMenu("Reveal/Dissolve", "Noise-thresholded dissolve with a hot burning edge.")]
    public class DissolveEffect : RevealModuleBase
    {
        [Tooltip("Noise scale. Higher = finer speckle.")]
        public float frequency = 0.05f;
        [Range(1, 4)] public int octaves = 2;
        public float scrollSpeed = 0.1f;

        [Tooltip("Width of the glowing edge.")]
        [Range(0f, 1f)] public float edgeWidth = 0.18f;
        [ColorUsage(true, true)] public Color edgeColor = new Color(1f, 0.55f, 0.1f, 1f);
        [Range(0f, 4f)] public float edgeIntensity = 2f;

        [Tooltip("Characters drift as they dissolve.")]
        public Vector2 driftAmount = new Vector2(0f, 18f);

        [Tooltip("Evaluate per character instead of per vertex for a chunkier, cheaper look.")]
        public bool perCharacter = false;

        public override LOStage Stage => LOStage.Reveal;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Dissolve" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float scroll = ctx.time * scrollSpeed;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float u = CharProgress(ctx, c);
                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                if (driftAmount != Vector2.zero)
                    ctx.OffsetChar(c, new Vector3(driftAmount.x, driftAmount.y, 0f) * ((1f - u) * m_Weight));

                float charN = perCharacter ? LONoise.Fbm2(c.charIndex * 3.7f + scroll, 0f, octaves) * 0.5f + 0.5f : 0f;

                for (int k = 0; k < 4; k++)
                {
                    float n = perCharacter
                        ? charN
                        : LONoise.Fbm2(v[vi + k].x * frequency + scroll, v[vi + k].y * frequency, octaves) * 0.5f + 0.5f;

                    // threshold sweeps from 1 (all hidden) down to 0 (all visible)
                    float threshold = 1f - u;
                    float d = n - threshold;

                    Color src = col[vi + k];
                    if (d <= 0f)
                    {
                        src.a *= 1f - m_Weight;
                        col[vi + k] = src;
                        continue;
                    }

                    if (edgeWidth > 1e-4f && d < edgeWidth && u < 1f)
                    {
                        float e = 1f - d / edgeWidth;
                        Color hot = edgeColor * (edgeIntensity * e);
                        hot.a = src.a;
                        src = Color.LerpUnclamped(src, hot, e * m_Weight);
                    }
                    col[vi + k] = src;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Wipe

    [Serializable]
    [EffectMenu("Reveal/Wipe", "Straight-edge or radial wipe with a soft, optionally coloured leading edge.")]
    public class WipeEffect : RevealModuleBase
    {
        public enum Shape { Linear, Radial, Box }
        public Shape shape = Shape.Linear;

        [Range(-180f, 180f)] public float angle = 0f;
        [Tooltip("Softness of the wipe edge, as a fraction of the text size.")]
        [Range(0f, 1f)] public float softness = 0.1f;

        [Tooltip("Centre of the radial or box wipe, 0..1 in the text bounds.")]
        public Vector2 origin = new Vector2(0.5f, 0.5f);

        [ColorUsage(true, true)] public Color edgeColor = Color.white;
        [Range(0f, 1f)] public float edgeAmount = 0f;

        [Tooltip("Uses the wipe to scale characters in rather than fading them.")]
        [Range(0f, 1f)] public float edgeScalePop = 0f;

        public override LOStage Stage => LOStage.Reveal;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wipe" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-4f && b.size.y < 1e-4f) return;

            Vector2 dir = LOMath.AngleToDir(angle);
            Vector3 o = new Vector3(Mathf.Lerp(b.min.x, b.max.x, origin.x),
                                    Mathf.Lerp(b.min.y, b.max.y, origin.y), 0f);
            float maxR = Mathf.Max(b.size.x, b.size.y);

            float projMin = float.MaxValue, projMax = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                float x = (k == 0 || k == 3) ? b.min.x : b.max.x;
                float y = (k < 2) ? b.min.y : b.max.y;
                float p = x * dir.x + y * dir.y;
                projMin = Mathf.Min(projMin, p);
                projMax = Mathf.Max(projMax, p);
            }
            float span = Mathf.Max(1e-4f, projMax - projMin);
            float soft = Mathf.Max(1e-4f, softness);
            float head = m_Progress * (1f + soft * 2f) - soft;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                float charEdge = 0f;

                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = v[vi + k];
                    float u;
                    switch (shape)
                    {
                        case Shape.Radial: u = Vector3.Distance(p, o) / Mathf.Max(1e-4f, maxR); break;
                        case Shape.Box:
                            u = Mathf.Max(Mathf.Abs(p.x - o.x) / Mathf.Max(1e-4f, b.size.x * 0.5f),
                                          Mathf.Abs(p.y - o.y) / Mathf.Max(1e-4f, b.size.y * 0.5f));
                            break;
                        default: u = (p.x * dir.x + p.y * dir.y - projMin) / span; break;
                    }

                    float a = Mathf.Clamp01((head - u) / soft + 0.5f);
                    charEdge = Mathf.Max(charEdge, 1f - Mathf.Abs(a - 0.5f) * 2f);

                    var col = ctx.colors[c.materialIndex];
                    Color src = col[vi + k];
                    src.a *= Mathf.Lerp(1f, a, m_Weight);
                    if (edgeAmount > 0f)
                    {
                        float e = 1f - Mathf.Abs(a - 0.5f) * 2f;
                        src = Color.LerpUnclamped(src, new Color(edgeColor.r, edgeColor.g, edgeColor.b, src.a), e * edgeAmount * m_Weight);
                    }
                    col[vi + k] = src;
                }

                if (edgeScalePop > 0f && charEdge > 0f)
                {
                    float s = 1f + charEdge * edgeScalePop * m_Weight;
                    Vector3 pivot = ctx.LiveCenter(c);
                    ctx.TransformChar(c, pivot, 0f, new Vector2(s, s), Vector2.zero);
                }
            }
        }
    }
}
