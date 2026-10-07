// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/CellSlotItem
//  Phase-driven sprite shader for match-3 board tiles.
//
//  The special looks (stripes, wrapper, fish, sprinkles) are baked into the FruitPieces
//  art; this shader adds the life on top of it:
//
//    0 = normal          → gentle breathing + a rare idle glint
//    1 = horizontalStriped → shine sweeping along the stripes
//    2 = verticalStriped   → shine sweeping along the stripes
//    3 = bomb (wrapped)  → throbbing scale + warm pulsing glow
//    4 = search (fish)   → tail wag + body bob + scale shimmer
//    5 = colorbomb       → wobble + glitter + rainbow rim
//    6 = target          → float + golden glint
//    7 = locked          → frosty sparkles
//
//  All animation is driven by _Time (GPU-side) and nothing is per-renderer, so every
//  tile shares one material with no property block and the whole board batches:
//    • the fruit art lives on a 256 px grid atlas; the cell a pixel falls in maps atlas
//      UVs back to 0..1 inside the tile's own sprite, so effects stay centred on it;
//    • on the fruit atlas (_PiecesAtlasHeight tall) the phase is the sprite's column:
//      normal, stripeH, stripeV, bomb, fish, target, locked, and the colour bomb in
//      column 7; any other atlas (the blocker tiles) plays the "normal" idle;
//    • the idle seed comes from where the tile stands on the board (its world
//      position rounded to half cells), so neighbours never sway in step.
//  _FB_IdleReduce (global, set by FarmQuality): 0 all idle life, 1 no glints,
//  2 no breathing or sway, 3 specials' idle motion halved too.
//  No clip()/discard: alpha test is expensive on mobile tile-based GPUs.
// ─────────────────────────────────────────────────────────────────────────────

Shader "FruitBlast/CellSlotItem"
{
    Properties
    {
        // ── Core sprite ───────────────────────────────────────────────────────
        [PerRendererData] _MainTex       ("Sprite Texture",    2D)     = "white" {}
        _Color                           ("Tint",              Color)  = (1,1,1,1)

        // ── Phase ─────────────────────────────────────────────────────────────
        [PerRendererData] _Phase         ("Phase",             Float)  = 0
        // xy = sprite UV min, zw = 1 / sprite UV size (0 = use raw UVs)
        [PerRendererData] _SpriteUV      ("Sprite UV Rect",    Vector) = (0,0,0,0)
        _PiecesAtlasHeight               ("Fruit Atlas Height (px)", Float) = 2048
        _TileWorldSize                   ("Tile World Size",   Float)  = 1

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
        [PerRendererData] _OutlineWidth  ("Outline Width (px)",Float)  = 3

        // ── Sway (all phases) ─────────────────────────────────────────────────
        [PerRendererData] _SwayAmount    ("Sway Amount",       Float)  = 0.018
        [PerRendererData] _SwaySpeed     ("Sway Speed",        Float)  = 1.2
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

            sampler2D _MainTex;
            float4    _MainTex_ST;
            float4    _MainTex_TexelSize;
            fixed4    _Color;
            fixed4    _RendererColor;
            float4    _Flip;

            float     _Phase;
            float4    _SpriteUV;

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
            float     _FB_IdleReduce;   // global (FarmQuality)
            float     _PiecesAtlasHeight, _TileWorldSize;

            sampler2D _AlphaTex;
            float     _EnableExternalAlpha;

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
                float2 local   : TEXCOORD1;   // 0..1 inside this tile's sprite
                float2 state   : TEXCOORD2;   // x = phase, y = seed
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ─────────────────────────────────────────────────── utilities

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1,0)), u.x),
                            lerp(Hash21(i + float2(0,1)), Hash21(i + float2(1,1)), u.x), u.y);
            }

            float2 Rot(float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            // soft band of half-width w around 0
            float Band(float x, float w)
            {
                return saturate(1.0 - abs(x) / w);
            }

            // cells per axis of the 256 px grid, or 0 when the texture is not such an atlas
            float2 GridCells()
            {
                float2 cells = _MainTex_TexelSize.zw / 256.0;
                return all(abs(cells - round(cells)) < 0.01) && all(cells >= 1.0) ? round(cells) : float2(0, 0);
            }

            // 0..1 inside the tile's own sprite (raw UVs off the grid)
            float2 LocalUV(float2 uv, out float2 cell)
            {
                float2 cells = GridCells();
                if (cells.x < 1.0) { cell = float2(-1, -1); return uv; }
                float2 g = uv * cells;
                cell = floor(g);
                return g - cell;
            }

            // the shader phase for an atlas cell (see header)
            float PhaseOf(float2 cell)
            {
                if (cell.x < 0.0 || abs(_MainTex_TexelSize.w - _PiecesAtlasHeight) > 0.5) return 0.0;
                float c = cell.x;
                return c < 4.5 ? c : (c < 5.5 ? 6.0 : (c < 6.5 ? 7.0 : 5.0));
            }

            // a stable per-tile number from where the tile stands (half-cell steps)
            float SeedOf(float3 world, float2 local)
            {
                float2 centre = world.xy - (local - 0.5) * _TileWorldSize;
                float2 q = floor(centre * 2.0 + 0.5);
                return frac(sin(dot(q, float2(12.9898, 78.233))) * 43758.5453) * 100.0;
            }

            float3 Hue(float h)
            {
                return saturate(float3(abs(h * 6.0 - 3.0) - 1.0,
                                       2.0 - abs(h * 6.0 - 2.0),
                                       2.0 - abs(h * 6.0 - 4.0)));
            }

            // ─────────────────────────────────────────────────── vertex

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 pos   = v.vertex;
                pos.xy      *= _Flip.xy;
                float2 cell;
                float2 local = LocalUV(v.texcoord, cell);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;   // batched sprites are already in world space
                int    phase = (int)PhaseOf(cell);
                float  t     = _Time.y;
                float  seed  = SeedOf(world, local);
                float2 state = float2(phase, seed);
                float  still = step(1.5, _FB_IdleReduce);            // quality: no breathing / sway
                float  calm  = 1.0 - step(2.5, _FB_IdleReduce) * 0.5; // quality: specials' idle halved

                // Sway: noise-seeded pendulum, strongest at the top of the sprite.
                float tSway = t * _SwaySpeed + seed;
                float nz    = VNoise(float2(tSway * 0.29, seed * 0.063));
                pos.x      += sin(tSway + nz * 6.28318) * _SwayAmount * saturate(local.y) * (1.0 - still);

                if (phase == 3)
                {
                    // wrapped bomb: nervous throb
                    float throb = 0.5 + 0.5 * sin(t * 6.5 + seed);
                    pos.xy *= 1.0 + throb * throb * 0.045 * calm;
                }
                else if (phase == 4)
                {
                    // fish: tail (left third of the art) wags, whole body bobs
                    float tail = saturate((0.42 - local.x) / 0.42);
                    pos.y += pos.x * sin(t * 9.0 + seed) * 0.22 * tail * tail * calm;
                    pos.xy = Rot(pos.xy, sin(t * 2.6 + seed) * 0.06 * calm);
                }
                else if (phase == 5)
                {
                    // colour bomb: wobble and breathe
                    pos.xy  = Rot(pos.xy, sin(t * _WiggleSpeed * 0.6 + seed) * 0.1 * calm);
                    pos.xy *= 1.0 + sin(t * _PulseSpeed) * _PulseAmount * 0.45 * calm;
                }
                else if (phase == 6)
                {
                    // target: gentle float
                    pos.xy *= 1.0 + sin(t * 2.2 + seed) * 0.025 * (1.0 - still);
                }

                o.vertex = UnityObjectToClipPos(pos);
                o.uv     = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.local  = local;
                o.state  = state;
                o.color  = v.color * _Color * _RendererColor;

                #ifdef PIXELSNAP_ON
                o.vertex = UnityPixelSnap(o.vertex);
                #endif
                return o;
            }

            // ─────────────────────────────────────────────────── fragment

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv    = i.uv;
                float2 lc;
                float  t     = _Time.y;
                float  seed  = i.state.y;
                float2 fcell;
                lc = LocalUV(i.uv, fcell);                      // per pixel: exact inside the cell
                int    phase = (int)PhaseOf(fcell);

                fixed4 col = tex2D(_MainTex, uv) * i.color;

                #if ETC1_EXTERNAL_ALPHA
                col.a = lerp(col.a, tex2D(_AlphaTex, uv).r, _EnableExternalAlpha);
                #endif

                // Optional outline (8 taps). Off by default; uniform branch.
                UNITY_BRANCH
                if (_OutlineEnabled > 0.5)
                {
                    float2 ow = _OutlineWidth * _MainTex_TexelSize.xy;
                    float  nA = 0.0;
                    nA += tex2D(_MainTex, uv + float2( ow.x,  0.0 )).a;
                    nA += tex2D(_MainTex, uv + float2(-ow.x,  0.0 )).a;
                    nA += tex2D(_MainTex, uv + float2( 0.0,   ow.y)).a;
                    nA += tex2D(_MainTex, uv + float2( 0.0,  -ow.y)).a;
                    nA += tex2D(_MainTex, uv + float2( ow.x,  ow.y)).a * 0.707;
                    nA += tex2D(_MainTex, uv + float2(-ow.x,  ow.y)).a * 0.707;
                    nA += tex2D(_MainTex, uv + float2( ow.x, -ow.y)).a * 0.707;
                    nA += tex2D(_MainTex, uv + float2(-ow.x, -ow.y)).a * 0.707;
                    float om = saturate(nA) * (1.0 - col.a);
                    col.rgb  = lerp(col.rgb, _OutlineColor.rgb, om * _OutlineColor.a);
                    col.a    = saturate(col.a + om * _OutlineColor.a);
                }

                float a = col.a;
                // only light up the opaque body, not the soft drop shadow
                float body = smoothstep(0.55, 0.95, a);

                UNITY_BRANCH
                if (phase == 1 || phase == 2)
                {
                    // shine that runs along the stripes, twice a second-ish
                    float along = phase == 1 ? lc.x : lc.y;
                    float cross = phase == 1 ? lc.y : lc.x;
                    float sweep = frac(t * 0.62 + seed * 0.37) * 1.8 - 0.4;
                    float s = Band(along + cross * 0.25 - sweep, 0.12);
                    col.rgb += s * s * 0.55 * body;
                    col.rgb *= 1.0 + 0.05 * sin(t * 4.0 + seed);
                }
                else if (phase == 3)
                {
                    float2 d     = lc - 0.5;
                    float  r     = length(d) * 2.0;
                    float  throb = 0.5 + 0.5 * sin(t * 6.5 + seed);
                    float  glow  = (1.0 - smoothstep(0.1, 0.9, r)) * throb;
                    col.rgb += float3(1.0, 0.72, 0.3) * glow * 0.28 * body;
                }
                else if (phase == 4)
                {
                    // scales shimmer running from tail to head
                    float sweep = frac(t * 0.9 + seed * 0.21) * 1.6 - 0.3;
                    float s = Band(lc.x - lc.y * 0.3 - sweep, 0.1);
                    col.rgb += s * 0.35 * body;
                }
                else if (phase == 5)
                {
                    float2 d = lc - 0.5;
                    float  r = length(d) * 2.0;
                    // rainbow rim that chases around the ball
                    float  ang = atan2(d.y, d.x) / 6.28318 + 0.5;
                    float  rim = smoothstep(0.6, 0.8, r) * (1.0 - smoothstep(0.8, 0.92, r));
                    col.rgb += Hue(frac(ang + t * 0.35)) * rim * 0.55 * body;
                    // glitter: random cells blink
                    float2 gUV  = lc * _GlitterDensity * 0.6;
                    float2 cell = floor(gUV);
                    float  rng  = Hash21(cell);
                    float  gT   = frac(rng * 7.31 + t * (1.4 + rng * 2.0));
                    float  flash = smoothstep(0.82, 0.92, gT) * smoothstep(1.0, 0.92, gT);
                    float  shape = 1.0 - smoothstep(0.04, 0.2, length(frac(gUV) - 0.5));
                    col.rgb = lerp(col.rgb, float3(1,1,1), saturate(shape * flash * 3.0) * body * step(r, 0.85));
                }
                else if (phase == 6)
                {
                    float sweep = frac(t * 0.45 + seed * 0.13) * 2.2 - 0.6;
                    float s = Band(lc.x + lc.y - sweep * 2.0, 0.16);
                    col.rgb += float3(1.0, 0.9, 0.55) * s * s * 0.6 * body;
                }
                else if (phase == 7)
                {
                    float2 gUV  = lc * 9.0;
                    float2 cell = floor(gUV);
                    float  rng  = Hash21(cell + 3.1);
                    float  gT   = frac(rng * 5.7 + t * (0.5 + rng));
                    float  flash = smoothstep(0.9, 0.96, gT) * smoothstep(1.0, 0.96, gT);
                    float  shape = 1.0 - smoothstep(0.02, 0.14, length(frac(gUV) - 0.5));
                    col.rgb += shape * flash * 1.5 * body;
                }
                else
                {
                    // normal: slow breathing plus a quick glint once every ~7 s per tile
                    // (the band spends ~0.45 s of each 7 s cycle crossing the piece)
                    col.rgb *= 0.97 + 0.03 * sin(t * 0.85 + seed) * (1.0 - step(1.5, _FB_IdleReduce));
                    float sweep = frac((t + seed * 7.3) / 7.0) * 30.0 - 0.8;
                    float s = Band(lc.x * 0.8 + lc.y - sweep, 0.1) * (1.0 - step(0.5, _FB_IdleReduce));
                    col.rgb += s * s * 0.3 * body;
                }

                col.rgb *= col.a;   // premultiply for Blend One OneMinusSrcAlpha
                return col;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
