// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/Board Cloth
//  The board surface as a picnic cloth laid in a wooden fruit crate. Two quads share
//  this shader: the crate (_Mode 0) and the cloth (_Mode 1).
//
//  _CellMask is one texel per board cell (plus a one-cell empty border), point
//  sampled: 1 = playable, 0 = hole. The cloth works in cell units:
//    • signed distance to the cloth's edge from the 3x3 neighbourhood (a smooth
//      union of rounded cells outside, the nearest hole or board edge inside), with
//      a little noise so the edge reads as cut and slightly frayed cloth;
//    • three-tone gingham, one tone per cell (white, half, full where coloured bands
//      cross), faint enough that the fruit always wins;
//    • a running-stitch hem inset from the edge, and a soft cast shadow on the crate.
//  The crate is plank rows with grain, dark gaps and nail heads, inside a rounded frame.
// ─────────────────────────────────────────────────────────────────────────────
Shader "FruitBlast/Board Cloth"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _CellMask ("Cell Mask", 2D) = "black" {}
        _Mode ("Mode (0 crate, 1 cloth)", Float) = 1
        _BoardCells ("Board size in cells (xy), mask size (zw)", Vector) = (7, 7, 9, 9)
        _QuadCells ("Quad size in cells (xy), quad origin in board cells (zw)", Vector) = (8, 8, -0.5, -0.5)
        _ClothBase ("Cloth White", Color) = (0.98, 0.95, 0.9, 1)
        _ClothInk ("Cloth Colour", Color) = (0.85, 0.25, 0.17, 1)
        _ClothTint ("Gingham Strength (mid, full)", Vector) = (0.09, 0.18, 0, 0)
        _Stitch ("Hem Stitch Colour", Color) = (0.85, 0.25, 0.17, 0.85)
        _StitchParams ("Hem (inset, width, dashes per cell, duty)", Vector) = (0.16, 0.035, 3, 0.55)
        _Fray ("Edge Fray (amount, frequency)", Vector) = (0.035, 3.5, 0, 0)
        _ShadowColor ("Shadow Colour", Color) = (0.17, 0.11, 0.07, 0.45)
        _ShadowParams ("Shadow (offset x, offset y, softness)", Vector) = (0.06, -0.12, 0.28, 0)
        _Wood ("Wood Colour", Color) = (0.78, 0.55, 0.32, 1)
        _WoodDark ("Wood Gap Colour", Color) = (0.45, 0.28, 0.14, 1)
        _WoodParams ("Crate (plank height, frame, corner radius, grain)", Vector) = (0.62, 0.32, 0.28, 0.12)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            sampler2D _CellMask;
            float4 _CellMask_TexelSize;
            float  _Mode;
            float4 _BoardCells, _QuadCells;
            float4 _ClothBase, _ClothInk, _ClothTint, _Stitch, _StitchParams, _Fray;
            float4 _ShadowColor, _ShadowParams, _Wood, _WoodDark, _WoodParams;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            // 1 when the board cell is playable (outside the board counts as empty)
            float Active(float2 cell)
            {
                if (cell.x < 0 || cell.y < 0 || cell.x >= _BoardCells.x || cell.y >= _BoardCells.y) return 0;
                float2 uv = (cell + 1.5) / _BoardCells.zw;   // one-texel border
                return tex2Dlod(_CellMask, float4(uv, 0, 0)).r > 0.5 ? 1 : 0;
            }

            float RoundBox(float2 p, float2 half, float r)
            {
                float2 q = abs(p) - half + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float SMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            // signed distance (cell units) to the cloth edge; negative inside
            float ClothSD(float2 c)
            {
                float2 base = floor(c);
                bool inside = Active(base) > 0.5;
                float d = 9.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 n = base + float2(x, y);
                    float a = Active(n);
                    float b = RoundBox(c - (n + 0.5), float2(0.5, 0.5), inside ? 0.0 : 0.22);
                    if (inside) { if (a < 0.5) d = min(d, b); }
                    else if (a > 0.5) d = SMin(d, b, 0.2);
                }
                return inside ? -min(d, 1.5) : d;
            }

            float4 Crate(float2 c)
            {
                // the frame: the quad itself, rounded
                float2 size = _QuadCells.xy;
                float2 p = c - _QuadCells.zw - size * 0.5;
                float frameSD = RoundBox(p, size * 0.5, _WoodParams.z);
                float fw = max(fwidth(frameSD), 1e-4);
                float cover = saturate(0.5 - frameSD / fw);
                if (cover <= 0.0) return 0;

                float plankH = _WoodParams.x;
                float row = floor(c.y / plankH);
                float fy = frac(c.y / plankH);
                float3 wood = _Wood.rgb * (0.9 + 0.2 * Hash(float2(row, 3.7)));
                float grain = Noise(float2(c.x * 1.2 + row * 13.1, fy * 9.0 + row)) * 0.6 + Noise(float2(c.x * 5.0, fy * 30.0 + row * 7.0)) * 0.4;
                wood *= 1.0 - _WoodParams.w + grain * _WoodParams.w * 2.0;
                float gap = smoothstep(0.06, 0.0, fy) + smoothstep(0.94, 1.0, fy);
                wood = lerp(wood, _WoodDark.rgb, saturate(gap) * 0.85);
                // frame boards around the outside and their nails
                float frame = step(-_WoodParams.y, frameSD);
                wood = lerp(wood, _Wood.rgb * 0.82, frame * 0.6);
                float edge = smoothstep(-0.05, 0.0, frameSD);
                wood = lerp(wood, _WoodDark.rgb, edge * 0.8);
                float2 nailGrid = float2(1.0, plankH);
                float2 nc = frac(float2(c.x + 0.5, c.y) / nailGrid) - 0.5;
                float nail = (1.0 - smoothstep(0.03, 0.05, length(nc * nailGrid))) * frame;
                wood = lerp(wood, float3(0.3, 0.3, 0.32), nail);
                return float4(wood * cover, cover);
            }

            float4 frag(v2f i) : SV_Target
            {
                // cells of the board, measured from its bottom-left corner
                float2 c = _QuadCells.zw + i.uv * _QuadCells.xy;
                if (_Mode < 0.5) return Crate(c) * i.color.a;

                float fray = (Noise(c * _Fray.y) - 0.5) * 2.0 * _Fray.x;
                float sd = ClothSD(c) + fray;
                float fw = max(fwidth(sd), 1e-4);
                float cloth = saturate(0.5 - sd / fw);

                // soft shadow the cloth casts on the crate
                float sdS = ClothSD(c - _ShadowParams.xy) + fray;
                float shadow = (1.0 - smoothstep(-0.02, _ShadowParams.z, sdS)) * _ShadowColor.a;

                // three-tone gingham, one tone per cell
                float2 cell = floor(c);
                float2 band = fmod(abs(cell), 2.0);
                float tone = (band.x + band.y) * 0.5;               // 0, 0.5 or 1
                float strength = tone < 0.25 ? 0.0 : (tone < 0.75 ? _ClothTint.x : _ClothTint.y);
                float3 col = lerp(_ClothBase.rgb, _ClothInk.rgb, strength);
                // a faint woven twill so it reads as fabric
                float twill = sin((c.x + c.y) * 60.0) * 0.5 + 0.5;
                col *= 0.985 + twill * 0.015;
                col *= 0.97 + Noise(c * 14.0) * 0.03;

                // hem: a running stitch inset from the edge
                float inset = _StitchParams.x, width = _StitchParams.y;
                float along = (abs(c.x - cell.x - 0.5) > abs(c.y - cell.y - 0.5)) ? c.y : c.x;
                float dash = step(frac(along * _StitchParams.z), _StitchParams.w);
                float thread = saturate(1.0 - abs(sd + inset) / width) * dash;
                col = lerp(col, _Stitch.rgb, thread * _Stitch.a);

                float3 rgb = col * cloth + _ShadowColor.rgb * shadow * (1.0 - cloth);
                float a = cloth + shadow * (1.0 - cloth);
                return float4(rgb, a) * i.color.a;
            }
            ENDCG
        }
    }
}
