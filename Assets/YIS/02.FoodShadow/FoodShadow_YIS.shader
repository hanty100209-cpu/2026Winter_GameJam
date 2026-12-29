// 음식 모델의 그림자만 만든다. 화면에는 아무것도 그리지 않는다. FoodShadow_YIS가 쓴다.
Shader "YIS/Food Shadow"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            half _Density; // 1이면 빛을 다 막고, 작을수록 듬성듬성 막아 그림자가 옅어진다

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 fromOrigin : TEXCOORD0; // 월드 원점에서 떨어진 거리 (그림자 맵 기준)
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
                output.fromOrigin = output.positionCS.xy - TransformWorldToHClip(float3(0, 0, 0)).xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 시점이 움직이면 그림자 맵도 따라 움직이므로, 무늬를 월드에 붙여 두어 자글거리지 않게 한다.
                float2 texel = floor(input.fromOrigin / float2(abs(ddx(input.fromOrigin.x)), abs(ddy(input.fromOrigin.y))));
                clip(_Density - InterleavedGradientNoise(texel, 0) - 0.001);
                return 0;
            }
            ENDHLSL
        }
    }
}
