// 양 끝이 뾰족한 가는 선과 포자 알갱이를 사각형 하나씩에 그린다. 균사와 같은 크기의 도트 격자에 맞춰 찍는다.
Shader "HTY/Streak Fx"
{
    Properties
    {
        _PixelsPerUnit ("Pixels Per Unit", Float) = 32
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelsPerUnit;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float4 ends : TEXCOORD0;  // xy = 꼬리, zw = 머리
                float2 shape : TEXCOORD1; // x = 가장 두꺼운 곳의 반지름, y = 그곳의 위치 (0 = 꼬리, 1 = 머리). 1보다 크면 두께가 고르다
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 world : TEXCOORD0;
                nointerpolation float4 ends : TEXCOORD1;
                nointerpolation float2 shape : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(input.positionOS);
                output.world = input.positionOS.xy;
                output.color = input.color;
                output.ends = input.ends;
                output.shape = input.shape;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 world = (floor(input.world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float2 d = world - input.ends.xy;
                float2 axis = input.ends.zw - input.ends.xy;
                float t = saturate(dot(d, axis) / max(dot(axis, axis), 1e-6));
                float peak = input.shape.y;
                float taper = peak > 1.5 ? 1 : t < peak ? t / peak : (1 - t) / max(1 - peak, 1e-4);
                // 가늘어져도 도트 한 칸은 이어진다.
                float radius = max(input.shape.x * taper, 0.55 / _PixelsPerUnit);
                float dist = length(d - axis * t);
                clip(radius - dist);
                half3 color = dist < radius * 0.5 && radius > 1.2 / _PixelsPerUnit ? lerp(input.color.rgb, 1, 0.7) : input.color.rgb;
                return half4(color * input.color.a, input.color.a);
            }
            ENDHLSL
        }
    }
}
