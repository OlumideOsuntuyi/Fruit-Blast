// LostOasis.SpriteEffector — SpriteDistortionModules.cs
// Per-vertex field deformations. Unlike the Transform modules these bend the artwork itself, so
// they read as real distortion rather than a moved sprite. They all need a grid to bend, and say
// so through MinimumGrid, so Auto Grid gives them one without you having to think about it.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    /// <summary>Shared plumbing for anything that displaces individual vertices.</summary>
    [Serializable]
    public abstract class SpriteVertexDistortionModule : SpriteEffectorModule
    {
        [Tooltip("Restricts the effect to cells whose spread value is inside the range.")]
        public LOSpriteSpread maskSpread = LOSpriteSpread.CellIndex;
        public Vector2 maskRange = new Vector2(0f, 1f);

        [Tooltip("Softens the edge of the mask.")]
        [Range(0f, 0.5f)] public float maskFeather = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Distort;

        protected float MaskFor(SpriteEffectContext ctx, in LOCellInfo c)
        {
            if (maskRange.x <= 0f && maskRange.y >= 1f && maskFeather <= 0f) return 1f;
            float d = ctx.Spread(c, maskSpread);
            if (maskFeather <= 1e-4f) return (d >= maskRange.x && d <= maskRange.y) ? 1f : 0f;
            float a = Mathf.SmoothStep(0f, 1f, (d - maskRange.x) / maskFeather);
            float b = Mathf.SmoothStep(0f, 1f, (maskRange.y - d) / maskFeather);
            return Mathf.Clamp01(Mathf.Min(a, b));
        }

        /// <summary>Implement this: return the displacement for one vertex.</summary>
        protected abstract Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner);

        public override void Apply(SpriteEffectContext ctx)
        {
            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float mask = MaskFor(ctx, c);
                if (mask <= 0f) continue;

                int vi = c.vertexIndex;
                for (int k = 0; k < 4; k++)
                    ctx.vertices[vi + k] += Displace(ctx, c, ctx.vertices[vi + k], k) * (mask * m_Weight);
            }
        }
    }

    // ------------------------------------------------------------------ Wave

    [Serializable]
    [SpriteEffectMenu("Distort/Wave", "Sine displacement evaluated per vertex, so the artwork actually bends.")]
    public class SpriteWaveDistortion : SpriteVertexDistortionModule
    {
        public enum Axis { Vertical, Horizontal, Perpendicular }
        public Axis axis = Axis.Vertical;

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public float amplitude = 0.06f;

        [Tooltip("Distance between wave crests.")]
        public float wavelength = 0.5f;
        public float speed = 1f;

        [Tooltip("Rotates the direction the wave travels in.")]
        [Range(-180f, 180f)] public float direction = 0f;

        [Tooltip("Fades the wave out towards one edge, so it reads as anchored there.")]
        [Range(0f, 1f)] public float anchorStrength = 0f;
        public LOSpriteSpread anchorSpread = LOSpriteSpread.PositionX;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Wave Distort" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(20, 20);

        protected override Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner)
        {
            float scale = UnitScale(ctx, unit);
            Vector2 dir = LOMath.AngleToDir(direction);
            float proj = p.x * dir.x + p.y * dir.y;
            float k = LOMath.Tau / Mathf.Max(1e-4f, wavelength * scale);
            float s = Mathf.Sin(proj * k + ctx.time * speed * LOMath.Tau);

            if (anchorStrength > 0f)
                s *= Mathf.Lerp(1f, ctx.Spread(c, anchorSpread), anchorStrength);

            float a = s * amplitude * scale;
            switch (axis)
            {
                case Axis.Horizontal: return new Vector3(a, 0f, 0f);
                case Axis.Perpendicular: return new Vector3(-dir.y, dir.x, 0f) * a;
                default: return new Vector3(0f, a, 0f);
            }
        }
    }

    // ------------------------------------------------------------------ Ripple

    [Serializable]
    [SpriteEffectMenu("Distort/Ripple", "Concentric ripples radiating from a point. The water-drop effect.")]
    public class SpriteRippleDistortion : SpriteVertexDistortionModule
    {
        [Tooltip("Ripple origin as a 0..1 position inside the sprite bounds.")]
        public Vector2 origin = new Vector2(0.5f, 0.5f);

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public float amplitude = 0.05f;
        public float wavelength = 0.35f;
        public float speed = 1.5f;

        [Tooltip("How quickly the ripple dies out with distance. 0 = never.")]
        [Range(0f, 8f)] public float falloff = 1.5f;

        [Tooltip("Push vertices outward from the origin as well as along the ripple.")]
        [Range(0f, 1f)] public float radialPush = 1f;

        [Tooltip("Vertical bob added on top of the radial displacement.")]
        [Range(0f, 1f)] public float verticalBob = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Ripple" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(24, 24);

        protected override Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner)
        {
            float scale = UnitScale(ctx, unit);
            Vector3 o = ctx.PointAt(origin);

            Vector3 d = p - o;
            d.z = 0f;
            float dist = d.magnitude;
            if (dist < 1e-5f) return Vector3.zero;
            Vector3 n = d / dist;

            float k = LOMath.Tau / Mathf.Max(1e-4f, wavelength * scale);
            float s = Mathf.Sin(dist * k - ctx.time * speed * LOMath.Tau);
            float att = falloff > 0f ? Mathf.Exp(-dist / Mathf.Max(1e-4f, scale) * falloff) : 1f;

            Vector3 result = n * (s * amplitude * scale * radialPush * att);
            result.y += s * amplitude * scale * verticalBob * att;
            return result;
        }
    }

    // ------------------------------------------------------------------ Twist

    [Serializable]
    [SpriteEffectMenu("Distort/Twist", "Swirls the sprite around a point. The angle falls off with distance.")]
    public class SpriteTwistDistortion : SpriteVertexDistortionModule
    {
        public Vector2 origin = new Vector2(0.5f, 0.5f);

        [Tooltip("Rotation at the origin, in degrees.")]
        public float angle = 120f;

        [Tooltip("Radius the twist reaches, as a fraction of the sprite height.")]
        [Range(0.05f, 4f)] public float radius = 0.6f;

        public LOEase falloff = LOEase.QuadOut;

        [Tooltip("Degrees per second added to the twist.")]
        public float speed = 0f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Twist" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(24, 24);

        protected override Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner)
        {
            Vector3 o = ctx.PointAt(origin);
            float r = Mathf.Max(1e-4f, radius * ctx.unitSize);

            Vector3 d = p - o;
            d.z = 0f;
            float dist = d.magnitude;
            if (dist > r) return Vector3.zero;

            float k = 1f - LOMath.Ease(dist / r, falloff);
            float deg = (angle + speed * ctx.time) * k;
            if (Mathf.Abs(deg) < 1e-5f) return Vector3.zero;

            float rad = deg * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            var rotated = new Vector3(d.x * cs - d.y * sn, d.x * sn + d.y * cs, 0f);
            return rotated - d;
        }
    }

    // ------------------------------------------------------------------ Bulge

    [Serializable]
    [SpriteEffectMenu("Distort/Bulge", "Fisheye bulge or pinch around a point. Good for a hover magnifier.")]
    public class SpriteBulgeDistortion : SpriteVertexDistortionModule
    {
        public Vector2 origin = new Vector2(0.5f, 0.5f);

        [Tooltip("Positive bulges outward, negative pinches inward.")]
        [Range(-1f, 2f)] public float strength = 0.4f;

        [Tooltip("Radius of the lens, as a fraction of the sprite height.")]
        [Range(0.05f, 4f)] public float radius = 0.5f;

        public LOEase falloff = LOEase.SineOut;

        [Tooltip("Animates the origin in a small circle.")]
        public float orbitSpeed = 0f;
        [Range(0f, 1f)] public float orbitRadius = 0.2f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Bulge" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(24, 24);

        protected override Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner)
        {
            Vector2 org = origin;
            if (Mathf.Abs(orbitSpeed) > 1e-5f)
            {
                float a = ctx.time * orbitSpeed * LOMath.Tau;
                org += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * orbitRadius;
            }

            Vector3 o = ctx.PointAt(org);
            float r = Mathf.Max(1e-4f, radius * ctx.unitSize);

            Vector3 d = p - o;
            d.z = 0f;
            float dist = d.magnitude;
            if (dist > r || dist < 1e-5f) return Vector3.zero;

            float k = 1f - LOMath.Ease(dist / r, falloff);
            return d.normalized * (strength * k * dist);
        }
    }

    // ------------------------------------------------------------------ Noise

    [Serializable]
    [SpriteEffectMenu("Distort/Noise", "Fractal noise displacement. The base for heat haze, jelly and grunge looks.")]
    public class SpriteNoiseDistortion : SpriteVertexDistortionModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public Vector2 amplitude = new Vector2(0.04f, 0.04f);

        [Tooltip("Noise features per sprite height. Higher is finer.")]
        [Range(0.2f, 24f)] public float frequency = 3f;

        public float speed = 0.6f;
        [Range(1, 5)] public int octaves = 2;

        [Tooltip("Scrolls the field instead of animating it in place. Reads as flowing rather than boiling.")]
        public Vector2 scroll = Vector2.zero;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Noise Distort" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(24, 24);

        protected override Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner)
        {
            float scale = UnitScale(ctx, unit);
            Vector2 n = ctx.Normalize(p);

            float fx = n.x * frequency + scroll.x * ctx.time + ctx.seed * 0.013f;
            float fy = n.y * frequency + scroll.y * ctx.time;
            float t = ctx.time * speed;

            float dx = LONoise.Fbm3(fx, fy, t, octaves);
            float dy = LONoise.Fbm3(fx + 37.1f, fy + 11.7f, t, octaves);
            return new Vector3(dx * amplitude.x * scale, dy * amplitude.y * scale, 0f);
        }
    }

    // ------------------------------------------------------------------ Liquid

    [Serializable]
    [SpriteEffectMenu("Distort/Liquid", "Curl-noise flow with a downward drip. Melting sprite.")]
    public class SpriteLiquidDistortion : SpriteVertexDistortionModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public float flow = 0.05f;

        [Tooltip("How far the bottom of the sprite sags.")]
        public float drip = 0.12f;

        [Range(0.2f, 12f)] public float frequency = 2.5f;
        public float speed = 0.4f;

        [Tooltip("Which end stays put. 1 = the top edge is pinned and the bottom melts.")]
        [Range(0f, 1f)] public float anchorTop = 1f;

        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Liquid" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(20, 28);

        protected override Vector3 Displace(SpriteEffectContext ctx, in LOCellInfo c, Vector3 p, int corner)
        {
            float scale = UnitScale(ctx, unit);
            Vector2 n = ctx.Normalize(p);

            float fx = n.x * frequency + ctx.seed * 0.019f;
            float fy = n.y * frequency - ctx.time * speed;

            Vector2 curl = LONoise.Curl2(fx, fy);
            float hang = Mathf.Lerp(1f, 1f - n.y, anchorTop);
            float sag = hang * hang;

            return new Vector3(curl.x * flow * scale,
                               curl.y * flow * scale - sag * drip * scale, 0f);
        }
    }

    // ------------------------------------------------------------------ Flag

    [Serializable]
    [SpriteEffectMenu("Distort/Flag", "Cloth waving from a pinned edge, with shading on the folds. Banners and capes.")]
    public class SpriteFlagDistortion : SpriteEffectorModule
    {
        public enum Pin { Left, Right, Top, Bottom }

        [Tooltip("Which edge the cloth is nailed to. The wave grows with distance from it.")]
        public Pin pin = Pin.Left;

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;
        public float amplitude = 0.12f;

        [Tooltip("Waves across the whole sprite.")]
        [Range(0.2f, 8f)] public float waves = 1.6f;
        public float speed = 1.2f;

        [Tooltip("Second, faster wave layered on top so the cloth does not look mechanical.")]
        [Range(0f, 1f)] public float turbulence = 0.35f;

        [Tooltip("Shortens the cloth as it billows, the way real fabric behaves.")]
        [Range(0f, 1f)] public float contraction = 0.3f;

        [Tooltip("Darkens the folds that curve away from the light. This is what sells the cloth.")]
        [Range(0f, 1f)] public float shading = 0.45f;
        [ColorUsage(true, true)] public Color shadowColor = new Color(0f, 0f, 0f, 1f);

        public override LOSpriteStage Stage => LOSpriteStage.Distort;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Flag" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(28, 20);

        public override void Apply(SpriteEffectContext ctx)
        {
            float scale = UnitScale(ctx, unit) * m_Weight;
            bool horizontal = pin == Pin.Left || pin == Pin.Right;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = ctx.vertices[vi + k];
                    Vector2 n = ctx.Normalize(p);

                    float along = horizontal ? n.x : n.y;
                    if (pin == Pin.Right || pin == Pin.Top) along = 1f - along;

                    float phase = (along * waves - ctx.time * speed) * LOMath.Tau;
                    float s = Mathf.Sin(phase);
                    if (turbulence > 0f) s = Mathf.Lerp(s, Mathf.Sin(phase * 2.3f + 1.7f), turbulence);

                    float grow = along * along;          // pinned edge stays put
                    float d = s * amplitude * scale * grow;

                    if (horizontal) p.y += d;
                    else p.x += d;

                    if (contraction > 0f)
                    {
                        // billowing eats length: pull the free end back towards the pin
                        float pull = grow * Mathf.Abs(s) * contraction * amplitude * scale;
                        if (horizontal) p.x -= pull * (pin == Pin.Left ? 1f : -1f);
                        else p.y -= pull * (pin == Pin.Bottom ? 1f : -1f);
                    }

                    ctx.vertices[vi + k] = p;

                    if (shading > 0f)
                    {
                        // cos of the same phase is the fold normal, so it darkens the back faces
                        float lit = Mathf.Cos(phase) * 0.5f + 0.5f;
                        float dark = (1f - lit) * shading * grow;
                        Color col = ctx.colors[vi + k];
                        ctx.colors[vi + k] = Color.Lerp(col, new Color(shadowColor.r, shadowColor.g, shadowColor.b, col.a), dark);
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------ Glitch

    [Serializable]
    [SpriteEffectMenu("Distort/Glitch", "Datamosh style row tearing with a colour fringe.")]
    public class SpriteGlitchDistortion : SpriteEffectorModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;

        [Tooltip("How far a torn band slides sideways.")]
        public float displacement = 0.12f;

        [Tooltip("Fraction of the bands that tear at any moment.")]
        [Range(0f, 1f)] public float density = 0.3f;

        [Tooltip("Tear pattern changes this many times per second.")]
        [Range(0.5f, 60f)] public float rate = 12f;

        [Tooltip("Tears run vertically instead of horizontally.")]
        public bool vertical = false;

        [Tooltip("Tints torn bands towards the fringe colours, which fakes a channel split.")]
        [Range(0f, 1f)] public float colorFringe = 0.4f;
        [ColorUsage(true, true)] public Color fringeA = new Color(1f, 0.25f, 0.35f);
        [ColorUsage(true, true)] public Color fringeB = new Color(0.25f, 0.85f, 1f);

        [Tooltip("Drops torn bands entirely instead of moving them.")]
        [Range(0f, 1f)] public float dropout = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Distort;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Glitch" : m_Label;
        public override Vector2Int MinimumGrid => vertical ? new Vector2Int(24, 4) : new Vector2Int(4, 24);

        public override void Apply(SpriteEffectContext ctx)
        {
            float scale = UnitScale(ctx, unit) * m_Weight;
            int step = Mathf.FloorToInt(ctx.time * Mathf.Max(0.5f, rate));

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                int band = vertical ? c.column : c.row;

                if (!LORandom.Chance(ctx.seed + step, band, 0, density)) continue;

                float amount = LORandom.Signed(ctx.seed + step, band, 1) * displacement * scale;
                ctx.OffsetCell(c, vertical ? new Vector3(0f, amount, 0f) : new Vector3(amount, 0f, 0f));

                if (dropout > 0f && LORandom.Chance(ctx.seed + step, band, 2, dropout))
                {
                    ctx.MultiplyCellAlpha(c, 0f);
                    continue;
                }

                if (colorFringe > 0f)
                {
                    Color fringe = amount >= 0f ? fringeA : fringeB;
                    ctx.LerpCellColor(c, new Color(fringe.r, fringe.g, fringe.b, 1f), colorFringe * m_Weight);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Shatter

    [Serializable]
    [SpriteEffectMenu("Distort/Shatter", "Blows the cells apart along their own random vectors. Pair it with a Reveal to explode on cue.")]
    public class SpriteShatterEffect : SpriteEffectorModule
    {
        [Tooltip("0 = intact, 1 = fully blown apart. Drive this from script or Auto Play.")]
        [Range(0f, 1f)] public float progress = 0f;

        [Tooltip("Advances Progress at this many units per second. 0 = manual.")]
        public float autoPlaySpeed = 0f;
        public bool loop = false;

        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;

        [Tooltip("How far pieces travel at full progress.")]
        public float distance = 0.6f;

        [Tooltip("Pushes pieces away from this point rather than in fully random directions.")]
        [Range(0f, 1f)] public float radialBias = 0.7f;
        public Vector2 origin = new Vector2(0.5f, 0.5f);

        [Tooltip("Constant downward pull, so pieces arc instead of flying straight.")]
        public float gravity = 0.8f;

        public float spin = 220f;
        [Range(0f, 1f)] public float shrink = 0.6f;
        [Range(0f, 1f)] public float fade = 1f;
        public LOEase easing = LOEase.QuadOut;

        [Tooltip("Spreads the moment each piece leaves, so the sprite comes apart rather than jumping.")]
        [Range(0f, 0.95f)] public float stagger = 0.3f;
        public LOSpriteSpread staggerSpread = LOSpriteSpread.Random;

        float m_Progress;

        public override LOSpriteStage Stage => LOSpriteStage.Transform;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Shatter" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(8, 8);

        public override void Prepare(SpriteEffectContext ctx)
        {
            m_Progress = progress;
            if (autoPlaySpeed > 1e-5f)
            {
                float t = ctx.time * autoPlaySpeed;
                m_Progress = loop ? LOMath.Repeat01(t) : Mathf.Clamp01(t);
            }
        }

        public override void Apply(SpriteEffectContext ctx)
        {
            if (m_Progress <= 0f) return;

            float scale = UnitScale(ctx, unit) * m_Weight;
            Vector3 o = ctx.PointAt(origin);
            float span = Mathf.Max(1e-4f, 1f - stagger);

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];

                float delay = stagger * ctx.Spread(c, staggerSpread);
                float u = Mathf.Clamp01((m_Progress - delay) / span);
                if (u <= 0f) continue;
                float e = LOMath.Ease(u, easing);

                var random = new Vector2(LORandom.Signed(ctx.seed, c.index, 0),
                                         LORandom.Signed(ctx.seed, c.index, 1));
                Vector3 centre = ctx.LiveCenter(c);
                Vector3 away = centre - o;
                away.z = 0f;
                if (away.sqrMagnitude < 1e-8f) away = new Vector3(random.x, random.y, 0f);
                away.Normalize();

                Vector3 dir = Vector3.Lerp(new Vector3(random.x, random.y, 0f).normalized, away, radialBias);
                float speed = Mathf.Lerp(0.5f, 1.5f, LORandom.Value01(ctx.seed, c.index, 2));

                Vector3 move = dir * (e * distance * scale * speed);
                move.y -= gravity * e * e * distance * scale;

                float s = Mathf.Lerp(1f, 1f - shrink, e * m_Weight);
                ctx.TransformCell(c, centre,
                    LORandom.Signed(ctx.seed, c.index, 3) * spin * e * m_Weight,
                    new Vector2(s, s), Vector2.zero);
                ctx.OffsetCell(c, move);

                if (fade > 0f) ctx.MultiplyCellAlpha(c, Mathf.Lerp(1f, 1f - e, fade * m_Weight));
            }
        }
    }

    // ------------------------------------------------------------------ Squeeze

    [Serializable]
    [SpriteEffectMenu("Distort/Squeeze", "A travelling pinch running through the sprite. Reads as a pulse under the skin.")]
    public class SpriteSqueezeDistortion : SpriteEffectorModule
    {
        public enum Axis { Horizontal, Vertical }

        [Tooltip("Which way the pinch travels.")]
        public Axis axis = Axis.Horizontal;

        [Tooltip("How much the sprite is squeezed at the centre of the envelope.")]
        [Range(-1f, 1f)] public float amount = 0.35f;

        [Tooltip("Width of the envelope, as a fraction of the sprite.")]
        [Range(0.05f, 1f)] public float width = 0.3f;

        public float speed = 0.8f;

        [Tooltip("Bulges the perpendicular axis to keep the area roughly constant.")]
        [Range(0f, 1f)] public float volumePreservation = 0.7f;

        public override LOSpriteStage Stage => LOSpriteStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Squeeze" : m_Label;
        public override Vector2Int MinimumGrid => axis == Axis.Horizontal ? new Vector2Int(28, 12) : new Vector2Int(12, 28);

        public override void Apply(SpriteEffectContext ctx)
        {
            float head = LOMath.Repeat01(ctx.time * speed);
            float w = Mathf.Max(1e-4f, width);
            Vector3 centre = ctx.bounds.center;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = ctx.vertices[vi + k];
                    Vector2 n = ctx.Normalize(p);
                    float along = axis == Axis.Horizontal ? n.x : n.y;

                    float d = Mathf.Abs(along - head);
                    d = Mathf.Min(d, 1f - d);                       // wrap around
                    float env = d >= w ? 0f : LOMath.Bell(1f - d / w);
                    if (env <= 0f) continue;

                    float squeeze = 1f - amount * env * m_Weight;
                    float bulge = 1f + amount * env * volumePreservation * m_Weight;

                    if (axis == Axis.Horizontal)
                    {
                        p.y = centre.y + (p.y - centre.y) * squeeze;
                        p.x = centre.x + (p.x - centre.x) * bulge;
                    }
                    else
                    {
                        p.x = centre.x + (p.x - centre.x) * squeeze;
                        p.y = centre.y + (p.y - centre.y) * bulge;
                    }

                    ctx.vertices[vi + k] = p;
                }
            }
        }
    }
}
