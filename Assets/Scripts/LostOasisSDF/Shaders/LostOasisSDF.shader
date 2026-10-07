// ---------------------------------------------------------------------------
// Lost Oasis SDF - uber shader for uGUI on URP (mobile first)
//
// One shader serves SDFRectangle, SDFStar and SDFTitleBar. Every effect sits
// behind a *local* shader_feature, so a material that only wants a flat
// rounded rect compiles down to roughly a rounded-box distance, one
// smoothstep and a colour, and pays nothing for bevel/shadow/pattern code.
// ---------------------------------------------------------------------------
Shader "Lost Oasis/SDF UI"
{
    Properties
    {
        [HideInInspector] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)

        // ---- global ----
        _Opacity        ("Opacity", Range(0,1)) = 1
        _AAWidth        ("Antialias Width (px)", Range(0.25, 4)) = 1
        _ShapeExpand    ("Shape Expand", Float) = 0

        // ---- handmade (wobble, stitch, print offset, tiled texture) ----
        _WobbleParams   ("Wobble (amp px, freq, boil fps, -)", Vector) = (2, 0.02, 0, 0)
        _StitchColor    ("Stitch Color", Color) = (1,1,1,0.9)
        _StitchParams   ("Stitch (width, inset, dash, gap)", Vector) = (3, 8, 10, 7)
        _PrintOffset    ("Print Offset (px)", Vector) = (2, -2, 0, 0)
        _TexParams      ("Texture (tile px, strength, -, -)", Vector) = (256, 1, 0, 0)

        // ---- fill ----
        [HDR] _FillColor ("Fill Color", Color) = (1,1,1,1)
        _FillInset      ("Fill Inset", Float) = 0
        _FillRound      ("Fill Corner Round", Vector) = (0,0,0,0)
        _FillChamfer    ("Fill Corner Chamfer", Vector) = (0,0,0,0)
        _FillStep       ("Fill Corner Step", Vector) = (0,0,0,0)
        _FillScoop      ("Fill Corner Scoop", Vector) = (0,0,0,0)

        // ---- rectangle ----
        _CornerRound    ("Corner Round", Vector) = (0,0,0,0)
        _CornerChamfer  ("Corner Chamfer", Vector) = (0,0,0,0)
        _CornerStep     ("Corner Step", Vector) = (0,0,0,0)
        _CornerScoop    ("Corner Scoop", Vector) = (0,0,0,0)
        _RectSkew       ("Skew (x,y)", Vector) = (0,0,0,0)
        _RectTaper      ("Taper (x,y)", Vector) = (0,0,0,0)

        // ---- star ----
        _StarPoints     ("Star Points", Range(3,24)) = 5
        _StarM          ("Star M", Range(2,24)) = 3
        _StarRotation   ("Star Rotation", Float) = 0
        _StarTipRound   ("Star Tip Round", Float) = 0
        _StarInnerRound ("Star Inner Round", Float) = 0
        _StarTwist      ("Star Twist", Float) = 0
        _StarJitter     ("Star Jitter", Range(0,1)) = 0
        _StarSeed       ("Star Seed", Float) = 0

        // ---- title bar / ribbon ----
        _ArcTop         ("Arc Top", Float) = 0
        _ArcBottom      ("Arc Bottom", Float) = 0
        _ArcSharpTop    ("Arc Sharpness Top", Range(0,1)) = 0.5
        _ArcSharpBottom ("Arc Sharpness Bottom", Range(0,1)) = 0.5
        _ArcBias        ("Arc Bias", Range(-1,1)) = 0
        _BodyRound      ("Body Round", Float) = 0
        _EdgeWidth      ("Edge Width", Float) = 0
        _EdgeHeight     ("Edge Height", Range(0,2)) = 1
        _EdgeOffset     ("Edge Offset", Float) = 0
        _EdgeArc        ("Edge Arc", Float) = 0
        _EdgeArcSharp   ("Edge Arc Sharpness", Range(0,1)) = 0
        _EdgeRound      ("Edge Round", Float) = 0
        _EdgeSlant      ("Edge Slant", Float) = 0
        _FoldSize       ("Fold Size", Float) = 0
        _PartTint       ("Part Tint", Color) = (0.75,0.75,0.75,1)
        _PartDarken     ("Part Darken", Range(0,1)) = 0

        // ---- gradation ----
        [HDR] _GradColorA ("Gradient A", Color) = (1,1,1,1)
        [HDR] _GradColorB ("Gradient B", Color) = (0.6,0.6,0.6,1)
        [HDR] _GradColorMid ("Gradient Mid", Color) = (0.8,0.8,0.8,1)
        _GradMidPoint   ("Gradient Mid Point", Range(0,1)) = 0.5
        _GradMode       ("Gradient Mode", Float) = 1
        _GradAngle      ("Gradient Angle", Float) = 1.5708
        _GradOffset     ("Gradient Offset", Float) = 0
        _GradScale      ("Gradient Scale", Float) = 1
        _GradPower      ("Gradient Power", Float) = 1
        _GradDither     ("Gradient Dither", Range(0,1)) = 1

        // ---- outline ----
        [HDR] _OutlineColor  ("Outline Color", Color) = (0,0,0,1)
        [HDR] _OutlineColor2 ("Outline Color 2", Color) = (0,0,0,1)
        _OutlineWidth   ("Outline Width", Float) = 0
        _OutlineAlign   ("Outline Align", Float) = 2
        _OutlineSoftness("Outline Softness", Float) = 0
        _OutlineGradient("Outline Gradient", Range(0,1)) = 0

        // ---- bevel ----
        _BevelWidth     ("Bevel Width", Float) = 8
        _BevelStrength  ("Bevel Strength", Float) = 1
        _BevelProfile   ("Bevel Profile", Float) = 0
        _BevelInvert    ("Bevel Invert", Range(0,1)) = 0
        _BevelLightAngle("Bevel Light Angle", Float) = 1.5708
        _BevelLightElev ("Bevel Light Elevation", Float) = 0.7854
        [HDR] _BevelHighlightColor ("Bevel Highlight", Color) = (1,1,1,1)
        [HDR] _BevelShadowColor    ("Bevel Shadow", Color) = (0.25,0.25,0.3,1)
        _BevelSpecPower ("Bevel Spec Power", Float) = 32
        _BevelSpecIntensity ("Bevel Spec Intensity", Float) = 0
        _BevelOpacity   ("Bevel Opacity", Range(0,1)) = 1

        // ---- shadow ----
        _ShadowColor    ("Shadow Color", Color) = (0,0,0,0.5)
        _ShadowOffset   ("Shadow Offset", Vector) = (0,-4,0,0)
        _ShadowBlur     ("Shadow Blur", Float) = 6
        _ShadowSpread   ("Shadow Spread", Float) = 0
        _InnerShadowColor ("Inner Shadow Color", Color) = (0,0,0,0.5)
        _InnerShadowOffset("Inner Shadow Offset", Vector) = (0,-3,0,0)
        _InnerShadowBlur  ("Inner Shadow Blur", Float) = 5
        _InnerShadowSpread("Inner Shadow Spread", Float) = 0

        // ---- specular highlights ----
        _HLAmount       ("Highlight Amount", Range(0,4)) = 2
        _HLSize         ("Highlight Size", Range(0,2)) = 0.3
        _HLSpread       ("Highlight Spread", Range(0,1.5)) = 0.5
        _HLSoftness     ("Highlight Softness", Range(0.001,1)) = 0.25
        _HLIntensity    ("Highlight Intensity", Float) = 0.5
        [HDR] _HLTint   ("Highlight Tint", Color) = (1,1,1,1)
        _HLSeed         ("Highlight Seed", Float) = 3
        _HLRotJitter    ("Highlight Rotation Jitter", Range(0,1)) = 1
        _HLAspect       ("Highlight Aspect", Range(0.05,6)) = 2
        _HLRect         ("Highlight Rect (cx,cy,hw,hh)", Vector) = (0,0.45,0.7,0.15)
        _HLRectRot      ("Highlight Rect Rotation", Float) = 0
        _HLRectRound    ("Highlight Rect Round", Range(0,1)) = 0.12
        _HLAnimSpeed    ("Highlight Anim Speed", Float) = 1
        _HLAnimAmp      ("Highlight Anim Amount", Range(0,1)) = 0

        // ---- pattern ----
        [HDR] _PatColorA ("Pattern Color A", Color) = (1,1,1,0)
        [HDR] _PatColorB ("Pattern Color B", Color) = (1,1,1,1)
        _PatScale       ("Pattern Scale", Vector) = (8,8,0,0)
        _PatAngle       ("Pattern Angle", Float) = 0
        _PatContrast    ("Pattern Contrast", Float) = 1
        _PatSoftness    ("Pattern Softness", Range(0.001,1)) = 0.1
        _PatStrength    ("Pattern Strength", Range(0,1)) = 1
        _PatBlend       ("Pattern Blend", Float) = 0
        _PatScroll      ("Pattern Scroll", Vector) = (0,0,0,0)
        _PatWarp        ("Pattern Warp", Float) = 0
        _PatOctaves     ("Pattern Octaves", Range(1,3)) = 2
        _PatThickness   ("Pattern Thickness", Range(0.001,1)) = 0.4
        _PatSeed        ("Pattern Seed", Float) = 0

        // ---- animation (packed) ----
        // 0: (speed, pulseAmp, breatheAmp, rotSpeed)
        // 1: (shimmerSpeed, shimmerAmp, bobAmp, hueSpeed)
        // 2: (outlineFlow, patternScrollMul, glowAmp, skewAmp)
        _AnimIdle0      ("Anim Idle 0", Vector) = (1,0,0,0)
        _AnimIdle1      ("Anim Idle 1", Vector) = (1,0,0,0)
        _AnimIdle2      ("Anim Idle 2", Vector) = (0,0,0,0)
        _AnimActive0    ("Anim Active 0", Vector) = (1,0,0,0)
        _AnimActive1    ("Anim Active 1", Vector) = (1,0,0,0)
        _AnimActive2    ("Anim Active 2", Vector) = (0,0,0,0)

        // ---- uGUI plumbing ----
        _StencilComp    ("Stencil Comparison", Float) = 8
        _Stencil        ("Stencil ID", Float) = 0
        _StencilOp      ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask  ("Stencil Read Mask", Float) = 255
        _ColorMask      ("Color Mask", Float) = 15
        _ClipRect       ("Clip Rect", Vector) = (-32767,-32767,32767,32767)
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"             = "Transparent"
            "IgnoreProjector"   = "True"
            "RenderType"        = "Transparent"
            "PreviewType"       = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref         [_Stencil]
            Comp        [_StencilComp]
            Pass        [_StencilOp]
            ReadMask    [_StencilReadMask]
            WriteMask   [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "LOSTOASIS_SDF_UI"

            HLSLPROGRAM
            #pragma vertex   LOVert
            #pragma fragment LOFrag
            #pragma target   3.0

            // Mobile: half precision wherever it is safe. Distances stay float
            // because they are in pixels and can be large.
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            // Rectangle is the no-keyword state, so a plain rounded rect adds no variant.
            #pragma shader_feature_local_fragment _ _SHAPE_STAR _SHAPE_TITLEBAR
            #pragma shader_feature_local_fragment _ _RIB_CLASSIC _RIB_FOLDED _RIB_PENNANT _RIB_CHEVRON _RIB_SCROLL

            #pragma shader_feature_local_fragment _ _CORNER_ROUND_ON
            #pragma shader_feature_local_fragment _ _CORNER_CHAMFER_ON
            #pragma shader_feature_local_fragment _ _CORNER_STEP_ON
            #pragma shader_feature_local_fragment _ _CORNER_SCOOP_ON
            #pragma shader_feature_local_fragment _ _RECT_SKEW_ON

            #pragma shader_feature_local_fragment _ _STAR_TWIST_ON
            #pragma shader_feature_local_fragment _ _STAR_JITTER_ON

            #pragma shader_feature_local_fragment _ _FIELD_NORMALIZE
            #pragma shader_feature_local_fragment _ _FILLSHAPE_INDEPENDENT
            #pragma shader_feature_local_fragment _ _GRADIENT_ON
            #pragma shader_feature_local_fragment _ _GRADIENT_TRICOLOR
            #pragma shader_feature_local_fragment _ _OUTLINE_ON
            #pragma shader_feature_local_fragment _ _BEVEL_ON
            #pragma shader_feature_local_fragment _ _SHADOW_ON
            #pragma shader_feature_local_fragment _ _SHADOW_EXACT
            #pragma shader_feature_local_fragment _ _INNERSHADOW_ON
            #pragma shader_feature_local_fragment _ _PART_TINT_ON

            #pragma shader_feature_local_fragment _ _HL_OVALS _HL_RECT _HL_BOTH

            #pragma shader_feature_local_fragment _ _PATTERN_NOISE _PATTERN_STRIPES _PATTERN_DOTS _PATTERN_CHECKER _PATTERN_GRID _PATTERN_RAYS _PATTERN_RINGS _PATTERN_SPARKLE _PATTERN_GINGHAM
            #pragma shader_feature_local_fragment _ _PATTERN_WARP_ON
            #pragma shader_feature_local_fragment _ _PATTERN_ON_OUTLINE

            #pragma shader_feature_local _ _ANIM_ON
            #pragma shader_feature_local_fragment _ _TEXTURE_ON
            #pragma shader_feature_local_fragment _ _TEXTURE_TILED

            // Handmade look: a hand-cut edge (optionally "boiling"), a running stitch inset
            // from the edge, and an outline printed slightly off register.
            #pragma shader_feature_local_fragment _ _EDGE_WOBBLE
            #pragma shader_feature_local_fragment _ _STITCH_ON
            #pragma shader_feature_local_fragment _ _PRINT_OFFSET

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // roll-up defines so the includes can test "is anything on"
            #if defined(_PATTERN_NOISE) || defined(_PATTERN_STRIPES) || defined(_PATTERN_DOTS) || \
                defined(_PATTERN_CHECKER) || defined(_PATTERN_GRID) || defined(_PATTERN_RAYS) || \
                defined(_PATTERN_RINGS) || defined(_PATTERN_SPARKLE) || defined(_PATTERN_GINGHAM)
                #define _PATTERN_ANY 1
            #endif

            #if defined(_HL_OVALS) || defined(_HL_RECT) || defined(_HL_BOTH)
                #define _HIGHLIGHT_ANY 1
            #endif

            #if defined(_BEVEL_ON) || defined(_SHADOW_ON) || defined(_INNERSHADOW_ON)
                #define _NEEDS_GRADIENT_VEC 1
            #endif

            #include "Includes/SDFCommon.hlsl"
            #include "Includes/SDFShapes.hlsl"
            #include "Includes/SDFEffects.hlsl"
            #include "Includes/SDFPatterns.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float  _Opacity, _AAWidth, _ShapeExpand;

                float4 _FillColor;
                float  _FillInset;
                float4 _FillRound, _FillChamfer, _FillStep, _FillScoop;

                float4 _CornerRound, _CornerChamfer, _CornerStep, _CornerScoop;
                float4 _RectSkew, _RectTaper;

                float  _StarPoints, _StarM, _StarRotation, _StarTipRound;
                float  _StarInnerRound, _StarTwist, _StarJitter, _StarSeed;

                float  _ArcTop, _ArcBottom, _ArcSharpTop, _ArcSharpBottom, _ArcBias, _BodyRound;
                float  _EdgeWidth, _EdgeHeight, _EdgeOffset, _EdgeArc, _EdgeArcSharp;
                float  _EdgeRound, _EdgeSlant, _FoldSize;
                float4 _PartTint;
                float  _PartDarken;

                float4 _GradColorA, _GradColorB, _GradColorMid;
                float  _GradMidPoint, _GradMode, _GradAngle, _GradOffset, _GradScale, _GradPower, _GradDither;

                float4 _OutlineColor, _OutlineColor2;
                float  _OutlineWidth, _OutlineAlign, _OutlineSoftness, _OutlineGradient;

                float  _BevelWidth, _BevelStrength, _BevelProfile, _BevelInvert;
                float  _BevelLightAngle, _BevelLightElev;
                float4 _BevelHighlightColor, _BevelShadowColor;
                float  _BevelSpecPower, _BevelSpecIntensity, _BevelOpacity;

                float4 _ShadowColor;   float4 _ShadowOffset;
                float  _ShadowBlur, _ShadowSpread;
                float4 _InnerShadowColor; float4 _InnerShadowOffset;
                float  _InnerShadowBlur, _InnerShadowSpread;

                float  _HLAmount, _HLSize, _HLSpread, _HLSoftness, _HLIntensity;
                float4 _HLTint;
                float  _HLSeed, _HLRotJitter, _HLAspect;
                float4 _HLRect;
                float  _HLRectRot, _HLRectRound, _HLAnimSpeed, _HLAnimAmp;

                float4 _PatColorA, _PatColorB;
                float4 _PatScale, _PatScroll;
                float  _PatAngle, _PatContrast, _PatSoftness, _PatStrength, _PatBlend;
                float  _PatWarp, _PatOctaves, _PatThickness, _PatSeed;

                float4 _AnimIdle0, _AnimIdle1, _AnimIdle2;
                float4 _AnimActive0, _AnimActive1, _AnimActive2;

                float4 _ClipRect;

                float4 _WobbleParams, _StitchColor, _StitchParams, _PrintOffset, _TexParams;
            CBUFFER_END

            // Global, set by the game's quality service: 1 holds every wobble still (no boil).
            float _FB_EdgeStill;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uvLocal    : TEXCOORD0;   // local pixel position, centred
                float4 uvHalf     : TEXCOORD1;   // xy: half size in the same units, z: per-graphic seed
                float2 uvAnim     : TEXCOORD2;   // x: phase offset, y: active 0..1
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 p          : TEXCOORD0;
                float2 halfSize   : TEXCOORD1;
                float2 anim       : TEXCOORD2;
                float4 worldPos   : TEXCOORD3;
                float  seed       : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings LOVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.worldPos   = IN.positionOS;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color      = IN.color;
                OUT.p          = IN.uvLocal;
                OUT.halfSize   = max(IN.uvHalf.xy, 1e-3);
                OUT.seed       = IN.uvHalf.z;
                OUT.anim       = IN.uvAnim;
                return OUT;
            }

            // ---------------------------------------------------------------
            // Shape dispatch. Only one branch survives preprocessing, so the
            // unused parameters are dead-stripped by the compiler.
            //   rect : r0=round r1=chamfer r2=step r3=scoop
            //   star : ea=tip round  eb=inner round
            //   bar  : ea=body round eb=edge round
            // ---------------------------------------------------------------
            float LOEvalShape(float2 pp, float2 hs,
                              float4 r0, float4 r1, float4 r2, float4 r3,
                              float ea, float eb, float starRot,
                              out float partMask)
            {
                partMask = 0.0;

            #if defined(_SHAPE_STAR)
                LOStarParams S;
                S.halfSize   = hs;
                S.points     = _StarPoints;
                S.m          = _StarM;
                S.rotation   = starRot;
                S.tipRound   = ea;
                S.innerRound = eb;
                S.twist      = _StarTwist;
                S.jitter     = _StarJitter;
                S.seed       = _StarSeed;
                return lo_sd_star(pp, S);

            #elif defined(_SHAPE_TITLEBAR)
                LORibbonParams B;
                B.halfSize       = hs;
                B.arcTop         = _ArcTop;
                B.arcBottom      = _ArcBottom;
                B.arcSharpTop    = _ArcSharpTop;
                B.arcSharpBottom = _ArcSharpBottom;
                B.arcBias        = _ArcBias;
                B.bodyRound      = ea;
                B.edgeWidth      = _EdgeWidth;
                B.edgeHeight     = _EdgeHeight;
                B.edgeOffset     = _EdgeOffset;
                B.edgeArc        = _EdgeArc;
                B.edgeArcSharp   = _EdgeArcSharp;
                B.edgeRound      = eb;
                B.edgeSlant      = _EdgeSlant;
                B.foldSize       = _FoldSize;
                return lo_sd_titlebar(pp, B, partMask);

            #else   // Rectangle (no shape keyword)
                LORectParams R;
                R.halfSize = hs;
                R.round    = r0;
                R.chamfer  = r1;
                R.stepCut  = r2;
                R.scoop    = r3;
                R.skew     = _RectSkew.xy;
                R.taper    = _RectTaper.xy;
                return lo_sd_rect(pp, R);
            #endif
            }

            // Hand-cut edge: two octaves of value noise added to the distance field. The
            // per-graphic seed keeps neighbours different; "boil" re-seeds it a few times
            // a second, the old Squigglevision trick.
            float LOWobble(float2 pp, float seed)
            {
            #if defined(_EDGE_WOBBLE)
                float fps  = _WobbleParams.z * (1.0 - _FB_EdgeStill);
                float tick = fps > 0.0 ? floor(_Time.y * fps) : 0.0;
                float2 q   = pp * _WobbleParams.y + float2(seed * 17.13 + tick * 3.71, seed * 9.37 + tick * 1.93);
                float  n   = (lo_vnoise(q) - 0.5) * 2.0 + (lo_vnoise(q * 2.7 + 5.3) - 0.5) * 0.6;
                return n * _WobbleParams.x;
            #else
                return 0.0;
            #endif
            }

            // Running stitch inset from the edge, laid along the rounded-rect path: straight runs
            // on the sides, arcs around the corners (a circle is all arc). Each run holds a whole
            // number of stitches centred on it, and every stitch is a capsule, so the ends are
            // round like real thread.
            float LOStitch(float2 pp, float2 hs, float d, float fw)
            {
                float width = _StitchParams.x, inset = _StitchParams.y;
                float dash  = max(_StitchParams.z, 1.0), gap = max(_StitchParams.w, 0.0);
                float period = dash + gap;
                float R  = min(max(max(_CornerRound.x, _CornerRound.y), max(_CornerRound.z, _CornerRound.w)), min(hs.x, hs.y));
                float2 a = max(hs - R, 0.0);
                float2 ap = abs(pp);
                float u;
                if (ap.x > a.x && ap.y > a.y)
                {
                    float rr  = max(R - inset, 0.5);
                    float ang = atan2(ap.y - a.y, ap.x - a.x);        // 0..pi/2 around this corner
                    float Lq  = rr * 1.5707963;
                    float n   = max(1.0, floor(Lq / period + 0.5));
                    float per = Lq / n;
                    u = frac(ang * rr / per) * per - per * 0.5;
                    period = per;
                }
                else
                {
                    float2 edge = hs - ap;
                    bool   vertical = edge.x < edge.y;               // nearest side is left/right
                    float  along = vertical ? pp.y : pp.x;
                    float  len   = max(vertical ? a.y : a.x, 0.5);
                    float  n     = max(1.0, floor((2.0 * len) / period + 0.5));
                    float  per   = (2.0 * len) / n;
                    u = frac((along + len) / per) * per - per * 0.5;
                    period = per;
                }
                float L  = min(dash * period / max(dash + gap, 1e-3), period);
                float v  = d + inset;                                      // across the thread
                float sd = length(float2(max(abs(u) - (L - width) * 0.5, 0.0), v)) - width * 0.5;
                return lo_cov(sd, fw);
            }

            half4 LOFrag(Varyings IN) : SV_Target
            {
                float2 p    = IN.p;
                float2 hs   = IN.halfSize;
                float  alphaMul = _Opacity;

                // -----------------------------------------------------------
                // Animation. Entirely GPU driven: the CPU only ever writes the
                // per-instance phase and the 0..1 active blend into the mesh,
                // so an idle animation costs zero CPU and never breaks batching.
                // -----------------------------------------------------------
                float4 A0 = _AnimIdle0, A1 = _AnimIdle1, A2 = _AnimIdle2;
                float  animT = 0.0;
                float  animSin = 0.0;

            #if defined(_ANIM_ON)
                {
                    float act = saturate(IN.anim.y);
                    A0 = lerp(_AnimIdle0, _AnimActive0, act);
                    A1 = lerp(_AnimIdle1, _AnimActive1, act);
                    A2 = lerp(_AnimIdle2, _AnimActive2, act);

                    animT   = _Time.y * A0.x + IN.anim.x;
                    animSin = sin(animT * LO_TAU);

                    // pulse (uniform scale about the centre)
                    p /= max(1.0 + animSin * A0.y, 0.05);
                    // bob
                    p.y -= sin(animT * LO_TAU * 0.7) * A1.z * hs.y;
                    // breathe (alpha)
                    alphaMul *= saturate(1.0 + animSin * A0.z);
                }
            #endif

                float starRot = _StarRotation;
            #if defined(_ANIM_ON) && defined(_SHAPE_STAR)
                starRot += _Time.y * A0.w * LO_TAU;
            #endif

                float2 uvN = p / hs;

                // -----------------------------------------------------------
                // Silhouette field
                // -----------------------------------------------------------
                float partMask;
            #if defined(_SHAPE_STAR)
                float eaOuter = _StarTipRound,  ebOuter = _StarInnerRound;
                float eaFill  = _FillRound.x,   ebFill  = _FillRound.y;
            #elif defined(_SHAPE_TITLEBAR)
                float eaOuter = _BodyRound,     ebOuter = _EdgeRound;
                float eaFill  = _FillRound.x,   ebFill  = _FillRound.y;
            #else
                float eaOuter = 0.0, ebOuter = 0.0, eaFill = 0.0, ebFill = 0.0;
            #endif

                float d = LOEvalShape(p, hs,
                                      _CornerRound, _CornerChamfer, _CornerStep, _CornerScoop,
                                      eaOuter, ebOuter, starRot, partMask);

            #if defined(_FIELD_NORMALIZE)
                d = lo_normalize_field(p, d);
            #endif
                d -= _ShapeExpand;
                float wob = LOWobble(p, IN.seed);
                d += wob;

                float fw = lo_fwidth(d) * _AAWidth;

                // -----------------------------------------------------------
                // Fill field. Two modes:
                //   offset      - dFill = d + inset      (1 add, exact, and the
                //                 corner radius shrinks naturally with inset)
                //   independent - a second shape evaluation with its own corner
                //                 set, so the inner fill can be round while the
                //                 outer silhouette is chamfered, etc.
                // -----------------------------------------------------------
            #if defined(_FILLSHAPE_INDEPENDENT)
                float pmF;
                float dFill = LOEvalShape(p, max(hs - _FillInset, 1e-3),
                                          _FillRound, _FillChamfer, _FillStep, _FillScoop,
                                          eaFill, ebFill, starRot, pmF);
                #if defined(_FIELD_NORMALIZE)
                    dFill = lo_normalize_field(p, dFill);
                #endif
                dFill += wob;
            #else
                float dFill = d + _FillInset;
            #endif

                // -----------------------------------------------------------
                // Local-space gradient (needed by bevel / cheap shadow)
                // -----------------------------------------------------------
            #if defined(_NEEDS_GRADIENT_VEC)
                float2 gradL = lo_local_gradient(p, d);
            #else
                float2 gradL = float2(0, 1);
            #endif

                // -----------------------------------------------------------
                // Base colour
                // -----------------------------------------------------------
                float4 col = _FillColor;

            #if defined(_GRADIENT_ON)
                {
                    LOGradientParams G;
                    G.colorA   = _GradColorA;
                    G.colorB   = _GradColorB;
                    G.colorMid = _GradColorMid;
                    G.useMid   = 1.0;
                    G.mode     = _GradMode;
                    G.angle    = _GradAngle;
                    G.offset   = _GradOffset - A2.x * animT;   // "flow" animation
                    G.scale    = _GradScale;
                    G.midPoint = _GradMidPoint;
                    G.dither   = _GradDither;
                    G.power    = _GradPower;

                    float gt = lo_gradient_t(uvN, dFill, hs, G);
                    float4 gc = lo_gradient_eval(gt, G);
                    col *= gc;

                    #if !defined(SHADER_API_GLES)
                    if (_GradDither > 0.0)
                        col.rgb += lo_dither(IN.positionCS.xy) * (1.0 / 255.0) * _GradDither * 2.0;
                    #endif
                }
            #endif

            #if defined(_TEXTURE_ON)
                #if defined(_TEXTURE_TILED)
                    // Tiled in pixel space (paper grain, felt, kraft): the grain keeps its size on
                    // every widget instead of stretching. Offset by the seed so neighbours differ.
                    {
                        float2 tuv = (p + IN.seed * float2(37.1, 19.7)) / max(_TexParams.x, 1.0);
                        float4 tx  = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, tuv);
                        col.rgb *= lerp(float3(1.0, 1.0, 1.0), tx.rgb, _TexParams.y);
                    }
                #else
                    col *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvN * 0.5 + 0.5);
                #endif
            #endif

                // -----------------------------------------------------------
                // Procedural pattern
                // -----------------------------------------------------------
                LOPatternParams T;
                T.colorA    = _PatColorA;
                T.colorB    = _PatColorB;
                T.scale     = _PatScale.xy;
                T.angle     = _PatAngle;
                T.contrast  = _PatContrast;
                T.softness  = _PatSoftness;
                T.strength  = _PatStrength;
                T.blendMode = _PatBlend;
                T.scroll    = _PatScroll.xy * (1.0 + A2.y);
                T.warp      = _PatWarp;
                T.octaves   = _PatOctaves;
                T.thickness = _PatThickness;
                T.time      = _Time.y;
                T.seed      = _PatSeed;
                T.px        = p;

            #if defined(_PATTERN_ANY)
                col = lo_pattern_apply(col, uvN, T);
            #endif

                // -----------------------------------------------------------
                // Ribbon part tint (tails / folds / rolls)
                // -----------------------------------------------------------
            #if defined(_PART_TINT_ON)
                col.rgb = lerp(col.rgb, col.rgb * _PartTint.rgb, partMask * _PartDarken);
            #endif

                // -----------------------------------------------------------
                // Bevel
                // -----------------------------------------------------------
            #if defined(_BEVEL_ON)
                {
                    LOBevelParams B;
                    B.width         = _BevelWidth;
                    B.strength      = _BevelStrength;
                    B.profile       = _BevelProfile;
                    B.invert        = _BevelInvert;
                    B.lightAngle    = _BevelLightAngle;
                    B.lightElev     = _BevelLightElev;
                    B.highlightCol  = _BevelHighlightColor;
                    B.shadowCol     = _BevelShadowColor;
                    B.specPower     = _BevelSpecPower;
                    B.specIntensity = _BevelSpecIntensity;

                    float bm;
                    float3 light = lo_bevel_shade(dFill, gradL, B, bm);
                    col.rgb = lerp(col.rgb, col.rgb * light * 2.0, bm * _BevelOpacity);
                }
            #endif

                // -----------------------------------------------------------
                // Specular highlights
                // -----------------------------------------------------------
            #if defined(_HIGHLIGHT_ANY)
                {
                    LOHighlightParams H;
                    H.amount    = _HLAmount;
                    H.size      = _HLSize;
                    H.spread    = _HLSpread;
                    H.softness  = _HLSoftness;
                    H.intensity = _HLIntensity + A2.z;
                    H.tint      = _HLTint;
                    H.seed      = _HLSeed;
                    H.rotJitter = _HLRotJitter;
                    H.aspect    = _HLAspect;
                    H.rectRect  = _HLRect;
                    H.rectRot   = _HLRectRot;
                    H.rectRound = _HLRectRound;
                    H.animSpeed = _HLAnimSpeed * max(A1.x, 1e-4);
                    H.animAmp   = _HLAnimAmp + A1.y;
                    H.time      = _Time.y;

                    float hm = lo_highlight_mask(uvN, H);
                    col.rgb += _HLTint.rgb * hm * _HLTint.a;
                }
            #endif

                // -----------------------------------------------------------
                // Coverage + straight-alpha compositing.
                //   fill    is the bottom layer
                //   outline is composited over it
                // -----------------------------------------------------------
                float fillA = lo_cov(dFill, fw);

                float3 rgb = col.rgb;
                float  a   = col.a * fillA;

                // Inner shadow sits on the fill, before the outline goes over it.
            #if defined(_INNERSHADOW_ON)
                {
                    float dIn = lo_shadow_field_approx(dFill, gradL, _InnerShadowOffset.xy);
                    float im  = 1.0 - lo_cov_soft(-(dIn + _InnerShadowSpread), fw, _InnerShadowBlur);
                    im = saturate(im) * fillA * _InnerShadowColor.a;
                    rgb = lerp(rgb, _InnerShadowColor.rgb, im);
                }
            #endif

            #if defined(_STITCH_ON)
                {
                    // thread over the fill, straight-alpha 'over': it also shows on a transparent fill
                    float sm = LOStitch(p, hs, dFill, fw) * _StitchColor.a * fillA;
                    float aS = sm + a * (1.0 - sm);
                    rgb = (_StitchColor.rgb * sm + rgb * a * (1.0 - sm)) / max(aS, LO_EPS);
                    a   = aS;
                }
            #endif

            #if defined(_OUTLINE_ON)
                {
                #if defined(_PRINT_OFFSET)
                    // Off-register print: the ink line is evaluated a few pixels away from the fill.
                    float pmO;
                    float dO = LOEvalShape(p - _PrintOffset.xy, hs,
                                           _CornerRound, _CornerChamfer, _CornerStep, _CornerScoop,
                                           eaOuter, ebOuter, starRot, pmO);
                    #if defined(_FIELD_NORMALIZE)
                        dO = lo_normalize_field(p - _PrintOffset.xy, dO);
                    #endif
                    dO = dO - _ShapeExpand + wob;
                #else
                    float dO = d;
                #endif
                    float om = lo_outline_mask(dO, _OutlineWidth, _OutlineAlign, _OutlineSoftness, fw);

                    float4 oc = _OutlineColor;
                    if (_OutlineGradient > 0.0)
                    {
                        float ot = uvN.y * 0.5 + 0.5 + A2.x * animT;
                        oc = lerp(_OutlineColor, _OutlineColor2, frac(ot));
                    }
                    #if defined(_PATTERN_ON_OUTLINE) && defined(_PATTERN_ANY)
                        oc = lo_pattern_apply(oc, uvN, T);
                    #endif

                    float ao = saturate(oc.a * om);
                    float aT = ao + a * (1.0 - ao);
                    rgb = (oc.rgb * ao + rgb * a * (1.0 - ao)) / max(aT, LO_EPS);
                    a   = aT;
                }
            #endif

                float  finalA   = a * alphaMul * IN.color.a;
                float3 finalRGB = rgb * IN.color.rgb;

            #if defined(_ANIM_ON)
                if (abs(A1.w) > 1e-5)
                    finalRGB = lo_hue_shift(finalRGB, frac(_Time.y * A1.w));
            #endif

                // -----------------------------------------------------------
                // Drop shadow, composited underneath
                // -----------------------------------------------------------
            #if defined(_SHADOW_ON)
                {
                    #if defined(_SHADOW_EXACT)
                        float pmS;
                        float dS = LOEvalShape(p - _ShadowOffset.xy, hs,
                                               _CornerRound, _CornerChamfer, _CornerStep, _CornerScoop,
                                               eaOuter, ebOuter, starRot, pmS);
                        #if defined(_FIELD_NORMALIZE)
                            dS = lo_normalize_field(p, dS);
                        #endif
                        dS -= _ShapeExpand;
                    #else
                        float dS = lo_shadow_field_approx(d, gradL, _ShadowOffset.xy);
                    #endif

                    float sa = lo_cov_soft(dS - _ShadowSpread, fw, _ShadowBlur) * _ShadowColor.a * alphaMul * IN.color.a;

                    float outA = finalA + sa * (1.0 - finalA);
                    finalRGB = (finalRGB * finalA + _ShadowColor.rgb * sa * (1.0 - finalA)) / max(outA, LO_EPS);
                    finalA = outA;
                }
            #endif

                // -----------------------------------------------------------
                // uGUI clipping
                // -----------------------------------------------------------
            #if defined(UNITY_UI_CLIP_RECT)
                finalA *= lo_clip_rect(IN.worldPos.xy, _ClipRect);
            #endif

            #if defined(UNITY_UI_ALPHACLIP)
                clip(finalA - 0.001);
            #endif

                return half4(finalRGB, finalA);
            }
            ENDHLSL
        }
    }

    CustomEditor "LostOasis.SDF.Editor.SDFShaderGUI"
    Fallback Off
}
