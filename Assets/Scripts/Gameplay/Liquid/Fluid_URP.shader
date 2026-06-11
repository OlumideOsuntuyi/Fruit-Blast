// Fluid_URP.shader — FruitBlast Liquid mode visual layer.
// URP Unlit, single draw call, GPU-driven animation via _Time.
// Targets OpenGL ES 3.0+ (Unity 2021.3 LTS minimum; Android low-end budget).
//
// Inputs set from LiquidRenderer.cs:
//   _FillMask   – R8 Texture2D (boardW × boardH); one byte per cell; 0 = empty, 255 = full.
//   _SurfaceTex – RFloat Texture2D (stripCount × 1); normalised surface position per strip.
//   _GradientTex– RGBA32 Texture2D (64 × 1); baked from FluidSettings.depthGradient.
//
// Gravity conventions  (_GravityDir):
//   0 = down  – liquid pools at bottom, free surface on TOP  (high Y).
//   1 = up    – liquid pools at top,    free surface on BOTTOM (low Y).
//   2 = left  – liquid pools on left,   free surface on RIGHT (high X).
//   3 = right – liquid pools on right,  free surface on LEFT  (low X).

Shader "FruitBlast/Fluid_URP"
{
    Properties
    {
        // Written entirely from C# – hide from inspector.
        [HideInInspector] _FillMask    ("Fill Mask",    2D) = "black" {}
        [HideInInspector] _SurfaceTex  ("Surface Tex",  2D) = "black" {}
        [HideInInspector] _GradientTex ("Gradient Tex", 2D) = "white" {}

        // Board layout
        _BoardWidth   ("Board Width",  Float) = 8
        _BoardHeight  ("Board Height", Float) = 8
        [Range(0,0.49)] _CornerRadius ("Corner Radius (cell units)", Float) = 0.28
        _GravityDir   ("Gravity Dir (0=down 1=up 2=left 3=right)", Float) = 0

        // Waves
        _WavesEnabled  ("Waves Enabled",            Float)       = 1
        [Range(0,0.5)]  _WaveAmplitude ("Wave Amplitude",  Float) = 0.08
        [Range(0.5,30)] _WaveWavelength("Wave Wavelength", Float) = 4.0
        _WaveSpeed     ("Wave Speed",               Float)       = 1.5
        _WaveOctaves   ("Wave Octaves (1-3)",       Float)       = 1

        // Noise
        _NoiseEnabled     ("Noise Enabled",      Float) = 1
        [Range(0,0.5)]  _NoiseAmount ("Noise Amount", Float) = 0.06
        _NoiseScale       ("Noise Scale",        Float) = 1.5
        _NoiseScrollSpeed ("Noise Scroll Speed", Float) = 0.2

        // Edge / meniscus
        _EdgeHighlightEnabled  ("Edge Highlight Enabled",  Float)       = 1
        [Range(0,1)] _EdgeHighlightStrength ("Edge Highlight Strength", Float) = 0.25

        // Global opacity
        [Range(0,1)] _Alpha ("Alpha", Float) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType"      = "Transparent"
            "Queue"           = "Transparent-1"
            "RenderPipeline"  = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "FluidForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma target   3.0
            #pragma require  derivatives       // fwidth(); mandatory on ES3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ── Textures ─────────────────────────────────────────────────────────────
            TEXTURE2D(_FillMask);    SAMPLER(sampler_FillMask);
            TEXTURE2D(_SurfaceTex);  SAMPLER(sampler_SurfaceTex);
            TEXTURE2D(_GradientTex); SAMPLER(sampler_GradientTex);

            // ── Per-material CBUFFER (SRP Batcher compatible) ─────────────────────────
            CBUFFER_START(UnityPerMaterial)
                // Texture STs (required even if unused, for SRP Batcher)
                float4 _FillMask_ST;
                float4 _SurfaceTex_ST;
                float4 _GradientTex_ST;

                float _BoardWidth;
                float _BoardHeight;
                float _CornerRadius;
                float _GravityDir;

                float _WavesEnabled;
                float _WaveAmplitude;
                float _WaveWavelength;
                float _WaveSpeed;
                float _WaveOctaves;

                float _NoiseEnabled;
                float _NoiseAmount;
                float _NoiseScale;
                float _NoiseScrollSpeed;

                float _EdgeHighlightEnabled;
                float _EdgeHighlightStrength;
                float _Alpha;
            CBUFFER_END

            // ── Vertex I/O ───────────────────────────────────────────────────────────
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;   // [0,1]^2, (0,0)=bottom-left
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Helper: 2D value noise (cheap, no texture lookup, ES3.0 compatible).
            // ═══════════════════════════════════════════════════════════════════════

            float _H(float2 p)
            {
                p  = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 19.19);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);   // smoothstep
                return lerp(
                    lerp(_H(i),               _H(i + float2(1, 0)), u.x),
                    lerp(_H(i + float2(0,1)), _H(i + float2(1, 1)), u.x),
                    u.y);
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Helper: point-sample the fill mask at a given integer cell index.
            // Returns 0.0 for out-of-bounds cells (treated as unfilled).
            // Uses LOD 0 to avoid GPU-computed gradients inside helper functions.
            // ═══════════════════════════════════════════════════════════════════════

            float SampleFill(float2 cellIdx)
            {
                if (cellIdx.x < 0 || cellIdx.y < 0 ||
                    cellIdx.x >= _BoardWidth || cellIdx.y >= _BoardHeight)
                    return 0.0;
                float2 uv = (cellIdx + 0.5) / float2(_BoardWidth, _BoardHeight);
                return SAMPLE_TEXTURE2D_LOD(_FillMask, sampler_FillMask, uv, 0).r;
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Rounded corner alpha.
            //
            // Strategy: outer convex corners of the liquid blob are clipped with a
            // cell-space SDF circle whose radius equals _CornerRadius.  Inner concave
            // corners are left square (cheaper, rarely noticeable in practice).
            //
            // Only the four corner zones (|fx| < r AND |fy| < r in each corner
            // quadrant) are affected; all other pixels return 1.0 immediately.
            // ═══════════════════════════════════════════════════════════════════════

            float CornerAlpha(float2 cellCoord)
            {
                float2 idx = floor(cellCoord);
                float2 f   = cellCoord - idx;   // within-cell [0,1]
                float  r   = _CornerRadius;

                bool inCX = (f.x < r) || (f.x > 1.0 - r);
                bool inCY = (f.y < r) || (f.y > 1.0 - r);
                if (!inCX || !inCY) return 1.0;     // fast exit for non-corner pixels

                // Determine corner quadrant direction (+1/-1 on each axis).
                float2 dir = float2(f.x < r ? -1.0 : 1.0,
                                    f.y < r ? -1.0 : 1.0);

                // If BOTH cardinal neighbours in the corner direction are filled,
                // this is an inner concave junction — keep it square.
                float nX = SampleFill(idx + float2(dir.x, 0.0));
                float nY = SampleFill(idx + float2(0.0, dir.y));
                if (nX > 0.5 && nY > 0.5) return 1.0;

                // Outer convex corner: anti-aliased SDF circle.
                float2 ctr  = float2(f.x < r ? r : 1.0 - r,
                                     f.y < r ? r : 1.0 - r);
                float  dist = length(f - ctr);
                float  aa   = fwidth(dist) * 0.5;
                return smoothstep(r + aa, r - aa, dist);
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Gravity-direction helpers.
            //
            // Naming convention used throughout:
            //   "fragPos"    – fragment coordinate along the axis of gravity
            //                  (Y for down/up, X for left/right).
            //   "fragAlong"  – coordinate perpendicular to gravity (wave axis).
            //   "surfSign"   – +1 if the free surface is at HIGH coordinate value,
            //                  −1 if at LOW coordinate value.
            //   "depthDim"   – board dimension in the gravity direction (in cells).
            //   "surfDim"    – board dimension perpendicular to gravity.
            // ═══════════════════════════════════════════════════════════════════════

            float FragPos(float2 uv)    { return (int(_GravityDir + 0.5) < 2) ? uv.y : uv.x; }
            float FragAlong(float2 uv)  { return (int(_GravityDir + 0.5) < 2) ? uv.x : uv.y; }
            float DepthDim()            { return (int(_GravityDir + 0.5) < 2) ? _BoardHeight : _BoardWidth;  }
            float SurfDim()             { return (int(_GravityDir + 0.5) < 2) ? _BoardWidth  : _BoardHeight; }

            // down(0)/left(2) → surface at high coord → +1.
            // up(1)/right(3)  → surface at low coord  → −1.
            float SurfSign()
            {
                int g = int(_GravityDir + 0.5);
                return (g == 0 || g == 2) ? 1.0 : -1.0;
            }

            // Sample the surface position for the current fragment's strip.
            // _SurfaceTex is (stripCount × 1); strips are columns for vertical gravity,
            // rows for horizontal gravity.
            float GetSurfacePos(float2 uv)
            {
                float coord = (int(_GravityDir + 0.5) < 2) ? uv.x : uv.y;
                return SAMPLE_TEXTURE2D_LOD(_SurfaceTex, sampler_SurfaceTex,
                                            float2(coord, 0.5), 0).r;
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Wave alpha.
            //
            // Modulates coverage near the free surface with one (or two) sine waves.
            // Returns 1 deep inside the fluid and fades to 0 just past the surface,
            // creating a wavy boundary instead of a hard horizontal edge.
            // ═══════════════════════════════════════════════════════════════════════

            float WaveAlpha(float2 uv, float surfPos, float surfSign)
            {
                float dd   = DepthDim();    // board cells in gravity direction
                float sd   = SurfDim();     // board cells along surface
                float fp   = FragPos(uv);
                float al   = FragAlong(uv);

                // Wave displacement in normalised depth-axis units.
                float wave = 0.0;
                if (_WavesEnabled > 0.5)
                {
                    float spd = _WaveSpeed;
                    wave  = (_WaveAmplitude / dd)
                           * sin(al * TWO_PI * sd / _WaveWavelength + _Time.y * spd);

                    // Second octave: higher freq, lower amplitude, phase-offset.
                    if (_WaveOctaves > 1.5)
                        wave += (_WaveAmplitude * 0.45 / dd)
                               * sin(al * TWO_PI * sd / (_WaveWavelength * 0.60)
                                     + _Time.y * spd * 1.5 + 1.5708);
                }

                // Effective surface position (wave displaces in ±surfSign direction).
                float effSurf = surfPos + surfSign * wave;

                // Anti-alias width: ~¾ of one cell in normalised space.
                float aa = 0.75 / dd;

                // Alpha = 1 on the liquid body side of the surface.
                if (surfSign > 0.0)
                    // Surface at high coord: body is BELOW → alpha 1 when fp < effSurf.
                    return 1.0 - smoothstep(effSurf - aa, effSurf + aa, fp);
                else
                    // Surface at low coord: body is ABOVE → alpha 1 when fp > effSurf.
                    return smoothstep(effSurf - aa, effSurf + aa, fp);
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Depth-based gradient parameter t  (0 = at surface, 1 = deep wall).
            // ═══════════════════════════════════════════════════════════════════════

            float DepthT(float fp, float surfPos, float surfSign)
            {
                if (surfSign > 0.0)
                    // High-coord surface: deeper = smaller fp.
                    return saturate((surfPos - fp) / max(surfPos, 0.001));
                else
                    // Low-coord surface: deeper = larger fp.
                    return saturate((fp - surfPos) / max(1.0 - surfPos, 0.001));
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Edge / meniscus highlight.
            //
            // Returns 0-1 brightness bump at cell boundaries adjacent to unfilled
            // cells (the "meniscus" rim around the liquid perimeter).
            // ═══════════════════════════════════════════════════════════════════════

            float EdgeHighlight(float2 cellCoord)
            {
                float2 idx = floor(cellCoord);
                float2 f   = cellCoord - idx;
                float  r   = _CornerRadius * 0.7;  // rim narrower than the corner arc
                if (r < 0.001) r = 0.06;

                float nR = SampleFill(idx + float2( 1,  0));
                float nL = SampleFill(idx + float2(-1,  0));
                float nU = SampleFill(idx + float2( 0,  1));
                float nD = SampleFill(idx + float2( 0, -1));

                float e = 0.0;
                if (nR < 0.5) e = max(e, saturate((f.x - (1.0 - r)) / r));
                if (nL < 0.5) e = max(e, saturate((r   -  f.x)      / r));
                if (nU < 0.5) e = max(e, saturate((f.y - (1.0 - r)) / r));
                if (nD < 0.5) e = max(e, saturate((r   -  f.y)      / r));
                return e;
            }

            // ═══════════════════════════════════════════════════════════════════════
            // Fragment shader
            // ═══════════════════════════════════════════════════════════════════════

            float4 frag(Varyings IN) : SV_Target
            {
                float2 uv        = IN.uv;
                float2 cellCoord = uv * float2(_BoardWidth, _BoardHeight);
                float2 cellIdx   = floor(cellCoord);

                // ── Fill level (0 = empty/animating in; 1 = fully filled) ────────────
                float fill = SampleFill(cellIdx);
                if (fill < 0.005) discard;

                // ── Rounded-corner SDF clip ──────────────────────────────────────────
                float cornerA = CornerAlpha(cellCoord);
                if (cornerA < 0.002) discard;

                // ── Surface & wave alpha ─────────────────────────────────────────────
                float surfSign   = SurfSign();
                float surfPos    = GetSurfacePos(uv);
                float waveA      = (surfPos > 0.0)
                                   ? WaveAlpha(uv, surfPos, surfSign)
                                   : 1.0;

                // ── Depth gradient ───────────────────────────────────────────────────
                float  fp     = FragPos(uv);
                float  dt     = DepthT(fp, surfPos, surfSign);
                float4 grad   = SAMPLE_TEXTURE2D(_GradientTex, sampler_GradientTex,
                                                 float2(dt, 0.5));

                // ── Value noise ──────────────────────────────────────────────────────
                float noise = 0.0;
                if (_NoiseEnabled > 0.5)
                {
                    // Scroll in slightly different directions on each axis for variety.
                    float2 nOff = float2(_Time.y, _Time.y * 0.67) * _NoiseScrollSpeed;
                    float2 nUV  = uv * _NoiseScale + nOff;
                    noise = (ValueNoise(nUV) * 2.0 - 1.0) * _NoiseAmount;
                }

                // ── Edge / meniscus highlight ────────────────────────────────────────
                float edge = 0.0;
                if (_EdgeHighlightEnabled > 0.5)
                    edge = EdgeHighlight(cellCoord) * _EdgeHighlightStrength;

                // ── Compose ──────────────────────────────────────────────────────────
                float3 col   = saturate(grad.rgb + noise + edge);
                float  alpha = fill * cornerA * waveA * _Alpha;

                return float4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
