// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/CellSlotItem
//  Phase-driven sprite shader for match-3 board tiles.
//
//  Phase codes (set via MaterialPropertyBlock from CellSlotItemStateController):
//    0 = normal          → gentle breathing brightness
//    1 = horizontalStriped → scrolling white horizontal lines
//    2 = verticalStriped   → scrolling white vertical lines
//    3 = bomb            → pulsing warm radial glow
//    4 = search          → rotating scan sweep + ring
//    5 = colorbomb       → UV wiggle, zoom pulse, hue shift, glitter
//    6+ = (target/locked/breakable) → treated as normal, no special FX
//
//  All animation is driven by _Time (GPU-side). CPU only writes properties once
//  per phase change via MaterialPropertyBlock — no per-frame C# updates needed.
//
//  Sway is applied in the vertex shader with a per-tile random offset (_SwayOffset)
//  so every tile on the board moves independently and asynchronously.
//
//  NOTE: Add [PerRendererData] properties are set per-instance; assign the shader
//  to a material and then drive each renderer via MaterialPropertyBlock.
// ─────────────────────────────────────────────────────────────────────────────

Shader "FruitBlast/CellSlotItem"
{
    Properties
    {
        // ── Core sprite ───────────────────────────────────────────────────────
        [PerRendererData] _MainTex       ("Sprite Texture",    2D)     = "white" {}
        _Color                           ("Tint",              Color)  = (1,1,1,1)

        // ── Phase ─────────────────────────────────────────────────────────────
        // 0=normal 1=hStripe 2=vStripe 3=bomb 4=search 5=colorbomb  6+=normal
        [PerRendererData] _Phase         ("Phase",             Float)  = 0

        // ── Stripes (phases 1 & 2) ────────────────────────────────────────────
        [PerRendererData] _StripeCount   ("Stripe Count",      Float)  = 6
        [PerRendererData] _StripeWidth   ("Stripe Width",      Float)  = 0.08
        [PerRendererData] _StripeAlpha   ("Stripe Alpha",      Float)  = 0.75

        // ── Color Bomb (phase 5) ──────────────────────────────────────────────
        [PerRendererData] _WiggleStrength("Wiggle Strength",   Float)  = 0.045
        [PerRendererData] _WiggleSpeed   ("Wiggle Speed",      Float)  = 3.5
        [PerRendererData] _GlitterDensity("Glitter Density",   Float)  = 45
        [PerRendererData] _PulseAmount   ("Pulse Amount",      Float)  = 0.09
        [PerRendererData] _PulseSpeed    ("Pulse Speed",       Float)  = 2.2

        // ── Outline (all phases) ──────────────────────────────────────────────
        [PerRendererData] _OutlineEnabled("Outline Enabled",   Float)  = 0
        [PerRendererData] _OutlineColor  ("Outline Color",     Color)  = (1,1,1,1)
        // Width in *pixels* — shader multiplies by _MainTex_TexelSize for UV offset
        [PerRendererData] _OutlineWidth  ("Outline Width (px)",Float)  = 3

        // ── Sway (all phases) ─────────────────────────────────────────────────
        [PerRendererData] _SwayAmount    ("Sway Amount",       Float)  = 0.018
        [PerRendererData] _SwaySpeed     ("Sway Speed",        Float)  = 1.2
        // Per-tile random seed — drives independent phase offset per item
        [PerRendererData] _SwayOffset    ("Sway Offset",       Float)  = 0

        // ── Unity internal (do not touch) ─────────────────────────────────────
        [HideInInspector] _Flip          ("Flip",              Vector) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor",     Color)  = (1,1,1,1)
        [HideInInspector] _AlphaTex      ("External Alpha",    2D)     = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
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

        Cull    Off
        Lighting Off
        ZWrite  Off
        Blend One OneMinusSrcAlpha   // premultiplied alpha — matches Sprites/Default

        Pass
        {
            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma target   3.0
            #pragma multi_compile_instancing
            #pragma multi_compile _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnityCG.cginc"

            // ── Uniforms ─────────────────────────────────────────────────────
            sampler2D _MainTex;
            float4    _MainTex_ST;
            float4    _MainTex_TexelSize;    // (1/W, 1/H, W, H)
            fixed4    _Color;
            fixed4    _RendererColor;
            float4    _Flip;

            float     _Phase;

            float     _StripeCount;
            float     _StripeWidth;
            float     _StripeAlpha;

            float     _WiggleStrength;
            float     _WiggleSpeed;
            float     _GlitterDensity;
            float     _PulseAmount;
            float     _PulseSpeed;

            float     _OutlineEnabled;
            float4    _OutlineColor;
            float     _OutlineWidth;

            float     _SwayAmount;
            float     _SwaySpeed;
            float     _SwayOffset;

            sampler2D _AlphaTex;
            float     _EnableExternalAlpha;

            // ── Structs ──────────────────────────────────────────────────────
            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex  : SV_POSITION;
                fixed4 color   : COLOR;
                float2 uv      : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ─────────────────────────────────────────────────────────────────
            //  UTILITY FUNCTIONS
            // ─────────────────────────────────────────────────────────────────

            // Deterministic 2-D → 1-D hash
            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Smooth value noise (2-D)
            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i),               Hash21(i + float2(1,0)), u.x),
                    lerp(Hash21(i + float2(0,1)), Hash21(i + float2(1,1)), u.x),
                    u.y);
            }

            // Rodrigues rotation — rotates RGB through hue space by angle 'a'
            float3 RotHue(float3 c, float a)
            {
                float3 k = float3(0.57735, 0.57735, 0.57735);
                return c * cos(a) + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - cos(a));
            }

            // Anti-aliased stripe mask: 1 inside a stripe, 0 outside
            float StripeMask(float coord, float count, float width)
            {
                float f = frac(coord * count);
                return smoothstep(0.0, 0.018, f) * smoothstep(width + 0.018, width, f);
            }

            // ─────────────────────────────────────────────────────────────────
            //  VERTEX
            // ─────────────────────────────────────────────────────────────────
            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 pos = v.vertex;
                pos.xy    *= _Flip.xy;

                // ── Sway: noise-seeded pendulum, root-anchored ───────────────
                // Each tile has a unique _SwayOffset so they move asynchronously.
                // Sway is strongest at the top of the sprite (wY → 1 at y=+0.5).
                float  tSway  = _Time.y * _SwaySpeed + _SwayOffset;
                float  nz     = VNoise(float2(tSway * 0.29, _SwayOffset * 0.063));
                float  angle  = tSway + nz * 6.28318;          // noise-modulated phase
                float  swing  = sin(angle) * _SwayAmount;
                float  wY     = saturate(pos.y + 0.5);          // 0 at bottom, 1 at top
                pos.x        += swing * wY;

                o.vertex = UnityObjectToClipPos(pos);
                o.uv     = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color  = v.color * _Color * _RendererColor;

                #ifdef PIXELSNAP_ON
                o.vertex = UnityPixelSnap(o.vertex);
                #endif
                return o;
            }

            // ─────────────────────────────────────────────────────────────────
            //  FRAGMENT
            // ─────────────────────────────────────────────────────────────────
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv    = i.uv;
                float  t     = _Time.y;
                int    phase = (int)round(_Phase);   // 0–5 (6+ → treated as 0)

                // ── STEP 1: ColorBomb UV warp ────────────────────────────────
                // Applied before sampling so the distortion affects the actual pixels.
                UNITY_BRANCH
                if (phase == 5)
                {
                    float2 c  = float2(0.5, 0.5);
                    float2 d  = uv - c;
                    float  wt = t * _WiggleSpeed;
                    float  ws = _WiggleStrength;

                    // Multi-frequency wiggle (primary + harmonic for organic chaos)
                    float wx = (sin(d.y * 18.0 + wt)         +
                                sin(d.y *  7.0 + wt * 2.1)   * 0.35) * ws;
                    float wy = (cos(d.x * 16.0 + wt * 1.25)  +
                                cos(d.x *  5.0 + wt * 1.9)   * 0.35) * ws;

                    // Asymmetric squirm (X and Y stretch independently)
                    d.x *= 1.0 + sin(wt * 0.71) * ws * 0.9;
                    d.y *= 1.0 + cos(wt * 0.93) * ws * 0.9;

                    // Zoom pulse: reciprocal so UV compresses → visual scale grows
                    float zoom = 1.0 / (1.0 + sin(t * _PulseSpeed) * _PulseAmount);
                    d         *= zoom;

                    uv = c + d + float2(wx, wy);
                }

                // ── STEP 2: Base sample ──────────────────────────────────────
                fixed4 col = tex2D(_MainTex, uv) * i.color;

                #if ETC1_EXTERNAL_ALPHA
                col.a = lerp(col.a, tex2D(_AlphaTex, uv).r, _EnableExternalAlpha);
                #endif

                // ── STEP 3: Outline ──────────────────────────────────────────
                // 8-tap neighbourhood sample (4 cardinal + 4 diagonal).
                // Outline pixels are those with near-zero alpha whose neighbours
                // are opaque. Width in pixels → converted to UV via TexelSize.
                UNITY_BRANCH
                if (_OutlineEnabled > 0.5)
                {
                    float2 ow = _OutlineWidth * _MainTex_TexelSize.xy;
                    float  nA = 0.0;
                    // Cardinal (weight 1.0)
                    nA += tex2D(_MainTex, uv + float2( ow.x,  0.0 )).a;
                    nA += tex2D(_MainTex, uv + float2(-ow.x,  0.0 )).a;
                    nA += tex2D(_MainTex, uv + float2( 0.0,   ow.y)).a;
                    nA += tex2D(_MainTex, uv + float2( 0.0,  -ow.y)).a;
                    // Diagonal (weight 0.707 for isotropic coverage)
                    nA += tex2D(_MainTex, uv + float2( ow.x,  ow.y)).a * 0.707;
                    nA += tex2D(_MainTex, uv + float2(-ow.x,  ow.y)).a * 0.707;
                    nA += tex2D(_MainTex, uv + float2( ow.x, -ow.y)).a * 0.707;
                    nA += tex2D(_MainTex, uv + float2(-ow.x, -ow.y)).a * 0.707;

                    float om = saturate(nA) * (1.0 - col.a);   // only transparent pixels
                    col.rgb  = lerp(col.rgb, _OutlineColor.rgb, om * _OutlineColor.a);
                    col.a    = saturate(col.a + om * _OutlineColor.a);
                }

                // Discard fully transparent pixels before expensive phase work
                clip(col.a - 0.01);

                float a = col.a;   // shorthand — used in phase blend weights

                // ── STEP 4: Phase-specific colour / lighting effects ──────────
                // Operate in non-premultiplied space; premultiply at the very end.

                UNITY_BRANCH
                if (phase == 1)
                {
                    // ── Horizontal stripes ─────────────────────────────────
                    // Scrolling white lines; shimmer oscillates along the stripe.
                    float scrollY = uv.y + t * 0.22;
                    float sm      = StripeMask(scrollY, _StripeCount, _StripeWidth);
                    float shimmer = 0.72 + 0.28 * sin(t * 7.0 + uv.y * 22.0);
                    // Additive brightness toward white inside stripe bands
                    col.rgb = lerp(col.rgb, saturate(col.rgb + shimmer), sm * _StripeAlpha * a);
                }
                else UNITY_BRANCH
                if (phase == 2)
                {
                    // ── Vertical stripes ───────────────────────────────────
                    float scrollX = uv.x + t * 0.22;
                    float sm      = StripeMask(scrollX, _StripeCount, _StripeWidth);
                    float shimmer = 0.72 + 0.28 * sin(t * 7.0 + uv.x * 22.0);
                    col.rgb = lerp(col.rgb, saturate(col.rgb + shimmer), sm * _StripeAlpha * a);
                }
                else UNITY_BRANCH
                if (phase == 3)
                {
                    // ── Bomb ───────────────────────────────────────────────
                    // Pulsing warm-orange radial core with a darkening outer rim
                    // for a "ready to explode" look.
                    float2 c      = float2(0.5, 0.5);
                    float  r      = length(uv - c) * 2.0;
                    float  throb  = 0.5 + 0.5 * sin(t * 5.8);
                    float  glow   = (1.0 - smoothstep(0.15, 0.85, r)) * throb;
                    // Warm orange tint in the core
                    col.rgb = lerp(col.rgb,
                                   saturate(col.rgb + float3(0.9, 0.4, 0.05) * 0.55 * glow),
                                   a);
                    // Subtle outer darkening for contrast / tension
                    float rim = smoothstep(0.55, 1.0, r) * (1.0 - throb) * 0.35;
                    col.rgb  *= (1.0 - rim);
                }
                else UNITY_BRANCH
                if (phase == 4)
                {
                    // ── Search ─────────────────────────────────────────────
                    // Rotating highlight sweep (target-lock aesthetic) + pulsing
                    // outer ring to suggest scanning.
                    float2 c      = uv - float2(0.5, 0.5);
                    float  ang    = atan2(c.y, c.x);
                    float  sweep  = 0.4 + 0.6 * saturate(sin(ang * 2.0 + t * 3.2) * 0.5 + 0.5);
                    float  dist   = length(c);
                    // Outer ring that pulses
                    float  ring   = smoothstep(0.06, 0.0, abs(dist - 0.36))
                                  * (0.5 + 0.5 * sin(t * 6.0));
                    float  pulse  = 0.87 + 0.13 * sin(t * 5.0);
                    float3 scanCol = float3(0.25, 0.75, 1.0);
                    col.rgb = saturate(col.rgb * pulse
                            + scanCol * (sweep * 0.2 + ring * 0.5) * a);
                }
                else UNITY_BRANCH
                if (phase == 5)
                {
                    // ── Color Bomb ─────────────────────────────────────────
                    // 1. Rainbow hue rotation
                    col.rgb = saturate(RotHue(col.rgb, t * 1.6));

                    // 2. Saturation pop — makes the hues vivid
                    float lum = dot(col.rgb, float3(0.2126, 0.7152, 0.0722));
                    col.rgb   = saturate(lerp(float3(lum,lum,lum), col.rgb, 1.35));

                    // 3. Glitter — random cells blink bright white
                    float2 gUV    = uv * _GlitterDensity;
                    float2 cell   = floor(gUV);
                    float  rng    = Hash21(cell);
                    // Each cell blinks at a unique speed driven by rng
                    float  gT     = frac(rng * 7.31 + t * (1.8 + rng * 2.4));
                    float  flash  = smoothstep(0.80, 0.91, gT)     // rise
                                  * smoothstep(1.00, 0.91, gT);     // fall
                    float2 fp     = frac(gUV) - 0.5;
                    float  shape  = 1.0 - smoothstep(0.05, 0.22, length(fp));
                    float  glitter = saturate(shape * flash * 3.2);
                    col.rgb = lerp(col.rgb, float3(1,1,1), glitter * a);
                }
                else
                {
                    // ── Normal: gentle breathing brightness ────────────────
                    // Very slow and subtle so it reads as "alive" rather than animated.
                    float breathe = 0.96 + 0.04 * sin(t * 0.85 + _SwayOffset);
                    col.rgb *= breathe;
                }

                // ── STEP 5: Premultiply alpha (required for Blend One OneMinusSrcAlpha) ──
                col.rgb *= col.a;
                return col;
            }
            ENDCG
        }
    }

    // ── URP upgrade path ──────────────────────────────────────────────────────
    // If using Universal Render Pipeline, replace the Pass above with a
    // Universal2D pass (add #include "Packages/com.unity.render-pipelines.universal/
    // Shaders/2D/Include/SpritesSelf-Lit.hlsl") and update the Tags block to include
    // "LightMode" = "Universal2D". All uniform names and semantics remain identical.
    // ─────────────────────────────────────────────────────────────────────────

    Fallback "Sprites/Default"
}
