// 음식 바로 밑의 선반을 어둡게 해서 음식이 선반에 닿아 보이게 한다. KTH_FoodModel이 그린다.
Shader "KTH/Contact Shadow"
{
    SubShader
    {
        // 음식과 균사보다 먼저 그린다.
        Tags { "RenderType"="Transparent" "Queue"="Transparent-1" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half _Opacity;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 offset : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.positionOS));
                output.offset = input.positionOS.xz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half falloff = 1 - smoothstep(0.45, 1, length(input.offset));
                return half4(0.02, 0.03, 0.06, _Opacity * falloff);
            }
            ENDHLSL
        }
    }
}
