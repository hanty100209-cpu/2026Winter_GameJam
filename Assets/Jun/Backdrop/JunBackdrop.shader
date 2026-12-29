// 냉장고 안쪽 벽. 꼭짓점 색을 그대로 섞어서 보여 준다. JunBackdrop이 메시와 색을 만든다.
Shader "Jun/Backdrop"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float _Brightness;
        CBUFFER_END

        struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 color : TEXCOORD0; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionCS = TransformObjectToHClip(input.positionOS);
            output.color = input.color.rgb;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                float3 color = input.color * _Brightness;
                // 어두운 색이 천천히 바뀌면 띠가 보이므로, 눈에 안 띄는 한 단계만큼만 흩는다.
                color += (InterleavedGradientNoise(input.positionCS.xy, 0) - 0.5) / 255.0;
                return float4(SRGBToLinear(max(color, 0)), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float Frag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}
