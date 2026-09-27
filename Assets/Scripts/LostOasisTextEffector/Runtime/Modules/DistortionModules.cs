// LostOasis.TextEffector — DistortionModules.cs
// Per-vertex field deformations. Unlike the Transform modules these bend the glyph shapes
// themselves, so they read as real distortion rather than moved letters.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    /// <summary>Shared plumbing for anything that displaces individual vertices.</summary>
    [Serializable]
    public abstract class VertexDistortionModule : TextEffectorModule
    {
        [Tooltip("Restricts the effect to characters whose spread value is inside the range.")]
        public LOSpread maskSpread = LOSpread.CharacterIndex;
        public Vector2 maskRange = new Vector2(0f, 1f);

        [Tooltip("Softens the edge of the mask.")]
        [Range(0f, 0.5f)] public float maskFeather = 0f;

        public override LOStage Stage => LOStage.Distort;

        protected float MaskFor(TextEffectContext ctx, in LOCharInfo c)
        {
            if (maskRange.x <= 0f && maskRange.y >= 1f && maskFeather <= 0f) return 1f;
            float d = ctx.Spread(c, maskSpread);
            if (maskFeather <= 1e-4f) return (d >= maskRange.x && d <= maskRange.y) ? 1f : 0f;
            float a = Mathf.SmoothStep(0f, 1f, (d - maskRange.x) / maskFeather);
            float b = Mathf.SmoothStep(0f, 1f, (maskRange.y - d) / maskFeather);
            return Mathf.Clamp01(Mathf.Min(a, b));
        }

        /// <summary>Implement this: return the displacement for one vertex.</summary>
        protected abstract Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner);

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                float mask = MaskFor(ctx, c);
                if (mask <= 0f) continue;

                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                for (int k = 0; k < 4; k++)
                    v[vi + k] += Displace(ctx, c, v[vi + k], k) * (mask * m_Weight);
            }
        }
    }

    // ------------------------------------------------------------------ Wave (per vertex)

    [Serializable]
    [EffectMenu("Distort/Wave", "Sine displacement evaluated per vertex, so glyphs actually bend.")]
    public class WaveDistortion : VertexDistortionModule
    {
        public enum Axis { Vertical, Horizontal, Both }
        public Axis axis = Axis.Vertical;
        public float amplitude = 12f;
        [Tooltip("Wavelength in text local units.")]
        public float wavelength = 120f;
        public float speed = 1f;
        [Tooltip("Rotates the wave direction.")]
        [Range(-180f, 180f)] public float direction = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wave Distort" : m_Label;

        protected override Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner)
        {
            Vector2 dir = LOMath.AngleToDir(direction);
            float proj = p.x * dir.x + p.y * dir.y;
            float k = LOMath.Tau / Mathf.Max(1e-3f, wavelength);
            float s = Mathf.Sin(proj * k + ctx.time * speed * LOMath.Tau);

            switch (axis)
            {
                case Axis.Horizontal: return new Vector3(s * amplitude, 0f, 0f);
                case Axis.Both: return new Vector3(-dir.y, dir.x, 0f) * (s * amplitude);
                default: return new Vector3(0f, s * amplitude, 0f);
            }
        }
    }

    // ------------------------------------------------------------------ Ripple

    [Serializable]
    [EffectMenu("Distort/Ripple", "Concentric ripples radiating from a point.")]
    public class RippleDistortion : VertexDistortionModule
    {
        [Tooltip("Ripple origin as a 0..1 position inside the text bounds.")]
        public Vector2 origin = new Vector2(0.5f, 0.5f);
        public float amplitude = 10f;
        public float wavelength = 90f;
        public float speed = 1.5f;

        [Tooltip("How quickly the ripple dies out with distance. 0 = never.")]
        public float falloff = 0.0035f;

        [Tooltip("Push vertices outward from the origin as well as along the ripple.")]
        [Range(0f, 1f)] public float radialPush = 1f;

        [Tooltip("Vertical bob added on top of the radial displacement.")]
        [Range(0f, 1f)] public float verticalBob = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Ripple" : m_Label;

        protected override Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner)
        {
            Vector3 o = new Vector3(
                Mathf.Lerp(ctx.bounds.min.x, ctx.bounds.max.x, origin.x),
                Mathf.Lerp(ctx.bounds.min.y, ctx.bounds.max.y, origin.y), 0f);

            Vector3 d = p - o;
            float dist = d.magnitude;
            if (dist < 1e-4f) return Vector3.zero;
            Vector3 n = d / dist;

            float k = LOMath.Tau / Mathf.Max(1e-3f, wavelength);
            float s = Mathf.Sin(dist * k - ctx.time * speed * LOMath.Tau);
            float att = falloff > 0f ? Mathf.Exp(-dist * falloff) : 1f;

            Vector3 result = n * (s * amplitude * radialPush * att);
            result.y += s * amplitude * verticalBob * att;
            return result;
        }
    }

    // ------------------------------------------------------------------ Twist

    [Serializable]
    [EffectMenu("Distort/Twist", "Swirls the text around a point. Angle falls off with distance.")]
    public class TwistDistortion : VertexDistortionModule
    {
        public Vector2 origin = new Vector2(0.5f, 0.5f);
        [Tooltip("Rotation at the origin, in degrees.")]
        public float angle = 60f;
        [Tooltip("Distance at which the twist reaches zero, in text local units. 0 = use the text width.")]
        public float radius = 0f;
        public LOEase falloff = LOEase.QuadOut;
        [Tooltip("Degrees per second added to the twist.")]
        public float spinSpeed = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Twist" : m_Label;

        protected override Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner)
        {
            Vector3 o = new Vector3(
                Mathf.Lerp(ctx.bounds.min.x, ctx.bounds.max.x, origin.x),
                Mathf.Lerp(ctx.bounds.min.y, ctx.bounds.max.y, origin.y), 0f);

            float r = radius > 1e-3f ? radius : Mathf.Max(ctx.bounds.size.x, ctx.bounds.size.y) * 0.75f;
            Vector3 d = p - o;
            float dist = d.magnitude;
            if (dist >= r) return Vector3.zero;

            float k = 1f - LOMath.Ease(dist / Mathf.Max(1e-4f, r), falloff);
            float a = (angle + spinSpeed * ctx.time) * k * Mathf.Deg2Rad;
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector3 rot = new Vector3(d.x * cs - d.y * sn, d.x * sn + d.y * cs, d.z);
            return rot - d;
        }
    }

    // ------------------------------------------------------------------ Arc / bend

    [Serializable]
    [EffectMenu("Distort/Arc", "Bends the whole line along a circular arc. The workhorse for badges and logos.")]
    public class ArcDistortion : TextEffectorModule
    {
        [Tooltip("Total sweep of the arc in degrees. Negative curves the other way.")]
        [Range(-360f, 360f)] public float arcDegrees = 60f;

        [Tooltip("Rotate glyphs to follow the arc tangent.")]
        public bool rotateGlyphs = true;

        [Tooltip("Bends each glyph's own vertices too, instead of only placing them on the arc.")]
        public bool bendGlyphs = true;

        [Tooltip("Radius override in text local units. 0 = derive from the text width and sweep.")]
        public float radius = 0f;

        [Tooltip("Animates the arc sweep over time, in degrees per second.")]
        public float animateSpeed = 0f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Arc" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float sweep = (arcDegrees + animateSpeed * ctx.time) * m_Weight;
            if (Mathf.Abs(sweep) < 0.01f) return;

            float width = Mathf.Max(1e-3f, ctx.bounds.size.x);
            float r = radius > 1e-3f ? radius : width / (Mathf.Abs(sweep) * Mathf.Deg2Rad);
            float cx = ctx.bounds.center.x;
            float baseY = ctx.bounds.min.y;
            float sign = Mathf.Sign(sweep);
            Vector3 pivot = new Vector3(cx, baseY + r * sign, 0f);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;

                if (bendGlyphs)
                {
                    for (int k = 0; k < 4; k++) v[vi + k] = MapToArc(v[vi + k], cx, baseY, r, sign, pivot);
                }
                else
                {
                    Vector3 center = (v[vi] + v[vi + 1] + v[vi + 2] + v[vi + 3]) * 0.25f;
                    Vector3 mapped = MapToArc(center, cx, baseY, r, sign, pivot);
                    Vector3 delta = mapped - center;
                    for (int k = 0; k < 4; k++) v[vi + k] += delta;

                    if (rotateGlyphs)
                    {
                        float ang = ((center.x - cx) / r) * Mathf.Rad2Deg * sign;
                        ctx.TransformChar(c, mapped, -ang, Vector2.one, Vector2.zero);
                    }
                }
            }
        }

        static Vector3 MapToArc(Vector3 p, float cx, float baseY, float r, float sign, Vector3 pivot)
        {
            float theta = ((p.x - cx) / r) * sign;
            float h = p.y - baseY;
            float rr = r - h * sign;
            float x = pivot.x + Mathf.Sin(theta) * rr;
            float y = pivot.y - Mathf.Cos(theta) * rr * sign;
            return new Vector3(x, y, p.z);
        }
    }

    // ------------------------------------------------------------------ Bulge / pinch

    [Serializable]
    [EffectMenu("Distort/Bulge", "Fisheye bulge or pinch around a point. Good for a hover magnifier.")]
    public class BulgeDistortion : VertexDistortionModule
    {
        public Vector2 origin = new Vector2(0.5f, 0.5f);
        [Tooltip("Positive bulges outward, negative pinches inward.")]
        [Range(-2f, 2f)] public float strength = 0.6f;
        [Tooltip("Radius of influence. 0 = half the text width.")]
        public float radius = 0f;
        [Tooltip("Scales glyphs as well as displacing them.")]
        [Range(0f, 1f)] public float magnify = 0f;
        [Tooltip("Sweeps the origin horizontally over time.")]
        public float sweepSpeed = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Bulge" : m_Label;

        Vector3 m_Origin;
        float m_Radius;

        public override void Prepare(TextEffectContext ctx)
        {
            float ox = origin.x;
            if (Mathf.Abs(sweepSpeed) > 1e-5f) ox = LOMath.Repeat01(origin.x + ctx.time * sweepSpeed);
            m_Origin = new Vector3(
                Mathf.Lerp(ctx.bounds.min.x, ctx.bounds.max.x, ox),
                Mathf.Lerp(ctx.bounds.min.y, ctx.bounds.max.y, origin.y), 0f);
            m_Radius = radius > 1e-3f ? radius : Mathf.Max(1e-3f, ctx.bounds.size.x * 0.5f);
        }

        protected override Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner)
        {
            Vector3 d = p - m_Origin;
            float dist = d.magnitude;
            if (dist >= m_Radius || dist < 1e-5f) return Vector3.zero;

            float u = dist / m_Radius;
            float f = (1f - u * u);
            float push = strength * f * f * m_Radius * 0.5f;
            Vector3 disp = (d / dist) * push;

            if (magnify > 0f)
            {
                Vector3 center = ctx.LiveCenter(c);
                disp += (p - center) * (magnify * f * strength);
            }
            return disp;
        }
    }

    // ------------------------------------------------------------------ Noise

    [Serializable]
    [EffectMenu("Distort/Noise", "Fractal noise displacement. The base for melt, heat haze and grunge looks.")]
    public class NoiseDistortion : VertexDistortionModule
    {
        public Vector2 amplitude = new Vector2(6f, 6f);
        [Tooltip("Lower = smoother, larger features.")]
        public float frequency = 0.02f;
        public float speed = 0.6f;
        [Range(1, 5)] public int octaves = 2;

        [Tooltip("Weights the displacement towards the top or bottom of each glyph. 0 = uniform.")]
        [Range(-1f, 1f)] public float verticalBias = 0f;

        [Tooltip("Uses a curl field instead of plain noise, which looks like flowing liquid.")]
        public bool curl = false;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Noise Distort" : m_Label;

        protected override Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner)
        {
            float t = ctx.time * speed;
            float x = p.x * frequency, y = p.y * frequency;

            float bias = 1f;
            if (Mathf.Abs(verticalBias) > 1e-4f)
            {
                // corner 0/3 = bottom, 1/2 = top in TMP's quad layout
                bool top = corner == 1 || corner == 2;
                bias = verticalBias > 0f ? (top ? 1f : 1f - verticalBias)
                                         : (top ? 1f + verticalBias : 1f);
            }

            if (curl)
            {
                Vector2 cv = LONoise.Curl2(x + t, y - t * 0.5f);
                return new Vector3(cv.x * amplitude.x, cv.y * amplitude.y, 0f) * bias;
            }

            float nx = LONoise.Fbm3(x, y, t, octaves);
            float ny = LONoise.Fbm3(x + 31.7f, y - 17.3f, t, octaves);
            return new Vector3(nx * amplitude.x, ny * amplitude.y, 0f) * bias;
        }
    }

    // ------------------------------------------------------------------ Shear / trapezoid

    [Serializable]
    [EffectMenu("Distort/Taper", "Trapezoid and bow deformation across the whole block.")]
    public class TaperDistortion : TextEffectorModule
    {
        [Tooltip("Width multiplier at the top of the block.")]
        public float topScale = 1f;
        [Tooltip("Width multiplier at the bottom of the block.")]
        public float bottomScale = 1f;
        [Tooltip("Height multiplier at the left edge.")]
        public float leftScale = 1f;
        [Tooltip("Height multiplier at the right edge.")]
        public float rightScale = 1f;

        [Tooltip("Bows the horizontal edges outward (positive) or inward (negative).")]
        [Range(-1f, 1f)] public float bowX = 0f;
        [Range(-1f, 1f)] public float bowY = 0f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Taper" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            float invW = b.size.x > 1e-4f ? 1f / b.size.x : 0f;
            float invH = b.size.y > 1e-4f ? 1f / b.size.y : 0f;
            float cx = b.center.x, cy = b.center.y;

            for (int m = 0; m < ctx.vertices.Length; m++)
            {
                var v = ctx.vertices[m];
                if (v == null) continue;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = v[i];
                    float u = (p.x - b.min.x) * invW;
                    float t = (p.y - b.min.y) * invH;

                    float sx = Mathf.Lerp(bottomScale, topScale, t);
                    float sy = Mathf.Lerp(leftScale, rightScale, u);

                    float nx = cx + (p.x - cx) * Mathf.LerpUnclamped(1f, sx, m_Weight);
                    float ny = cy + (p.y - cy) * Mathf.LerpUnclamped(1f, sy, m_Weight);

                    if (Mathf.Abs(bowY) > 1e-4f)
                        ny += Mathf.Sin(u * Mathf.PI) * bowY * b.size.y * 0.25f * m_Weight * (t * 2f - 1f);
                    if (Mathf.Abs(bowX) > 1e-4f)
                        nx += Mathf.Sin(t * Mathf.PI) * bowX * b.size.x * 0.25f * m_Weight * (u * 2f - 1f);

                    v[i] = new Vector3(nx, ny, p.z);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Glitch

    [Serializable]
    [EffectMenu("Distort/Glitch", "Datamosh style horizontal tearing, with optional channel split.")]
    public class GlitchDistortion : TextEffectorModule
    {
        [Tooltip("How often a new glitch pattern is picked, per second.")]
        [Range(1f, 60f)] public float rate = 12f;

        [Tooltip("Chance that any given band is displaced.")]
        [Range(0f, 1f)] public float density = 0.35f;

        [Tooltip("Number of horizontal bands the text is sliced into.")]
        [Range(2, 64)] public int bands = 12;

        public float maxOffset = 18f;
        [Tooltip("Vertical component of the tear.")]
        public float verticalOffset = 0f;

        [Tooltip("Tints displaced bands towards these colours for a cheap RGB split.")]
        public bool channelSplit = true;
        [ColorUsage(true, true)] public Color splitA = new Color(1f, 0.15f, 0.2f, 1f);
        [ColorUsage(true, true)] public Color splitB = new Color(0.15f, 0.9f, 1f, 1f);
        [Range(0f, 1f)] public float splitAmount = 0.6f;

        [Tooltip("Randomly blanks a few bands entirely.")]
        [Range(0f, 1f)] public float dropout = 0f;

        [Tooltip("Overall on/off gate. 1 = always glitching.")]
        [Range(0f, 1f)] public float activity = 1f;

        public override LOStage Stage => LOStage.Distort;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Glitch" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            int frame = Mathf.FloorToInt(ctx.time * rate);
            if (activity < 1f && LORandom.Value01(ctx.seed + 4242, frame, 9) > activity) return;

            Bounds b = ctx.bounds;
            float invH = b.size.y > 1e-4f ? 1f / b.size.y : 0f;
            int bandCount = Mathf.Max(2, bands);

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
                    int band = Mathf.Clamp(Mathf.FloorToInt((p.y - b.min.y) * invH * bandCount), 0, bandCount - 1);
                    int key = frame * 131 + band;

                    if (LORandom.Value01(ctx.seed, key, 0) > density) continue;

                    float ox = LORandom.Signed(ctx.seed, key, 1) * maxOffset * m_Weight;
                    float oy = LORandom.Signed(ctx.seed, key, 2) * verticalOffset * m_Weight;
                    v[vi + k] = new Vector3(p.x + ox, p.y + oy, p.z);

                    if (channelSplit && splitAmount > 0f)
                    {
                        Color target = LORandom.Value01(ctx.seed, key, 3) < 0.5f ? splitA : splitB;
                        Color cur = col[vi + k];
                        col[vi + k] = Color.LerpUnclamped(cur, new Color(target.r, target.g, target.b, cur.a),
                                                          splitAmount * m_Weight);
                    }

                    if (dropout > 0f && LORandom.Value01(ctx.seed, key, 4) < dropout)
                    {
                        Color cur = col[vi + k];
                        cur.a = 0f;
                        col[vi + k] = cur;
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------ Shatter

    [Serializable]
    [EffectMenu("Distort/Shatter", "Blows the characters apart along their own random vectors.")]
    public class ShatterDistortion : TextEffectorModule
    {
        [Tooltip("0 = intact, 1 = fully scattered.")]
        [Range(0f, 1f)] public float amount = 0f;

        [Tooltip("Drives Amount automatically. 0 = manual.")]
        public float autoSpeed = 0f;

        public float distance = 220f;
        [Range(0f, 720f)] public float spin = 180f;
        [Range(0f, 2f)] public float shrink = 0.6f;
        [Range(0f, 1f)] public float fade = 1f;

        [Tooltip("Bias for the explosion direction. Zero means fully radial from the text centre.")]
        public Vector2 directionBias = new Vector2(0f, 0.4f);

        [Tooltip("Gravity applied over the second half of the animation.")]
        public float gravity = 0f;

        [Tooltip("Staggers characters so they leave one after another.")]
        [Range(0f, 1f)] public float stagger = 0.35f;
        public LOSpread staggerSpread = LOSpread.Random;
        public LOEase shaping = LOEase.CubicOut;

        public override LOStage Stage => LOStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Shatter" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float a = amount;
            if (Mathf.Abs(autoSpeed) > 1e-5f) a = Mathf.Clamp01(LOMath.Repeat01(ctx.time * autoSpeed));
            if (a <= 0f) return;

            Vector3 center = ctx.bounds.center;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float delay = stagger * ctx.Spread(c, staggerSpread);
                float span = Mathf.Max(1e-4f, 1f - stagger);
                float u = Mathf.Clamp01((a - delay) / span);
                if (u <= 0f) continue;
                float e = LOMath.Ease(u, shaping) * m_Weight;

                Vector3 radial = c.center - center;
                if (radial.sqrMagnitude < 1e-6f) radial = new Vector3(LORandom.Signed(ctx.seed, i, 5), 1f, 0f);
                radial.Normalize();

                Vector2 jitter = LORandom.InsideUnitCircle(ctx.seed, i, 6);
                Vector3 dir = (radial + new Vector3(directionBias.x + jitter.x * 0.5f,
                                                    directionBias.y + jitter.y * 0.5f, 0f)).normalized;

                float dist = distance * (0.6f + 0.8f * LORandom.Value01(ctx.seed, i, 7));
                Vector3 off = dir * (dist * e);
                off.y -= gravity * e * e;

                ctx.OffsetChar(c, off);

                float rot = spin * LORandom.Signed(ctx.seed, i, 8) * e;
                float sc = Mathf.Max(0.001f, 1f - shrink * e);
                Vector3 pivot = ctx.LiveCenter(c);
                ctx.TransformChar(c, pivot, rot, new Vector2(sc, sc), Vector2.zero);

                if (fade > 0f) ctx.MultiplyCharAlpha(c, 1f - fade * e);
            }
        }
    }

    // ------------------------------------------------------------------ Fold

    [Serializable]
    [EffectMenu("Distort/Fold", "Accordion folding along one axis, with shading on the back faces.")]
    public class FoldDistortion : TextEffectorModule
    {
        [Range(1, 32)] public int folds = 6;
        [Tooltip("0 = flat, 1 = fully folded.")]
        [Range(0f, 1f)] public float amount = 0.4f;
        public bool vertical = false;
        [Tooltip("Darkens the faces that turn away from the viewer.")]
        [Range(0f, 1f)] public float shading = 0.5f;
        public float animateSpeed = 0f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Fold" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            float a = amount * m_Weight;
            if (Mathf.Abs(animateSpeed) > 1e-5f) a = Mathf.Abs(Mathf.Sin(ctx.time * animateSpeed * Mathf.PI)) * m_Weight;
            if (a <= 1e-4f) return;

            Bounds b = ctx.bounds;
            float span = vertical ? b.size.y : b.size.x;
            if (span < 1e-4f) return;
            float min = vertical ? b.min.y : b.min.x;
            float segment = span / folds;
            float squeeze = Mathf.Lerp(1f, 0.35f, a);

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
                    float coord = vertical ? p.y : p.x;
                    float local = (coord - min) / segment;
                    int seg = Mathf.FloorToInt(local);
                    float f = local - seg;

                    float newCoord = min + (seg + f) * segment * squeeze;
                    float depth = (seg % 2 == 0 ? f : 1f - f);
                    float lift = Mathf.Sin(depth * Mathf.PI) * segment * a * 0.5f;

                    if (vertical) { p.y = newCoord; p.x += (seg % 2 == 0 ? lift : -lift); }
                    else { p.x = newCoord; p.y += (seg % 2 == 0 ? lift : -lift); }
                    v[vi + k] = p;

                    if (shading > 0f)
                    {
                        float dark = 1f - shading * a * (seg % 2 == 0 ? 0f : 1f) * (1f - depth * 0.5f);
                        Color cc = col[vi + k];
                        col[vi + k] = new Color(cc.r * dark, cc.g * dark, cc.b * dark, cc.a);
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------ Liquid

    [Serializable]
    [EffectMenu("Distort/Liquid", "Curl-noise flow with vertical drip. Melting text.")]
    public class LiquidDistortion : VertexDistortionModule
    {
        public float flow = 12f;
        public float frequency = 0.015f;
        public float speed = 0.4f;
        [Tooltip("Extra downward pull on the bottom vertices only.")]
        public float drip = 10f;
        [Tooltip("Randomises drip length per character.")]
        [Range(0f, 1f)] public float dripVariation = 0.7f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Liquid" : m_Label;

        protected override Vector3 Displace(TextEffectContext ctx, in LOCharInfo c, Vector3 p, int corner)
        {
            float t = ctx.time * speed;
            Vector2 cv = LONoise.Curl2(p.x * frequency + t, p.y * frequency - t * 0.6f);
            Vector3 d = new Vector3(cv.x * flow, cv.y * flow, 0f);

            bool bottom = corner == 0 || corner == 3;
            if (bottom && drip > 0f)
            {
                float k = Mathf.Lerp(1f, LORandom.Value01(ctx.seed, c.charIndex, 12), dripVariation);
                float wave = 0.5f + 0.5f * Mathf.Sin((t + c.charIndex * 0.6f) * LOMath.Tau * 0.5f);
                d.y -= drip * k * wave;
            }
            return d;
        }
    }

    // ------------------------------------------------------------------ Squeeze

    [Serializable]
    [EffectMenu("Distort/Squeeze", "Horizontal compression driven by a travelling envelope.")]
    public class SqueezeDistortion : TextEffectorModule
    {
        [Range(0f, 1f)] public float amount = 0.5f;
        [Tooltip("Width of the squeeze zone as a fraction of the text.")]
        [Range(0.02f, 1f)] public float width = 0.25f;
        [Tooltip("Position of the squeeze zone, 0..1. Animate with Speed.")]
        [Range(0f, 1f)] public float position = 0.5f;
        public float speed = 0f;
        [Tooltip("Stretches vertically as it squeezes horizontally, preserving apparent volume.")]
        [Range(0f, 1f)] public float volumePreserve = 1f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Squeeze" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-4f) return;
            float pos = Mathf.Abs(speed) > 1e-5f ? LOMath.Repeat01(position + ctx.time * speed) : position;
            float centerX = Mathf.Lerp(b.min.x, b.max.x, pos);
            float w = Mathf.Max(1e-4f, width * b.size.x);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = v[vi + k];
                    float d = Mathf.Abs(p.x - centerX) / w;
                    if (d >= 1f) continue;
                    float env = Mathf.Cos(d * Mathf.PI) * 0.5f + 0.5f;
                    float sx = 1f - amount * env * m_Weight;
                    float sy = 1f + amount * env * m_Weight * volumePreserve;
                    p.x = centerX + (p.x - centerX) * sx;
                    p.y = b.min.y + (p.y - b.min.y) * sy;
                    v[vi + k] = p;
                }
            }
        }
    }
}
