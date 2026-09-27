using System;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.Effects
{
    public enum StarGradientMode { Vertical, Horizontal, Radial }

    /// <summary>
    /// Procedural star shape UI Graphic.
    ///
    /// Two independent rounding controls
    /// ─────────────────────────────────────────────────
    ///  Base Roundness  (roundness)
    ///    Morphs the inner concave vertices radially outward toward outerR*0.7,
    ///    fattening the star until it becomes a circle at 1.0.
    ///    No extra geometry; moves existing vertices only.
    ///
    ///  Tip Roundness   (tipRoundness)
    ///    Replaces each sharp outer convex tip with a proper tangent-arc strip.
    ///    Uses the inscribed-circle method:
    ///      1. Find the two edges meeting at the tip (tip to prev/next inner verts).
    ///      2. Compute the inward bisector and half-corner angle alpha.
    ///      3. Fit a circle of radius r = tipRoundness * maxR (clamped so tangent
    ///         points never overrun the edges; safe to set to 1.0 for any star).
    ///      4. Emit tipRoundSegments+1 arc verts sweeping CCW from the left
    ///         tangent point to the right one.
    ///    Fully independent from Base Roundness — combine freely.
    ///
    /// Layering order (back to front): Shadow, Glow, Outline, Fill
    /// All properties live-preview in the Editor via [ExecuteAlways].
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("FruitBlast/Effects/Star Graphic")]
    [RequireComponent(typeof(CanvasRenderer))]
    public class StarGraphic : MaskableGraphic
    {
        // ── Shape ────────────────────────────────────────────────────────────────────────────

        [Header("Shape")]
        [Range(3, 12)] public int points = 5;
        [Range(0.10f, 0.90f)] public float innerRadiusRatio = 0.38f;

        [Tooltip("Morphs inner concave vertices outward. 0 = star, 1 = circle.\n" +
                 "For rounding the outer tips use Tip Roundness below.")]
        [Range(0f, 1f)] public float roundness = 0f;

        [Tooltip("Rotation offset in degrees. -90 puts the first tip at the top.")]
        public float rotationDeg = -90f;

        // ── Tip Rounding ─────────────────────────────────────────────────────────────────────

        [Header("Tip Rounding")]

        [Tooltip("Rounds each outer convex tip with a geometrically correct tangent arc.\n" +
                 "Fully independent of Base Roundness above.\n\n" +
                 "0 = sharp original tips.\n" +
                 "1 = maximum arc that fits without overrunning the adjacent edges.\n\n" +
                 "Safe to push to 1.0 for any innerRadiusRatio value.")]
        [Range(0f, 1f)] public float tipRoundness = 0f;

        [Tooltip("Arc segments per tip. 2-3 is fine for small stars; use 6-10 for large ones.\n" +
                 "Each step adds one vertex and one triangle per point.")]
        [Range(2, 12)] public int tipRoundSegments = 5;

        // ── Fill ─────────────────────────────────────────────────────────────────────────────

        [Header("Fill")]
        public bool useGradient = true;
        public StarGradientMode gradientMode = StarGradientMode.Vertical;
        public Color gradientColorA = new Color(1.00f, 0.95f, 0.22f, 1f);
        public Color gradientColorB = new Color(1.00f, 0.48f, 0.00f, 1f);

        // ── Outline ──────────────────────────────────────────────────────────────────────────

        [Header("Outline")]
        public bool showOutline = true;
        [Min(0f)] public float outlineWidth = 3f;
        public Color outlineColor = new Color(0.85f, 0.40f, 0.00f, 1f);

        // ── Shadow ───────────────────────────────────────────────────────────────────────────

        [Header("Shadow")]
        public bool showShadow = true;
        public Color shadowColor = new Color(0f, 0f, 0f, 0.45f);
        public Vector2 shadowOffset = new Vector2(1.5f, -2.5f);
        [Range(0f, 0.30f)] public float shadowBloom = 0.06f;

        // ── Glow ─────────────────────────────────────────────────────────────────────────────

        [Header("Glow")]
        public bool showGlow = false;
        public Color glowColor = new Color(1f, 0.95f, 0.3f, 0.45f);
        [Min(0f)] public float glowSize = 10f;

        // ── Runtime hooks ────────────────────────────────────────────────────────────────────

        [NonSerialized] public float fillAlpha = 1f;
        [NonSerialized] public float glowAlpha = 1f;
        [NonSerialized] public float shadowAlpha = 1f;

        // ── Internal ─────────────────────────────────────────────────────────────────────────

        // Reused across all DrawStarCore calls within one OnPopulateMesh to avoid per-call allocs
        private readonly List<int> _perimBuffer = new List<int>(64);

        // ── Editor ───────────────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif

        // ── Mesh generation ──────────────────────────────────────────────────────────────────

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            float size = Mathf.Min(rect.width, rect.height) * 0.5f;
            float outerR = size;
            float innerR = size * Mathf.Clamp(innerRadiusRatio, 0.01f, 0.99f);
            float rotRad = rotationDeg * Mathf.Deg2Rad;

            if (showShadow)
            {
                float bloom = 1f + shadowBloom;
                Color sc = shadowColor * new Color(1f, 1f, 1f, shadowAlpha);
                DrawStarFlat(vh, center + shadowOffset, outerR * bloom, innerR * bloom, rotRad, sc);
            }

            if (showGlow && glowSize > 0f)
            {
                Color gc = glowColor * new Color(1f, 1f, 1f, glowAlpha);
                Color gcT = new Color(gc.r, gc.g, gc.b, 0f);
                DrawStarWithEdgeFade(vh, center, outerR + glowSize, innerR + glowSize * 0.5f, rotRad, gc, gcT);
            }

            if (showOutline && outlineWidth > 0f)
                DrawStarFlat(vh, center, outerR + outlineWidth, innerR, rotRad, outlineColor);

            Color colA = (useGradient ? gradientColorA : color) * new Color(1f, 1f, 1f, fillAlpha);
            Color colB = (useGradient ? gradientColorB : color) * new Color(1f, 1f, 1f, fillAlpha);
            DrawStarGradient(vh, center, outerR, innerR, rotRad, colA, colB);
        }

        // ── Layer draw helpers ───────────────────────────────────────────────────────────────

        private void DrawStarFlat(VertexHelper vh, Vector2 center, float outerR, float innerR, float rotRad, Color flatColor)
            => DrawStarCore(vh, center, outerR, innerR, rotRad, _ => flatColor);

        private void DrawStarWithEdgeFade(VertexHelper vh, Vector2 center, float outerR, float innerR, float rotRad, Color innerColor, Color edgeColor)
            => DrawStarCore(vh, center, outerR, innerR, rotRad, pos =>
            {
                float t = Mathf.Clamp01(Vector2.Distance(pos, center) / outerR);
                return Color.Lerp(innerColor, edgeColor, t);
            });

        private void DrawStarGradient(VertexHelper vh, Vector2 center, float outerR, float innerR, float rotRad, Color colA, Color colB)
            => DrawStarCore(vh, center, outerR, innerR, rotRad, pos =>
            {
                if (!useGradient) return color;
                return Color.Lerp(colA, colB, GetGradientT(pos, center, outerR));
            });

        // ── Core triangulator ────────────────────────────────────────────────────────────────

        /// <summary>
        /// Fan-triangulated star from the centre vertex.
        ///
        /// Perimeter layout per iteration:
        ///   Even i (outer/convex):  1 sharp vertex OR tipRoundSegments+1 arc verts
        ///   Odd  i (inner/concave): 1 vertex, radius lerped outward by base roundness
        ///
        /// All perimeter verts are collected in _perimBuffer in CCW angular order,
        /// then fanned from the centre. The list handles variable arc vert counts naturally.
        /// </summary>
        private void DrawStarCore(VertexHelper vh, Vector2 center, float outerR, float innerR, float rotRad, Func<Vector2, Color> colorAt)
        {
            int n = points * 2;
            float step = Mathf.PI * 2f / n;
            int centerIdx = vh.currentVertCount;
            float innerMorphed = Mathf.Lerp(innerR, outerR * 0.70f, roundness);
            bool doRoundTips = tipRoundness > 0f;

            vh.AddVert(MakeVert(center, colorAt(center)));

            _perimBuffer.Clear();

            for (int i = 0; i < n; i++)
            {
                float angle = rotRad + i * step;
                bool isOuter = (i % 2 == 0);
                int base_ = vh.currentVertCount;

                if (!isOuter)
                {
                    Vector2 pos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * innerMorphed;
                    vh.AddVert(MakeVert(pos, colorAt(pos)));
                    _perimBuffer.Add(base_);
                }
                else if (!doRoundTips)
                {
                    Vector2 pos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * outerR;
                    vh.AddVert(MakeVert(pos, colorAt(pos)));
                    _perimBuffer.Add(base_);
                }
                else
                {
                    AddRoundedTip(vh, center, outerR, innerMorphed, rotRad, i, n, step, colorAt);
                    int added = vh.currentVertCount - base_;
                    for (int k = 0; k < added; k++)
                        _perimBuffer.Add(base_ + k);
                }
            }

            int total = _perimBuffer.Count;
            for (int i = 0; i < total; i++)
                vh.AddTriangle(centerIdx, _perimBuffer[i], _perimBuffer[(i + 1) % total]);
        }

        // ── Tip arc geometry ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Emits tipRoundSegments+1 arc vertices for the outer tip at perimeter index tipIdx.
        /// Falls back to one sharp vertex if the computed arc radius is below 0.5px.
        ///
        /// Inscribed-circle construction
        /// ─────────────────────────────────────────────────────────────────
        ///   e1, e2    = unit vecs from tip toward adjacent inner verts (inward edges)
        ///   b         = normalize(e1+e2) = inward bisector
        ///   alpha     = acos(dot(e1,b))  = half corner angle
        ///   maxR      = edgeLength * tan(alpha) * 0.96   (largest safe inscribed circle)
        ///   rTip      = tipRoundness * maxR, clamped to <= 0.48 * outerR
        ///   arcCenter = tip + b * (rTip / sin(alpha))
        ///   arcStart  = tip + e1 * (rTip / tan(alpha))   on the left edge
        ///   arcEnd    = tip + e2 * (rTip / tan(alpha))   on the right edge
        ///   sweep     = CCW angle from arcStart to arcEnd (always < pi for valid stars)
        ///
        /// arcStart lies on segment tip->prevInner and arcEnd on tip->nextInner, so the
        /// arc verts join seamlessly with adjacent inner vertices through fan triangles.
        /// </summary>
        private void AddRoundedTip(
            VertexHelper vh,
            Vector2 starCenter,
            float outerR,
            float innerMorphed,
            float rotRad,
            int tipIdx,
            int n,
            float step,
            Func<Vector2, Color> colorAt)
        {
            float angle = rotRad + tipIdx * step;
            int prevI = (tipIdx - 1 + n) % n;
            int nextI = (tipIdx + 1) % n;

            Vector2 tip = starCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * outerR;
            Vector2 prevInner = starCenter + new Vector2(Mathf.Cos(rotRad + prevI * step), Mathf.Sin(rotRad + prevI * step)) * innerMorphed;
            Vector2 nextInner = starCenter + new Vector2(Mathf.Cos(rotRad + nextI * step), Mathf.Sin(rotRad + nextI * step)) * innerMorphed;

            Vector2 e1 = (prevInner - tip).normalized;
            Vector2 e2 = (nextInner - tip).normalized;
            Vector2 bisector = (e1 + e2).normalized;               // tip -> star centre direction

            float cosA = Mathf.Clamp(Vector2.Dot(e1, bisector), 0.001f, 0.9999f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            float tanA = sinA / cosA;

            float edgeLen = Vector2.Distance(tip, prevInner);
            float maxRTip = edgeLen * tanA * 0.96f;                // 4% safety margin
            float rTip = Mathf.Min(tipRoundness * maxRTip, outerR * 0.48f);

            // Too small — fall back to a single sharp vertex
            if (rTip < 0.5f)
            {
                vh.AddVert(MakeVert(tip, colorAt(tip)));
                return;
            }

            Vector2 arcCenter = tip + bisector * (rTip / sinA);
            Vector2 arcStart = tip + e1 * (rTip / tanA);          // left tangent point
            Vector2 arcEnd = tip + e2 * (rTip / tanA);          // right tangent point

            float startA = Mathf.Atan2(arcStart.y - arcCenter.y, arcStart.x - arcCenter.x);
            float endA = Mathf.Atan2(arcEnd.y - arcCenter.y, arcEnd.x - arcCenter.x);

            // CCW sweep from arcStart to arcEnd = the outer (shorter) arc.
            // For any valid star geometry cross((arcStart-AC),(arcEnd-AC)) > 0, so
            // AngleDiff_CCW always returns the correct outer arc here.
            float sweep = AngleDiff_CCW(startA, endA);

            // Safety clamp: if we somehow get the reflex arc, flip to CW short arc
            if (sweep > Mathf.PI) sweep -= Mathf.PI * 2f;

            int segs = tipRoundSegments;
            for (int s = 0; s <= segs; s++)
            {
                float t = (float)s / segs;
                float phi = startA + t * sweep;
                Vector2 v = arcCenter + new Vector2(Mathf.Cos(phi), Mathf.Sin(phi)) * rTip;
                vh.AddVert(MakeVert(v, colorAt(v)));
            }
        }

        // ── Utilities ────────────────────────────────────────────────────────────────────────

        private float GetGradientT(Vector2 pos, Vector2 center, float outerR)
        {
            switch (gradientMode)
            {
                case StarGradientMode.Vertical:
                    return Mathf.InverseLerp(center.y + outerR, center.y - outerR, pos.y);
                case StarGradientMode.Horizontal:
                    return Mathf.InverseLerp(center.x - outerR, center.x + outerR, pos.x);
                default: // Radial
                    return Mathf.Clamp01(Vector2.Distance(pos, center) / outerR);
            }
        }

        /// <summary>
        /// Positive (CCW) angular distance from 'from' to 'to' in radians, range [0, 2pi).
        /// </summary>
        private static float AngleDiff_CCW(float from, float to)
        {
            float d = (to - from) % (Mathf.PI * 2f);
            if (d < 0f) d += Mathf.PI * 2f;
            return d;
        }

        private static UIVertex MakeVert(Vector2 pos, Color col)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = new Vector3(pos.x, pos.y, 0f);
            v.color = col;
            return v;
        }

        /// <summary>Force a mesh rebuild. Call after modifying runtime multipliers.</summary>
        public void Refresh() => SetVerticesDirty();
    }
}