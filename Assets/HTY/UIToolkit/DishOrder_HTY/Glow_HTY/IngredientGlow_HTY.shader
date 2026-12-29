// 화면에 보이는 음식 모델의 테두리를 따라 빛난다. 음식보다 조금 큰 사각형에 그리며 음식 뒤에 놓인다.
// 두 번째 패스는 IngredientGlow_HTY.cs가 모델의 모양을 _GlowMask에 그릴 때만 쓴다.
Shader "HTY/Ingredient Glow"
{
    Properties
    {
        _LineWidth ("Line Width", Float) = 0.09
        _GlowWidth ("Glow Width", Float) = 0.45
        _GlowPower ("Glow Power", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always // 선반에 닿은 아래쪽 테두리도 보이게 한다.

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define DIRECTIONS 20
            #define GLOW_STEPS 5

            TEXTURE2D(_GlowMask); // 음식마다 다른 번호로 칠한 모델의 모양
            SamplerState glow_point_clamp_sampler;
            float4x4 _GlowViewProjection;
            float2 _GlowProjectionScale;

            // 음식마다 다르므로 MaterialPropertyBlock으로 받는다. 그래서 CBUFFER에 넣지 않는다.
            float _FoodNumber;
            half4 _GlowColor;
            float _LineWidth, _GlowWidth, _GlowPower;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 screen : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.screen = mul(_GlowViewProjection, float4(positionWS, 1)).xyw;
                return output;
            }

            float FoodAlpha(float2 uv)
            {
                float number = SAMPLE_TEXTURE2D_LOD(_GlowMask, glow_point_clamp_sampler, uv, 0).r * 255;
                return abs(number - _FoodNumber) < 0.5 ? 1 : 0;
            }

            // 주어진 거리 안에 음식이 얼마나 닿아 있는지. unit은 월드 길이 1이 화면에서 차지하는 비율이다.
            float Ring(float2 uv, float2 unit, float radius)
            {
                float alpha = 0;
                for (int i = 0; i < DIRECTIONS; i++)
                {
                    float angle = i * (TWO_PI / DIRECTIONS);
                    alpha = max(alpha, FoodAlpha(uv + float2(cos(angle), sin(angle)) * radius * unit));
                }
                return alpha;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.screen.xy / input.screen.z * 0.5 + 0.5;
                float2 unit = _GlowProjectionScale * 0.5 / input.screen.z;
                float outline = max(FoodAlpha(uv), max(Ring(uv, unit, _LineWidth), Ring(uv, unit, _LineWidth * 0.5)));
                float glow = 0;
                for (int i = 1; i <= GLOW_STEPS; i++)
                {
                    float amount = (float)i / GLOW_STEPS;
                    float fade = 1 - (i - 1.0) / GLOW_STEPS;
                    glow = max(glow, Ring(uv, unit, _LineWidth + _GlowWidth * amount) * fade * fade);
                }
                return half4(_GlowColor.rgb, max(outline, glow * _GlowPower) * _GlowColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Mask"
            Tags { "LightMode"="FoodMask_HTY" } // 카메라는 그리지 않는다
            Blend Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _FoodNumber;

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            float4 Frag() : SV_Target { return _FoodNumber / 255; }
            ENDHLSL
        }
    }
}
