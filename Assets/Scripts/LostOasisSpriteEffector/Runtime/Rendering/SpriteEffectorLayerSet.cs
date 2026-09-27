// LostOasis.SpriteEffector — SpriteEffectorLayerSet.cs
//
// The geometry-side features: 3D extrusion, drop shadow, mirror reflection and outline —
// the sprite counterparts of the Text Effector layer stack.
//
// Every pass is merged into the one stream the builder owns, so a 24-step extrusion costs the
// same number of draw calls as no extrusion at all. Sizes are expressed as a fraction of the
// sprite height by default so a look survives a resize instead of falling apart.
using System;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    public enum LOSpriteSizeUnit
    {
        /// <summary>Fractions of the sprite height. A 0.1 outline looks the same at any size.</summary>
        Fraction,
        /// <summary>Raw local units — pixels on a canvas, world units on a 3D sprite.</summary>
        Units
    }

    public enum LOSpriteExtrudeMode
    {
        /// <summary>Flat screen-space smear. No Z, works identically on every canvas type.</summary>
        Flat,
        /// <summary>Screen offset plus real Z depth. Gives genuine parallax in 3D and on a perspective canvas.</summary>
        Depth,
        /// <summary>Pure Z push with no screen offset. Reads as the sprite standing up off the surface.</summary>
        Straight
    }

    public enum LOSpriteExtrudeShading
    {
        Flat,
        DepthFalloff,
        Gradient,
        /// <summary>Shades the wall by a light direction, which is what actually sells the third dimension.</summary>
        Lit
    }

    public enum LOSpriteOutlineMode
    {
        /// <summary>Samples evenly around a circle. Roundest result.</summary>
        Ring,
        /// <summary>Four axes plus four diagonals. Squarer, good for blocky pixel art.</summary>
        Box,
        /// <summary>Four axes only. Cheapest, slightly cross-shaped on tight corners.</summary>
        Cross,
        /// <summary>One scaled-up copy behind the sprite. A single pass, but it only reads as an
        /// outline when the artwork is roughly centred in its rect.</summary>
        Scale
    }

    // ------------------------------------------------------------------ extrude

    [Serializable]
    public class LOSpriteExtrudeLayer
    {
        public bool enabled = false;
        public LOSpriteExtrudeMode mode = LOSpriteExtrudeMode.Depth;

        [Tooltip("Screen direction of the extrusion in degrees. -60 is the classic poster look.")]
        [Range(-180f, 180f)] public float angle = -60f;

        [Tooltip("Length of the side wall. A fraction of the sprite height by default.")]
        public float length = 0.25f;

        [Tooltip("How much of the length becomes real Z depth. Only visible in 3D or on a perspective canvas.")]
        [Range(0f, 2f)] public float depth = 1f;

        [Tooltip("Slices in the wall. These merge into one mesh, so 24 costs the same draw calls as 4.")]
        [Range(1, 64)] public int steps = 16;

        public LOSpriteExtrudeShading shading = LOSpriteExtrudeShading.Lit;
        [ColorUsage(true, true)] public Color nearColor = new Color(0.42f, 0.44f, 0.52f, 1f);
        [ColorUsage(true, true)] public Color farColor = new Color(0.07f, 0.07f, 0.11f, 1f);

        [Tooltip("Light direction used by Lit shading.")]
        [Range(-180f, 180f)] public float lightAngle = 115f;
        [Range(0f, 1f)] public float lightStrength = 0.7f;

        [Tooltip("Darkens the slices closest to the face, which fakes contact shadowing where the wall meets the front.")]
        [Range(0f, 1f)] public float ambientOcclusion = 0.35f;

        [Tooltip("How much the wall colour replaces the sprite colours. 1 = a fully solid silhouette.")]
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
    public class LOSpriteShadowLayer
    {
        public bool enabled = false;

        [Tooltip("Offset. A fraction of the sprite height by default.")]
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
    public class LOSpriteMirrorLayer
    {
        public bool enabled = false;

        [Tooltip("Fold line as a 0..1 position in the sprite bounds. 0 = bottom edge.")]
        [Range(-0.5f, 1.5f)] public float pivot = 0f;

        [Tooltip("Gap between the sprite and its reflection. A fraction of the sprite height by default.")]
        public float gap = 0.03f;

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
    public class LOSpriteOutlineLayer
    {
        public bool enabled = false;
        public LOSpriteOutlineMode mode = LOSpriteOutlineMode.Ring;

        [Tooltip("Thickness. A fraction of the sprite height by default.")]
        public float thickness = 0.05f;

        [Tooltip("Samples around the ring. Merged into one mesh, so higher is nearly free. 12-16 is smooth.")]
        [Range(4, 32)] public int quality = 14;

        [ColorUsage(true, true)] public Color color = Color.black;

        [Tooltip("Second colour blended around the ring, for a lit-from-one-side outline. Leave equal to Color for a flat one.")]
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
        public float secondThickness = 0.04f;
        [ColorUsage(true, true)] public Color secondColor = Color.white;
    }

    // ------------------------------------------------------------------ the set

    [Serializable]
    public class SpriteEffectorLayerSet
    {
        public bool enabled = false;

        [Tooltip("How the size fields below are interpreted. Fraction scales with the sprite and is almost always what you want.")]
        public LOSpriteSizeUnit unit = LOSpriteSizeUnit.Fraction;

        [Range(0f, 1f)] public float masterOpacity = 1f;

        public LOSpriteMirrorLayer mirror = new LOSpriteMirrorLayer();
        public LOSpriteShadowLayer shadow = new LOSpriteShadowLayer();
        public LOSpriteExtrudeLayer extrude = new LOSpriteExtrudeLayer();
        public LOSpriteOutlineLayer outline = new LOSpriteOutlineLayer();

        public bool AnyGeometry => enabled && (mirror.enabled || shadow.enabled || extrude.enabled || outline.enabled);

        /// <summary>Copies emitted last frame, not counting the sprite itself.</summary>
        public int LastPassCount { get; private set; }

        public void OnValidateLayers()
        {
            extrude.steps = Mathf.Clamp(extrude.steps, 1, 64);
            extrude.chamferSteps = Mathf.Clamp(extrude.chamferSteps, 1, 8);
            shadow.softnessSamples = Mathf.Clamp(shadow.softnessSamples, 1, 32);
            mirror.softnessSamples = Mathf.Clamp(mirror.softnessSamples, 1, 16);
            outline.quality = Mathf.Clamp(outline.quality, 4, 32);
            outline.softRings = Mathf.Clamp(outline.softRings, 1, 6);
        }

        float m_Scale = 1f;
        float S(float v) => v * m_Scale;

        /// <summary>
        /// Emits every enabled layer behind the sprite, then the sprite itself. Always call this
        /// rather than DrawBase directly — it is what guarantees the painter order.
        /// </summary>
        public void Render(SpriteEffectContext ctx, SpriteEffectorMeshBuilder builder)
        {
            LastPassCount = 0;
            if (builder == null) return;

            if (!AnyGeometry || ctx.cellCount == 0)
            {
                builder.DrawBase(ctx);
                return;
            }

            m_Scale = unit == LOSpriteSizeUnit.Fraction ? Mathf.Max(1e-4f, ctx.unitSize) : 1f;

            // Painter order: mirror -> shadow -> extrude (far to near) -> outline -> the sprite.
            if (mirror.enabled) DrawMirror(ctx, builder);
            if (shadow.enabled) DrawShadow(ctx, builder);
            if (extrude.enabled) DrawExtrude(ctx, builder);
            if (outline.enabled) DrawOutline(ctx, builder);

            builder.DrawBase(ctx);
        }

        void Emit(SpriteEffectorMeshBuilder b, SpriteEffectContext ctx, in SpriteLayerDraw d)
        {
            LastPassCount++;
            b.Draw(ctx, d);
        }

        // ------------------------------------------------------------------ mirror

        void DrawMirror(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b)
        {
            Bounds bb = ctx.bounds;
            Vector3 pivotPoint;
            Matrix4x4 flip;
            float gap = S(mirror.gap);

            if (mirror.horizontal)
            {
                float px = Mathf.Lerp(bb.min.x, bb.max.x, mirror.pivot);
                pivotPoint = new Vector3(px, bb.center.y, 0f);
                flip = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            }
            else
            {
                float py = Mathf.Lerp(bb.min.y, bb.max.y, mirror.pivot);
                pivotPoint = new Vector3(bb.center.x, py, 0f);
                flip = Matrix4x4.Scale(new Vector3(1f, -Mathf.Max(0.01f, mirror.verticalScale), 1f));
            }

            if (Mathf.Abs(mirror.skewX) > 1e-5f)
            {
                var skew = Matrix4x4.identity;
                skew.m01 = mirror.skewX;
                flip = skew * flip;
            }

            Vector3 gapOffset = mirror.horizontal ? new Vector3(-gap, 0f, 0f) : new Vector3(0f, -gap, 0f);

            float h = Mathf.Max(1e-4f, bb.size.y * Mathf.Max(0.01f, mirror.verticalScale));
            float top = pivotPoint.y - gap;
            float bottom = top - h;

            float soft = S(mirror.softness);
            int samples = soft > 0f ? Mathf.Max(1, mirror.softnessSamples) : 1;
            float inv = 1f / samples;

            for (int s = 0; s < samples; s++)
            {
                var d = SpriteLayerDraw.Default;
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

                Emit(b, ctx, d);
            }
        }

        // ------------------------------------------------------------------ shadow

        void DrawShadow(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b)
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
                var d = SpriteLayerDraw.Default;
                d.useMatrix = useMatrix;
                d.matrix = m;
                d.pivot = center;
                d.offset = baseOffset;

                if (samples > 1)
                {
                    float a = (s / (float)samples) * LOMath.Tau * 2.399963f;   // golden angle spiral
                    float rad = soft * Mathf.Sqrt((s + 0.5f) / samples);
                    d.offset += new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 0f);
                }

                d.solid = shadow.color;
                d.solidAmount = shadow.solidity;
                d.tint = new Color(1f, 1f, 1f, shadow.color.a);
                d.alpha = perSample;
                Emit(b, ctx, d);
            }
        }

        // ------------------------------------------------------------------ extrude

        void DrawExtrude(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b)
        {
            int steps = Mathf.Max(1, extrude.steps);
            float len = S(extrude.length);
            if (Mathf.Abs(len) < 1e-5f) return;

            Vector2 dir = LOMath.AngleToDir(extrude.angle);
            Vector3 center = ctx.bounds.center;

            float xy = extrude.mode == LOSpriteExtrudeMode.Straight ? 0f : 1f;
            float z = extrude.mode == LOSpriteExtrudeMode.Flat ? 0f : extrude.depth;

            // The wall normal is constant along the extrusion, so its lighting term is too.
            // Cheap, and it is what makes the extrusion read as solid rather than as a smear.
            Vector2 lightDir = LOMath.AngleToDir(extrude.lightAngle);
            float wallLight = Mathf.Clamp01((-(dir.x * lightDir.x + dir.y * lightDir.y)) * 0.5f + 0.5f);

            // far to near, so nearer slices overdraw further ones
            for (int i = steps; i >= 1; i--)
            {
                float k = i / (float)steps;                 // 1 = furthest from the face
                float dist = len * k;

                var d = SpriteLayerDraw.Default;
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
                Emit(b, ctx, d);
            }

            if (extrude.chamfer && extrude.chamferSteps > 0)
            {
                int cs = Mathf.Max(1, extrude.chamferSteps);
                float cl = len * Mathf.Clamp(extrude.chamferSize, 0.001f, 0.5f);
                for (int i = cs; i >= 1; i--)
                {
                    float k = i / (float)cs;
                    float dist = cl * k;

                    var d = SpriteLayerDraw.Default;
                    d.offset = new Vector3(dir.x * dist * xy, dir.y * dist * xy, dist * z);
                    d.pivot = center;
                    d.solid = Color.Lerp(extrude.chamferColor, WallColor(0f, wallLight), k);
                    d.solidAmount = extrude.solidity;
                    d.tint = new Color(1f, 1f, 1f, extrude.chamferColor.a);
                    d.alpha = extrude.opacity * masterOpacity;
                    Emit(b, ctx, d);
                }
            }
        }

        Color WallColor(float k, float wallLight)
        {
            Color c;
            switch (extrude.shading)
            {
                case LOSpriteExtrudeShading.Flat:
                    c = extrude.nearColor;
                    break;
                case LOSpriteExtrudeShading.Gradient:
                    c = Color.Lerp(extrude.nearColor, extrude.farColor, k);
                    break;
                case LOSpriteExtrudeShading.Lit:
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
                float ao = 1f - extrude.ambientOcclusion * Mathf.Pow(1f - Mathf.Clamp01(k), 2.5f);
                c = new Color(c.r * ao, c.g * ao, c.b * ao, c.a);
            }
            return c;
        }

        // ------------------------------------------------------------------ outline

        void DrawOutline(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b)
        {
            float t = S(outline.thickness);
            if (t <= 1e-5f) return;

            if (outline.mode == LOSpriteOutlineMode.Scale)
            {
                DrawScaledOutline(ctx, b, t);
                return;
            }

            float rot = (outline.rotation + outline.rotateSpeed * ctx.time) * Mathf.Deg2Rad;

            if (outline.doubleOutline)
            {
                float gap = t * outline.secondGap;
                float t2 = S(outline.secondThickness);
                DrawOutlineRings(ctx, b, t + gap + t2, rot, outline.secondColor, outline.secondColor, 0f, 1);
            }

            DrawOutlineRings(ctx, b, t, rot, outline.color, outline.colorSecondary,
                             outline.softness, Mathf.Max(1, outline.softRings));
        }

        void DrawScaledOutline(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b, float thickness)
        {
            Vector3 size = ctx.bounds.size;
            float sx = size.x > 1e-4f ? 1f + thickness * 2f / size.x : 1f;
            float sy = size.y > 1e-4f ? 1f + thickness * 2f / size.y : 1f;

            if (outline.doubleOutline)
            {
                float t2 = S(outline.secondThickness) + thickness * (1f + outline.secondGap);
                float sx2 = size.x > 1e-4f ? 1f + t2 * 2f / size.x : 1f;
                float sy2 = size.y > 1e-4f ? 1f + t2 * 2f / size.y : 1f;
                EmitScaled(ctx, b, sx2, sy2, outline.secondColor);
            }

            EmitScaled(ctx, b, sx, sy, outline.color);
        }

        void EmitScaled(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b, float sx, float sy, Color color)
        {
            var d = SpriteLayerDraw.Default;
            d.useMatrix = true;
            d.matrix = Matrix4x4.Scale(new Vector3(sx, sy, 1f));
            d.pivot = ctx.bounds.center;
            d.solid = color;
            d.solidAmount = 1f;
            d.tint = new Color(1f, 1f, 1f, color.a);
            d.alpha = outline.opacity * masterOpacity;
            Emit(b, ctx, d);
        }

        void DrawOutlineRings(SpriteEffectContext ctx, SpriteEffectorMeshBuilder b, float radius, float rot,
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
                float ringAlpha = softness > 1e-4f
                    ? Mathf.Clamp01(Mathf.Lerp(1f, 1f - rk * 0.85f, softness))
                    : 1f;

                for (int i = 0; i < samples; i++)
                {
                    float a = rot + AngleFor(outline.mode, i, samples);
                    float dx = Mathf.Cos(a), dy = Mathf.Sin(a);

                    var d = SpriteLayerDraw.Default;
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
                    Emit(b, ctx, d);
                }
            }
        }

        static int SampleCountFor(LOSpriteOutlineMode mode, int quality)
        {
            switch (mode)
            {
                case LOSpriteOutlineMode.Cross: return 4;
                case LOSpriteOutlineMode.Box: return 8;
                default: return Mathf.Max(4, quality);
            }
        }

        static float AngleFor(LOSpriteOutlineMode mode, int index, int samples)
        {
            if (mode == LOSpriteOutlineMode.Box) return index * (LOMath.Tau / 8f);
            if (mode == LOSpriteOutlineMode.Cross) return index * (LOMath.Tau / 4f);
            return (index / (float)samples) * LOMath.Tau;
        }
    }
}
