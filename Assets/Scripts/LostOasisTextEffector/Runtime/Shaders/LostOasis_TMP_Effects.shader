// LostOasis.TextEffector — LostOasis_TMP_Effects.shader
//
// A hand-written SDF text shader for TextMeshPro on URP. Everything is behind a
// shader_feature_local toggle, so a material that only uses Outline compiles down to
// roughly the cost of TMP's own mobile shader. Turn on only what you need.
//
// Works with: TextMeshProUGUI (Canvas) and TextMeshPro (world space), Unity 6 + URP.
// Assign it to a TMP font material, or let the Text Effector "Style" section drive it.

Shader "Lost Oasis/TMP/SDF Effects"
{
    Properties
    {
        [HideInInspector] _MainTex ("Font Atlas", 2D) = "white" {}

        [Header(Face)]
        [HDR] _FaceColor        ("Face Color", Color) = (1,1,1,1)
        _FaceDilate             ("Face Dilate", Range(-0.4, 0.4)) = 0
        _FaceSoftness           ("Face Softness", Range(0, 0.5)) = 0

        [Toggle(_FACETEX_ON)] _FaceTexOn ("Enable Face Texture", Float) = 0
        _FaceTex                ("Face Texture", 2D) = "white" {}
        _FaceTexParams          ("Face Tex (ScrollX, ScrollY, Power, Blend)", Vector) = (0,0,1,1)

        [Toggle(_GRADIENT_ON)] _GradientOn ("Enable Gradient", Float) = 0
        [HDR] _GradTopColor     ("Gradient Top", Color) = (1,1,1,1)
        [HDR] _GradBottomColor  ("Gradient Bottom", Color) = (0.55,0.6,0.85,1)
        _GradientParams         ("Gradient (Angle, Tiling, Offset, Unused)", Vector) = (90,1,0,0)

        [Header(Outline)]
        [Toggle(_OUTLINE_ON)] _OutlineOn ("Enable Outline", Float) = 0
        [HDR] _OutlineColor     ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth           ("Outline Width", Range(0, 0.5)) = 0.15
        _OutlineSoftness        ("Outline Softness", Range(0, 0.5)) = 0
        [HDR] _OutlineColor2    ("Outline Color 2 (inner)", Color) = (0,0,0,1)
        _OutlineGradient        ("Outline Inner/Outer Blend", Range(0,1)) = 0

        [Toggle(_OUTLINE2_ON)] _Outline2On ("Enable Second Outline", Float) = 0
        [HDR] _Outline2Color    ("Second Outline Color", Color) = (1,1,1,1)
        _Outline2Width          ("Second Outline Width", Range(0, 0.5)) = 0.08
        _Outline2Gap            ("Second Outline Gap", Range(0, 0.5)) = 0.02

        [Header(Bevel)]
        [Toggle(_BEVEL_ON)] _BevelOn ("Enable Bevel", Float) = 0
        _BevelAmount            ("Bevel Amount", Range(0, 1)) = 0.5
        _BevelWidth             ("Bevel Width", Range(0.001, 0.5)) = 0.12
        _BevelRoundness         ("Bevel Roundness", Range(0.05, 4)) = 1
        _BevelOffset            ("Bevel Offset", Range(-0.5, 0.5)) = 0
        _BevelClamp             ("Bevel Clamp", Range(0, 1)) = 1

        [Header(Lighting)]
        [Toggle(_CEL_ON)] _CelOn ("Enable Cel Shading", Float) = 0
        _CelBands               ("Cel Bands", Range(2, 12)) = 3
        _CelSharpness           ("Cel Sharpness", Range(0, 1)) = 0.9
        _CelWrap                ("Cel Wrap", Range(0, 1)) = 0.25
        [HDR] _CelLightColor    ("Cel Light Color", Color) = (1,1,1,1)
        [HDR] _CelShadowColor   ("Cel Shadow Color", Color) = (0.30,0.34,0.55,1)
        _CelStrength            ("Cel Strength", Range(0,1)) = 1

        [Toggle(_SPECULAR_ON)] _SpecularOn ("Enable Specular Lights", Float) = 0
        [HDR] _Light0Color      ("Light 0 Color", Color) = (1,1,1,1)
        _Light0Params           ("Light 0 (Azimuth, Elevation, Power, Intensity)", Vector) = (120, 45, 24, 1)
        [HDR] _Light1Color      ("Light 1 Color", Color) = (0.45,0.75,1,1)
        _Light1Params           ("Light 1 (Azimuth, Elevation, Power, Intensity)", Vector) = (-40, 30, 40, 0.7)
        [HDR] _Light2Color      ("Light 2 Color", Color) = (1,0.6,0.35,1)
        _Light2Params           ("Light 2 (Azimuth, Elevation, Power, Intensity)", Vector) = (200, 15, 12, 0.35)
        _DiffuseWrap            ("Diffuse Contribution", Range(0,1)) = 0.35

        [Toggle(_RIM_ON)] _RimOn ("Enable Rim", Float) = 0
        [HDR] _RimColor         ("Rim Color", Color) = (0.6,0.85,1,1)
        _RimPower               ("Rim Power", Range(0.2, 12)) = 3
        _RimIntensity           ("Rim Intensity", Range(0, 4)) = 1

        [Header(Glint)]
        [Toggle(_GLINT_ON)] _GlintOn ("Enable Glint", Float) = 0
        [HDR] _GlintColor       ("Glint Color", Color) = (1,1,1,1)
        _GlintParams            ("Glint (Angle, Width, Softness, Intensity)", Vector) = (70, 0.12, 0.6, 1.5)
        _GlintTiming            ("Glint (Speed, Interval, Offset, Count)", Vector) = (0.5, 0.5, 0, 1)
        _GlintBevelMask         ("Glint Follows Bevel", Range(0,1)) = 0.5

        [Header(Underlay)]
        [Toggle(_UNDERLAY_ON)] _UnderlayOn ("Enable Underlay", Float) = 0
        [HDR] _UnderlayColor    ("Underlay Color", Color) = (0,0,0,0.6)
        _UnderlayParams         ("Underlay (OffsetX, OffsetY, Dilate, Softness)", Vector) = (2, -2, 0, 0.1)

        [Header(Rendering)]
        _LOBounds               ("Text Bounds (minX, minY, sizeX, sizeY)", Vector) = (0,0,1,1)
        _LOTime                 ("Effect Time Override (-1 = use _Time)", Float) = -1

        [Enum(UnityEngine.Rendering.CullMode)] _CullMode ("Cull Mode", Float) = 0

        // Depth state is explicit. The old build used [unity_GUIZTestMode], which is only defined
        // by a Canvas — outside one it resolved to an invalid compare function and world-space text
        // drew nothing at all. LEqual is the correct default for 3D; set 8 (Always) for UI.
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTestMode ("ZTest Mode", Float) = 4
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
        _ClipRect               ("Clip Rect", Vector) = (-32767, -32767, 32767, 32767)
        _MaskSoftnessX          ("Mask Softness X", Float) = 0
        _MaskSoftnessY          ("Mask Softness Y", Float) = 0

        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull [_CullMode]
        Lighting Off
        ZWrite [_ZWrite]
        ZTest [_ZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "LOSTOASIS_TMP_SDF"

            HLSLPROGRAM
            #pragma vertex LOVert
            #pragma fragment LOFrag
            #pragma target 3.0

            #pragma multi_compile_local __ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local __ UNITY_UI_ALPHACLIP

            #pragma shader_feature_local _FACETEX_ON
            #pragma shader_feature_local _GRADIENT_ON
            #pragma shader_feature_local _OUTLINE_ON
            #pragma shader_feature_local _OUTLINE2_ON
            #pragma shader_feature_local _BEVEL_ON
            #pragma shader_feature_local _CEL_ON
            #pragma shader_feature_local _SPECULAR_ON
            #pragma shader_feature_local _RIM_ON
            #pragma shader_feature_local _GLINT_ON
            #pragma shader_feature_local _UNDERLAY_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ------------------------------------------------------------------ state

            TEXTURE2D(_MainTex);        SAMPLER(sampler_MainTex);
            TEXTURE2D(_FaceTex);        SAMPLER(sampler_FaceTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                float4 _FaceTex_ST;

                half4  _FaceColor;
                half   _FaceDilate;
                half   _FaceSoftness;
                float4 _FaceTexParams;

                half4  _GradTopColor;
                half4  _GradBottomColor;
                float4 _GradientParams;

                half4  _OutlineColor;
                half4  _OutlineColor2;
                half   _OutlineWidth;
                half   _OutlineSoftness;
                half   _OutlineGradient;
                half4  _Outline2Color;
                half   _Outline2Width;
                half   _Outline2Gap;

                half   _BevelAmount;
                half   _BevelWidth;
                half   _BevelRoundness;
                half   _BevelOffset;
                half   _BevelClamp;

                half   _CelBands;
                half   _CelSharpness;
                half   _CelWrap;
                half4  _CelLightColor;
                half4  _CelShadowColor;
                half   _CelStrength;

                half4  _Light0Color;  float4 _Light0Params;
                half4  _Light1Color;  float4 _Light1Params;
                half4  _Light2Color;  float4 _Light2Params;
                half   _DiffuseWrap;

                half4  _RimColor;
                half   _RimPower;
                half   _RimIntensity;

                half4  _GlintColor;
                float4 _GlintParams;
                float4 _GlintTiming;
                half   _GlintBevelMask;

                half4  _UnderlayColor;
                float4 _UnderlayParams;

                float4 _LOBounds;
                float  _LOTime;

                float4 _ClipRect;
                float  _MaskSoftnessX;
                float  _MaskSoftnessY;

                // Render-state and toggle properties live here too: the SRP Batcher requires every
                // material property to be inside UnityPerMaterial, even ones only HLSL never reads.
                float  _CullMode;
                float  _ZTestMode;
                float  _ZWrite;
                float  _ColorMask;
                float  _Stencil;
                float  _StencilComp;
                float  _StencilOp;
                float  _StencilReadMask;
                float  _StencilWriteMask;
                float  _FaceTexOn;
                float  _GradientOn;
                float  _OutlineOn;
                float  _Outline2On;
                float  _BevelOn;
                float  _CelOn;
                float  _SpecularOn;
                float  _RimOn;
                float  _GlintOn;
                float  _UnderlayOn;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv0        : TEXCOORD0;
                float2 uvFace     : TEXCOORD1;
                float2 uvBlock    : TEXCOORD2;   // 0..1 across the text bounds
                float4 mask       : TEXCOORD3;   // UI clip rect data
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ------------------------------------------------------------------ helpers

            float LOTime()
            {
                return _LOTime >= 0.0 ? _LOTime : _Time.y;
            }

            // msdfgen-style screen pixel range: gives crisp text at any size without
            // relying on TMP's internal scale-ratio properties.
            float LOScreenPxRange(float2 uv)
            {
                float2 texSize = float2(_MainTex_TexelSize.z, _MainTex_TexelSize.w);
                float2 screenTexSize = 1.0 / max(fwidth(uv), 1e-8);
                float2 unitRange = 4.0 / texSize;          // ~4 texel SDF spread, TMP's default
                return max(0.5 * dot(unitRange, screenTexSize), 1.0);
            }

            float LOSampleSDF(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            }

            float3 LOLightDir(float2 angles)
            {
                float az = radians(angles.x);
                float el = radians(angles.y);
                float ce = cos(el);
                return float3(cos(az) * ce, sin(az) * ce, sin(el));
            }

            half3 LOApplySpecular(half3 col, float3 N, inout half3 addLight)
            {
                #if defined(_SPECULAR_ON)
                    const float3 V = float3(0, 0, 1);
                    float4 P[3];
                    half4  C[3];
                    P[0] = _Light0Params; C[0] = _Light0Color;
                    P[1] = _Light1Params; C[1] = _Light1Color;
                    P[2] = _Light2Params; C[2] = _Light2Color;

                    UNITY_UNROLL
                    for (int i = 0; i < 3; i++)
                    {
                        float intensity = P[i].w;
                        if (intensity <= 0.0) continue;

                        float3 L = LOLightDir(P[i].xy);
                        float3 H = normalize(L + V);
                        float ndh = saturate(dot(N, H));
                        float ndl = saturate(dot(N, L) * (1.0 - _DiffuseWrap) + _DiffuseWrap);

                        float spec = pow(ndh, max(1.0, P[i].z));
                        addLight += C[i].rgb * (spec * intensity);
                        col *= lerp(half3(1.0, 1.0, 1.0), C[i].rgb * ndl + (1.0 - _DiffuseWrap), _DiffuseWrap * intensity * 0.5);
                    }
                #endif
                return col;
            }

            // ------------------------------------------------------------------ vertex

            Varyings LOVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);

                o.color = v.color;
                o.uv0 = TRANSFORM_TEX(v.uv0, _MainTex);
                o.uvFace = TRANSFORM_TEX(v.uv0, _FaceTex);

                float2 ext = max(_LOBounds.zw, 1e-4);
                o.uvBlock = (v.positionOS.xy - _LOBounds.xy) / ext;

                // UI clipping data, matching the layout uGUI expects
                float2 pixelSize = o.positionCS.w;
                pixelSize /= float2(1, 1) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float2 maskSoft = float2(_MaskSoftnessX, _MaskSoftnessY) + abs(pixelSize.xy);
                o.mask = float4(positionWS.xy * 2.0 - (_ClipRect.xy + _ClipRect.zw),
                                0.25 / (0.25 * maskSoft + abs(pixelSize.xy)));
                return o;
            }

            // ------------------------------------------------------------------ fragment

            half4 LOFrag(Varyings i) : SV_Target
            {
                float2 uv = i.uv0;
                float d = LOSampleSDF(uv);
                float range = LOScreenPxRange(uv);
                float aa = 1.0 / range;

                float faceThr = 0.5 - _FaceDilate;
                float faceMask = smoothstep(faceThr - aa - _FaceSoftness, faceThr + aa + _FaceSoftness, d);

                // ---------------- face colour ----------------
                half4 face = _FaceColor * i.color;

                #if defined(_GRADIENT_ON)
                {
                    float ang = radians(_GradientParams.x);
                    float2 gdir = float2(cos(ang), sin(ang));
                    float t = dot(i.uvBlock - 0.5, gdir) + 0.5;
                    t = frac(t * _GradientParams.y + _GradientParams.z);
                    half4 grad = lerp(_GradBottomColor, _GradTopColor, t);
                    face.rgb *= grad.rgb;
                    face.a *= grad.a;
                }
                #endif

                #if defined(_FACETEX_ON)
                {
                    float2 fuv = i.uvFace + _FaceTexParams.xy * LOTime();
                    half4 ft = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, fuv);
                    ft.rgb = pow(max(ft.rgb, 1e-5), max(0.01, _FaceTexParams.z));
                    face.rgb = lerp(face.rgb, face.rgb * ft.rgb, _FaceTexParams.w);
                }
                #endif

                // ---------------- bevel normal ----------------
                float3 N = float3(0, 0, 1);
                float bevelHeight = 1.0;

                #if defined(_BEVEL_ON)
                {
                    float2 texel = _MainTex_TexelSize.xy;
                    float dR = LOSampleSDF(uv + float2(texel.x, 0));
                    float dL = LOSampleSDF(uv - float2(texel.x, 0));
                    float dU = LOSampleSDF(uv + float2(0, texel.y));
                    float dD = LOSampleSDF(uv - float2(0, texel.y));
                    float2 grad = float2(dR - dL, dU - dD);

                    float inside = (d - faceThr + _BevelOffset) / max(1e-4, _BevelWidth);
                    inside = saturate(inside);
                    bevelHeight = pow(inside, max(0.05, _BevelRoundness));
                    float slope = (1.0 - bevelHeight) * _BevelAmount * lerp(1.0, saturate(inside * 4.0), _BevelClamp);

                    N = normalize(float3(-grad * slope * 24.0, 1.0));
                }
                #endif

                // ---------------- cel shading ----------------
                half3 addLight = 0;

                #if defined(_CEL_ON)
                {
                    float3 L = LOLightDir(_Light0Params.xy);
                    float ndl = dot(N, L) * 0.5 + 0.5;
                    ndl = saturate(ndl * (1.0 - _CelWrap) + _CelWrap);

                    float bands = max(2.0, floor(_CelBands));
                    float scaled = ndl * bands;
                    float b = floor(scaled);
                    float f = scaled - b;
                    float soft = 1.0 - _CelSharpness;
                    float step01 = soft > 1e-4 ? smoothstep(0.0, soft, f) : 0.0;
                    float q = saturate((b + step01) / max(1.0, bands - 1.0));

                    half3 celCol = lerp(_CelShadowColor.rgb, _CelLightColor.rgb, q);
                    face.rgb = lerp(face.rgb, face.rgb * celCol, _CelStrength);
                }
                #endif

                // ---------------- specular ----------------
                #if defined(_SPECULAR_ON)
                    face.rgb = LOApplySpecular(face.rgb, N, addLight);
                #endif

                // ---------------- rim ----------------
                #if defined(_RIM_ON)
                {
                    float rim = pow(saturate(1.0 - bevelHeight), max(0.2, _RimPower));
                    addLight += _RimColor.rgb * (rim * _RimIntensity);
                }
                #endif

                // ---------------- glint ----------------
                #if defined(_GLINT_ON)
                {
                    float ang = radians(_GlintParams.x);
                    float2 gdir = float2(cos(ang), sin(ang));
                    float p = dot(i.uvBlock - 0.5, gdir) + 0.5;

                    float speed    = _GlintTiming.x;
                    float interval = saturate(_GlintTiming.y);
                    float offset   = _GlintTiming.z;
                    float count    = max(1.0, floor(_GlintTiming.w));

                    float cyc = frac(LOTime() * speed + offset);
                    float active = max(1e-4, 1.0 - interval);
                    float head = cyc / active;

                    float w = max(1e-4, _GlintParams.y);
                    float g = 0;
                    UNITY_UNROLL
                    for (int gi = 0; gi < 4; gi++)
                    {
                        if (gi >= count) break;
                        float c = head * (1.0 + w * 2.0) - w - gi * w * 1.6;
                        float dist = abs(p - c) / w;
                        float e = saturate(1.0 - dist);
                        g += pow(e, lerp(6.0, 1.2, saturate(_GlintParams.z)));
                    }
                    g = saturate(g) * _GlintParams.w;

                    #if defined(_BEVEL_ON)
                        g *= lerp(1.0, saturate(N.x * 0.5 + N.y * 0.5 + 0.6), _GlintBevelMask);
                    #endif

                    addLight += _GlintColor.rgb * g;
                }
                #endif

                face.rgb += addLight;

                // ---------------- outline ----------------
                half4 col = face;
                float alpha = faceMask * face.a;

                #if defined(_OUTLINE_ON)
                {
                    // Bands, measured inward from the glyph edge:
                    //   face | ring 1 | (optional gap) | ring 2 | nothing
                    float ring1Thr = faceThr - _OutlineWidth;
                    float m1 = smoothstep(ring1Thr - aa - _OutlineSoftness,
                                          ring1Thr + aa + _OutlineSoftness, d);

                    float band = saturate((d - ring1Thr) / max(1e-4, _OutlineWidth));
                    half4 ring1Col = lerp(_OutlineColor, _OutlineColor2, band * _OutlineGradient);
                    ring1Col.rgb *= i.color.rgb;
                    ring1Col.a   *= i.color.a;

                    #if defined(_OUTLINE2_ON)
                        float gapThr   = ring1Thr - _Outline2Gap;
                        float ring2Thr = gapThr - _Outline2Width;

                        float mGap = smoothstep(gapThr - aa, gapThr + aa, d);
                        float m2   = smoothstep(ring2Thr - aa - _OutlineSoftness,
                                                ring2Thr + aa + _OutlineSoftness, d);

                        half4 ring2Col = _Outline2Color;
                        ring2Col.rgb *= i.color.rgb;
                        ring2Col.a   *= i.color.a;

                        // composite outside-in
                        half3 rgb = ring2Col.rgb;
                        rgb = lerp(rgb, ring1Col.rgb, mGap);
                        rgb = lerp(rgb, face.rgb, faceMask);

                        half a = ring2Col.a;
                        a = lerp(a, (half)0.0, mGap);          // the gap band is transparent
                        a = lerp(a, ring1Col.a, m1);      // ring 1 brings the alpha back
                        a = lerp(a, face.a, faceMask);

                        col.rgb = rgb;
                        alpha = m2 * a;
                    #else
                        col.rgb = lerp(ring1Col.rgb, face.rgb, faceMask);
                        alpha = m1 * lerp(ring1Col.a, face.a, faceMask);
                    #endif
                }
                #endif

                // ---------------- underlay ----------------
                #if defined(_UNDERLAY_ON)
                {
                    float2 uoff = _UnderlayParams.xy * _MainTex_TexelSize.xy;
                    float ud = LOSampleSDF(uv - uoff);
                    float uThr = faceThr - _UnderlayParams.z;
                    float uSoft = _UnderlayParams.w;
                    float uMask = smoothstep(uThr - aa - uSoft, uThr + aa + uSoft, ud);
                    float uA = uMask * _UnderlayColor.a * (1.0 - alpha);

                    col.rgb = (col.rgb * alpha + _UnderlayColor.rgb * uA) / max(1e-5, alpha + uA);
                    alpha = saturate(alpha + uA);
                }
                #endif

                // ---------------- UI clipping ----------------
                #ifdef UNITY_UI_CLIP_RECT
                    half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw);
                    alpha *= m.x * m.y;
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                    clip(alpha - 0.001);
                #endif

                // premultiplied output to match the Blend One OneMinusSrcAlpha state
                return half4(col.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "TextMeshPro/Mobile/Distance Field"
    CustomEditor "LostOasis.TextEffector.EditorTools.LOTextShaderGUI"
}
