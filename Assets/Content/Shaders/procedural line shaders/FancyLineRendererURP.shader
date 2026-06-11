// ================================================================
//  FancyLineRendererURP.shader
//  State-of-the-art procedural URP shader for Unity Line Renderer
//
//  Features:
//    * Multi-layer radial glow with inner/outer color gradient
//    * Bright core beam with configurable sharpness & bloom
//    * Energy bolts / pulses traveling along the line
//    * Simplex + FBM + Voronoi procedural noise
//    * Multi-iteration domain warp & curl warp
//    * Voronoi spark shimmer with animated flicker
//    * Full HSV hue-shift & saturation animation
//    * Brightness wave, chromatic-aberration edge fringing
//    * UV distortion / texture-based displacement
//    * SRP Batcher compatible, GPU Instancing support
//    * Additive blending - HDR bloom-ready
//
//  Usage:
//    Assign to Material used by Line Renderer component.
//    Set Line Renderer Texture Mode -> "Tile" for tiling effects,
//    or "Stretch" for whole-line effects.
//    Enable HDR on camera + URP Bloom post-process for best results.
// ================================================================

Shader "Custom/URP/FancyLineRenderer"
{
    Properties
    {
        // -- BASE ----------------------------------------------
        [Header(Base)]
        _MainTex             ("Line Texture (optional)",    2D)           = "white" {}
        [HDR] _BaseColor     ("Base Tint",                  Color)        = (0.2, 0.6, 1.0, 1.0)

        // -- CORE BEAM ------------------------------------------
        [Header(Core Beam)]
        [HDR] _CoreColor     ("Core Color",                 Color)        = (1.0, 1.0, 1.0, 1.0)
        _CoreWidth           ("Core Half-Width",            Range(0.001, 0.48))  = 0.07
        _CoreIntensity       ("Core Intensity",             Range(1,  30))  = 10.0
        _CoreSharpness       ("Core Edge Sharpness",        Range(1,  20))  = 6.0
        _CoreSoftness        ("Core Softness",              Range(0.001, 0.15)) = 0.03

        // -- GLOW ----------------------------------------------
        [Header(Glow)]
        [HDR] _GlowInner     ("Inner Glow Color",           Color)        = (0.3, 0.7, 1.0, 1.0)
        [HDR] _GlowOuter     ("Outer Glow Color",           Color)        = (0.05, 0.2, 0.8, 1.0)
        _GlowWidth           ("Glow Radius",                Range(0.05, 0.5)) = 0.42
        _GlowFalloff         ("Glow Falloff Power",         Range(0.5, 8.0))  = 2.8
        _GlowIntensity       ("Glow Intensity",             Range(0,  8))   = 2.5
        _GlowPulseSpeed      ("Glow Pulse Speed",           Range(0, 15))   = 2.0
        _GlowPulseAmount     ("Glow Pulse Amount",          Range(0,  1))   = 0.25
        _GlowFlickerSpeed    ("Glow Flicker Speed",         Range(0, 60))   = 0.0
        _GlowFlickerAmount   ("Glow Flicker Amount",        Range(0,  1))   = 0.0

        // -- ENERGY BOLTS ---------------------------------------
        [Header(Energy Bolts)]
        [HDR] _BoltColor     ("Bolt Color",                 Color)        = (1.0, 0.95, 0.35, 1.0)
        _BoltSpeed           ("Bolt Travel Speed",          Range(-40, 40))  = 8.0
        _BoltCount           ("Bolt Count",                 Range(1,  8))   = 3
        _BoltWidth           ("Bolt Width",                 Range(0.02, 0.6)) = 0.14
        _BoltSoftness        ("Bolt Softness",              Range(0.001, 0.4)) = 0.07
        _BoltIntensity       ("Bolt Intensity",             Range(0, 15))   = 5.0
        _BoltNoiseMix        ("Bolt Noise Warp",            Range(0,  1))   = 0.45
        _BoltJitter          ("Bolt Jitter",                Range(0,  1))   = 0.3

        // -- NOISE ----------------------------------------------
        [Header(Procedural Noise FBM)]
        _NoiseScale          ("Noise UV Scale",             Range(0.5, 80))   = 14.0
        _NoiseSpeed          ("Noise Scroll Speed",         Float)            = 1.5
        _NoiseIntensity      ("Noise Intensity",            Range(0, 2.0))    = 0.35
        _NoiseOctaves        ("FBM Octaves",                Range(1, 6))      = 4
        _NoiseLacunarity     ("FBM Lacunarity",             Range(1, 4))      = 2.05
        _NoisePersistence    ("FBM Persistence",            Range(0.1, 0.9))  = 0.48
        _RidgedNoiseMix      ("Ridge Noise Mix",            Range(0, 1))      = 0.3
        _NoiseColorMix       ("Noise Color Influence",      Range(0, 1))      = 0.4

        // -- DOMAIN WARP ----------------------------------------
        [Header(Domain Warp)]
        _WarpScale           ("Warp UV Scale",              Range(0.5, 20))   = 4.5
        _WarpSpeed           ("Warp Speed",                 Float)            = 0.35
        _WarpIntensity       ("Warp Intensity",             Range(0, 0.6))    = 0.15
        _WarpIterations      ("Warp Iterations (1-4)",      Range(1, 4))      = 2
        _CurlWarpMix         ("Curl Warp Mix",              Range(0, 1))      = 0.4
        _CurlSpeed           ("Curl Speed",                 Float)            = 0.2
        _CurlIntensity       ("Curl Intensity",             Range(0, 0.5))    = 0.1

        // -- VORONOI SPARKS -------------------------------------
        [Header(Voronoi Sparks)]
        [HDR] _SparkColor    ("Spark Color",                Color)        = (1.0, 1.0, 0.8, 1.0)
        _SparkDensity        ("Spark Density",              Range(5, 120))    = 40.0
        _SparkSpeed          ("Spark Drift Speed",          Range(0, 100))    = 20.0
        _SparkIntensity      ("Spark Intensity",            Range(0, 20))     = 8.0
        _SparkThreshold      ("Spark Threshold",            Range(0.5, 0.999)) = 0.86
        _SparkFlickerSpeed   ("Spark Flicker Speed",        Range(0, 30))     = 10.0
        _SparkOnlyInCore     ("Sparks In Core Only",        Range(0, 1))      = 0.0

        // -- COLOR ANIMATION ------------------------------------
        [Header(Color Animation)]
        _HueShiftSpeed       ("Hue Shift Speed",            Range(0, 10))     = 0.6
        _HueShiftAmount      ("Hue Shift Range",            Range(0, 1))      = 0.18
        _SaturationMult      ("Saturation Multiplier",      Range(0, 3))      = 1.3
        _BrightnessWave      ("Brightness Wave",            Range(0, 1))      = 0.1
        _BrightnessWaveSpeed ("Brightness Wave Speed",      Range(0, 20))     = 3.0
        _BrightnessWaveFreq  ("Brightness Wave Frequency",  Range(0.5, 10))   = 1.0

        // -- UV DISTORTION --------------------------------------
        [Header(UV Distortion)]
        _DistortScale        ("Distort UV Scale",           Range(0.5, 20))   = 5.0
        _DistortSpeed        ("Distort Speed",              Float)            = 0.7
        _DistortAmount       ("Distort Amount",             Range(0, 0.3))    = 0.04

        // -- CHROMATIC ABERRATION -------------------------------
        [Header(Chromatic Aberration)]
        _ChromaAmount        ("Chroma Aberration Amount",   Range(0, 0.05))   = 0.012
        _ChromaEdgeFocus     ("Chroma Edge Focus",          Range(0, 1))      = 0.6

        // -- MISC ------------------------------------------------
        [Header(Misc)]
        _OverallBrightness   ("Overall Brightness",         Range(0, 5))      = 1.0
        _AlphaMultiplier     ("Alpha Multiplier",           Range(0, 2))      = 1.0
        _EdgeFadePower       ("Edge Fade Power",            Range(0.5, 5))    = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType"       = "Transparent"
            "Queue"            = "Transparent+1"
            "RenderPipeline"   = "UniversalPipeline"
            "IgnoreProjector"  = "True"
            "PreviewType"      = "Plane"
        }

        // -- PASS: ADDITIVE GLOW ---------------------------------
        Pass
        {
            Name "FancyLineForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend  One One          // Additive - combines with scene for bloom
            ZWrite Off
            ZTest  LEqual
            Cull   Off

            HLSLPROGRAM
            #pragma vertex   Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
                                    
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ---------- HASH ----------
            float hash12L(float2 p){ return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float2 hash22L(float2 p){
                p=float2(dot(p,float2(127.1,311.7)),dot(p,float2(269.5,183.3)));
                return frac(sin(p)*43758.5453);
            }
            float2 hash2TL(float2 p,float t){
                p=float2(dot(p,float2(127.1,311.7)),dot(p,float2(269.5,183.3)));
                return 0.5+0.5*sin(t+6.2831853*frac(sin(p)*43758.5453));
            }

            // ---------- GRADIENT NOISE (quintic) ----------
            float gNoiseL(float2 p){
                float2 i=floor(p); float2 f=frac(p);
                float2 u=f*f*f*(f*(f*6.0-15.0)+10.0);
                float2 g00=(hash22L(i+float2(0,0))*2.0-1.0),
                       g10=(hash22L(i+float2(1,0))*2.0-1.0),
                       g01=(hash22L(i+float2(0,1))*2.0-1.0),
                       g11=(hash22L(i+float2(1,1))*2.0-1.0);
                return lerp(lerp(dot(g00,f-float2(0,0)),dot(g10,f-float2(1,0)),u.x),
                            lerp(dot(g01,f-float2(0,1)),dot(g11,f-float2(1,1)),u.x),u.y);
            }

            // ---------- VALUE NOISE ----------
            float vNoiseL(float2 p){
                float2 i=floor(p); float2 f=frac(p);
                float2 u=f*f*(3.0-2.0*f);
                return lerp(lerp(hash12L(i+float2(0,0)),hash12L(i+float2(1,0)),u.x),
                            lerp(hash12L(i+float2(0,1)),hash12L(i+float2(1,1)),u.x),u.y);
            }

            // ---------- FBM ----------
            float fbmL(float2 p,int oct,float lac,float per){
                float v=0,a=0.5,fr=1,mx=0;
                [unroll(6)]
                for(int i=0;i<6;i++){
                    if(i>=oct) break;
                    v+=a*gNoiseL(p*fr); mx+=a; fr*=lac; a*=per;
                }
                return v/(mx+1e-5);
            }

            // ---------- RIDGE FBM ----------
            float ridgeFBML(float2 p,int oct){
                float v=0,a=0.5,fr=1,mx=0;
                [unroll(6)]
                for(int i=0;i<6;i++){
                    if(i>=oct) break;
                    float n=1.0-abs(gNoiseL(p*fr)); n*=n;
                    v+=a*n; mx+=a; fr*=2.0; a*=0.48;
                }
                return v/(mx+1e-5);
            }

            // ---------- VORONOI (animated) ----------
            float voronoiL(float2 p,float t){
                float2 i=floor(p),f=frac(p); float md=8.0;
                [unroll(9)]
                for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++){
                    float2 nb=float2(x,y);
                    float2 h=hash2TL(i+nb,t);
                    float2 d=nb-f+h; md=min(md,dot(d,d));
                }
                return sqrt(md);
            }

            // ---------- DOMAIN WARP ----------
            float2 domainWarpL(float2 p,float sc,float spd,float inten,int iters){
                float t=_Time.y*spd;
                [unroll(4)]
                for(int i=0;i<4;i++){
                    if(i>=iters) break;
                    float fi=float(i);
                    p+=float2(gNoiseL(p*sc+float2(t+fi*1.73,0)),
                              gNoiseL(p*sc+float2(0,t+fi*2.17)))*inten;
                }
                return p;
            }

            // ---------- CURL WARP ----------
            float2 curlWarpL(float2 p,float sc,float spd,float inten){
                float t=_Time.y*spd; float eps=0.01;
                float n0=gNoiseL(p*sc+float2(t,0));
                float nx=gNoiseL(p*sc+float2(t,eps));
                float ny=gNoiseL(p*sc+float2(t+eps,0));
                return p+float2(nx-n0,-(ny-n0))/eps*inten*0.05;
            }

            // ---------- HSV ----------
            float3 rgb2hsvL(float3 c){
                float4 K=float4(0,-1.0/3.0,2.0/3.0,-1.0);
                float4 p=lerp(float4(c.bg,K.wz),float4(c.gb,K.xy),step(c.b,c.g));
                float4 q=lerp(float4(p.xyw,c.r),float4(c.r,p.yzx),step(p.x,c.r));
                float d=q.x-min(q.w,q.y);
                return float3(abs(q.z+(q.w-q.y)/(6.0*d+1e-10)),d/(q.x+1e-10),q.x);
            }
            float3 hsv2rgbL(float3 c){
                float4 K=float4(1.0,2.0/3.0,1.0/3.0,3.0);
                return c.z*lerp(K.xxx,saturate(abs(frac(c.xxx+K.xyz)*6.0-K.www)-K.xxx),c.y);
            }
            float3 shiftHueL(float3 col,float sh,float sat){
                float3 h=rgb2hsvL(col); h.x=frac(h.x+sh); h.y=saturate(h.y*sat);
                return hsv2rgbL(h);
            }

            // - Textures & Samplers ------------------------------
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // - CBuffer (SRP Batcher) ----------------------------
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BaseColor;
                float4 _CoreColor;
                float  _CoreWidth, _CoreIntensity, _CoreSharpness, _CoreSoftness;
                float4 _GlowInner, _GlowOuter;
                float  _GlowWidth, _GlowFalloff, _GlowIntensity;
                float  _GlowPulseSpeed, _GlowPulseAmount;
                float  _GlowFlickerSpeed, _GlowFlickerAmount;
                float4 _BoltColor;
                float  _BoltSpeed, _BoltCount, _BoltWidth, _BoltSoftness;
                float  _BoltIntensity, _BoltNoiseMix, _BoltJitter;
                float  _NoiseScale, _NoiseSpeed, _NoiseIntensity;
                float  _NoiseOctaves, _NoiseLacunarity, _NoisePersistence;
                float  _RidgedNoiseMix, _NoiseColorMix;
                float  _WarpScale, _WarpSpeed, _WarpIntensity, _WarpIterations;
                float  _CurlWarpMix, _CurlSpeed, _CurlIntensity;
                float4 _SparkColor;
                float  _SparkDensity, _SparkSpeed, _SparkIntensity;
                float  _SparkThreshold, _SparkFlickerSpeed, _SparkOnlyInCore;
                float  _HueShiftSpeed, _HueShiftAmount, _SaturationMult;
                float  _BrightnessWave, _BrightnessWaveSpeed, _BrightnessWaveFreq;
                float  _DistortScale, _DistortSpeed, _DistortAmount;
                float  _ChromaAmount, _ChromaEdgeFocus;
                float  _OverallBrightness, _AlphaMultiplier, _EdgeFadePower;

            CBUFFER_END

            // - Vertex I/O ---------------------------------------
            struct Attributes {
                float4 posOS : POSITION;
                float2 uv    : TEXCOORD0;
                float4 col   : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings {
                float4 posHCS : SV_POSITION;
                float2 uv     : TEXCOORD0;
                float4 col    : TEXCOORD1;
                float3 wpos   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // - VERTEX -------------------------------------------
            Varyings Vert(Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                Varyings OUT;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.posHCS = TransformObjectToHClip(IN.posOS.xyz);
                OUT.uv     = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.col    = IN.col;
                OUT.wpos   = TransformObjectToWorld(IN.posOS.xyz);
                return OUT;
            }

            // - FRAGMENT -----------------------------------------
            half4 Frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;         // x: along line, y: 0..1 across width
                float  t  = _Time.y;

                // centV: 0 at beam center, 1 at edge
                float centV = abs(uv.y * 2.0 - 1.0);

                // -- 1. UV DISTORTION (wavy displacement) --------
                float2 distP = uv * _DistortScale + float2(t * _DistortSpeed,
                                                            t * _DistortSpeed * 0.31);
                float2 distOff = float2(gNoiseL(distP + float2(0.0, 3.14)),
                                         gNoiseL(distP + float2(1.73, 0.0)));
                float2 warpedUV = uv + distOff * _DistortAmount;

                // -- 2. DOMAIN WARP (cross-beam distortion) ------
                float2 dwP = domainWarpL(uv * _WarpScale, 1.0,
                                          _WarpSpeed, _WarpIntensity,
                                          (int)_WarpIterations);
                float2 cwP = curlWarpL(uv * _WarpScale, 1.0,
                                        _CurlSpeed, _CurlIntensity);
                float2 finalWarpP = lerp(dwP, cwP, _CurlWarpMix);

                float warpDisp = gNoiseL(finalWarpP + float2(t * _WarpSpeed * 0.4, 0));
                centV = saturate(centV + warpDisp * _WarpIntensity * 0.6);

                // -- 3. FBM + RIDGE NOISE -------------------------
                float2 nP = float2(uv.x * _NoiseScale + t * _NoiseSpeed,
                                    uv.y * _NoiseScale * 0.45);
                float fbmN    = fbmL(nP, (int)_NoiseOctaves, _NoiseLacunarity, _NoisePersistence);
                float ridgeN  = ridgeFBML(nP * 0.7 + float2(1.5, 2.3), (int)_NoiseOctaves);
                float noiseN  = lerp(fbmN, ridgeN, _RidgedNoiseMix);
                noiseN = noiseN * 0.5 + 0.5; // remap to [0,1]

                // Noise also warps centV slightly for organic edge
                centV = saturate(centV + (noiseN - 0.5) * _NoiseIntensity * 0.3);

                // -- 4. TEXTURE SAMPLE (with chroma aberration) ---
                float chromaStr = _ChromaAmount * lerp(1.0 - centV, centV, _ChromaEdgeFocus);
                float2 chromaDir = float2(gNoiseL(uv * 3.0 + t), gNoiseL(uv * 3.0 + t + 1.5)) * 2.0 - 1.0;
                chromaDir = normalize(chromaDir + float2(0.001, 0.001));
                float4 texR = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUV + chromaDir * chromaStr);
                float4 texG = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUV);
                float4 texB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUV - chromaDir * chromaStr);
                float4 texCol = float4(texR.r, texG.g, texB.b, texG.a);

                // -- 5. GLOW SHAPE --------------------------------
                float glowPulse = 1.0 + sin(t * _GlowPulseSpeed) * _GlowPulseAmount;
                float flicker   = 1.0 - _GlowFlickerAmount * saturate(
                    vNoiseL(float2(t * _GlowFlickerSpeed * 0.1, 0.3)) );
                float glowMask  = saturate(1.0 - centV / (_GlowWidth + 1e-5));
                float glowShape = pow(glowMask, _GlowFalloff) * glowPulse * flicker;
                glowShape      *= lerp(1.0, noiseN, _NoiseIntensity * 0.5); // noise variation
                glowShape      *= _GlowIntensity;

                // Glow gradient from inner to outer
                float glowT     = saturate(centV / (_GlowWidth + 1e-5));
                float3 glowRGB  = lerp(_GlowInner.rgb, _GlowOuter.rgb, pow(glowT, 1.5));

                // -- 6. CORE BEAM ---------------------------------
                float coreMask  = 1.0 - smoothstep(_CoreWidth - _CoreSoftness,
                                                    _CoreWidth + _CoreSoftness, centV);
                float coreShape = pow(coreMask, _CoreSharpness) * _CoreIntensity;

                // -- 7. ENERGY BOLTS ------------------------------
                float boltTotal = 0.0;
                int   boltCount = (int)clamp(_BoltCount, 1, 8);
                [unroll(8)]
                for (int bi = 0; bi < 8; bi++)
                {
                    if (bi >= boltCount) break;
                    float bOffset = float(bi) / float(boltCount);
                    // Jitter timing per bolt
                    float jitter  = _BoltJitter * (hash12L(float2(float(bi), 1.23)) - 0.5) * 0.05;
                    float bPhase  = frac(uv.x + t * _BoltSpeed * 0.05 + bOffset + jitter);
                    float bDist   = abs(bPhase - 0.5) * 2.0;
                    float bShape  = 1.0 - smoothstep(_BoltWidth - _BoltSoftness,
                                                      _BoltWidth + _BoltSoftness, bDist);
                    // Restrict bolts to glow volume
                    bShape       *= glowShape / (_GlowIntensity + 1e-5);
                    // Noise modulates bolt brightness
                    float bNoise  = noiseN * _BoltNoiseMix + (1.0 - _BoltNoiseMix);
                    bShape       *= bNoise;
                    boltTotal    += bShape;
                }
                boltTotal = saturate(boltTotal);

                // -- 8. VORONOI SPARKS ----------------------------
                float sparkZone = lerp(glowShape / (_GlowIntensity + 1e-5), coreShape / (_CoreIntensity + 1e-5), _SparkOnlyInCore);
                float2 spP  = float2(uv.x * _SparkDensity + t * _SparkSpeed * 0.06,
                                      uv.y * _SparkDensity * 0.45);
                float  vd   = voronoiL(spP, t * _SparkFlickerSpeed * 0.1);
                float  sparkShape = smoothstep(_SparkThreshold, 1.0, 1.0 - vd);
                sparkShape   *= sparkZone;
                // Random flicker kill
                float spFlick = step(0.25, vNoiseL(spP * 0.08 + float2(t * 2.5, 0.7)));
                sparkShape   *= spFlick;

                // -- 9. COLOR ANIMATION ---------------------------
                float hShift      = t * _HueShiftSpeed * _HueShiftAmount;
                float brightWave  = 1.0 + sin(t * _BrightnessWaveSpeed
                                             * _BrightnessWaveFreq) * _BrightnessWave;

                float3 cGlow  = shiftHueL(glowRGB,        hShift,        _SaturationMult);
                float3 cCore  = shiftHueL(_CoreColor.rgb,  hShift * 0.4,  _SaturationMult);
                float3 cBolt  = shiftHueL(_BoltColor.rgb,  hShift * 2.1,  _SaturationMult * 1.1);
                float3 cSpark = shiftHueL(_SparkColor.rgb, hShift * 1.7,  _SaturationMult);

                // Noise tints glow slightly
                float3 noiseColor = lerp(float3(1,1,1),
                                          float3(noiseN, noiseN * 0.7, 1.0 - noiseN * 0.4),
                                          _NoiseColorMix);

                // -- 10. COMPOSITE --------------------------------
                float3 col = float3(0, 0, 0);
                col += cGlow  * glowShape * noiseColor;       // Glow halo
                col += cCore  * coreShape;                     // Core beam
                col += cBolt  * boltTotal * _BoltIntensity;   // Energy bolts
                col += cSpark * sparkShape * _SparkIntensity; // Sparks

                // Base tint  texture  vertex color
                col *= _BaseColor.rgb * texCol.rgb * IN.col.rgb;

                // Global brightness wave
                col *= brightWave * _OverallBrightness;

                // -- 11. ALPHA ------------------------------------
                float edgeFade = pow(saturate(glowShape / (_GlowIntensity + 1e-5)), _EdgeFadePower);
                float alpha    = saturate(edgeFade * IN.col.a * _AlphaMultiplier);

                // For additive blending: output color  alpha so dim
                // areas don't over-contribute
                return half4(col * alpha, alpha);
            }

            ENDHLSL
        }
    }

    FallBack Off
}
