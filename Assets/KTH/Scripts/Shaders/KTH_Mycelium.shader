// KTH_MyceliumCanvas가 그린 마스크에 색과 외곽선을 입힌다.
Shader "KTH/Mycelium"
{
    Properties
    {
        [HideInInspector] _MainTex ("Mask", 2D) = "black" {}
        _StemColor ("Stem", Color) = (0.965, 0.941, 0.871, 1)
        _BranchColor ("Branch", Color) = (0.863, 0.847, 0.769, 1)
        _TwigColor ("Twig", Color) = (0.682, 0.749, 0.714, 1)
        _OutlineColor ("Outline", Color) = (0.08, 0.11, 0.125, 0.45)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            half4 _StemColor, _BranchColor, _TwigColor, _OutlineColor;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half Mask(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).r; }

            half4 Frag(Varyings input) : SV_Target
            {
                half mask = Mask(input.uv);
                if (mask > 0.8) return _StemColor;
                if (mask > 0.5) return _BranchColor;
                if (mask > 0.1) return _TwigColor;

                float2 texel = _MainTex_TexelSize.xy;
                half around = max(max(Mask(input.uv + float2(texel.x, 0)), Mask(input.uv - float2(texel.x, 0))),
                                  max(Mask(input.uv + float2(0, texel.y)), Mask(input.uv - float2(0, texel.y))));
                clip(around - 0.1);
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
}
