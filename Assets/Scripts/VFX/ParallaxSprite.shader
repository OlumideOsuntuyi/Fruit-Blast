// =============================================================================
//  FruitBlast / ParallaxSprite  v2
//  URP sprite shader for moving parallax backgrounds.
//
//  Features — each toggled independently in the Material Inspector:
//    1.  HSV Colour Adjust   — hue rotation, saturation, brightness
//    2.  Shimmer Sweep       — animated diagonal highlight band
//    3.  Outline Glow        — alpha-expansion glow with pulse / rainbow / electric
//    4.  Soft Blur           — 9-tap box blur (radius in pixels)
//    5.  UV Shake            — pseudo-random UV oscillation
//    6.  Wave Warp           — sinusoidal UV distortion (H or V axis)
//    7.  Brightness Pulse    — oscillating brightness multiplier
//    8.  Dissolve            — noise-clip dissolve with edge colour glow
//    ─── New in v2 ──────────────────────────────────────────────────
//    9.  Crosshatch          — cartoon ink hatching on shadowed areas
//   10.  CRT TV Filter       — scanlines, barrel distortion, chromatic aberration,
//                              flicker, and vignette
//   11.  Pixelate            — retro pixel-art quantization
//   Glow sub-modes (stack on top of Outline Glow):
//        Rainbow             — outline cycles through the full hue wheel
//        Electric            — rapid noise-flicker gives a lightning/zap look
//
//  Compatibility:
//    • URP 2021.3 LTS +
//    • SpriteRenderer  (flip, per-renderer colour, external alpha atlas)
//    • UniversalForward  AND  Universal2D  render paths (two passes)
//    • SRP Batcher  (all properties in a single UnityPerMaterial CBUFFER)
//    • GPU Instancing  (#pragma multi_compile_instancing)
//    • Android / OpenGL ES 2.0 +
//
//  Runtime control:
//    Use ParallaxSpriteController.cs to drive effects from C# / GameEvents.
// =============================================================================

Shader "FruitBlast/ParallaxSprite"
{
    Properties
    {
        // ── Core sprite ──────────────────────────────────────────────────────
        [PerRendererData] _MainTex ("Sprite Texture", 2D)    = "white" {}
        [PerRendererData] _Color   ("Tint Colour",    Color) = (1,1,1,1)

        // ── 1. HSV Colour Adjustment ─────────────────────────────────────────
        [Space(8)]
        [Header(HSV Colour Adjustment)]
        _HueShift   ("Hue Shift   (0-1 = full wheel)", Range(0,1)) = 0
        _Saturation ("Saturation  (1 = unchanged)",     Range(0,2)) = 1
        _Brightness ("Brightness  (1 = unchanged)",     Range(0,2)) = 1

        // ── 2. Shimmer Sweep ─────────────────────────────────────────────────
        [Space(8)]
        [Header(Shimmer Sweep)]
        [Toggle(_SHIMMER_ON)] _ShimmerEnabled ("Enable", Float) = 0
        _ShimmerColor     ("Colour",    Color)             = (1,1,0.9,0.9)
        _ShimmerSpeed     ("Speed",     Float)             = 1.2
        _ShimmerWidth     ("Band Width",Range(0.01,0.45))  = 0.07
        _ShimmerAngle     ("UV Angle",  Range(-3,3))       = 1.0
        _ShimmerIntensity ("Intensity", Range(0,3))        = 1.5

        // ── 3. Outline Glow ──────────────────────────────────────────────────
        [Space(8)]
        [Header(Outline Glow)]
        [Toggle(_GLOW_ON)] _GlowEnabled ("Enable", Float) = 0
        _GlowColor      ("Colour",         Color)       = (1,0.5,0,1)
        _GlowSize       ("Size (px)",       Range(0,10)) = 3
        _GlowIntensity  ("Intensity",       Range(0,4))  = 2
        _GlowPulseSpeed ("Pulse Speed",     Float)       = 2
        [Space(4)]
        [Toggle(_GLOW_RAINBOW_ON)] _GlowRainbow  ("Rainbow Cycle",    Float)       = 0
        _GlowRainbowSpeed                         ("  Speed",          Float)       = 0.5
        [Toggle(_GLOW_ELECTRIC_ON)] _GlowElectric ("Electric Flicker", Float)       = 0
        _GlowElectricSpeed                        ("  Speed",          Float)       = 20
        _GlowElectricIntensity                    ("  Intensity",      Range(0,3))  = 1.5

        // ── 4. Soft Blur ─────────────────────────────────────────────────────
        [Space(8)]
        [Header(Soft Blur  9 tap box)]
        [Toggle(_BLUR_ON)] _BlurEnabled ("Enable", Float) = 0
        _BlurSize ("Radius (px)", Range(0.1,8)) = 2

        // ── 5. UV Shake ──────────────────────────────────────────────────────
        [Space(8)]
        [Header(UV Shake)]
        [Toggle(_SHAKE_ON)] _ShakeEnabled ("Enable", Float) = 0
        _ShakeSpeed    ("Speed",    Float)          = 14
        _ShakeStrength ("Strength", Range(0,0.05))  = 0.006

        // ── 6. Wave Warp ─────────────────────────────────────────────────────
        [Space(8)]
        [Header(Wave Warp)]
        [Toggle(_WAVE_ON)] _WaveEnabled ("Enable", Float) = 0
        _WaveSpeed     ("Speed",              Float)          = 1.5
        _WaveAmplitude ("Amplitude",          Range(0,0.08))  = 0.012
        _WaveFrequency ("Frequency",          Range(0.5,25))  = 5
        _WaveVertical  ("Vertical (0=H 1=V)", Range(0,1))     = 0

        // ── 7. Brightness Pulse ──────────────────────────────────────────────
        [Space(8)]
        [Header(Brightness Pulse)]
        [Toggle(_PULSE_ON)] _PulseEnabled ("Enable", Float) = 0
        _PulseSpeed ("Speed",           Float)        = 2
        _PulseMin   ("Min Brightness",  Range(0,1))   = 0.6
        _PulseMax   ("Max Brightness",  Range(1,3))   = 1.4

        // ── 8. Dissolve ──────────────────────────────────────────────────────
        [Space(8)]
        [Header(Dissolve)]
        [Toggle(_DISSOLVE_ON)] _DissolveEnabled ("Enable", Float) = 0
        _DissolveTex      ("Noise Texture", 2D)           = "white" {}
        _DissolveAmount   ("Amount",        Range(0,1))   = 0
        _DissolveEdge     ("Edge Width",    Range(0,0.2)) = 0.05
        _DissolveEdgeColor("Edge Colour",   Color)        = (1,0.3,0,1)

        // ── 9. Crosshatch ────────────────────────────────────────────────────
        // Three progressive hatch layers (45° / -45° / horizontal) appear in
        // successively darker luminance bands, mimicking traditional ink shading.
        [Space(8)]
        [Header(Crosshatch  Cartoon Ink)]
        [Toggle(_CROSSHATCH_ON)] _CrosshatchEnabled ("Enable", Float) = 0
        _CrosshatchColor     ("Ink Colour",       Color)             = (0.08,0.04,0,1)
        _CrosshatchScale     ("Line Spacing (px)", Range(2,40))      = 8
        _CrosshatchThreshold ("Lum Threshold",    Range(0.1,1))      = 0.65
        _CrosshatchSoftness  ("Edge Softness",    Range(0.01,0.4))   = 0.1

        // ── 10. CRT TV Filter ────────────────────────────────────────────────
        // Barrel distortion warps UVs in Step 1.  Chromatic aberration resamples
        // R/B after the main texture sample.  Scanlines, flicker, and vignette
        // are applied as a colour post-process in Step 8.
        [Space(8)]
        [Header(CRT TV Filter)]
        [Toggle(_CRT_ON)] _CRTEnabled ("Enable", Float) = 0
        _CRTScanlines        ("Scanline Density",   Range(20,400)) = 120
        _CRTScanlineStrength ("Scanline Strength",  Range(0,1))    = 0.35
        _CRTCurvature        ("Screen Curvature",   Range(0,0.4))  = 0.12
        _CRTAberration       ("RGB Aberration (px)", Range(0,8))   = 2
        _CRTFlicker          ("Flicker Strength",   Range(0,0.15)) = 0.03
        _CRTVignette         ("Vignette",            Range(0,1))   = 0.35

        // ── 11. Pixelate ─────────────────────────────────────────────────────
        // Quantises UVs to a coarse grid before sampling, producing chunky
        // retro pixel blocks.  Pairs well with CRT for an 8-bit TV look.
        [Space(8)]
        [Header(Pixelate  Retro Pixel)]
        [Toggle(_PIXEL_ON)] _PixelEnabled ("Enable", Float) = 0
        _PixelSize ("Pixel Size (px)", Range(1,32)) = 4

        // ── Sprite renderer internals (set automatically by Unity) ───────────
        [HideInInspector] _RendererColor       ("RendererColor",        Color)  = (1,1,1,1)
        [HideInInspector] _Flip                ("Flip",                 Vector) = (1,1,0,0)
        [HideInInspector] _AlphaTex            ("External Alpha",       2D)     = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float)  = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
            "RenderPipeline"  = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // Standard transparent blend.  Separate alpha for correct compositing
        // when the sprite is rendered into a RenderTexture.
        Blend  SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull   Off
        ZWrite Off

        // ── Shared HLSL ─── included automatically in every pass below ───────
        HLSLINCLUDE

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Textures & samplers
        TEXTURE2D(_MainTex);       SAMPLER(sampler_MainTex);
        TEXTURE2D(_AlphaTex);      SAMPLER(sampler_AlphaTex);
        TEXTURE2D(_DissolveTex);   SAMPLER(sampler_DissolveTex);

        // ── SRP-Batcher compatible uniform block ─────────────────────────────
        // All per-material properties MUST live here (no loose uniforms).
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;   // .xy = 1/size px,  .zw = size px

            float4 _Color;
            float4 _RendererColor;
            float4 _Flip;                // .xy used; kept as float4 for alignment

            // HSV
            float  _HueShift;
            float  _Saturation;
            float  _Brightness;

            // Shimmer
            float4 _ShimmerColor;
            float  _ShimmerSpeed;
            float  _ShimmerWidth;
            float  _ShimmerAngle;
            float  _ShimmerIntensity;

            // Glow (base)
            float4 _GlowColor;
            float  _GlowSize;
            float  _GlowIntensity;
            float  _GlowPulseSpeed;
            // Glow sub-modes
            float  _GlowRainbowSpeed;
            float  _GlowElectricSpeed;
            float  _GlowElectricIntensity;

            // Blur
            float  _BlurSize;

            // Shake
            float  _ShakeSpeed;
            float  _ShakeStrength;

            // Wave
            float  _WaveSpeed;
            float  _WaveAmplitude;
            float  _WaveFrequency;
            float  _WaveVertical;

            // Pulse
            float  _PulseSpeed;
            float  _PulseMin;
            float  _PulseMax;

            // Dissolve
            float4 _DissolveTex_ST;
            float4 _DissolveEdgeColor;
            float  _DissolveAmount;
            float  _DissolveEdge;

            // Crosshatch
            float4 _CrosshatchColor;
            float  _CrosshatchScale;
            float  _CrosshatchThreshold;
            float  _CrosshatchSoftness;

            // CRT
            float  _CRTScanlines;
            float  _CRTScanlineStrength;
            float  _CRTCurvature;
            float  _CRTAberration;
            float  _CRTFlicker;
            float  _CRTVignette;

            // Pixelate
            float  _PixelSize;

            float  _EnableExternalAlpha;
        CBUFFER_END

        // ── I/O structs ──────────────────────────────────────────────────────
        struct Attributes
        {
            float4 positionOS : POSITION;
            float4 color      : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 color      : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        // ── Branchless HSV helpers ───────────────────────────────────────────
        // Algorithm by Sam Hocevar – safe on ES 2.0 (no conditionals).
        float3 RGBtoHSV(float3 c)
        {
            float4 K = float4(0.0, -1.0/3.0, 2.0/3.0, -1.0);
            float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
            float4 q = lerp(float4(p.xyw, c.r),  float4(c.r, p.yzx), step(p.x, c.r));
            float  d = q.x - min(q.w, q.y);
            return float3(abs(q.z + (q.w - q.y) / (6.0*d + 1e-10)),
                              d / (q.x + 1e-10),
                              q.x);
        }

        float3 HSVtoRGB(float3 c)
        {
            float4 K = float4(1.0, 2.0/3.0, 1.0/3.0, 3.0);
            float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
            return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
        }

        // ── Vertex ───────────────────────────────────────────────────────────
        Varyings VertSprite(Attributes IN)
        {
            UNITY_SETUP_INSTANCE_ID(IN);
            Varyings OUT;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

            // SpriteRenderer sets _Flip to (-1,1) for H-flip, etc.
            IN.positionOS.xy  *= _Flip.xy;

            OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
            OUT.uv         = TRANSFORM_TEX(IN.uv, _MainTex);
            // Combine vertex colour, material tint, per-renderer instance colour
            OUT.color      = IN.color * _Color * _RendererColor;
            return OUT;
        }

        // ── Fragment ─────────────────────────────────────────────────────────
        half4 FragSprite(Varyings IN) : SV_Target
        {
            float2 uv = IN.uv;
            float  t  = _Time.y;

            // ================================================================
            //  STEP 1 — UV MODIFICATIONS  (applied before any texture sample)
            // ================================================================

            // ── 1a. UV Shake ─────────────────────────────────────────────────
            // Two independent sinusoids with irrational frequency ratios produce
            // an irregular, pseudo-random jitter rather than a simple oscillation.
            #if defined(_SHAKE_ON)
            {
                float sx = sin(t * _ShakeSpeed + 1.73) *
                           cos(t * _ShakeSpeed * 0.63 + 0.9) * _ShakeStrength;
                float sy = cos(t * _ShakeSpeed * 0.87 + 2.3) *
                           sin(t * _ShakeSpeed * 0.51) * _ShakeStrength * 0.5;
                uv += float2(sx, sy);
            }
            #endif

            // ── 1b. Wave Warp ─────────────────────────────────────────────────
            // _WaveVertical = 0  →  horizontal wave (X shifts, driven by Y pos)
            // _WaveVertical = 1  →  vertical wave   (Y shifts, driven by X pos)
            // Values between 0-1 produce a diagonal blend of both.
            #if defined(_WAVE_ON)
            {
                float axis = lerp(uv.y, uv.x, _WaveVertical);
                float wave = sin(axis * _WaveFrequency + t * _WaveSpeed) * _WaveAmplitude;
                uv.x += wave * (1.0 - _WaveVertical);
                uv.y += wave * _WaveVertical;
            }
            #endif

            // ── 1c. CRT Barrel Distortion ────────────────────────────────────
            // Warps UV coordinates outward from centre, simulating the curved glass
            // of an old CRT screen.  At _CRTCurvature = 0 the warp is disabled.
            #if defined(_CRT_ON)
            {
                float2 p      = uv * 2.0 - 1.0;          // remap to [-1, 1]
                float2 offset = p * dot(p, p) * _CRTCurvature;
                uv = (p + offset) * 0.5 + 0.5;            // back to [0, 1]
            }
            #endif

            // ── 1d. Pixelate ──────────────────────────────────────────────────
            // Quantises UV to a coarse grid before sampling.  Block size in pixels
            // is _PixelSize — higher values give chunkier, more retro pixels.
            #if defined(_PIXEL_ON)
            {
                float2 res = _MainTex_TexelSize.zw / max(_PixelSize, 1.0);
                uv = (floor(uv * res) + 0.5) / res;
            }
            #endif

            // ================================================================
            //  STEP 2 — TEXTURE SAMPLE  (with optional blur)
            // ================================================================
            half4 col;

            // ── 4. Soft Blur — 9-tap equal-weight box kernel ─────────────────
            #if defined(_BLUR_ON)
            {
                float2 ts = _MainTex_TexelSize.xy * _BlurSize;
                col  = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-ts.x, -ts.y));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(  0.0, -ts.y));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2( ts.x, -ts.y));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-ts.x,   0.0));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2( ts.x,   0.0));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-ts.x,  ts.y));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(  0.0,  ts.y));
                col += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2( ts.x,  ts.y));
                col *= (1.0 / 9.0);
            }
            #else
            {
                col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
            }
            #endif

            // External alpha channel (packed sprite atlas support)
            if (_EnableExternalAlpha > 0.5)
                col.a = SAMPLE_TEXTURE2D(_AlphaTex, sampler_AlphaTex, uv).r;

            // ── CRT Chromatic Aberration ──────────────────────────────────────
            // Resamples R and B with a lateral UV offset, splitting colour
            // channels like an old phosphor tube with imperfect convergence.
            // Runs after the main sample so it layers correctly on top of blur.
            #if defined(_CRT_ON)
            {
                float2 aberr = _MainTex_TexelSize.xy * _CRTAberration;
                col.r = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + aberr).r;
                col.b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - aberr).b;
            }
            #endif

            // ================================================================
            //  STEP 3 — HSV COLOUR ADJUSTMENT
            // ================================================================
            {
                float3 hsv = RGBtoHSV(col.rgb);
                hsv.x      = frac(hsv.x + _HueShift);       // rotate hue
                hsv.y      = saturate(hsv.y * _Saturation);  // scale saturation
                hsv.z      = saturate(hsv.z * _Brightness);  // scale brightness
                col.rgb    = HSVtoRGB(hsv);
            }

            // ================================================================
            //  STEP 4 — OUTLINE GLOW
            //  Expands the sprite's alpha footprint with an 8-directional max-alpha
            //  sample.  Sub-modes (Rainbow, Electric) replace the standard pulse.
            //
            //  Sub-mode combinations:
            //    Rainbow ON,  Electric OFF  → cycling hue + slow pulse
            //    Rainbow OFF, Electric ON   → base colour + lightning flicker
            //    Rainbow ON,  Electric ON   → cycling hue + lightning flicker
            //    both OFF                  → base colour + standard sin pulse
            // ================================================================
            #if defined(_GLOW_ON)
            {
                float2 ts  = _MainTex_TexelSize.xy * _GlowSize;
                float  ga  = 0.0;

                // Cardinal directions (full weight)
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2( ts.x,    0)).a);
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-ts.x,    0)).a);
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(    0, ts.y)).a);
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(    0,-ts.y)).a);

                // Diagonal directions (weighted by 1/√2 for uniform ring feel)
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2( ts.x, ts.y)).a * 0.7071);
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-ts.x, ts.y)).a * 0.7071);
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2( ts.x,-ts.y)).a * 0.7071);
                ga = max(ga, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-ts.x,-ts.y)).a * 0.7071);

                // ── Glow colour (Rainbow overrides base colour) ───────────────
                #if defined(_GLOW_RAINBOW_ON)
                    float4 glowCol = float4(
                        HSVtoRGB(float3(frac(t * _GlowRainbowSpeed), 1.0, 1.0)),
                        _GlowColor.a);
                #else
                    float4 glowCol = _GlowColor;
                #endif

                // ── Glow intensity animation ──────────────────────────────────
                float glowAnim;
                #if defined(_GLOW_ELECTRIC_ON)
                {
                    // Two quantised noise functions at different speeds — their
                    // max produces sporadic bright bursts like electrical arcing.
                    float n1 = frac(sin(floor(t * _GlowElectricSpeed)          * 127.31) * 43758.55);
                    float n2 = frac(sin(floor(t * _GlowElectricSpeed * 1.618) * 92.17)  * 15731.23);
                    glowAnim = max(n1, n2 * 0.5 + 0.25) * _GlowElectricIntensity;
                }
                #else
                {
                    // Standard slow pulse
                    glowAnim = 1.0 + 0.25 * sin(t * _GlowPulseSpeed);
                }
                #endif

                // Only paint glow in the expanded region (outside original alpha)
                float glowMask = saturate(ga - col.a) * _GlowIntensity * glowAnim;
                col.rgb = lerp(col.rgb,  glowCol.rgb, glowMask * glowCol.a);
                col.a   = max(col.a,     glowMask     * glowCol.a);
            }
            #endif

            // ================================================================
            //  STEP 5 — SHIMMER SWEEP
            //  A narrow, bright band sweeps diagonally across the sprite.
            //  Projection onto the UV diagonal is controlled by _ShimmerAngle.
            //  The band only appears over opaque pixels (col.a mask).
            // ================================================================
            #if defined(_SHIMMER_ON)
            {
                float proj  = uv.x + uv.y * _ShimmerAngle;
                // Animate: frac sweeps 0→1 continuously
                float sweep = frac(proj - t * _ShimmerSpeed * 0.08);
                // Tent function centred at 0.5 → narrow band
                float band  = saturate(1.0 - abs(sweep - 0.5) / max(_ShimmerWidth, 0.001));
                band        = band * band;                // square sharpens the falloff
                float mask  = band * _ShimmerIntensity * col.a;
                col.rgb    += _ShimmerColor.rgb * mask * _ShimmerColor.a;
            }
            #endif

            // ================================================================
            //  STEP 6 — BRIGHTNESS PULSE
            //  Multiplies brightness by a sine wave between _PulseMin and
            //  _PulseMax — drives a heartbeat or alarm-flash look.
            // ================================================================
            #if defined(_PULSE_ON)
            {
                float pulseMul = lerp(_PulseMin, _PulseMax,
                                      0.5 + 0.5 * sin(t * _PulseSpeed));
                col.rgb = saturate(col.rgb * pulseMul);
            }
            #endif

            // ================================================================
            //  STEP 7 — CROSSHATCH  (cartoon ink shading)
            //
            //  Three hatch layers appear progressively in darker luminance bands:
            //    Layer 1 — 45°   diagonal : mid-tone shadows
            //    Layer 2 — -45°  diagonal : deeper shadows (cross-hatch)
            //    Layer 3 — horizontal     : darkest areas  (triple-hatch)
            //
            //  The ink lines are drawn in sprite UV space scaled to pixel pitch by
            //  _CrosshatchScale.  Each line uses a smooth tent SDF so the edges
            //  anti-alias regardless of zoom or rotation.
            // ================================================================
            #if defined(_CROSSHATCH_ON)
            {
                float2 hUV = uv * (_MainTex_TexelSize.zw / max(_CrosshatchScale, 1.0));

                // Per-layer signed distance to nearest line (0 = on line, 0.5 = mid gap)
                float lineW = 0.18;   // fraction of spacing occupied by ink

                float t1 = frac(hUV.x + hUV.y);          // 45°  (NE–SW)
                float t2 = frac(hUV.x - hUV.y + 0.5);    // -45° (NW–SE)
                float t3 = frac(hUV.y + 0.25);            // Horizontal

                // Map to ink mask: 1 = on line, 0 = clear
                float l1 = 1.0 - smoothstep(lineW * 0.4, lineW, min(t1, 1.0 - t1));
                float l2 = 1.0 - smoothstep(lineW * 0.4, lineW, min(t2, 1.0 - t2));
                float l3 = 1.0 - smoothstep(lineW * 0.4, lineW, min(t3, 1.0 - t3));

                // Luminance of the sampled (and HSV-adjusted) pixel
                float lum  = dot(col.rgb, float3(0.299, 0.587, 0.114));
                float thr  = _CrosshatchThreshold;
                float soft = max(_CrosshatchSoftness, 0.001);

                // Per-layer luminance weights — each activates at a lower threshold
                float w1 = 1.0 - smoothstep(thr        - soft, thr,        lum);
                float w2 = 1.0 - smoothstep(thr * 0.60 - soft, thr * 0.60, lum);
                float w3 = 1.0 - smoothstep(thr * 0.30 - soft, thr * 0.30, lum);

                float hatchMask = saturate(l1 * w1 + l2 * w2 + l3 * w3);
                // Ink is only drawn over opaque parts of the sprite
                col.rgb = lerp(col.rgb, _CrosshatchColor.rgb,
                               hatchMask * _CrosshatchColor.a * col.a);
            }
            #endif

            // ================================================================
            //  STEP 8 — CRT TV POST-PROCESS
            //
            //  Applied after crosshatch so the retro look is unified.
            //    Scanlines    — repeating horizontal brightness bands
            //    Flicker      — quantised random brightness noise (~24fps grain)
            //    Vignette     — radial edge darkening
            //
            //  (Barrel distortion was applied in Step 1c; chromatic aberration
            //   was applied in Step 2.)
            // ================================================================
            #if defined(_CRT_ON)
            {
                // Scanlines: sine wave aligned to sprite UV Y axis
                float scanline = 0.5 + 0.5 * sin(uv.y * _CRTScanlines * 6.28318);
                col.rgb *= lerp(1.0 - _CRTScanlineStrength, 1.0, scanline);

                // Flicker: pseudo-random brightness noise quantised to ~24 fps ticks
                float flicker = 1.0 + (frac(sin(floor(t * 24.0) * 127.1) * 43758.5) - 0.5)
                                    * _CRTFlicker;
                col.rgb = saturate(col.rgb * flicker);

                // Vignette: radial darkening strongest at the corners
                float2 vUV  = uv * 2.0 - 1.0;
                float  vign = 1.0 - saturate(dot(vUV, vUV) * _CRTVignette);
                col.rgb *= vign;
            }
            #endif

            // ================================================================
            //  STEP 9 — DISSOLVE
            //  Discards pixels where noise < _DissolveAmount.
            //  The thin strip just above the clip threshold is tinted with
            //  _DissolveEdgeColor for a burning / crystallising edge look.
            // ================================================================
            #if defined(_DISSOLVE_ON)
            {
                float2 dUV   = TRANSFORM_TEX(uv, _DissolveTex);
                float  noise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, dUV).r;
                clip(noise - _DissolveAmount);                    // discard fragment
                float  edge = saturate((noise - _DissolveAmount)
                                        / max(_DissolveEdge, 0.001));
                col.rgb     = lerp(_DissolveEdgeColor.rgb, col.rgb, edge);
                col.a      *= saturate(edge + 0.01);
            }
            #endif

            // ================================================================
            //  STEP 10 — VERTEX COLOUR × MATERIAL TINT
            //  IN.color already bakes _Color * _RendererColor from the vertex.
            // ================================================================
            col *= IN.color;
            return col;
        }

        ENDHLSL


        // ── Pass A: Standard URP forward renderer ────────────────────────────
        Pass
        {
            Name "FB_UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex   VertSprite
            #pragma fragment FragSprite
            #pragma target   2.0
            #pragma multi_compile_instancing

            #pragma shader_feature_local _SHIMMER_ON
            #pragma shader_feature_local _GLOW_ON
            #pragma shader_feature_local _GLOW_RAINBOW_ON
            #pragma shader_feature_local _GLOW_ELECTRIC_ON
            #pragma shader_feature_local _BLUR_ON
            #pragma shader_feature_local _SHAKE_ON
            #pragma shader_feature_local _WAVE_ON
            #pragma shader_feature_local _PULSE_ON
            #pragma shader_feature_local _DISSOLVE_ON
            #pragma shader_feature_local _CROSSHATCH_ON
            #pragma shader_feature_local _CRT_ON
            #pragma shader_feature_local _PIXEL_ON
            ENDHLSL
        }

        // ── Pass B: URP 2D Renderer ──────────────────────────────────────────
        // Used when the project's URP asset targets the 2D Renderer pipeline.
        Pass
        {
            Name "FB_Universal2D"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex   VertSprite
            #pragma fragment FragSprite
            #pragma target   2.0
            #pragma multi_compile_instancing

            #pragma shader_feature_local _SHIMMER_ON
            #pragma shader_feature_local _GLOW_ON
            #pragma shader_feature_local _GLOW_RAINBOW_ON
            #pragma shader_feature_local _GLOW_ELECTRIC_ON
            #pragma shader_feature_local _BLUR_ON
            #pragma shader_feature_local _SHAKE_ON
            #pragma shader_feature_local _WAVE_ON
            #pragma shader_feature_local _PULSE_ON
            #pragma shader_feature_local _DISSOLVE_ON
            #pragma shader_feature_local _CROSSHATCH_ON
            #pragma shader_feature_local _CRT_ON
            #pragma shader_feature_local _PIXEL_ON
            ENDHLSL
        }
    }

    // Fallback keeps sprites visible if the shader fails to compile.
    FallBack "Universal Render Pipeline/2D/Sprite-Unlit-Default"
}
