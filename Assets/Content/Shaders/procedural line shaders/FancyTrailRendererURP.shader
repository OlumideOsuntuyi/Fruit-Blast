// ================================================================
//  FancyTrailRendererURP.shader
//  State-of-the-art procedural URP shader for Unity Trail Renderer
//
//  Unique Trail Features (beyond line shader):
//    * Lifetime fade via vertex alpha  (0=old tail, 1=new head)
//    * Age-driven turbulence - tail warps MORE over time
//    * Ribbon sheen - anisotropic specular band
//    * Nebula swirl - voronoi cloud billowing in the wake
//    * Wake streaks - speed-line afterglow inside trail
//    * Natural taper - trail narrows toward old end
//    * Ember discharge - hot particles at fresh head
//    * Heat shimmer - wavy UV offset for refraction
//    * Full FBM / Ridged / Voronoi noise suite
//    * Multi-iteration domain warp (age-amplified)
//    * HSV colour animation, brightness wave
//    * SRP Batcher & GPU Instancing compatible
//    * Additive blend - HDR bloom-ready
//
//  Usage:
//    Assign to Material on Trail Renderer component.
//    Texture Mode -> Tile or Stretch.
//    Trail Renderer's built-in vertex alpha drives lifetime fade.
// ================================================================

Shader "Custom/URP/FancyTrailRenderer"
{
    Properties
    {
        [Header(Base)]
        _MainTex              ("Trail Texture",               2D)      = "white" {}
        [HDR] _BaseColor      ("Base Tint",                   Color)   = (0.1, 0.8, 1.0, 1.0)
        _TextureScrollSpeed   ("Texture Scroll Speed",        Float)   = 1.0

        [Header(Core Beam)]
        [HDR] _CoreColor      ("Core Color",                  Color)   = (1.0, 1.0, 1.0, 1.0)
        _CoreWidth            ("Core Half-Width",             Range(0.001, 0.49)) = 0.07
        _CoreIntensity        ("Core Intensity",              Range(1, 25)) = 9.0
        _CoreSharpness        ("Core Sharpness",              Range(1, 20)) = 7.0

        [Header(Glow)]
        [HDR] _GlowInner      ("Inner Glow",                  Color)   = (0.2, 0.8, 1.0, 1.0)
        [HDR] _GlowOuter      ("Outer Glow",                  Color)   = (0.0, 0.2, 0.7, 1.0)
        _GlowWidth            ("Glow Radius",                 Range(0.05, 0.5)) = 0.44
        _GlowFalloff          ("Glow Falloff Power",          Range(0.5, 8))  = 2.6
        _GlowIntensity        ("Glow Intensity",              Range(0, 8))    = 2.2
        _GlowPulseSpeed       ("Pulse Speed",                 Range(0, 15))   = 2.5
        _GlowPulseAmount      ("Pulse Amount",                Range(0, 1))    = 0.2

        [Header(Lifetime and Tail)]
        _LifetimeFadePower    ("Lifetime Fade Power",         Range(0.1, 5))  = 1.4
        _LifetimeFadeStart    ("Fade Start (0=tail,1=head)",  Range(0, 1))    = 0.0
        _TailNarrowPower      ("Tail Narrow Power",           Range(0.1, 5))  = 1.2
        _TailColorShift       ("Tail Hue Shift",              Range(-0.5, 0.5)) = -0.1
        _TailSaturationFade   ("Tail Saturation Fade",        Range(0, 1))    = 0.4

        [Header(Age Turbulence)]
        _TurbulenceMaxAge     ("Max Turbulence at Tail",      Range(0, 2))    = 0.6
        _TurbulenceFreq       ("Turbulence Frequency",        Range(0.5, 30)) = 8.0
        _TurbulenceSpeed      ("Turbulence Speed",            Float)          = 2.0
        _TurbulenceOctaves    ("Turbulence Octaves",          Range(1, 5))    = 3

        [Header(Nebula Swirl)]
        [HDR] _NebulaColor    ("Nebula Color",                Color)   = (0.2, 0.1, 0.8, 1.0)
        _NebulaScale          ("Nebula Scale",                Range(1, 30)) = 8.0
        _NebulaSpeed          ("Nebula Speed",                Float)        = 0.25
        _NebulaIntensity      ("Nebula Intensity",            Range(0, 5))  = 1.5
        _NebulaContrast       ("Nebula Contrast",             Range(1, 8))  = 3.0
        _NebulaDomainWarp     ("Nebula Warp",                 Range(0, 0.5)) = 0.15
        _NebulaAgeFade        ("Nebula Fades at Head",        Range(0, 1))  = 0.7

        [Header(Ribbon Sheen)]
        [HDR] _SheenColor     ("Sheen Color",                 Color)   = (1.0, 1.0, 0.9, 1.0)
        _SheenWidth           ("Sheen Band Width",            Range(0.01, 0.49)) = 0.12
        _SheenOffset          ("Sheen Position (0-1)",        Range(0, 0.9)) = 0.3
        _SheenIntensity       ("Sheen Intensity",             Range(0, 10)) = 3.0
        _SheenSpeed           ("Sheen Oscillate Speed",       Range(0, 10)) = 1.5
        _SheenOscillate       ("Sheen Oscillate Amount",      Range(0, 0.4)) = 0.1
        _SheenSharpness       ("Sheen Sharpness",             Range(1, 20)) = 6.0

        [Header(Wake Streaks)]
        [HDR] _WakeColor      ("Wake Color",                  Color)   = (0.4, 0.7, 1.0, 1.0)
        _WakeCount            ("Wake Count",                  Range(1, 10)) = 4
        _WakeSpeed            ("Wake Drift Speed",            Float)       = -0.5
        _WakeWidth            ("Wake Width",                  Range(0.001, 0.3)) = 0.04
        _WakeIntensity        ("Wake Intensity",              Range(0, 6))  = 2.0
        _WakeAgeFade          ("Wake Fades with Age",         Range(0, 1))  = 0.8
        _WakeNoise            ("Wake Noise Warp",             Range(0, 1))  = 0.5

        [Header(Ember Discharge at Head)]
        [HDR] _EmberColor     ("Ember Color",                 Color)   = (1.0, 0.6, 0.1, 1.0)
        _EmberDensity         ("Ember Density",               Range(5, 80))  = 30.0
        _EmberSpeed           ("Ember Speed",                 Range(0, 50))  = 15.0
        _EmberIntensity       ("Ember Intensity",             Range(0, 15))  = 6.0
        _EmberThreshold       ("Ember Threshold",             Range(0.5, 0.999)) = 0.85
        _EmberHeadWidth       ("Ember Head Zone",             Range(0, 1))   = 0.3

        [Header(Procedural Noise)]
        _NoiseScale           ("Noise Scale",                 Range(0.5, 80)) = 12.0
        _NoiseSpeed           ("Noise Speed",                 Float)          = 1.8
        _NoiseIntensity       ("Noise Intensity",             Range(0, 2))    = 0.3
        _NoiseOctaves         ("FBM Octaves",                 Range(1, 6))    = 4
        _NoiseLacunarity      ("FBM Lacunarity",              Range(1, 4))    = 2.1
        _NoisePersistence     ("FBM Persistence",             Range(0.1, 0.9)) = 0.47

        [Header(Domain Warp)]
        _WarpScale            ("Warp Scale",                  Range(0.5, 20)) = 5.0
        _WarpSpeed            ("Warp Speed",                  Float)          = 0.4
        _WarpIntensity        ("Warp Intensity",              Range(0, 0.6))  = 0.12
        _WarpIterations       ("Warp Iterations",             Range(1, 4))    = 2

        [Header(Voronoi Sparks)]
        [HDR] _SparkColor     ("Spark Color",                 Color)   = (1.0, 0.9, 0.7, 1.0)
        _SparkDensity         ("Spark Density",               Range(5, 120)) = 35.0
        _SparkSpeed           ("Spark Speed",                 Range(0, 100)) = 18.0
        _SparkIntensity       ("Spark Intensity",             Range(0, 20))  = 7.0
        _SparkThreshold       ("Spark Threshold",             Range(0.5, 0.999)) = 0.87
        _SparkFlickerSpeed    ("Spark Flicker",               Range(0, 30))  = 10.0

        [Header(Color Animation)]
        _HueShiftSpeed        ("Hue Shift Speed",             Range(0, 10)) = 0.7
        _HueShiftAmount       ("Hue Shift Range",             Range(0, 1))  = 0.15
        _SaturationMult       ("Saturation Mult",             Range(0, 3))  = 1.25
        _BrightnessWave       ("Brightness Wave",             Range(0, 1))  = 0.12
        _BrightnessWaveSpeed  ("Wave Speed",                  Range(0, 20)) = 3.5

        [Header(Heat Shimmer)]
        _ShimmerScale         ("Shimmer Scale",               Range(1, 30)) = 10.0
        _ShimmerSpeed         ("Shimmer Speed",               Float)        = 3.0
        _ShimmerAmount        ("Shimmer Amount",              Range(0, 0.2)) = 0.025

        [Header(Misc)]
        _OverallBrightness    ("Overall Brightness",          Range(0, 5))  = 1.0
        _AlphaMultiplier      ("Alpha Multiplier",            Range(0, 2))  = 1.0
        _EdgeFadePower        ("Edge Fade Power",             Range(0.5, 5)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType"      = "Transparent"
            "Queue"           = "Transparent+1"
            "RenderPipeline"  = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType"     = "Plane"
        }

        Pass
        {
            Name "FancyTrailForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend  One One
            ZWrite Off
            ZTest  LEqual
            Cull   Off

            HLSLPROGRAM
            #pragma vertex   Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ====================================================
            //  NOISE & UTILITY FUNCTIONS (declared before use)
            // ====================================================

            float  _hash12T(float2 p){ return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float2 _hash22T(float2 p){
                p = float2(dot(p,float2(127.1,311.7)), dot(p,float2(269.5,183.3)));
                return frac(sin(p)*43758.5453);
            }
            // Animated hash - cell positions drift with time (sparks)
            float2 _hash2AT(float2 p, float t){
                p = float2(dot(p,float2(127.1,311.7)), dot(p,float2(269.5,183.3)));
                return 0.5 + 0.5*sin(t + 6.28318*frac(sin(p)*43758.5453));
            }
            // Gradient noise (quintic smoothstep)
            float _gN(float2 p){
                float2 i=floor(p), f=frac(p), u=f*f*f*(f*(f*6.0-15.0)+10.0);
                float2 g00=(_hash22T(i            )*2.0-1.0),
                       g10=(_hash22T(i+float2(1,0))*2.0-1.0),
                       g01=(_hash22T(i+float2(0,1))*2.0-1.0),
                       g11=(_hash22T(i+float2(1,1))*2.0-1.0);
                return lerp(lerp(dot(g00,f            ),dot(g10,f-float2(1,0)),u.x),
                            lerp(dot(g01,f-float2(0,1)),dot(g11,f-float2(1,1)),u.x),u.y);
            }
            // Value noise
            float _vN(float2 p){
                float2 i=floor(p), f=frac(p), u=f*f*(3.0-2.0*f);
                return lerp(lerp(_hash12T(i            ),_hash12T(i+float2(1,0)),u.x),
                            lerp(_hash12T(i+float2(0,1)),_hash12T(i+float2(1,1)),u.x),u.y);
            }
            // FBM
            float _fbm(float2 p, int oct, float lac, float per){
                float v=0,a=0.5,fr=1,mx=0;
                [unroll(6)]
                for(int i=0;i<6;i++){
                    if(i>=oct) break;
                    v+=a*_gN(p*fr); mx+=a; fr*=lac; a*=per;
                }
                return v/(mx+1e-5);
            }
            // Ridged FBM
            float _ridgeFBM(float2 p, int oct){
                float v=0,a=0.5,fr=1,mx=0;
                [unroll(6)]
                for(int i=0;i<6;i++){
                    if(i>=oct) break;
                    float n=1.0-abs(_gN(p*fr)); n*=n;
                    v+=a*n; mx+=a; fr*=2.0; a*=0.48;
                }
                return v/(mx+1e-5);
            }
            // Animated Voronoi
            float _voronoi(float2 p, float t){
                float2 i=floor(p), f=frac(p); float md=8.0;
                [unroll(9)]
                for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++){
                    float2 nb=float2(x,y), h=_hash2AT(i+nb,t), d=nb-f+h;
                    md=min(md,dot(d,d));
                }
                return sqrt(md);
            }
            // Domain warp
            float2 _domainWarp(float2 p, float sc, float sp, float inten, int iters){
                float t=_Time.y*sp;
                [unroll(4)]
                for(int i=0;i<4;i++){
                    if(i>=iters) break;
                    float fi=float(i);
                    p+=float2(_gN(p*sc+float2(t+fi*1.73,0.0)),
                              _gN(p*sc+float2(0.0,t+fi*2.17)))*inten;
                }
                return p;
            }
            // HSV <-> RGB
            float3 _rgb2hsv(float3 c){
                float4 K=float4(0,-1.0/3.0,2.0/3.0,-1);
                float4 p=lerp(float4(c.bg,K.wz),float4(c.gb,K.xy),step(c.b,c.g));
                float4 q=lerp(float4(p.xyw,c.r),float4(c.r,p.yzx),step(p.x,c.r));
                float d=q.x-min(q.w,q.y);
                return float3(abs(q.z+(q.w-q.y)/(6.0*d+1e-10)),d/(q.x+1e-10),q.x);
            }
            float3 _hsv2rgb(float3 c){
                float4 K=float4(1.0,2.0/3.0,1.0/3.0,3.0);
                return c.z*lerp(K.xxx,saturate(abs(frac(c.xxx+K.xyz)*6.0-K.www)-K.xxx),c.y);
            }
            float3 _hshift(float3 col, float sh, float sat){
                float3 h=_rgb2hsv(col); h.x=frac(h.x+sh); h.y=saturate(h.y*sat);
                return _hsv2rgb(h);
            }

            // ====================================================
            //  TEXTURES & CBUFFER
            // ====================================================
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BaseColor;
                float  _TextureScrollSpeed;
                float4 _CoreColor;
                float  _CoreWidth, _CoreIntensity, _CoreSharpness;
                float4 _GlowInner, _GlowOuter;
                float  _GlowWidth, _GlowFalloff, _GlowIntensity;
                float  _GlowPulseSpeed, _GlowPulseAmount;
                float  _LifetimeFadePower, _LifetimeFadeStart;
                float  _TailNarrowPower, _TailColorShift, _TailSaturationFade;
                float  _TurbulenceMaxAge, _TurbulenceFreq, _TurbulenceSpeed, _TurbulenceOctaves;
                float4 _NebulaColor;
                float  _NebulaScale, _NebulaSpeed, _NebulaIntensity;
                float  _NebulaContrast, _NebulaDomainWarp, _NebulaAgeFade;
                float4 _SheenColor;
                float  _SheenWidth, _SheenOffset, _SheenIntensity;
                float  _SheenSpeed, _SheenOscillate, _SheenSharpness;
                float4 _WakeColor;
                float  _WakeCount, _WakeSpeed, _WakeWidth;
                float  _WakeIntensity, _WakeAgeFade, _WakeNoise;
                float4 _EmberColor;
                float  _EmberDensity, _EmberSpeed, _EmberIntensity;
                float  _EmberThreshold, _EmberHeadWidth;
                float  _NoiseScale, _NoiseSpeed, _NoiseIntensity;
                float  _NoiseOctaves, _NoiseLacunarity, _NoisePersistence;
                float  _WarpScale, _WarpSpeed, _WarpIntensity, _WarpIterations;
                float4 _SparkColor;
                float  _SparkDensity, _SparkSpeed, _SparkIntensity;
                float  _SparkThreshold, _SparkFlickerSpeed;
                float  _HueShiftSpeed, _HueShiftAmount, _SaturationMult;
                float  _BrightnessWave, _BrightnessWaveSpeed;
                float  _ShimmerScale, _ShimmerSpeed, _ShimmerAmount;
                float  _OverallBrightness, _AlphaMultiplier, _EdgeFadePower;
            CBUFFER_END

            // ====================================================
            //  VERTEX / FRAGMENT STRUCTS
            // ====================================================
            struct Attributes {
                float4 posOS : POSITION;
                float2 uv    : TEXCOORD0;
                float4 col   : COLOR;   // alpha = trail lifetime (1=head, 0=tail)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 posHCS : SV_POSITION;
                float2 uv     : TEXCOORD0;
                float4 col    : TEXCOORD1;
                float3 wpos   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ====================================================
            //  VERTEX
            // ====================================================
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

            // ====================================================
            //  FRAGMENT
            // ====================================================
            half4 Frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;   // x: along trail, y: 0..1 across width
                float  t  = _Time.y;

                // -- Lifetime: 1 = head (newest), 0 = tail (oldest) --
                float life = saturate(IN.col.a);
                float age  = 1.0 - life;

                // -- centV: 0 = center, 1 = edge -----------------
                float centV = abs(uv.y * 2.0 - 1.0);

                // -- Tail taper - older end narrows ---------------
                float narrowFactor = pow(life + 0.01, _TailNarrowPower);
                centV = saturate(centV / narrowFactor);

                // -- Age-driven turbulence ------------------------
                float turbStr = age * _TurbulenceMaxAge;
                float2 turbP  = float2(uv.x * _TurbulenceFreq + t * _TurbulenceSpeed,
                                        uv.y * _TurbulenceFreq * 0.5 + t * _TurbulenceSpeed * 0.7);
                float  turbN  = _fbm(turbP, (int)_TurbulenceOctaves, 2.1, 0.48);
                centV = saturate(centV + (turbN * 2.0 - 1.0) * turbStr * 0.35);

                // -- Heat shimmer (UV distortion) ------------------
                float2 shimP  = float2(uv.x * _ShimmerScale + t * _ShimmerSpeed,
                                        uv.y * _ShimmerScale * 0.5);
                float2 shimOff = float2(_gN(shimP + float2(0.0, 3.14)),
                                         _gN(shimP + float2(1.73, 0.0)));
                float2 shimUV  = uv + shimOff * _ShimmerAmount;

                // -- Domain warp (amplified at tail) --------------
                float  warpMult = 1.0 + age * 0.7;
                float2 dwP = _domainWarp(uv * _WarpScale, 1.0, _WarpSpeed,
                                          _WarpIntensity * warpMult, (int)_WarpIterations);
                float  warpDisp = _gN(dwP + float2(t * 0.3, 0.0));
                centV = saturate(centV + warpDisp * _WarpIntensity * 0.5);

                // -- FBM Noise -------------------------------------
                float2 nP    = float2(uv.x * _NoiseScale + t * _NoiseSpeed,
                                       uv.y * _NoiseScale * 0.4);
                float noiseN = _fbm(nP, (int)_NoiseOctaves, _NoiseLacunarity, _NoisePersistence);
                noiseN = noiseN * 0.5 + 0.5;

                // -- Texture sample (scrolling + shimmer) ---------
                float2 texUV = shimUV;
                texUV.x     += t * _TextureScrollSpeed * 0.05;
                float4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(texUV, _MainTex));

                // -- Glow shape ------------------------------------
                float glowPulse = 1.0 + sin(t * _GlowPulseSpeed) * _GlowPulseAmount;
                float glowMask  = saturate(1.0 - centV / (_GlowWidth + 1e-5));
                float glowNorm  = glowMask;   // [0..1], used for zone tests
                float glowShape = pow(glowMask, _GlowFalloff) * glowPulse * _GlowIntensity;
                glowShape      *= lerp(1.0, noiseN, _NoiseIntensity * 0.5);
                float glowT     = saturate(centV / (_GlowWidth + 1e-5));
                float3 glowRGB  = lerp(_GlowInner.rgb, _GlowOuter.rgb, pow(glowT, 1.5));

                // -- Core beam -------------------------------------
                float coreMask  = 1.0 - smoothstep(_CoreWidth - 0.02, _CoreWidth + 0.02, centV);
                float coreShape = pow(coreMask, _CoreSharpness) * _CoreIntensity;

                // -- Nebula swirl ----------------------------------
                float2 nebP  = _domainWarp(uv * _NebulaScale, 1.0, _NebulaSpeed,
                                            _NebulaDomainWarp, 2);
                float nebN   = _fbm(nebP + float2(t * _NebulaSpeed, 0.0), 4, 2.1, 0.5);
                nebN = saturate(pow(nebN * 0.5 + 0.5, _NebulaContrast));
                float nebMask = glowNorm * age * (1.0 - life * _NebulaAgeFade);
                float3 nebContr = _NebulaColor.rgb * nebN * nebMask * _NebulaIntensity;

                // -- Ribbon sheen ----------------------------------
                float sheenPos   = _SheenOffset + sin(t * _SheenSpeed) * _SheenOscillate;
                float sheenDist  = abs(centV - sheenPos);
                float sheenShape = pow(saturate(1.0 - smoothstep(0.0, _SheenWidth, sheenDist)),
                                       _SheenSharpness) * _SheenIntensity * life;

                // -- Wake streaks ----------------------------------
                float wakeAcc = 0.0;
                int   wkCnt   = (int)clamp(_WakeCount, 1, 10);
                [unroll(10)]
                for (int wi = 0; wi < 10; wi++)
                {
                    if (wi >= wkCnt) break;
                    float wOff   = float(wi) / float(wkCnt);
                    float wPos   = _hash12T(float2(float(wi), 0.73));  // fixed cross-pos
                    float wNoise = _gN(float2(uv.x * 6.0 + wOff * 3.0, t * 1.5)) * _WakeNoise;
                    float wDist  = abs(uv.y - wPos + wNoise) * 2.0;
                    float wShape = 1.0 - smoothstep(0.0, _WakeWidth * 2.0, wDist);
                    wShape      *= age * (1.0 - _WakeAgeFade * life);
                    wakeAcc     += wShape;
                }
                float wakeShape = saturate(wakeAcc);

                // -- Ember discharge (fresh head) ------------------
                float emberZone = smoothstep(1.0 - _EmberHeadWidth, 1.0, life);
                float2 embP     = float2(uv.x * _EmberDensity * 2.0 + t * _EmberSpeed * 0.08,
                                          uv.y * _EmberDensity);
                float  embVD    = _voronoi(embP, t * _SparkFlickerSpeed * 0.08);
                float  emberShape = smoothstep(_EmberThreshold, 1.0, 1.0 - embVD) * emberZone;
                emberShape      *= step(0.3, _vN(embP * 0.07 + float2(t * 5.0, 0.0)));

                // -- Voronoi sparks --------------------------------
                float2 spP    = float2(uv.x * _SparkDensity + t * _SparkSpeed * 0.06,
                                        uv.y * _SparkDensity * 0.4);
                float  spVD   = _voronoi(spP, t * _SparkFlickerSpeed * 0.1);
                float  sparkShape = smoothstep(_SparkThreshold, 1.0, 1.0 - spVD);
                sparkShape   *= glowNorm;
                sparkShape   *= step(0.25, _vN(spP * 0.07 + float2(t * 2.5, 0.7)));

                // -- Color animation -------------------------------
                float hShift     = t * _HueShiftSpeed * _HueShiftAmount;
                float brightWave = 1.0 + sin(t * _BrightnessWaveSpeed) * _BrightnessWave;

                // Tail naturally shifts hue and desaturates
                float tailShift  = age * _TailColorShift;
                float tailSatMul = 1.0 - age * _TailSaturationFade;

                float3 cGlow   = _hshift(glowRGB,          hShift + tailShift, _SaturationMult * tailSatMul);
                float3 cCore   = _hshift(_CoreColor.rgb,    hShift * 0.4,       _SaturationMult);
                float3 cSheen  = _hshift(_SheenColor.rgb,   hShift * 0.3,       _SaturationMult);
                float3 cWake   = _hshift(_WakeColor.rgb,    hShift * 1.2,       _SaturationMult);
                float3 cEmber  = _hshift(_EmberColor.rgb,   hShift * 2.5,       _SaturationMult * 1.2);
                float3 cSpark  = _hshift(_SparkColor.rgb,   hShift * 1.7,       _SaturationMult);

                // -- Composite -------------------------------------
                float3 col = 0;
                col += cGlow  * glowShape;                        // glow halo
                col += cCore  * coreShape;                        // bright core
                col += nebContr;                                   // nebula swirl
                col += cSheen * sheenShape;                       // ribbon sheen
                col += cWake  * wakeShape * _WakeIntensity;      // wake streaks
                col += cEmber * emberShape * _EmberIntensity;    // embers at head
                col += cSpark * sparkShape * _SparkIntensity;    // voronoi sparks

                // Texture  vertex RGB  base tint
                col *= texCol.rgb * IN.col.rgb * _BaseColor.rgb;
                col *= brightWave * _OverallBrightness;

                // -- Alpha (lifetime + edge fade) ------------------
                float fadedLife = saturate(
                    (life - _LifetimeFadeStart) / (1.0 - _LifetimeFadeStart + 1e-5));
                float lifeFade  = pow(fadedLife, _LifetimeFadePower);
                float edgeFade  = pow(saturate(glowNorm), _EdgeFadePower);
                float alpha     = saturate(edgeFade * lifeFade * _AlphaMultiplier);

                // Additive output: premultiply by alpha
                return half4(col * alpha, alpha);
            }

            ENDHLSL
        }
    }

    FallBack Off
}
