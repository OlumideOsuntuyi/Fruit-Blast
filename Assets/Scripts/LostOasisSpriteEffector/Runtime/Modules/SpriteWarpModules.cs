// LostOasis.SpriteEffector — SpriteWarpModules.cs
// Whole-sprite projection: true perspective warping, arcs, tapers, folds and real Z depth.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    // ------------------------------------------------------------------ Perspective

    [Serializable]
    [SpriteEffectMenu("Warp/Perspective", "Corner-pin homography or a virtual 3D camera rotation. Works on an overlay canvas.")]
    public class SpritePerspectiveWarp : SpriteEffectorModule
    {
        public enum Mode
        {
            /// <summary>Drag the four corners. Solves a real projective homography, so it foreshortens correctly.</summary>
            CornerPin,
            /// <summary>Rotate the sprite plane in 3D and project it through a virtual camera.</summary>
            Rotate3D
        }

        public enum Projection
        {
            /// <summary>Project through a virtual camera and write flat XY. Works on every canvas type, Screen Space Overlay included.</summary>
            Virtual,
            /// <summary>Write real Z and let the scene camera do the projection. The right choice for a 3D sprite.</summary>
            TrueZ
        }

        public Mode mode = Mode.Rotate3D;

        [Tooltip("Rotate 3D only. Virtual fakes the projection so it works on a flat overlay canvas; True Z writes real depth.")]
        public Projection projection = Projection.Virtual;

        // ---- corner pin ----
        [Tooltip("Corner offsets in normalised bounds space. (0,0) leaves the corner where it is; 0.25 moves it a quarter of the sprite.")]
        public Vector2 bottomLeft = Vector2.zero;
        public Vector2 bottomRight = Vector2.zero;
        public Vector2 topRight = Vector2.zero;
        public Vector2 topLeft = Vector2.zero;

        // ---- 3D ----
        [Tooltip("Rotation around the vertical axis. This is the one that makes the sprite recede to one side.")]
        [Range(-89f, 89f)] public float yaw = 25f;
        [Range(-89f, 89f)] public float pitch = 0f;
        [Range(-180f, 180f)] public float roll = 0f;

        [Tooltip("Virtual camera field of view. Lower is a longer lens and a gentler warp.")]
        [Range(5f, 120f)] public float fieldOfView = 45f;

        [Tooltip("Multiplier on the camera distance. Below 1 exaggerates the perspective.")]
        [Range(0.2f, 6f)] public float distance = 1.6f;

        [Tooltip("Pivot inside the sprite bounds that stays put, 0..1.")]
        public Vector2 pivot = new Vector2(0.5f, 0.5f);

        [Tooltip("Extra push along the view axis. Positive moves the sprite away from the camera.")]
        public float depthOffset = 0f;

        // ---- shared ----
        [Tooltip("Darkens vertices that end up further away, which sells the depth without any lighting.")]
        [Range(0f, 1f)] public float depthShading = 0f;
        [ColorUsage(true, true)] public Color depthShadeColor = new Color(0f, 0f, 0f, 1f);

        [Tooltip("Fades vertices that end up further away.")]
        [Range(0f, 1f)] public float depthFade = 0f;

        [Tooltip("Animates yaw over time, degrees per second.")]
        public float autoYawSpeed = 0f;
        public bool autoYawOscillate = true;
        [Range(0f, 89f)] public float autoYawAmplitude = 30f;

        public override LOSpriteStage Stage => LOSpriteStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Perspective" : m_Label;

        // A projective warp is non-linear, so the quad has to be subdivided or the texture
        // stretches wrong across the two triangles of a single quad.
        public override Vector2Int MinimumGrid => new Vector2Int(16, 16);

        Matrix4x4 m_H;
        bool m_HValid;
        float m_Yaw;

        public override void Prepare(SpriteEffectContext ctx)
        {
            m_Yaw = yaw;
            if (Mathf.Abs(autoYawSpeed) > 1e-5f)
            {
                m_Yaw = autoYawOscillate
                    ? Mathf.Sin(ctx.time * autoYawSpeed * LOMath.Tau) * autoYawAmplitude
                    : yaw + ctx.time * autoYawSpeed;
            }

            if (mode == Mode.CornerPin)
            {
                Vector2 bl = new Vector2(0f, 0f) + bottomLeft * m_Weight;
                Vector2 br = new Vector2(1f, 0f) + bottomRight * m_Weight;
                Vector2 tr = new Vector2(1f, 1f) + topRight * m_Weight;
                Vector2 tl = new Vector2(0f, 1f) + topLeft * m_Weight;
                m_HValid = LOMath.UnitSquareHomography(bl, br, tr, tl, out m_H);
            }
        }

        public override void Apply(SpriteEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-5f || b.size.y < 1e-5f) return;

            if (mode == Mode.CornerPin) ApplyCornerPin(ctx, b);
            else ApplyRotate3D(ctx, b);
        }

        void ApplyCornerPin(SpriteEffectContext ctx, Bounds b)
        {
            if (!m_HValid) return;
            float invW = 1f / b.size.x, invH = 1f / b.size.y;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector3 p = ctx.vertices[i];
                float u = (p.x - b.min.x) * invW;
                float t = (p.y - b.min.y) * invH;

                Vector2 warped = LOMath.ApplyHomography(m_H, u, t, out float w);
                ctx.vertices[i] = new Vector3(b.min.x + warped.x * b.size.x,
                                              b.min.y + warped.y * b.size.y,
                                              p.z);
                ApplyDepthShade(ctx, i, 1f / Mathf.Max(1e-4f, w));
            }
        }

        void ApplyRotate3D(SpriteEffectContext ctx, Bounds b)
        {
            Vector3 piv = ctx.PointAt(pivot);

            float halfFov = Mathf.Max(1f, fieldOfView) * 0.5f * Mathf.Deg2Rad;
            float camDist = (b.size.y * 0.5f) / Mathf.Tan(halfFov) * Mathf.Max(0.05f, distance);
            if (camDist < 1e-4f) camDist = 1e-4f;

            Quaternion rot = Quaternion.Euler(pitch * m_Weight, m_Yaw * m_Weight, roll * m_Weight);
            Matrix4x4 R = Matrix4x4.Rotate(rot);

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector3 local = ctx.vertices[i] - piv;
                Vector3 r = R.MultiplyPoint3x4(local);
                r.z += depthOffset;

                if (projection == Projection.TrueZ)
                {
                    // Real 3D: keep the rotated Z and let the camera project it.
                    ctx.vertices[i] = piv + r;
                    ApplyDepthShade(ctx, i, camDist / Mathf.Max(1e-4f, camDist - r.z));
                    continue;
                }

                float denom = camDist - r.z;
                if (denom < 1e-4f) denom = 1e-4f;
                float s = camDist / denom;

                ctx.vertices[i] = new Vector3(piv.x + r.x * s, piv.y + r.y * s, ctx.vertices[i].z);
                ApplyDepthShade(ctx, i, s);
            }
        }

        void ApplyDepthShade(SpriteEffectContext ctx, int index, float scale)
        {
            if (depthShading <= 0f && depthFade <= 0f) return;
            // scale > 1 means closer to the camera, < 1 means further away
            float depth = Mathf.Clamp01(scale - 0.5f);
            Color c = ctx.colors[index];
            if (depthShading > 0f)
            {
                float k = (1f - depth) * depthShading;
                c.r = Mathf.Lerp(c.r, depthShadeColor.r, k);
                c.g = Mathf.Lerp(c.g, depthShadeColor.g, k);
                c.b = Mathf.Lerp(c.b, depthShadeColor.b, k);
            }
            if (depthFade > 0f) c.a *= Mathf.Lerp(1f, depth, depthFade);
            ctx.colors[index] = c;
        }
    }

    // ------------------------------------------------------------------ Arc

    [Serializable]
    [SpriteEffectMenu("Warp/Arc", "Bends the sprite along a circular arc. The workhorse for banners and badges.")]
    public class SpriteArcWarp : SpriteEffectorModule
    {
        [Tooltip("Total sweep across the sprite in degrees. Positive arcs upward.")]
        [Range(-180f, 180f)] public float curvature = 40f;

        [Tooltip("Bends vertically instead of horizontally.")]
        public bool vertical = false;

        [Tooltip("Rotates each column to follow the arc. Off keeps the artwork upright and only slides it.")]
        public bool followTangent = true;

        [Tooltip("Slides the middle of the arc along the sprite.")]
        [Range(-1f, 2f)] public float center = 0.5f;

        [Tooltip("Degrees per second added to the curvature, for a breathing bend.")]
        public float speed = 0f;
        [Range(0f, 180f)] public float oscillation = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Arc" : m_Label;
        public override Vector2Int MinimumGrid => vertical ? new Vector2Int(8, 32) : new Vector2Int(32, 8);

        public override void Apply(SpriteEffectContext ctx)
        {
            float sweep = curvature;
            if (oscillation > 0f) sweep += Mathf.Sin(ctx.time * Mathf.Max(1e-4f, speed) * LOMath.Tau) * oscillation;
            else if (Mathf.Abs(speed) > 1e-5f) sweep += ctx.time * speed;

            sweep *= m_Weight;
            // Below a twentieth of a degree the arc radius is large enough that r * sin(a) loses
            // more precision than the bend is worth, and the sprite visibly jitters.
            if (Mathf.Abs(sweep) < 0.05f) return;

            Bounds b = ctx.bounds;
            float span = vertical ? b.size.y : b.size.x;
            if (span < 1e-5f) return;

            float sweepRad = sweep * Mathf.Deg2Rad;
            float radius = span / sweepRad;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector3 p = ctx.vertices[i];
                Vector2 n = ctx.Normalize(p);

                float along = (vertical ? n.y : n.x) - center;
                float across = vertical ? p.x - b.center.x : p.y - b.center.y;

                float a = along * sweepRad;
                float r = radius - across;

                float offAlong = r * Mathf.Sin(a) - along * span;
                float offAcross = radius - r * Mathf.Cos(a) - across;

                if (!followTangent)
                {
                    // No rotation: keep the vertex upright and only shift it onto the arc.
                    offAlong = 0f;
                    offAcross = radius * (1f - Mathf.Cos(a));
                }

                if (vertical) { p.y += offAlong; p.x += offAcross; }
                else { p.x += offAlong; p.y += offAcross; }

                ctx.vertices[i] = p;
            }
        }
    }

    // ------------------------------------------------------------------ Taper

    [Serializable]
    [SpriteEffectMenu("Warp/Taper", "Trapezoid and bow deformation across the whole sprite.")]
    public class SpriteTaperWarp : SpriteEffectorModule
    {
        [Tooltip("Narrows the top relative to the bottom. Negative widens it.")]
        [Range(-1f, 1f)] public float taperVertical = 0.25f;

        [Tooltip("Narrows the right relative to the left.")]
        [Range(-1f, 1f)] public float taperHorizontal = 0f;

        [Tooltip("Bows the sprite outward or inward like a barrel.")]
        [Range(-1f, 1f)] public float bow = 0f;

        [Tooltip("Bows the top and bottom edges as a flag would.")]
        [Range(-1f, 1f)] public float archTop = 0f;
        [Range(-1f, 1f)] public float archBottom = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Taper" : m_Label;
        public override Vector2Int MinimumGrid => new Vector2Int(16, 16);

        public override void Apply(SpriteEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-5f || b.size.y < 1e-5f) return;

            float halfH = b.size.y * 0.5f;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector3 p = ctx.vertices[i];
                Vector2 n = ctx.Normalize(p);
                float dx = p.x - b.center.x;
                float dy = p.y - b.center.y;

                float sx = 1f - taperVertical * m_Weight * (n.y - 0.5f) * 2f;
                float sy = 1f - taperHorizontal * m_Weight * (n.x - 0.5f) * 2f;

                dx *= sx;
                dy *= sy;

                if (Mathf.Abs(bow) > 1e-5f)
                    dx += dx * LOMath.Bell(n.y) * bow * m_Weight;

                float arch = Mathf.Lerp(archBottom, archTop, n.y) * m_Weight;
                if (Mathf.Abs(arch) > 1e-5f)
                    dy += LOMath.Bell(n.x) * arch * halfH;

                p.x = b.center.x + dx;
                p.y = b.center.y + dy;
                ctx.vertices[i] = p;
            }
        }
    }

    // ------------------------------------------------------------------ Fold

    [Serializable]
    [SpriteEffectMenu("Warp/Fold", "Accordion folding along one axis, with shading on the back faces.")]
    public class SpriteFoldWarp : SpriteEffectorModule
    {
        public bool vertical = false;

        [Tooltip("Number of folds across the sprite.")]
        [Range(1, 24)] public int folds = 4;

        [Tooltip("How far the folds squeeze the sprite. 1 = fully collapsed.")]
        [Range(0f, 1f)] public float amount = 0.4f;

        [Tooltip("Depth the creases push into Z. Only visible in 3D or on a perspective canvas.")]
        public float depth = 0f;

        [Tooltip("Darkens the panels that face away, which is what makes the fold read as paper.")]
        [Range(0f, 1f)] public float shading = 0.5f;
        [ColorUsage(true, true)] public Color shadowColor = Color.black;

        public float speed = 0f;

        public override LOSpriteStage Stage => LOSpriteStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Fold" : m_Label;
        public override Vector2Int MinimumGrid => vertical ? new Vector2Int(6, 40) : new Vector2Int(40, 6);

        public override void Apply(SpriteEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            float amt = amount * m_Weight;
            if (amt <= 1e-5f) return;

            float phase = ctx.time * speed;
            int n = Mathf.Max(1, folds);
            float d = depth * ctx.unitSize * m_Weight;

            for (int i = 0; i < ctx.vertexCount; i++)
            {
                Vector3 p = ctx.vertices[i];
                Vector2 uv = ctx.Normalize(p);
                float along = vertical ? uv.y : uv.x;

                // Triangle wave: 0 at a crease, 1 at the middle of a panel.
                float tri = LOMath.Triangle01(along * n + phase);

                // Every panel of an accordion foreshortens by the same amount when you look at
                // it head on, so the fold is a uniform squeeze along the axis; what makes it read
                // as folded is the zig-zag in Z and the alternating shading below.
                float centreAxis = vertical ? b.center.y : b.center.x;
                float value = vertical ? p.y : p.x;
                float folded = centreAxis + (value - centreAxis) * (1f - amt);

                if (vertical) p.y = folded; else p.x = folded;
                p.z += (tri - 0.5f) * 2f * d;
                ctx.vertices[i] = p;

                if (shading > 0f)
                {
                    float dark = (1f - tri) * shading * m_Weight;
                    Color col = ctx.colors[i];
                    ctx.colors[i] = Color.Lerp(col, new Color(shadowColor.r, shadowColor.g, shadowColor.b, col.a), dark);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Depth

    [Serializable]
    [SpriteEffectMenu("Warp/Depth", "Pushes cells along Z. Only visible on a 3D sprite or with a perspective canvas.")]
    public class SpriteDepthEffect : SpriteEffectorModule
    {
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;

        [Tooltip("Z pushed at the far end of the spread.")]
        public float depth = 0.3f;
        public LOSpriteSpread spread = LOSpriteSpread.PositionX;
        public LOEase easing = LOEase.Linear;

        [Tooltip("Waves the depth over time instead of holding it.")]
        public float speed = 0f;

        [Tooltip("Darkens cells that end up further away.")]
        [Range(0f, 1f)] public float depthShading = 0f;
        [ColorUsage(true, true)] public Color shadeColor = Color.black;

        public override LOSpriteStage Stage => LOSpriteStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Depth" : m_Label;
        public override Vector2Int MinimumGrid => GridForSpread(spread, 16);

        public override void Apply(SpriteEffectContext ctx)
        {
            float k = UnitScale(ctx, unit) * m_Weight;
            float wave = Mathf.Abs(speed) > 1e-5f ? Mathf.Sin(ctx.time * speed * LOMath.Tau) : 1f;

            for (int i = 0; i < ctx.cellCount; i++)
            {
                ref var c = ref ctx.cells[i];
                float d = LOMath.Ease(ctx.Spread(c, spread), easing);
                float z = d * depth * k * wave;
                ctx.OffsetCell(c, new Vector3(0f, 0f, z));

                if (depthShading > 0f)
                {
                    float dark = Mathf.Clamp01(d) * depthShading * m_Weight;
                    ctx.LerpCellColor(c, new Color(shadeColor.r, shadeColor.g, shadeColor.b, 1f), dark);
                }
            }
        }
    }
}
