// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/Stream Tile
//  Sprite shader for board tiles. Scrolls the (tiling) texture along the sprite's local +x,
//  so a stream cell rotated to its flow direction animates on the GPU with no script work.
//  Two layers at different speeds give the water a shimmer. _Speed 0 = a plain tinted sprite
//  (used for the direction markers, whose shared _Color the view pulses).
//  Premultiplied alpha, single pass, no clip.
// ─────────────────────────────────────────────────────────────────────────────
Shader "FruitBlast/Stream Tile"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Speed ("Flow Speed (tiles/s)", Float) = 0.55
        _Shimmer ("Shimmer", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Speed;
            float _Shimmer;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                fixed4 a = tex2D(_MainTex, float2(i.uv.x - t, i.uv.y));
                fixed4 c = a;
                if (_Speed > 0.0001)
                {
                    // whole-tile offsets only, so neighbouring stream cells still line up
                    fixed4 b = tex2D(_MainTex, float2(i.uv.x - t * 1.7, i.uv.y + 0.37));
                    c = lerp(a, max(a, b), _Shimmer);
                    c.a = a.a;
                }
                c *= i.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
