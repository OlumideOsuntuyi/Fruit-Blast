// LostOasis.TextEffector — PerspectiveModules.cs
// Whole-block projection: true perspective warping, path warping, radial layout and real Z depth.
using System;
using UnityEngine;

namespace LostOasis.TextEffector
{
    // ------------------------------------------------------------------ Perspective warp

    [Serializable]
    [EffectMenu("Warp/Perspective", "Corner-pin homography or a virtual 3D camera rotation. Works on UGUI text.")]
    public class PerspectiveWarp : TextEffectorModule
    {
        public enum Mode
        {
            /// <summary>Drag the four corners. Solves a real projective homography, so it foreshortens correctly.</summary>
            CornerPin,
            /// <summary>Rotate the text plane in 3D and project it through a virtual camera.</summary>
            Rotate3D
        }

        public enum Projection
        {
            /// <summary>Project through a virtual camera and write flat XY. Works on every canvas type, including Screen Space Overlay.</summary>
            Virtual,
            /// <summary>Write real Z and let the scene camera do the projection. Correct choice for world-space text and perspective canvases.</summary>
            TrueZ
        }

        public Mode mode = Mode.Rotate3D;

        [Tooltip("Rotate 3D only. Virtual fakes the projection so it works on a flat overlay canvas; True Z writes real depth so a perspective camera does the work.")]
        public Projection projection = Projection.Virtual;

        // ---- corner pin ----
        [Tooltip("Corner offsets in normalised bounds space. (0,0) leaves the corner where it is; 0.25 moves it a quarter of the block.")]
        public Vector2 bottomLeft = Vector2.zero;
        public Vector2 bottomRight = Vector2.zero;
        public Vector2 topRight = Vector2.zero;
        public Vector2 topLeft = Vector2.zero;

        // ---- 3D ----
        [Tooltip("Rotation around the vertical axis. This is the one that makes text recede to one side.")]
        [Range(-89f, 89f)] public float yaw = 25f;
        [Range(-89f, 89f)] public float pitch = 0f;
        [Range(-180f, 180f)] public float roll = 0f;

        [Tooltip("Virtual camera field of view. Lower is a longer lens and a gentler warp.")]
        [Range(5f, 120f)] public float fieldOfView = 45f;

        [Tooltip("Multiplier on the camera distance. Below 1 exaggerates the perspective.")]
        [Range(0.2f, 6f)] public float distance = 1.6f;

        [Tooltip("Pivot inside the text bounds that stays put, 0..1.")]
        public Vector2 pivot = new Vector2(0.5f, 0.5f);

        [Tooltip("Extra push along the view axis. Positive moves the text away from the camera.")]
        public float depthOffset = 0f;

        // ---- shared ----
        [Tooltip("Darkens vertices that end up further away, which sells the depth without any lighting.")]
        [Range(0f, 1f)] public float depthShading = 0f;
        [ColorUsage(true, true)] public Color depthShadeColor = new Color(0f, 0f, 0f, 1f);

        [Tooltip("Fades vertices that end up further away.")]
        [Range(0f, 1f)] public float depthFade = 0f;

        [Tooltip("Animates yaw over time, degrees per second.")]
        public float autoYawSpeed = 0f;
        [Tooltip("Yaw sweep amplitude when Auto Yaw Speed is used as an oscillation.")]
        public bool autoYawOscillate = true;
        [Range(0f, 89f)] public float autoYawAmplitude = 30f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Perspective" : m_Label;

        Matrix4x4 m_H;
        bool m_HValid;
        float m_Yaw;

        public override void Prepare(TextEffectContext ctx)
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

        public override void Apply(TextEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-4f || b.size.y < 1e-4f) return;

            if (mode == Mode.CornerPin) ApplyCornerPin(ctx, b);
            else ApplyRotate3D(ctx, b);
        }

        void ApplyCornerPin(TextEffectContext ctx, Bounds b)
        {
            if (!m_HValid) return;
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

                    Vector2 warped = LOMath.ApplyHomography(m_H, u, t, out float w);
                    Vector3 outP = new Vector3(b.min.x + warped.x * b.size.x,
                                               b.min.y + warped.y * b.size.y,
                                               p.z);
                    v[vi + k] = outP;
                    ApplyDepthShade(col, vi + k, 1f / Mathf.Max(1e-4f, w));
                }
            }
        }

        void ApplyRotate3D(TextEffectContext ctx, Bounds b)
        {
            Vector3 piv = new Vector3(Mathf.Lerp(b.min.x, b.max.x, pivot.x),
                                      Mathf.Lerp(b.min.y, b.max.y, pivot.y), 0f);

            float halfFov = Mathf.Max(1f, fieldOfView) * 0.5f * Mathf.Deg2Rad;
            float camDist = (b.size.y * 0.5f) / Mathf.Tan(halfFov) * Mathf.Max(0.05f, distance);
            if (camDist < 1e-3f) camDist = 1e-3f;

            Quaternion rot = Quaternion.Euler(pitch * m_Weight, m_Yaw * m_Weight, roll * m_Weight);
            Matrix4x4 R = Matrix4x4.Rotate(rot);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                var v = ctx.vertices[c.materialIndex];
                var col = ctx.colors[c.materialIndex];
                int vi = c.vertexIndex;

                for (int k = 0; k < 4; k++)
                {
                    Vector3 local = v[vi + k] - piv;
                    Vector3 r = R.MultiplyPoint3x4(local);
                    r.z += depthOffset;

                    if (projection == Projection.TrueZ)
                    {
                        // Real 3D: keep the rotated Z and let the camera project it.
                        v[vi + k] = piv + r;
                        float sTrue = camDist / Mathf.Max(1e-3f, camDist - r.z);
                        ApplyDepthShade(col, vi + k, sTrue);
                        continue;
                    }

                    float denom = camDist - r.z;
                    if (denom < 1e-3f) denom = 1e-3f;
                    float s = camDist / denom;

                    v[vi + k] = new Vector3(piv.x + r.x * s, piv.y + r.y * s, v[vi + k].z);
                    ApplyDepthShade(col, vi + k, s);
                }
            }
        }

        void ApplyDepthShade(Color32[] col, int index, float scale)
        {
            if (depthShading <= 0f && depthFade <= 0f) return;
            // scale > 1 means closer to camera, < 1 means further away
            float depth = Mathf.Clamp01((scale - 0.5f) / 1.0f);
            Color c = col[index];
            if (depthShading > 0f)
            {
                float k = (1f - depth) * depthShading;
                c.r = Mathf.Lerp(c.r, depthShadeColor.r, k);
                c.g = Mathf.Lerp(c.g, depthShadeColor.g, k);
                c.b = Mathf.Lerp(c.b, depthShadeColor.b, k);
            }
            if (depthFade > 0f) c.a *= Mathf.Lerp(1f, depth, depthFade);
            col[index] = c;
        }
    }

    // ------------------------------------------------------------------ Path warp

    [Serializable]
    [EffectMenu("Warp/Path", "Lays the text along a cubic bezier. Control points are in normalised bounds space.")]
    public class PathWarp : TextEffectorModule
    {
        public Vector2 p0 = new Vector2(0f, 0.5f);
        public Vector2 p1 = new Vector2(0.33f, 1.1f);
        public Vector2 p2 = new Vector2(0.66f, -0.1f);
        public Vector2 p3 = new Vector2(1f, 0.5f);

        [Tooltip("Rotate each glyph to follow the path tangent.")]
        public bool alignToPath = true;

        [Tooltip("Bend the glyph's own vertices along the curve instead of only moving it.")]
        public bool bendGlyphs = true;

        [Tooltip("Scrolls the text along the path over time.")]
        public float scrollSpeed = 0f;

        [Tooltip("Multiplier on how far the glyph sits from the path.")]
        public float thickness = 1f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Path Warp" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            Bounds b = ctx.bounds;
            if (b.size.x < 1e-4f) return;
            float invW = 1f / b.size.x;
            float scroll = scrollSpeed * ctx.time;

            Vector2 s = new Vector2(b.size.x, b.size.y);
            Vector2 o = new Vector2(b.min.x, b.min.y);

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;
                var v = ctx.vertices[c.materialIndex];
                int vi = c.vertexIndex;

                if (bendGlyphs)
                {
                    for (int k = 0; k < 4; k++)
                        v[vi + k] = MapPoint(v[vi + k], b, invW, scroll, s, o);
                }
                else
                {
                    Vector3 center = (v[vi] + v[vi + 1] + v[vi + 2] + v[vi + 3]) * 0.25f;
                    Vector3 mapped = MapPoint(center, b, invW, scroll, s, o);
                    Vector3 delta = mapped - center;
                    for (int k = 0; k < 4; k++) v[vi + k] += delta;

                    if (alignToPath)
                    {
                        float t = Mathf.Clamp01(LOMath.Repeat01((center.x - b.min.x) * invW + scroll));
                        Vector2 tan = LOMath.BezierTangent(p0, p1, p2, p3, t);
                        tan.x *= s.x; tan.y *= s.y;
                        float ang = Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg;
                        ctx.TransformChar(c, mapped, ang * m_Weight, Vector2.one, Vector2.zero);
                    }
                }
            }
        }

        Vector3 MapPoint(Vector3 p, Bounds b, float invW, float scroll, Vector2 s, Vector2 o)
        {
            float t = Mathf.Clamp01(LOMath.Repeat01((p.x - b.min.x) * invW + scroll));
            Vector2 curve = LOMath.Bezier(p0, p1, p2, p3, t);
            Vector2 tan = LOMath.BezierTangent(p0, p1, p2, p3, t);
            tan = new Vector2(tan.x * s.x, tan.y * s.y);
            if (tan.sqrMagnitude < 1e-8f) tan = Vector2.right;
            tan.Normalize();
            Vector2 nrm = new Vector2(-tan.y, tan.x);

            float offY = (p.y - b.center.y) * thickness;
            Vector2 basePos = new Vector2(o.x + curve.x * s.x, o.y + curve.y * s.y);
            Vector2 finalPos = basePos + nrm * offY;

            Vector3 target = new Vector3(finalPos.x, finalPos.y, p.z);
            return Vector3.LerpUnclamped(p, target, m_Weight);
        }
    }

    // ------------------------------------------------------------------ Radial layout

    [Serializable]
    [EffectMenu("Warp/Radial", "Wraps the text around a full circle. Set Sweep to 360 for a seal or badge.")]
    public class RadialLayout : TextEffectorModule
    {
        public float radius = 160f;
        [Range(-360f, 360f)] public float sweep = 360f;
        [Range(-180f, 180f)] public float startAngle = 90f;
        [Tooltip("Flip so the text reads correctly on the bottom of the circle.")]
        public bool flipInside = false;
        public bool alignGlyphs = true;
        public float spinSpeed = 0f;
        [Tooltip("Anchor point in the text bounds that maps to the circle centre.")]
        public Vector2 center = new Vector2(0.5f, 0.5f);

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Radial" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            if (ctx.visibleCount == 0) return;
            Bounds b = ctx.bounds;
            Vector3 c0 = new Vector3(Mathf.Lerp(b.min.x, b.max.x, center.x),
                                     Mathf.Lerp(b.min.y, b.max.y, center.y), 0f);
            float spin = spinSpeed * ctx.time;

            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float t = ctx.visibleCount <= 1 ? 0.5f : c.visibleIndex / (float)ctx.visibleCount;
                float ang = (startAngle + spin - sweep * t) * Mathf.Deg2Rad;
                float dir = flipInside ? -1f : 1f;

                Vector3 target = c0 + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * radius;
                Vector3 cur = ctx.LiveCenter(c);
                Vector3 delta = Vector3.LerpUnclamped(Vector3.zero, target - cur, m_Weight);
                ctx.OffsetChar(c, delta);

                if (alignGlyphs)
                {
                    float rot = (ang * Mathf.Rad2Deg - 90f) * dir;
                    if (flipInside) rot += 180f;
                    ctx.TransformChar(c, cur + delta, rot * m_Weight, Vector2.one, Vector2.zero);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Real Z depth

    [Serializable]
    [EffectMenu("Warp/Depth", "Pushes characters along Z. Only visible on world-space text or with a perspective canvas.")]
    public class DepthEffect : TextEffectorModule
    {
        public float amount = 30f;
        public LOSpread spread = LOSpread.CharacterIndex;
        public LOEase shaping = LOEase.Linear;
        [Tooltip("Adds a travelling sine on top of the spread.")]
        public LOTimeSettings timing = LOTimeSettings.Default;
        [Range(0f, 1f)] public float waveMix = 0f;

        [Tooltip("Darkens characters that sit further back.")]
        [Range(0f, 1f)] public float depthShading = 0f;

        public override LOStage Stage => LOStage.Warp;
        public override string DisplayName => string.IsNullOrEmpty(m_Label) ? "Depth" : m_Label;

        public override void Apply(TextEffectContext ctx)
        {
            for (int i = 0; i < ctx.charCount; i++)
            {
                ref var c = ref ctx.chars[i];
                if (!c.visible) continue;

                float d = LOMath.Ease(ctx.Spread(c, spread), shaping) * 2f - 1f;
                if (waveMix > 0f) d = Mathf.Lerp(d, timing.Sin(ctx, c), waveMix);
                float z = W(amount) * d;

                ctx.OffsetChar(c, new Vector3(0f, 0f, z));

                if (depthShading > 0f)
                {
                    float k = Mathf.Clamp01((d * 0.5f + 0.5f)) * depthShading;
                    ctx.MultiplyCharColor(c, new Color(1f - k, 1f - k, 1f - k, 1f));
                }
            }
        }
    }
}
