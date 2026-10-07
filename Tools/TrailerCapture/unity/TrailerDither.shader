// Sandbox-only: float scene colour -> sRGB 8-bit with triangular (TPDF) dither, so gradients don't band.
Shader "Hidden/TrailerDither"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Frame;
            float4 _Size;

            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float3 toSrgb(float3 c)
            {
                c = saturate(c);
                float3 lo = c * 12.92;
                float3 hi = 1.055 * pow(c, 1.0 / 2.4) - 0.055;
                return lerp(hi, lo, step(c, 0.0031308));
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 src = tex2D(_MainTex, i.uv);
                float3 c = toSrgb(src.rgb);
                float2 px = floor(i.uv * _Size.xy) + _Frame * float2(37.0, 17.0);
                float3 n = float3(hash(px), hash(px + 11.3), hash(px + 27.1))
                         + float3(hash(px + 5.7), hash(px + 19.9), hash(px + 41.3)) - 1.0;
                c += n / 255.0;
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
