// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/Backdrop Sky
//  The sky behind the animated backdrops: a strip mesh whose vertex colours hold the
//  gradient, so it costs one untextured full-screen pass. Unblended (it is the back-most
//  layer) except while fading; sorted with the sprites through the renderer's sorting order.
// ─────────────────────────────────────────────────────────────────────────────
Shader "FruitBlast/Backdrop Sky"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Cull Off
        Lighting Off
        ZWrite Off
        // opaque (One Zero) normally; alpha-blended only while the backdrop fades in or out
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return i.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
