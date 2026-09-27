// ─────────────────────────────────────────────────────────────────────────────
//  FruitBlast/FX Particle
//  One material for every board effect. Premultiplied blending lets a single draw
//  call mix alpha-blended and additive particles:
//
//      vertex colour rgb = sRGB tint,  vertex colour a = fade
//      uv.z              = additive amount (0 = alpha blend, 1 = pure additive light)
//
//  The vertex stage linearises the tint and only then premultiplies, so fades stay
//  correct in a linear-space project. One texture sample, no clip/discard (alpha test
//  is expensive on tile GPUs), half precision throughout.
// ─────────────────────────────────────────────────────────────────────────────
Shader "FruitBlast/FX Particle"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "FruitFX"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4  color      : COLOR;
                float3 uv         : TEXCOORD0;   // xy = atlas uv, z = additive
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;       // premultiplied, linear
                float2 uv         : TEXCOORD0;
            };

            // Cheap sRGB -> linear fit (max error < 0.5%); avoids pulling in Color.hlsl.
            half3 SrgbToLinear(half3 c)
            {
                return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                half3 tint = v.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                tint = SrgbToLinear(tint);
                #endif
                half a = v.color.a;
                o.color = half4(tint * a, a * (1.0h - (half)v.uv.z));
                o.uv = v.uv.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return half4(t.rgb * (t.a * i.color.rgb), t.a * i.color.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
