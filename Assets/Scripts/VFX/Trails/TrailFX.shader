// ============================================================
//  TrailFX.shader  –  URP Trail Renderer Material
//  Drop onto any Trail Renderer material slot.
//
//  UV convention (Unity TrailRenderer "Stretch" mode):
//    uv.x  0 → 1 along trail  (0 = oldest/tail, 1 = newest/head)
//    uv.y  0 → 1 across width (0 = one edge, 1 = other edge)
//
//  Requires URP Renderer to have:
//    • Depth Texture  enabled  (for Soft Particles)
//    • Opaque Texture enabled  (optional, not used here)
// ============================================================

Shader "Custom/URP/TrailFX"
{
    Properties
    {
        // ════════════════════════════════════════════════════
        //  COLOR GRADIENT  (head = newest end of trail)
        // ════════════════════════════════════════════════════
        [Header(Color Gradient)]
        [HDR] _ColorHead ("Head Color",  Color) = (1.0, 0.6, 0.05, 1.0)
        [HDR] _ColorMid  ("Mid Color",   Color) = (0.8, 0.1, 0.9,  1.0)
        [HDR] _ColorTail ("Tail Color",  Color) = (0.0, 0.2, 1.0,  0.0)
        [Space(4)]
        _MidPoint ("Mid Point", Range(0,1)) = 0.45

        // Flip UV.x so the gradient runs tail→head if your renderer is reversed.
        [Toggle] _FlipAlong ("Flip Along-Trail UV", Float) = 0

        // ════════════════════════════════════════════════════
        //  TEXTURES
        // ════════════════════════════════════════════════════
        [Header(Textures)]
        _MainTex  ("Trail Texture (A=opacity mask)", 2D) = "white" {}
        _NoiseTex ("Noise Texture  (R channel)", 2D)    = "white" {}

        // ════════════════════════════════════════════════════
        //  EMISSION
        // ════════════════════════════════════════════════════
        [Header(Emission)]
        _EmissionStrength ("Emission Strength", Float) = 3.0

        // Animated hue cycling (0 = off).
        _HueShiftSpeed  ("Hue Shift Speed",  Float)        = 0.0
        _HueShiftAmount ("Hue Shift Amount", Range(0,1))   = 0.4

        // ════════════════════════════════════════════════════
        //  SCROLL / PULSE
        // ════════════════════════════════════════════════════
        [Header(Scroll and Pulse)]
        _ScrollSpeed ("Texture Scroll Speed (along trail)", Float) = 2.0

        // Global brightness pulse (breathing effect).
        _PulseSpeed  ("Pulse Speed",  Float)       = 4.0
        _PulseAmount ("Pulse Amount", Range(0,1))  = 0.25

        // Energy-wave that travels along the trail.
        _WaveSpeed    ("Travel Wave Speed",    Float)      = 6.0
        _WaveStrength ("Travel Wave Strength", Range(0,1)) = 0.35
        _WaveFreq     ("Travel Wave Frequency",Float)      = 8.0

        // ════════════════════════════════════════════════════
        //  DISTORTION  (wiggly UV warp)
        // ════════════════════════════════════════════════════
        [Header(Distortion)]
        _DistortAmount ("Distort Amount", Range(0, 0.25)) = 0.04
        _DistortSpeed  ("Distort Speed",  Float)          = 2.5
        _DistortFreqA  ("Distort Freq A (along)", Float)  = 6.0
        _DistortFreqB  ("Distort Freq B (cross)", Float)  = 4.0

        // ════════════════════════════════════════════════════
        //  EDGE & CORE GLOW
        // ════════════════════════════════════════════════════
        [Header(Edge and Core Glow)]
        _CoreGlow   ("Core Glow Intensity", Range(0,8))  = 2.5
        _CoreWidth  ("Core Width",          Range(0,1))  = 0.35
        _EdgeGlow   ("Edge Glow Intensity", Range(0,8))  = 1.5
        _EdgeWidth  ("Edge Width",          Range(0.01,0.5)) = 0.12

        // ════════════════════════════════════════════════════
        //  SPARKLE
        // ════════════════════════════════════════════════════
        [Header(Sparkle)]
        _SparkleIntensity ("Sparkle Intensity", Range(0,5))  = 1.5
        _SparkleDensity   ("Sparkle Density",   Float)       = 60.0
        _SparkleSpeed     ("Sparkle Speed",     Float)       = 6.0
        _SparkleThreshold ("Sparkle Threshold", Range(0,1))  = 0.65

        // ════════════════════════════════════════════════════
        //  SPEED LINES  (streak streaks along the trail)
        // ════════════════════════════════════════════════════
        [Header(Speed Lines)]
        _LineIntensity ("Line Intensity",  Range(0,3))   = 0.6
        _LineCount     ("Line Count",      Float)        = 12.0
        _LineSharpness ("Line Sharpness",  Range(1,32))  = 8.0
        _LineSpeed     ("Line Anim Speed", Float)        = 3.0

        // ════════════════════════════════════════════════════
        //  NOISE / EROSION
        // ════════════════════════════════════════════════════
        [Header(Noise Erosion)]
        _NoiseStrength ("Noise Brightness Variation", Range(0,1)) = 0.3
        _NoiseErosion  ("Noise Alpha Erosion",        Range(0,1)) = 0.15
        _NoiseTiling   ("Noise Tiling",               Float)      = 3.0

        // ════════════════════════════════════════════════════
        //  ALPHA / FADE
        // ════════════════════════════════════════════════════
        [Header(Alpha and Fade)]
        _HeadFadeEnd    ("Head Fade Length",   Range(0,0.5)) = 0.04
        _TailFadeStart  ("Tail Fade Start",    Range(0.5,1)) = 0.75
        _WidthFalloff   ("Width Falloff",      Range(0.5,8)) = 2.0

        // ════════════════════════════════════════════════════
        //  SOFT PARTICLES
        // ════════════════════════════════════════════════════
        [Header(Soft Particles)]
        [Toggle(_SOFTPARTICLES_ON)] _SoftParticles ("Enabled", Float) = 1
        _SoftParticleNear ("Near Fade Distance", Float) = 0.05
        _SoftParticleFar  ("Far  Fade Distance", Float) = 0.5

        // ════════════════════════════════════════════════════
        //  BLEND MODE
        //  Additive  (default, great for glow effects):
        //    SrcBlend=SrcAlpha  DstBlend=One     ZWrite=Off
        //  Alpha-blended:
        //    SrcBlend=SrcAlpha  DstBlend=OneMinusSrcAlpha  ZWrite=Off
        // ════════════════════════════════════════════════════
        [Header(Blend Mode)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        [Enum(Off, 0, On, 1)] _ZWrite ("Z Write", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType"      = "Transparent"
            "Queue"           = "Transparent+10"
            "RenderPipeline"  = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TrailFX"

            Blend   [_SrcBlend] [_DstBlend]
            ZWrite  [_ZWrite]
            ZTest   LEqual
            Cull    Off          // visible from both sides

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #pragma multi_compile_fog
            #pragma multi_compile_local _ _SOFTPARTICLES_ON

            // ── URP includes ──────────────────────────────────────────
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // ════════════════════════════════════════════════════════
            //  Structs
            // ════════════════════════════════════════════════════════

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;       // TrailRenderer vertex colour
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            // ════════════════════════════════════════════════════════
            //  Textures & Samplers
            // ════════════════════════════════════════════════════════

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            // ════════════════════════════════════════════════════════
            //  Constant Buffer
            // ════════════════════════════════════════════════════════

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;

                float4 _ColorHead;
                float4 _ColorMid;
                float4 _ColorTail;
                float  _MidPoint;
                float  _FlipAlong;

                float  _EmissionStrength;
                float  _HueShiftSpeed;
                float  _HueShiftAmount;

                float  _ScrollSpeed;
                float  _PulseSpeed;
                float  _PulseAmount;
                float  _WaveSpeed;
                float  _WaveStrength;
                float  _WaveFreq;

                float  _DistortAmount;
                float  _DistortSpeed;
                float  _DistortFreqA;
                float  _DistortFreqB;

                float  _CoreGlow;
                float  _CoreWidth;
                float  _EdgeGlow;
                float  _EdgeWidth;

                float  _SparkleIntensity;
                float  _SparkleDensity;
                float  _SparkleSpeed;
                float  _SparkleThreshold;

                float  _LineIntensity;
                float  _LineCount;
                float  _LineSharpness;
                float  _LineSpeed;

                float  _NoiseStrength;
                float  _NoiseErosion;
                float  _NoiseTiling;

                float  _HeadFadeEnd;
                float  _TailFadeStart;
                float  _WidthFalloff;

                float  _SoftParticleNear;
                float  _SoftParticleFar;
            CBUFFER_END

            // ════════════════════════════════════════════════════════
            //  Utility – colour space
            // ════════════════════════════════════════════════════════

            // RGB → HSV
            float3 RGBtoHSV(float3 c)
            {
                float4 K = float4(0.0, -1.0/3.0, 2.0/3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float  d = q.x - min(q.w, q.y);
                float  e = 1.0e-10;
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)),
                              d / (q.x + e),
                              q.x);
            }

            // HSV → RGB
            float3 HSVtoRGB(float3 c)
            {
                float4 K = float4(1.0, 2.0/3.0, 1.0/3.0, 3.0);
                float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
                return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
            }

            // Rotate hue by 'shift' (0–1 = full revolution)
            float3 ShiftHue(float3 rgb, float shift)
            {
                float3 hsv = RGBtoHSV(rgb);
                hsv.x      = frac(hsv.x + shift);
                return HSVtoRGB(hsv);
            }

            // ════════════════════════════════════════════════════════
            //  Utility – noise / hash
            // ════════════════════════════════════════════════════════

            // Fast 2-D hash [0,1]
            float Hash21(float2 p)
            {
                p  = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 19.19);
                return frac(p.x * p.y);
            }

            // Smooth value noise [0,1]
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);    // smoothstep curve

                return lerp(
                    lerp(Hash21(i),               Hash21(i + float2(1,0)), u.x),
                    lerp(Hash21(i + float2(0,1)), Hash21(i + float2(1,1)), u.x),
                    u.y);
            }

            // 2-octave fBm
            float FBM(float2 p)
            {
                float v = 0.0;
                v += ValueNoise(p)       * 0.6;
                v += ValueNoise(p * 2.1) * 0.3;
                v += ValueNoise(p * 4.3) * 0.1;
                return v;
            }

            // ════════════════════════════════════════════════════════
            //  Utility – sparkle
            //  Tiny bright flashes randomly distributed across the UV grid.
            // ════════════════════════════════════════════════════════

            float Sparkle(float2 uv, float time)
            {
                float2 cell   = floor(uv * _SparkleDensity);
                float  rng    = Hash21(cell);                       // stable random per cell
                float  phase  = frac(time * _SparkleSpeed + rng);  // each cell on own cycle
                float  flash  = pow(max(0.0, 1.0 - abs(phase - 0.5) * 5.0), 3.0);
                flash        *= step(_SparkleThreshold, rng);       // only some cells spark
                return flash;
            }

            // ════════════════════════════════════════════════════════
            //  Utility – speed lines
            //  Thin bright streaks running along UV.x for motion feel.
            // ════════════════════════════════════════════════════════

            float SpeedLines(float2 uv, float time)
            {
                // Offset each line band with a slow random drift
                float band       = frac(uv.y * _LineCount + Hash21(float2(floor(uv.y * _LineCount), 0)) * 2.0);
                float lineBright = pow(abs(sin(band * PI)), _LineSharpness);

                // Sliding energy along each streak
                float slide = frac(uv.x - time * _LineSpeed * 0.1 + Hash21(float2(floor(uv.y * _LineCount), 1)));
                float mask  = smoothstep(1.0, 0.4, slide);   // bright head, fade tail

                return lineBright * mask;
            }

            // ════════════════════════════════════════════════════════
            //  Vertex Shader
            // ════════════════════════════════════════════════════════

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color      = IN.color;
                OUT.screenPos  = ComputeScreenPos(OUT.positionCS);
                OUT.fogFactor  = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // ════════════════════════════════════════════════════════
            //  Fragment Shader
            // ════════════════════════════════════════════════════════

            half4 frag(Varyings IN) : SV_Target
            {
                float t  = _Time.y;
                float2 uv = IN.uv;                 // raw UVs from vertex

                // ── Along / across decomposition ──────────────────────
                // along : 0 = tail (oldest), 1 = head (newest)  [can flip]
                // cross : 0..1 across width
                float along = lerp(uv.x, 1.0 - uv.x, _FlipAlong);
                float cross = uv.y;

                // ─────────────────────────────────────────────────────
                //  1. UV DISTORTION  –  organic wiggle
                // ─────────────────────────────────────────────────────

                float2 distUV = float2(along, cross);

                // Primary wave (along-axis frequency)
                float waveA = sin(along * _DistortFreqA + t * _DistortSpeed) * _DistortAmount;
                // Secondary wave (cross-axis frequency, slight offset)
                float waveB = cos(cross * _DistortFreqB + t * _DistortSpeed * 0.7 + 1.3) * _DistortAmount * 0.5;

                distUV.y += waveA;
                distUV.x += waveB;

                // ─────────────────────────────────────────────────────
                //  2. TEXTURE SAMPLES
                // ─────────────────────────────────────────────────────

                // Scrolling main texture
                float2 mainUV   = distUV * _MainTex_ST.xy + _MainTex_ST.zw;
                mainUV.x       -= t * _ScrollSpeed;
                half4  texSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUV);

                // Noise texture (slower scroll, independent tiling)
                float2 noiseUV  = distUV * _NoiseTiling + _NoiseTex_ST.zw;
                noiseUV.x      -= t * _ScrollSpeed * 0.3;
                noiseUV.y      += t * _ScrollSpeed * 0.1;
                float  noiseT   = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).r;

                // Procedural fBm (always available, layered on top)
                float  noiseP   = FBM(distUV * _NoiseTiling * 2.0 + float2(t * 0.2, 0.0));

                // Blend texture and procedural noise
                float  noise    = lerp(noiseP, noiseT, 0.5);

                // ─────────────────────────────────────────────────────
                //  3. THREE-POINT COLOR GRADIENT  (tail → mid → head)
                // ─────────────────────────────────────────────────────

                float  t01      = saturate(along);
                float  blend1   = saturate(t01 / max(_MidPoint, 0.001));
                float  blend2   = saturate((t01 - _MidPoint) / max(1.0 - _MidPoint, 0.001));
                half4  gradCol  = lerp(lerp(_ColorTail, _ColorMid, blend1), _ColorHead, blend2);

                // Multiply by TrailRenderer vertex colour (supports its own gradient / alpha)
                gradCol        *= IN.color;

                // ─────────────────────────────────────────────────────
                //  4. HUE SHIFT ANIMATION
                // ─────────────────────────────────────────────────────

                if (_HueShiftSpeed > 0.001)
                {
                    float hShift   = frac(t * _HueShiftSpeed * 0.05);
                    gradCol.rgb    = lerp(gradCol.rgb,
                                         ShiftHue(gradCol.rgb, hShift),
                                         _HueShiftAmount);
                }

                // ─────────────────────────────────────────────────────
                //  5. CROSS-WIDTH PROFILE  (centre glow + edge rim)
                // ─────────────────────────────────────────────────────

                float centreW = 1.0 - abs(cross * 2.0 - 1.0);    // 0 at edges → 1 at centre
                float edgeW   = 1.0 - centreW;                    // 1 at edges → 0 at centre

                float coreBoost = pow(saturate(centreW / max(_CoreWidth, 0.001)), 2.0) * _CoreGlow;
                float edgeBoost = pow(saturate(edgeW  / max(_EdgeWidth,  0.001)), 3.0) * _EdgeGlow;

                // ─────────────────────────────────────────────────────
                //  6. PULSE  (global breathing + travelling wave)
                // ─────────────────────────────────────────────────────

                float breathe    = 1.0 + sin(t * _PulseSpeed) * _PulseAmount;
                float travelWave = 1.0 + sin(along * _WaveFreq - t * _WaveSpeed) * _WaveStrength;

                // ─────────────────────────────────────────────────────
                //  7. SPARKLE
                // ─────────────────────────────────────────────────────

                float2 sparkUV  = distUV * float2(1.5, 3.0);
                float  spark    = Sparkle(sparkUV, t) * _SparkleIntensity;

                // ─────────────────────────────────────────────────────
                //  8. SPEED LINES
                // ─────────────────────────────────────────────────────

                float lines = SpeedLines(distUV, t) * _LineIntensity;

                // ─────────────────────────────────────────────────────
                //  9. COMPOSE EMISSION
                // ─────────────────────────────────────────────────────

                // Base: gradient * texture, modulated by noise brightness
                half3 emission  = gradCol.rgb * texSample.rgb;
                emission       *= 1.0 + (noise - 0.5) * _NoiseStrength * 2.0;

                // Apply emission multiplier and animation
                emission       *= _EmissionStrength * breathe * travelWave;

                // Additive glow layers
                emission       += gradCol.rgb * coreBoost;
                emission       += gradCol.rgb * edgeBoost;

                // Sparkle and speed-line overlays (use gradient colour)
                emission       += gradCol.rgb * spark;
                emission       += gradCol.rgb * lines;

                // ─────────────────────────────────────────────────────
                //  10. ALPHA
                // ─────────────────────────────────────────────────────

                float alpha = gradCol.a * texSample.a;

                // Soft head & tail fade
                float headFade = smoothstep(0.0, _HeadFadeEnd,   along);   // fade in at head end
                float tailFade = smoothstep(1.0, _TailFadeStart, along);   // fade out to tail
                alpha         *= headFade * tailFade;

                // Smooth width falloff (rounded cross-section)
                float widthAlpha = pow(centreW, _WidthFalloff);
                alpha           *= widthAlpha;

                // Noise erosion – breaks up the silhouette organically
                float erosion = smoothstep(0.0, _NoiseErosion, noise);
                alpha        *= saturate(erosion + (1.0 - _NoiseErosion));

                // ─────────────────────────────────────────────────────
                //  11. SOFT PARTICLES  (fade where trail clips geometry)
                // ─────────────────────────────────────────────────────

                #if defined(_SOFTPARTICLES_ON)
                {
                    float2 screenUV    = IN.screenPos.xy / IN.screenPos.w;
                    float  rawDepth    = SampleSceneDepth(screenUV);
                    float  sceneEye    = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float  fragEye     = IN.screenPos.w;
                    float  depthDelta  = sceneEye - fragEye;
                    float  softFade    = saturate((depthDelta - _SoftParticleNear)
                                                / max(_SoftParticleFar - _SoftParticleNear, 0.001));
                    softFade           = smoothstep(0.0, 1.0, softFade);
                    alpha             *= softFade;
                }
                #endif

                // ─────────────────────────────────────────────────────
                //  12. FOG & OUTPUT
                // ─────────────────────────────────────────────────────

                half3 finalRGB = MixFog(emission, IN.fogFactor);

                return half4(finalRGB, saturate(alpha));
            }

            ENDHLSL
        }
    }

    // Soft-particles keyword is toggled via the _SoftParticles toggle
    // in the Inspector; no custom ShaderGUI needed.
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
