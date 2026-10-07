// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/Backdrop Sway
//  Sprite shader that bends a sprite in the wind, entirely in the vertex shader.
//  _Hang = 0: anchored along its bottom edge (grass, flowers) - the top moves most.
//  _Hang = 1: anchored at its pivot (a canopy hanging from a screen corner) - the far
//             end moves most, with a little lift.
//  The phase comes from the object's world position plus a wave along the sprite, so
//  a long grass strip ripples like wind across a meadow. Batching is disabled so the
//  object-space positions survive.
// ─────────────────────────────────────────────────────────────────────────────
Shader "FruitBlast/Backdrop Sway"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Sway ("Sway (local units)", Float) = 0.08
        _SwaySpeed ("Speed", Float) = 1.3
        _Wave ("Wave along the sprite", Float) = 0.9
        _Height ("Reach (local units)", Float) = 1.5
        _Hang ("Anchored at pivot", Range(0, 1)) = 0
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
            "DisableBatching" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Sway, _SwaySpeed, _Wave, _Height, _Hang;
            float _FB_BackdropStill;   // global, set by FarmQuality (0 = moving)

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                float4 p = v.vertex;
                float reach = max(_Height, 0.001);
                float fromBottom = saturate(p.y / reach);
                float fromPivot = saturate(length(p.xy) / reach);
                float w = lerp(fromBottom, fromPivot, _Hang);
                w *= w;
                float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float phase = _Time.y * _SwaySpeed + origin.x * 0.7 + origin.y * 0.3 + p.x * _Wave;
                float s = sin(phase) + 0.35 * sin(phase * 2.3 + 1.7);
                float sway = _Sway * (1.0 - _FB_BackdropStill);   // quality: 1 holds the scene still
                p.x += s * sway * w;
                p.y += cos(phase * 0.9) * sway * 0.3 * w * _Hang;
                o.pos = UnityObjectToClipPos(p);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return tex2D(_MainTex, i.uv) * i.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
