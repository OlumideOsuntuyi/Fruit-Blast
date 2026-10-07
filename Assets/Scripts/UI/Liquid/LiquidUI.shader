// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/Liquid UI
//  Juice, jam and honey for the interface: jars, jam-drop buttons, screen pours.
//  The same look as the board's Fluid_URP (depth gradient, waves, bubbles, a bright
//  surface line) but drawn from one quad per widget with everything per-instance in
//  the vertex stream, so every liquid widget on a canvas shares this one material:
//
//    uv0 = 0..1 across the widget
//    uv1 = (fill 0..1, surface tilt (height per width), wave energy, seed)
//    uv2 = (width / height, corner radius as a fraction of the height, glass 0/1, bubble scale (0 = none))
//    uv3 = deep colour (rgb) + unused;   vertex colour = surface colour (alpha = opacity)
//
//  The widget's own shape is a rounded rectangle (the container). With glass on, the
//  empty part of the container shows as a faint glass wall with a rim and a highlight.
//  _FB_LiquidReduce (global, set by the quality service): 0 full, 1 two wave octaves,
//  2 one octave, 3 flat (no waves, no bubbles).
// ─────────────────────────────────────────────────────────────────────────────
Shader "FruitBlast/Liquid UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _WaveAmp      ("Wave Amplitude (fraction of height)", Float) = 0.035
        _WaveFreq     ("Wave Frequency (waves per width)", Float) = 1.6
        _WaveSpeed    ("Wave Speed", Float) = 1.4
        _FoamWidth    ("Surface Line Width", Float) = 0.035
        _FoamColor    ("Surface Line Colour", Color) = (1,1,1,0.55)
        _BubbleSize   ("Bubble Size", Float) = 0.05
        _BubbleSpeed  ("Bubble Rise Speed", Float) = 0.22
        _GlassColor   ("Glass Colour", Color) = (1,1,1,0.28)
        _GlassRim     ("Glass Rim Colour", Color) = (1,1,1,0.85)
        _GlassRimWidth("Glass Rim Width (fraction of height)", Float) = 0.022
        _Highlight    ("Glass Highlight", Float) = 0.5

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float4 uv0    : TEXCOORD0;
                float4 uv1    : TEXCOORD1;
                float4 uv2    : TEXCOORD2;
                float4 uv3    : TEXCOORD3;
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
                float4 p1     : TEXCOORD1;
                float4 p2     : TEXCOORD2;
                float4 deep   : TEXCOORD3;   // rgb deep colour, w: 1 = fills sideways
                float4 world  : TEXCOORD4;
            };

            float  _WaveAmp, _WaveFreq, _WaveSpeed, _FoamWidth, _BubbleSize, _BubbleSpeed, _GlassRimWidth, _Highlight;
            float4 _FoamColor, _GlassColor, _GlassRim, _ClipRect;
            float  _FB_LiquidReduce;   // global (quality)

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos   = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv    = v.uv0.xy;
                o.p1    = v.uv1;
                o.p2    = v.uv2;
                o.deep  = v.uv3;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // rounded box distance in "height units" (the widget is aspect x 1)
            float Box(float2 q, float2 half, float r)
            {
                float2 d = abs(q) - half + r;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r;
            }

            float4 frag(v2f i) : SV_Target
            {
                float aspect = max(i.p2.x, 0.01);
                float2 q = float2((i.uv.x - 0.5) * aspect, i.uv.y - 0.5);   // height units, centred
                float radius = saturate(i.p2.y) * 0.5;
                float dBox = Box(q, float2(aspect * 0.5, 0.5), min(radius, aspect * 0.5));
                float fw = max(fwidth(dBox), 1e-4);
                float inside = saturate(0.5 - dBox / fw);
                if (inside <= 0.0) return 0;

                float fill = i.p1.x, tilt = i.p1.y, energy = i.p1.z, seed = i.p1.w;
                float reduce = _FB_LiquidReduce;
                float t = _Time.y * _WaveSpeed + seed * 13.1;
                // a tube on its side fills left to right: swap the axes (the surface stands upright)
                bool sideways = i.deep.w > 0.5;
                float2 uvL = sideways ? float2(1.0 - i.uv.y, i.uv.x) : i.uv;
                float x = uvL.x * (sideways ? 1.0 / aspect : aspect);

                // surface height: fill level, tilt from sloshing, then waves (fewer on lower quality)
                float h = fill + tilt * (uvL.x - 0.5);
                float amp = _WaveAmp * (0.35 + energy);
                float waves = 0.0;
                if (reduce < 2.5)
                {
                    waves += sin(x * _WaveFreq * 6.2832 + t) * 0.6;
                    if (reduce < 1.5) waves += sin(x * _WaveFreq * 11.3 - t * 1.37 + 1.7) * 0.28;
                    if (reduce < 0.5) waves += sin(x * _WaveFreq * 23.9 + t * 2.1 + 4.1) * 0.12;
                }
                // an empty or full container has a still surface at the ends
                amp *= saturate(fill * 8.0) * saturate((1.0 - fill) * 8.0 + 0.25);
                h += waves * amp;

                float y = uvL.y;
                float dy = y - h;
                float lfw = max(fwidth(dy), 1e-4);
                float liquid = saturate(0.5 - dy / lfw);

                // colour: surface colour at the top, deep colour toward the bottom
                float depth = saturate((h - y) / max(h, 0.05));
                float3 col = lerp(i.color.rgb, i.deep.rgb, smoothstep(0.0, 0.9, depth));

                // bright line along the surface
                float foam = saturate(1.0 - abs(dy + _FoamWidth * 0.5) / max(_FoamWidth * 0.5, 1e-3)) * liquid;
                col = lerp(col, _FoamColor.rgb, foam * _FoamColor.a);

                // bubbles rising through the liquid
                if (i.p2.w > 0.0 && reduce < 2.5)
                {
                    // bubbles rise up the screen whichever way the container fills; uv2.w keeps
                    // them a constant size on screen (small in a jar, still small in a full-screen pour)
                    float bs = _BubbleSize * 4.0 * i.p2.w;
                    float2 cellUV = float2(i.uv.x * aspect, i.uv.y - _Time.y * _BubbleSpeed * i.p2.w) / bs;
                    float2 cell = floor(cellUV);
                    float2 f = frac(cellUV) - 0.5;
                    float rnd = Hash(cell + seed);
                    float2 off = float2(Hash(cell + 3.1) - 0.5, Hash(cell + 7.7) - 0.5) * 0.5;
                    float r = 0.18 + 0.12 * rnd;
                    float bd = length(f - off) - r;
                    // fewer bubbles per cell in big containers, so a full-screen pour isn't froth
                    float ring = saturate(1.0 - abs(bd) * 18.0) * step(lerp(0.95, 0.62, saturate(i.p2.w)), rnd);
                    float fadeTop = saturate(-dy / 0.08);
                    col += ring * 0.35 * fadeTop * liquid;
                }

                float a = liquid;

                // glass: faint wall over the empty part, a rim, and a streak of highlight
                float3 outRgb = col * a;
                float outA = a;
                if (i.p2.z > 0.5)
                {
                    float glassA = _GlassColor.a * (1.0 - a);
                    outRgb += _GlassColor.rgb * glassA;
                    outA += glassA;
                    float rim = saturate(1.0 - abs(dBox + _GlassRimWidth * 0.5) / max(_GlassRimWidth * 0.5, fw));
                    outRgb = lerp(outRgb, _GlassRim.rgb * _GlassRim.a, rim * _GlassRim.a);
                    outA = lerp(outA, _GlassRim.a, rim * _GlassRim.a);
                    float streak = smoothstep(0.02, 0.0, abs(q.x + aspect * 0.28 - q.y * 0.08)) * _Highlight;
                    streak *= smoothstep(0.45, 0.2, abs(q.y));
                    outRgb += streak * 0.6;
                    outA = max(outA, streak * 0.6);
                }

                float alpha = i.color.a * inside;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(outA * alpha - 0.001);
                #endif
                return float4(outRgb * alpha, outA * alpha);
            }
            ENDCG
        }
    }
}
