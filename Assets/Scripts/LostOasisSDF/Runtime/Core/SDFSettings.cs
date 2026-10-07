using System;
using UnityEngine;

namespace LostOasis.SDF
{
    // =======================================================================
    // FILL
    // =======================================================================
    [Serializable]
    public struct SDFFillSettings
    {
        public Color color;

        [Tooltip("Shrinks the filled area inwards from the silhouette. Positive values leave room for an inner outline or a bevel lip.")]
        public float inset;

        [Tooltip("FollowOuter costs one add. Independent re-evaluates the shape with its own corner set, so the fill can be round while the silhouette is chamfered - roughly 2x the shape cost.")]
        public SDFFillShapeMode shapeMode;

        [Tooltip("Independent mode only. Per-corner radius for the fill: x=TR y=TL z=BL w=BR. On Star this is (tipRound, innerRound); on TitleBar it is (bodyRound, edgeRound).")]
        public Vector4 round;
        public Vector4 chamfer;
        public Vector4 stepCut;
        public Vector4 scoop;

        [Tooltip("Multiplies the fill by the sprite assigned to the Graphic.")]
        public bool useTexture;

        [Tooltip("With a texture: tile it every this many pixels instead of stretching it over the shape (paper grain, felt, kraft). 0 stretches. The texture should use Repeat wrapping.")]
        public float textureTile;
        [Tooltip("How strongly a tiled texture multiplies the fill.")]
        [Range(0f, 1f)] public float textureStrength;

        public static SDFFillSettings Default => new SDFFillSettings
        {
            color = Color.white,
            inset = 0f,
            shapeMode = SDFFillShapeMode.FollowOuter,
            round = Vector4.zero, chamfer = Vector4.zero, stepCut = Vector4.zero, scoop = Vector4.zero,
            useTexture = false,
            textureTile = 0f,
            textureStrength = 1f
        };

        public void WriteTo(SDFPropertyWriter w)
        {
            w.Color(SDFShaderIDs.FillColor, color);
            w.Float(SDFShaderIDs.FillInset, inset);
            w.Keyword(useTexture, SDFShaderIDs.KW_Texture);
            if (useTexture && textureTile > 0f)
            {
                w.Keyword(SDFShaderIDs.KW_TextureTiled);
                w.Vector(SDFShaderIDs.TexParams, new Vector4(textureTile, textureStrength, 0f, 0f));
            }

            if (shapeMode == SDFFillShapeMode.Independent)
            {
                w.Keyword(SDFShaderIDs.KW_FillIndep);
                w.Vector(SDFShaderIDs.FillRound, round);
                w.Vector(SDFShaderIDs.FillChamfer, chamfer);
                w.Vector(SDFShaderIDs.FillStep, stepCut);
                w.Vector(SDFShaderIDs.FillScoop, scoop);
            }
        }
    }

    // =======================================================================
    // GRADATION
    // =======================================================================
    [Serializable]
    public struct SDFGradientSettings
    {
        public SDFGradientMode mode;
        public Color colorA;
        public Color colorB;

        [Tooltip("Adds a third stop. Costs one extra lerp plus a step.")]
        public bool useMidColor;
        public Color colorMid;
        [Range(0f, 1f)] public float midPoint;

        [Tooltip("Degrees. Used by Linear and Angular.")]
        public float angle;
        public float offset;
        public float scale;
        [Tooltip("Gamma on the gradient parameter. 1 = linear.")]
        public float power;

        [Tooltip("Ordered dither. ~4 ALU, kills banding on wide gradients on low precision mobile backbuffers.")]
        [Range(0f, 1f)] public float dither;

        public static SDFGradientSettings Default => new SDFGradientSettings
        {
            mode = SDFGradientMode.None,
            colorA = Color.white,
            colorB = new Color(0.75f, 0.75f, 0.8f, 1f),
            useMidColor = false,
            colorMid = new Color(0.9f, 0.9f, 0.9f, 1f),
            midPoint = 0.5f,
            angle = 90f, offset = 0f, scale = 1f, power = 1f, dither = 1f
        };

        public bool Enabled => mode != SDFGradientMode.None;

        public void WriteTo(SDFPropertyWriter w)
        {
            if (!Enabled) return;

            w.Keyword(SDFShaderIDs.KW_Gradient);
            w.Keyword(useMidColor, SDFShaderIDs.KW_GradientTri);

            w.Color(SDFShaderIDs.GradColorA, colorA);
            w.Color(SDFShaderIDs.GradColorB, colorB);
            w.Color(SDFShaderIDs.GradColorMid, colorMid);
            w.Float(SDFShaderIDs.GradMidPoint, midPoint);
            w.Float(SDFShaderIDs.GradMode, (float)(int)mode);
            w.Float(SDFShaderIDs.GradAngle, angle * Mathf.Deg2Rad);
            w.Float(SDFShaderIDs.GradOffset, offset);
            w.Float(SDFShaderIDs.GradScale, scale);
            w.Float(SDFShaderIDs.GradPower, Mathf.Max(0.01f, power));
            w.Float(SDFShaderIDs.GradDither, dither);
        }
    }

    // =======================================================================
    // OUTLINE
    // =======================================================================
    [Serializable]
    public struct SDFOutlineSettings
    {
        public bool enabled;
        public Color color;
        public float width;
        public SDFOutlineAlign align;
        [Tooltip("Extra softness on top of the 1px analytic antialias.")]
        public float softness;

        [Tooltip("Fades between the two outline colours along the shape. Combine with the animation Flow channel for a marching-ants / energy edge.")]
        public bool gradient;
        public Color color2;

        [Tooltip("Runs the procedural pattern over the outline as well as the fill.")]
        public bool patternOnOutline;

        public static SDFOutlineSettings Default => new SDFOutlineSettings
        {
            enabled = false,
            color = new Color(0.1f, 0.1f, 0.15f, 1f),
            color2 = Color.white,
            width = 4f,
            align = SDFOutlineAlign.Outer,
            softness = 0f,
            gradient = false,
            patternOnOutline = false
        };

        public float Grow => !enabled ? 0f :
            (align == SDFOutlineAlign.Inner ? 0f : (align == SDFOutlineAlign.Center ? width * 0.5f : width));

        public void WriteTo(SDFPropertyWriter w)
        {
            if (!enabled || width <= 0f) return;

            w.Keyword(SDFShaderIDs.KW_Outline);
            w.Keyword(patternOnOutline, SDFShaderIDs.KW_PatternOutline);
            w.Color(SDFShaderIDs.OutlineColor, color);
            w.Color(SDFShaderIDs.OutlineColor2, color2);
            w.Float(SDFShaderIDs.OutlineWidth, width);
            w.Float(SDFShaderIDs.OutlineAlign, (float)(int)align);
            w.Float(SDFShaderIDs.OutlineSoftness, softness);
            w.Float(SDFShaderIDs.OutlineGradient, gradient ? 1f : 0f);
        }
    }

    // =======================================================================
    // BEVEL
    // =======================================================================
    [Serializable]
    public struct SDFBevelSettings
    {
        public bool enabled;
        [Tooltip("How far the bevel band reaches inwards, in pixels.")]
        public float width;
        public float strength;
        public SDFBevelProfile profile;
        [Tooltip("Flips the lit side - turns an emboss into a deboss.")]
        public bool invert;

        [Tooltip("Degrees, in shape space. 90 = light from directly above.")]
        public float lightAngle;
        [Tooltip("Degrees. Higher flattens the shading.")]
        public float lightElevation;

        public Color highlightColor;
        public Color shadowColor;

        [Tooltip("Blinn-Phong exponent for the moving hotspot along the bevel.")]
        public float specularPower;
        public float specularIntensity;

        [Range(0f, 1f)] public float opacity;

        public static SDFBevelSettings Default => new SDFBevelSettings
        {
            enabled = false,
            width = 10f,
            strength = 1.2f,
            profile = SDFBevelProfile.Round,
            invert = false,
            lightAngle = 90f,
            lightElevation = 45f,
            highlightColor = new Color(1f, 1f, 1f, 1f),
            shadowColor = new Color(0.35f, 0.32f, 0.4f, 1f),
            specularPower = 32f,
            specularIntensity = 0f,
            opacity = 1f
        };

        public void WriteTo(SDFPropertyWriter w)
        {
            if (!enabled || width <= 0f || opacity <= 0f) return;

            w.Keyword(SDFShaderIDs.KW_Bevel);
            w.Float(SDFShaderIDs.BevelWidth, width);
            w.Float(SDFShaderIDs.BevelStrength, strength);
            w.Float(SDFShaderIDs.BevelProfile, (float)(int)profile);
            w.Float(SDFShaderIDs.BevelInvert, invert ? 1f : 0f);
            w.Float(SDFShaderIDs.BevelLightAngle, lightAngle * Mathf.Deg2Rad);
            w.Float(SDFShaderIDs.BevelLightElev, lightElevation * Mathf.Deg2Rad);
            w.Color(SDFShaderIDs.BevelHighlightColor, highlightColor);
            w.Color(SDFShaderIDs.BevelShadowColor, shadowColor);
            w.Float(SDFShaderIDs.BevelSpecPower, Mathf.Max(1f, specularPower));
            w.Float(SDFShaderIDs.BevelSpecIntensity, specularIntensity);
            w.Float(SDFShaderIDs.BevelOpacity, opacity);
        }
    }

    // =======================================================================
    // SHADOW
    // =======================================================================
    [Serializable]
    public struct SDFShadowSettings
    {
        [Header("Drop")]
        public bool drop;
        public Color color;
        public Vector2 offset;
        public float blur;
        [Tooltip("Grows the shadow before blurring.")]
        public float spread;
        [Tooltip("Approximate uses a first order field expansion and costs zero extra shape evaluations. Exact re-evaluates the shape at the offset position - use it only for large offsets on spiky shapes.")]
        public SDFShadowQuality quality;

        [Header("Inner")]
        public bool inner;
        public Color innerColor;
        public Vector2 innerOffset;
        public float innerBlur;
        public float innerSpread;

        public static SDFShadowSettings Default => new SDFShadowSettings
        {
            drop = false,
            color = new Color(0f, 0f, 0f, 0.45f),
            offset = new Vector2(0f, -6f),
            blur = 8f,
            spread = 0f,
            quality = SDFShadowQuality.Approximate,
            inner = false,
            innerColor = new Color(0f, 0f, 0f, 0.4f),
            innerOffset = new Vector2(0f, -4f),
            innerBlur = 6f,
            innerSpread = 0f
        };

        public float Padding => !drop ? 0f :
            blur + Mathf.Max(0f, spread) + Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y));

        public void WriteTo(SDFPropertyWriter w)
        {
            if (drop && color.a > 0f)
            {
                w.Keyword(SDFShaderIDs.KW_Shadow);
                w.Keyword(quality == SDFShadowQuality.Exact, SDFShaderIDs.KW_ShadowExact);
                w.Color(SDFShaderIDs.ShadowColor, color);
                w.Vector(SDFShaderIDs.ShadowOffset, offset);
                w.Float(SDFShaderIDs.ShadowBlur, Mathf.Max(0.01f, blur));
                w.Float(SDFShaderIDs.ShadowSpread, spread);
            }

            if (inner && innerColor.a > 0f)
            {
                w.Keyword(SDFShaderIDs.KW_InnerShadow);
                w.Color(SDFShaderIDs.InnerShadowColor, innerColor);
                w.Vector(SDFShaderIDs.InnerShadowOffset, innerOffset);
                w.Float(SDFShaderIDs.InnerShadowBlur, Mathf.Max(0.01f, innerBlur));
                w.Float(SDFShaderIDs.InnerShadowSpread, innerSpread);
            }
        }
    }

    // =======================================================================
    // SPECULAR HIGHLIGHTS
    // =======================================================================
    [Serializable]
    public struct SDFHighlightSettings
    {
        public SDFHighlightMode mode;

        [Header("Ovals")]
        [Tooltip("Oval count. Fractional values fade the last one in, so this can be animated.")]
        [Range(0f, 4f)] public float amount;
        [Range(0f, 2f)] public float size;
        [Tooltip("How far from the centre the ovals scatter, in normalised shape space.")]
        [Range(0f, 1.5f)] public float spread;
        [Range(0.05f, 6f)] public float aspect;
        [Tooltip("0 = all ovals axis aligned, 1 = fully random rotation.")]
        [Range(0f, 1f)] public float rotationJitter;
        [Tooltip("Change this to reshuffle the oval layout.")]
        public int seed;

        [Header("Rectangle")]
        [Tooltip("Centre x, centre y, half width, half height - all in normalised -1..1 shape space.")]
        public Vector4 rect;
        public float rectRotation;
        [Range(0f, 1f)] public float rectRound;

        [Header("Shared")]
        [Range(0.001f, 1f)] public float softness;
        public float intensity;
        public Color tint;

        [Header("Animation")]
        public float animSpeed;
        [Tooltip("Drift and breathe of the highlights. Drives the 'highlights that change' idle look.")]
        [Range(0f, 1f)] public float animAmount;

        public static SDFHighlightSettings Default => new SDFHighlightSettings
        {
            mode = SDFHighlightMode.Off,
            amount = 2f, size = 0.28f, spread = 0.5f, aspect = 2.2f,
            rotationJitter = 1f, seed = 3,
            rect = new Vector4(0f, 0.45f, 0.72f, 0.16f),
            rectRotation = 0f, rectRound = 0.12f,
            softness = 0.22f, intensity = 0.45f, tint = Color.white,
            animSpeed = 0.6f, animAmount = 0f
        };

        public void WriteTo(SDFPropertyWriter w)
        {
            if (mode == SDFHighlightMode.Off) return;

            w.KeywordSet(SDFShaderIDs.HighlightKeywords, (int)mode);
            w.Float(SDFShaderIDs.HLAmount, amount);
            w.Float(SDFShaderIDs.HLSize, size);
            w.Float(SDFShaderIDs.HLSpread, spread);
            w.Float(SDFShaderIDs.HLSoftness, Mathf.Max(0.001f, softness));
            w.Float(SDFShaderIDs.HLIntensity, intensity);
            w.Color(SDFShaderIDs.HLTint, tint);
            w.Float(SDFShaderIDs.HLSeed, seed);
            w.Float(SDFShaderIDs.HLRotJitter, rotationJitter);
            w.Float(SDFShaderIDs.HLAspect, Mathf.Max(0.05f, aspect));
            w.Vector(SDFShaderIDs.HLRect, rect);
            w.Float(SDFShaderIDs.HLRectRot, rectRotation * Mathf.Deg2Rad);
            w.Float(SDFShaderIDs.HLRectRound, rectRound);
            w.Float(SDFShaderIDs.HLAnimSpeed, animSpeed);
            w.Float(SDFShaderIDs.HLAnimAmp, animAmount);
        }
    }

    // =======================================================================
    // PROCEDURAL PATTERN
    // =======================================================================
    [Serializable]
    public struct SDFPatternSettings
    {
        public SDFPatternType type;
        public Color colorA;
        public Color colorB;
        public Vector2 scale;
        [Tooltip("Degrees.")]
        public float angle;
        public float contrast;
        [Range(0.001f, 1f)] public float softness;
        [Range(0f, 1f)] public float strength;
        public SDFPatternBlend blend;
        [Tooltip("Units per second. Free animation - it reads the global time in the shader.")]
        public Vector2 scroll;
        [Tooltip("Domain warp by noise. Adds one noise evaluation.")]
        public float warp;
        [Range(1, 3)] public int octaves;
        [Tooltip("Stripe / grid line width, dot radius, ring width.")]
        [Range(0.001f, 1f)] public float thickness;
        public int seed;

        public static SDFPatternSettings Default => new SDFPatternSettings
        {
            type = SDFPatternType.None,
            colorA = new Color(1f, 1f, 1f, 0f),
            colorB = new Color(1f, 1f, 1f, 1f),
            scale = new Vector2(8f, 8f),
            angle = 0f, contrast = 1f, softness = 0.08f, strength = 1f,
            blend = SDFPatternBlend.Mix,
            scroll = Vector2.zero, warp = 0f, octaves = 2, thickness = 0.4f, seed = 0
        };

        public void WriteTo(SDFPropertyWriter w)
        {
            if (type == SDFPatternType.None) return;

            w.KeywordSet(SDFShaderIDs.PatternKeywords, (int)type);
            w.Keyword(warp > 0f, SDFShaderIDs.KW_PatternWarp);

            w.Color(SDFShaderIDs.PatColorA, colorA);
            w.Color(SDFShaderIDs.PatColorB, colorB);
            w.Vector(SDFShaderIDs.PatScale, scale);
            w.Float(SDFShaderIDs.PatAngle, angle * Mathf.Deg2Rad);
            w.Float(SDFShaderIDs.PatContrast, Mathf.Max(0.001f, contrast));
            w.Float(SDFShaderIDs.PatSoftness, Mathf.Max(0.001f, softness));
            w.Float(SDFShaderIDs.PatStrength, strength);
            w.Float(SDFShaderIDs.PatBlend, (float)(int)blend);
            w.Vector(SDFShaderIDs.PatScroll, scroll);
            w.Float(SDFShaderIDs.PatWarp, warp);
            w.Float(SDFShaderIDs.PatOctaves, octaves);
            w.Float(SDFShaderIDs.PatThickness, Mathf.Max(0.001f, thickness));
            w.Float(SDFShaderIDs.PatSeed, seed);
        }
    }

    // =======================================================================
    // ANIMATION
    // =======================================================================
    /// <summary>
    /// One animation state. Packs into three float4s; the shader lerps between
    /// the idle and active channel using a per-vertex weight, so switching state
    /// never touches the material and never breaks a batch.
    /// </summary>
    [Serializable]
    public struct SDFAnimationChannel
    {
        [Tooltip("Master cycles per second for this channel.")]
        public float speed;
        [Tooltip("Uniform scale pulse, as a fraction of size.")]
        [Range(0f, 0.5f)] public float pulse;
        [Tooltip("Alpha breathe.")]
        [Range(0f, 1f)] public float breathe;
        [Tooltip("Star only. Turns per second.")]
        public float rotate;

        [Tooltip("Speed multiplier for the highlight drift.")]
        public float shimmerSpeed;
        [Tooltip("Extra highlight drift/breathe on top of the Highlights block.")]
        [Range(0f, 1f)] public float shimmer;
        [Tooltip("Vertical bob, as a fraction of half height.")]
        [Range(0f, 1f)] public float bob;
        [Tooltip("Hue rotation, turns per second.")]
        public float hue;

        [Tooltip("Scrolls the gradient and the outline gradient.")]
        public float flow;
        [Tooltip("Extra multiplier on the pattern scroll.")]
        public float patternSpeed;
        [Tooltip("Adds to the highlight intensity - a glow.")]
        public float glow;
        [Tooltip("Reserved for per-shape use.")]
        public float skew;

        public static SDFAnimationChannel Idle => new SDFAnimationChannel
        { speed = 0.5f, shimmerSpeed = 1f };

        public static SDFAnimationChannel Active => new SDFAnimationChannel
        { speed = 2f, pulse = 0.06f, shimmerSpeed = 2.5f, shimmer = 0.35f, glow = 0.25f };

        public Vector4 V0 => new Vector4(speed, pulse, breathe, rotate);
        public Vector4 V1 => new Vector4(shimmerSpeed, shimmer, bob, hue);
        public Vector4 V2 => new Vector4(flow, patternSpeed, glow, skew);

        public bool IsIdentity =>
            pulse == 0f && breathe == 0f && rotate == 0f && shimmer == 0f &&
            bob == 0f && hue == 0f && flow == 0f && patternSpeed == 0f &&
            glow == 0f && skew == 0f;
    }

    [Serializable]
    public struct SDFAnimationSettings
    {
        public bool enabled;
        public SDFAnimationChannel idle;
        public SDFAnimationChannel active;

        [Tooltip("Seconds to blend between idle and active. The blend is written into the mesh, not the material.")]
        public float blendDuration;

        [Tooltip("Gives every instance a different phase so a row of icons does not pulse in lockstep. Derived from the transform, so it is stable across runs.")]
        public bool randomizePhase;

        public static SDFAnimationSettings Default => new SDFAnimationSettings
        {
            enabled = false,
            idle = SDFAnimationChannel.Idle,
            active = SDFAnimationChannel.Active,
            blendDuration = 0.15f,
            randomizePhase = true
        };

        public bool HasAnyMotion => enabled && (!idle.IsIdentity || !active.IsIdentity);

        public void WriteTo(SDFPropertyWriter w)
        {
            if (!enabled) return;

            w.Keyword(SDFShaderIDs.KW_Anim);
            w.Vector(SDFShaderIDs.AnimIdle0, idle.V0);
            w.Vector(SDFShaderIDs.AnimIdle1, idle.V1);
            w.Vector(SDFShaderIDs.AnimIdle2, idle.V2);
            w.Vector(SDFShaderIDs.AnimActive0, active.V0);
            w.Vector(SDFShaderIDs.AnimActive1, active.V1);
            w.Vector(SDFShaderIDs.AnimActive2, active.V2);
        }
    }
}
