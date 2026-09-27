// LostOasis.TextEffector — TextEffectorLayerSet.cs
//
// The geometry-side features: 3D extrusion, drop shadow, mirror reflection and outline.
//
// v1.1: every pass is merged into a single batch mesh by TextEffectorRenderer, so step counts
// that used to be expensive are now basically free. Sizes are expressed in em by default
// (fractions of the font size) so a look survives a font size change instead of falling apart.
using System;
using UnityEngine;
using TMPro;

namespace LostOasis.TextEffector
{
    public enum LOSizeUnit
    {
        /// <summary>Fractions of the font size. A 0.1 em outline looks the same at 24pt and 96pt.</summary>
        Em,
        /// <summary>Raw text local units. Matches what you would type into TMP's own offset fields.</summary>
        Units
    }

    public enum LOExtrudeMode
    {
        /// <summary>Flat screen-space smear. No Z, works identically on every canvas type.</summary>
        Flat,
        /// <summary>Screen offset plus real Z depth. Gives genuine parallax on world text and perspective canvases.</summary>
        Depth,
        /// <summary>Pure Z push with no screen offset. Reads as text standing up off the surface.</summary>
        Straight
    }

    public enum LOExtrudeShading
    {
        Flat,
        DepthFalloff,
        Gradient,
        /// <summary>Shades the wall by a light direction, which is what actually sells the third dimension.</summary>
        Lit
    }

    public enum LOOutlineMode
    {
        /// <summary>Samples evenly around a circle. Roundest result.</summary>
        Ring,
        /// <summary>Four axes plus four diagonals. Squarer, good for blocky fonts.</summary>
        Box,
        /// <summary>Four axes only. Cheapest, slightly cross-shaped on tight corners.</summary>
        Cross,
        /// <summary>No geometry at all. Drives the font material's per-pixel outline instead — sharpest result and zero extra vertices.</summary>
        Sdf
    }

    // ------------------------------------------------------------------ extrude

    [Serializable]
    public class LOExtrudeLayer
    {
        public bool enabled = false;
        public LOExtrudeMode mode = LOExtrudeMode.Depth;

        [Tooltip("Screen direction of the extrusion in degrees. -60 is the classic poster look.")]
        [Range(-180f, 180f)] public float angle = -60f;

        [Tooltip("Length of the side wall. In em by default, so it scales with the font size.")]
        public float length = 0.35f;

        [Tooltip("How much of the length becomes real Z depth. Only visible on world-space text or a perspective canvas.")]
        [Range(0f, 2f)] public float depth = 1f;

        [Tooltip("Slices in the wall. These are merged into one mesh, so 24 costs the same draw calls as 4.")]
        [Range(1, 64)] public int steps = 20;

        public LOExtrudeShading shading = LOExtrudeShading.Lit;
        [ColorUsage(true, true)] public Color nearColor = new Color(0.42f, 0.44f, 0.52f, 1f);
        [ColorUsage(true, true)] public Color farColor = new Color(0.07f, 0.07f, 0.11f, 1f);

        [Tooltip("Light direction used by Lit shading.")]
        [Range(-180f, 180f)] public float lightAngle = 115f;
        [Range(0f, 1f)] public float lightStrength = 0.7f;

        [Tooltip("Darkens the slices closest to the face, which fakes contact shadowing where the wall meets the front.")]
        [Range(0f, 1f)] public float ambientOcclusion = 0.35f;

        [Tooltip("How much the wall colour replaces the glyph's own colour. 1 = fully solid.")]
        [Range(0f, 1f)] public float solidity = 1f;

        [Tooltip("Scales each successive slice. Slightly under 1 tapers the wall.")]
        [Range(0.9f, 1.1f)] public float taper = 1f;
        [Range(-3f, 3f)] public float twistPerStep = 0f;

        [Header("Front chamfer")]
        [Tooltip("Adds a few bright slices between the face and the wall, so the front edge catches a highlight.")]
        public bool chamfer = true;
        [Range(1, 8)] public int chamferSteps = 3;
        [Tooltip("Chamfer size as a fraction of the wall length.")]
        [Range(0.005f, 0.4f)] public float chamferSize = 0.06f;
        [ColorUsage(true, true)] public Color chamferColor = new Color(0.95f, 0.95f, 1f, 1f);

        [Range(0f, 1f)] public float opacity = 1f;
    }

    // ------------------------------------------------------------------ shadow

    [Serializable]
    public class LOShadowLayer
    {
        public bool enabled = false;

        [Tooltip("Offset. In em by default.")]
        public Vector2 offset = new Vector2(0.06f, -0.06f);
        [ColorUsage(true, true)] public Color color = new Color(0f, 0f, 0f, 0.65f);

        [Tooltip("Fake blur: extra copies scattered in a ring. Merged, so the samples are cheap.")]
        public float softness = 0f;
        [Range(1, 32)] public int softnessSamples = 10;

        [Tooltip("Pushes the shadow back in Z as well. Only visible with a perspective camera.")]
        public float depth = 0f;

        public float scale = 1f;
        [Range(-2f, 2f)] public float skewX = 0f;

        [Range(0f, 1f)] public float solidity = 1f;
        [Range(0f, 1f)] public float opacity = 1f;
    }

    // ------------------------------------------------------------------ mirror

    [Serializable]
    public class LOMirrorLayer
    {
        public bool enabled = false;

        [Tooltip("Fold line as a 0..1 position in the text bounds. 0 = bottom edge.")]
        [Range(-0.5f, 1.5f)] public float pivot = 0f;

        [Tooltip("Gap between the text and its reflection. In em by default.")]
        public float gap = 0.05f;

        [Range(0f, 2f)] public float verticalScale = 1f;
        [Range(-2f, 2f)] public float skewX = 0f;

        [Range(0f, 1f)] public float nearAlpha = 0.45f;
        [Range(0f, 1f)] public float farAlpha = 0f;

        [ColorUsage(true, true)] public Color tint = Color.white;
        [Range(0f, 1f)] public float tintAmount = 0f;

        public bool horizontal = false;

        public float softness = 0f;
        [Range(1, 16)] public int softnessSamples = 6;
    }

    // ------------------------------------------------------------------ outline

    [Serializable]
    public class LOOutlineLayer
    {
        public bool enabled = false;
        public LOOutlineMode mode = LOOutlineMode.Ring;

        [Tooltip("Thickness. In em by default, so it tracks the font size instead of drifting.")]
        public float thickness = 0.07f;

        [Tooltip("Samples around the ring. Merged into one mesh, so higher is nearly free. 12-16 is smooth.")]
        [Range(4, 32)] public int quality = 14;

        [ColorUsage(true, true)] public Color color = Color.black;

        [Tooltip("Second colour blended around the ring, for a lit-from-one-side outline. Leave equal to Color for a flat outline.")]
        [ColorUsage(true, true)] public Color colorSecondary = Color.black;
        [Range(-180f, 180f)] public float colorAngle = 90f;

        [Range(0f, 1f)] public float opacity = 1f;

        [Tooltip("Rotates the sample ring. Animate it with Rotate Speed for a crawling outline.")]
        [Range(0f, 360f)] public float rotation = 0f;
        public float rotateSpeed = 0f;

        [Tooltip("Fills the ring inwards with extra radii so the edge fades instead of ending hard.")]
        [Range(0f, 1f)] public float softness = 0f;
        [Range(1, 6)] public int softRings = 3;

        [Header("Second outline")]
        public bool doubleOutline = false;
        [Tooltip("Gap between the two outlines, as a fraction of the first thickness.")]
        [Range(0f, 3f)] public float secondGap = 0.6f;
        public float secondThickness = 0.05f;
        [ColorUsage(true, true)] public Color secondColor = Color.white;

        [Tooltip("Sdf mode only: how far the per-pixel outline extends, in SDF units (0.5 is the maximum a TMP atlas can express).")]
        [Range(0f, 0.5f)] public float sdfWidth = 0.15f;
        [Range(0f, 0.5f)] public float sdfSoftness = 0f;
    }

    // ------------------------------------------------------------------ the set

    [Serializable]
    public class TextEffectorLayerSet
    {
        public bool enabled = false;

        [Tooltip("How the size fields below are interpreted. Em scales with the font size and is almost always what you want.")]
        public LOSizeUnit unit = LOSizeUnit.Em;

        [Range(0f, 1f)] public float masterOpacity = 1f;

        public LOMirrorLayer mirror = new LOMirrorLayer();
        public LOShadowLayer shadow = new LOShadowLayer();
        public LOExtrudeLayer extrude = new LOExtrudeLayer();
        public LOOutlineLayer outline = new LOOutlineLayer();

        static readonly int ID_OutlineColor = Shader.PropertyToID("_OutlineColor");
        static readonly int ID_OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        static readonly int ID_OutlineSoftness = Shader.PropertyToID("_OutlineSoftness");

        Material m_SdfMaterial;

        public bool AnyGeometry => enabled &&
            (mirror.enabled || shadow.enabled || extrude.enabled ||
             (outline.enabled && outline.mode != LOOutlineMode.Sdf));

        public void OnValidateLayers()
        {
            extrude.steps = Mathf.Clamp(extrude.steps, 1, 64);
            extrude.chamferSteps = Mathf.Clamp(extrude.chamferSteps, 1, 8);
            shadow.softnessSamples = Mathf.Clamp(shadow.softnessSamples, 1, 32);
            mirror.softnessSamples = Mathf.Clamp(mirror.softnessSamples, 1, 16);
            outline.quality = Mathf.Clamp(outline.quality, 4, 32);
            outline.softRings = Mathf.Clamp(outline.softRings, 1, 6);
        }

        /// <summary>Total passes emitted this frame. Draw calls stay at 1-2 per material regardless.</summary>
        public int LastPassCount { get; private set; }

        float m_Scale = 1f;
        float S(float v) => v * m_Scale;

        public void Render(TextEffectContext ctx, TextEffectorRenderer renderer)
        {
            LastPassCount = 0;
            if (renderer == null) return;

            m_Scale = unit == LOSizeUnit.Em ? Mathf.Max(1e-4f, ctx.emSize) : 1f;

            ApplySdfOutline(ctx);

            if (!AnyGeometry || ctx.visibleCount == 0)
            {
                renderer.HideAll();
                return;
            }

            if (!renderer.Begin(ctx)) { renderer.HideAll(); return; }

            // Painter order inside the "behind" group:
            // mirror -> shadow -> extrude (far to near) -> outline -> [the text itself]
            if (mirror.enabled) DrawMirror(ctx, renderer);
            if (shadow.enabled) DrawShadow(ctx, renderer);
            if (extrude.enabled) DrawExtrude(ctx, renderer);
            if (outline.enabled && outline.mode != LOOutlineMode.Sdf) DrawOutline(ctx, renderer);

            renderer.End();
        }

        void Emit(TextEffectorRenderer r, TextEffectContext ctx, in LOLayerDraw d)
        {
            LastPassCount++;
            r.Draw(ctx, d);
        }

        // ------------------------------------------------------------------ SDF outline

        void ApplySdfOutline(TextEffectContext ctx)
        {
            if (!enabled || !outline.enabled || outline.mode != LOOutlineMode.Sdf) return;
            if (ctx.text == null) return;

            var shared = ctx.text.fontSharedMaterial;
            if (shared == null || !shared.HasProperty(ID_OutlineWidth)) return;

            // Writes to TMP's own per-object material instance, never the shared asset.
            if (m_SdfMaterial == null || m_SdfMaterial.shader != shared.shader)
                m_SdfMaterial = ctx.text.fontMaterial;
            if (m_SdfMaterial == null) return;

            Color c = outline.color;
            c.a *= outline.opacity * masterOpacity;
            m_SdfMaterial.SetColor(ID_OutlineColor, c);
            m_SdfMaterial.SetFloat(ID_OutlineWidth, outline.sdfWidth);
            if (m_SdfMaterial.HasProperty(ID_OutlineSoftness))
                m_SdfMaterial.SetFloat(ID_OutlineSoftness, outline.sdfSoftness);
            m_SdfMaterial.EnableKeyword("_OUTLINE_ON");
            m_SdfMaterial.EnableKeyword("OUTLINE_ON");
        }

        // ------------------------------------------------------------------ mirror

        void DrawMirror(TextEffectContext ctx, TextEffectorRenderer r)
        {
            Bounds b = ctx.bounds;
            Vector3 pivotPoint;
            Matrix4x4 flip;
            float gap = S(mirror.gap);

            if (mirror.horizontal)
            {
                float px = Mathf.Lerp(b.min.x, b.max.x, mirror.pivot);
                pivotPoint = new Vector3(px, b.center.y, 0f);
                flip = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            }
            else
            {
                float py = Mathf.Lerp(b.min.y, b.max.y, mirror.pivot);
                pivotPoint = new Vector3(b.center.x, py, 0f);
                flip = Matrix4x4.Scale(new Vector3(1f, -Mathf.Max(0.01f, mirror.verticalScale), 1f));
            }

            if (Mathf.Abs(mirror.skewX) > 1e-5f)
            {
                var skew = Matrix4x4.identity;
                skew.m01 = mirror.skewX;
                flip = skew * flip;
            }

            Vector3 gapOffset = mirror.horizontal ? new Vector3(-gap, 0f, 0f) : new Vector3(0f, -gap, 0f);

            float h = Mathf.Max(1e-4f, b.size.y * Mathf.Max(0.01f, mirror.verticalScale));
            float top = pivotPoint.y - gap;
            float bottom = top - h;

            float soft = S(mirror.softness);
            int samples = soft > 0f ? Mathf.Max(1, mirror.softnessSamples) : 1;
            float inv = 1f / samples;

            for (int s = 0; s < samples; s++)
            {
                var d = LOLayerDraw.Default;
                d.useMatrix = true;
                d.matrix = flip;
                d.pivot = pivotPoint;
                d.offset = gapOffset;
                d.solid = mirror.tint;
                d.solidAmount = mirror.tintAmount;
                d.alpha = masterOpacity * inv;

                if (samples > 1)
                {
                    Vector2 j = LORandom.InsideUnitCircle(ctx.seed + 77, s, 3) * soft;
                    d.offset += new Vector3(j.x, j.y, 0f);
                }

                if (!mirror.horizontal)
                {
                    d.gradMinY = bottom;
                    d.gradMaxY = top;
                    d.gradAlphaMin = mirror.farAlpha;
                    d.gradAlphaMax = mirror.nearAlpha;
                }
                else d.alpha *= mirror.nearAlpha;

                Emit(r, ctx, d);
            }
        }

        // ------------------------------------------------------------------ shadow

        void DrawShadow(TextEffectContext ctx, TextEffectorRenderer r)
        {
            Vector3 center = ctx.bounds.center;
            var m = Matrix4x4.identity;
            bool useMatrix = false;

            if (!Mathf.Approximately(shadow.scale, 1f))
            {
                m = Matrix4x4.Scale(new Vector3(shadow.scale, shadow.scale, 1f));
                useMatrix = true;
            }
            if (Mathf.Abs(shadow.skewX) > 1e-5f)
            {
                var skew = Matrix4x4.identity;
                skew.m01 = shadow.skewX;
                m = skew * m;
                useMatrix = true;
            }

            float soft = S(shadow.softness);
            int samples = soft > 0f ? Mathf.Max(1, shadow.softnessSamples) : 1;
            float perSample = shadow.opacity * masterOpacity / samples;
            Vector3 baseOffset = new Vector3(S(shadow.offset.x), S(shadow.offset.y), S(shadow.depth));

            for (int s = 0; s < samples; s++)
            {
                var d = LOLayerDraw.Default;
                d.useMatrix = useMatrix;
                d.matrix = m;
                d.pivot = center;
                d.offset = baseOffset;

                if (samples > 1)
                {
                    float a = (s / (float)samples) * LOMath.Tau * 2.399963f; // golden angle spiral
                    float rad = soft * Mathf.Sqrt((s + 0.5f) / samples);
                    d.offset += new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 0f);
                }

                d.solid = shadow.color;
                d.solidAmount = shadow.solidity;
                d.tint = new Color(1f, 1f, 1f, shadow.color.a);
                d.alpha = perSample;
                Emit(r, ctx, d);
            }
        }

        // ------------------------------------------------------------------ extrude

        void DrawExtrude(TextEffectContext ctx, TextEffectorRenderer r)
        {
            int steps = Mathf.Max(1, extrude.steps);
            float len = S(extrude.length);
            if (Mathf.Abs(len) < 1e-5f) return;

            Vector2 dir = LOMath.AngleToDir(extrude.angle);
            Vector3 center = ctx.bounds.center;

            float xy = extrude.mode == LOExtrudeMode.Straight ? 0f : 1f;
            float z = extrude.mode == LOExtrudeMode.Flat ? 0f : extrude.depth;

            // Lit shading: how much light the wall catches, constant across the wall because the
            // wall normal is constant. Cheap, and it is what makes the extrusion read as solid.
            Vector2 lightDir = LOMath.AngleToDir(extrude.lightAngle);
            float wallLight = Mathf.Clamp01((-(dir.x * lightDir.x + dir.y * lightDir.y)) * 0.5f + 0.5f);

            // far to near, so nearer slices overdraw further ones
            for (int i = steps; i >= 1; i--)
            {
                float k = i / (float)steps;                 // 1 = furthest from the face
                float dist = len * k;

                var d = LOLayerDraw.Default;
                d.offset = new Vector3(dir.x * dist * xy, dir.y * dist * xy, dist * z);
                d.pivot = center;

                float scale = Mathf.Pow(extrude.taper, i);
                float twist = extrude.twistPerStep * i;
                if (!Mathf.Approximately(scale, 1f) || Mathf.Abs(twist) > 1e-5f)
                {
                    d.useMatrix = true;
                    d.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, twist), new Vector3(scale, scale, 1f));
                }

                d.solid = WallColor(k, wallLight);
                d.solidAmount = extrude.solidity;
                d.tint = new Color(1f, 1f, 1f, extrude.nearColor.a);
                d.alpha = extrude.opacity * masterOpacity;
                Emit(r, ctx, d);
            }

            // chamfer: a few bright slices right against the face
            if (extrude.chamfer && extrude.chamferSteps > 0)
            {
                int cs = Mathf.Max(1, extrude.chamferSteps);
                float cl = len * Mathf.Clamp(extrude.chamferSize, 0.001f, 0.5f);
                for (int i = cs; i >= 1; i--)
                {
                    float k = i / (float)cs;
                    float dist = cl * k;

                    var d = LOLayerDraw.Default;
                    d.offset = new Vector3(dir.x * dist * xy, dir.y * dist * xy, dist * z);
                    d.pivot = center;
                    d.solid = Color.Lerp(extrude.chamferColor, WallColor(0f, wallLight), k);
                    d.solidAmount = extrude.solidity;
                    d.tint = new Color(1f, 1f, 1f, extrude.chamferColor.a);
                    d.alpha = extrude.opacity * masterOpacity;
                    Emit(r, ctx, d);
                }
            }
        }

        Color WallColor(float k, float wallLight)
        {
            Color c;
            switch (extrude.shading)
            {
                case LOExtrudeShading.Flat:
                    c = extrude.nearColor;
                    break;
                case LOExtrudeShading.Gradient:
                    c = Color.Lerp(extrude.nearColor, extrude.farColor, k);
                    break;
                case LOExtrudeShading.Lit:
                {
                    c = Color.Lerp(extrude.nearColor, extrude.farColor, k * 0.85f);
                    float lit = Mathf.Lerp(1f, wallLight * 1.6f, extrude.lightStrength);
                    c = new Color(c.r * lit, c.g * lit, c.b * lit, c.a);
                    break;
                }
                default:
                {
                    float f = 1f - k * 0.85f;
                    c = new Color(extrude.nearColor.r * f, extrude.nearColor.g * f, extrude.nearColor.b * f, extrude.nearColor.a);
                    break;
                }
            }

            if (extrude.ambientOcclusion > 0f)
            {
                // darkest right where the wall meets the face, fading out along the wall
                float ao = 1f - extrude.ambientOcclusion * Mathf.Pow(1f - Mathf.Clamp01(k), 2.5f);
                c = new Color(c.r * ao, c.g * ao, c.b * ao, c.a);
            }
            return c;
        }

        // ------------------------------------------------------------------ outline

        void DrawOutline(TextEffectContext ctx, TextEffectorRenderer r)
        {
            float t = S(outline.thickness);
            if (t <= 1e-5f) return;

            float rot = (outline.rotation + outline.rotateSpeed * ctx.time) * Mathf.Deg2Rad;

            if (outline.doubleOutline)
            {
                float gap = t * outline.secondGap;
                float t2 = S(outline.secondThickness);
                DrawOutlineRings(ctx, r, t + gap + t2, rot, outline.secondColor, outline.secondColor, 0f, 1);
            }

            DrawOutlineRings(ctx, r, t, rot, outline.color, outline.colorSecondary,
                             outline.softness, Mathf.Max(1, outline.softRings));
        }

        void DrawOutlineRings(TextEffectContext ctx, TextEffectorRenderer r, float radius, float rot,
                              Color colorA, Color colorB, float softness, int rings)
        {
            int samples = SampleCountFor(outline.mode, outline.quality);
            Vector2 colorDir = LOMath.AngleToDir(outline.colorAngle);
            bool twoTone = colorA != colorB;

            int ringCount = softness > 1e-4f ? rings : 1;

            // outer rings first so the innermost ends up on top
            for (int ring = ringCount; ring >= 1; ring--)
            {
                float rk = ring / (float)ringCount;              // 1 = outermost ring
                float rad = radius * rk;
                // Outer rings fade out, turning the hard geometric edge into a soft one.
                float ringAlpha = softness > 1e-4f
                    ? Mathf.Clamp01(Mathf.Lerp(1f, 1f - rk * 0.85f, softness))
                    : 1f;

                for (int i = 0; i < samples; i++)
                {
                    float a = rot + AngleFor(outline.mode, i, samples);
                    float dx = Mathf.Cos(a), dy = Mathf.Sin(a);

                    var d = LOLayerDraw.Default;
                    d.offset = new Vector3(dx * rad, dy * rad, 0f);

                    Color col = colorA;
                    if (twoTone)
                    {
                        float f = (dx * colorDir.x + dy * colorDir.y) * 0.5f + 0.5f;
                        col = Color.Lerp(colorB, colorA, f);
                    }

                    d.solid = col;
                    d.solidAmount = 1f;
                    d.tint = new Color(1f, 1f, 1f, col.a);
                    d.alpha = outline.opacity * masterOpacity * ringAlpha;
                    Emit(r, ctx, d);
                }
            }
        }

        static int SampleCountFor(LOOutlineMode mode, int quality)
        {
            switch (mode)
            {
                case LOOutlineMode.Cross: return 4;
                case LOOutlineMode.Box: return 8;
                default: return Mathf.Max(4, quality);
            }
        }

        static float AngleFor(LOOutlineMode mode, int index, int samples)
        {
            if (mode == LOOutlineMode.Box) return index * (LOMath.Tau / 8f);
            if (mode == LOOutlineMode.Cross) return index * (LOMath.Tau / 4f);
            return (index / (float)samples) * LOMath.Tau;
        }
    }
}
