// 끈적한 균사 덩어리와 가닥, 포자 뭉치를 사각형 하나씩에 그린다. 균사와 같은 크기의 도트 격자에 맞춰 찍는다.
Shader "HTY/Goo Fx"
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

            // GooFx_HTY.Kind와 순서가 같아야 한다.
            #define GOO 0
            #define PUFF 1
            #define SPECK 2

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float4 ends : TEXCOORD0;  // xy = 시작, zw = 끝
                float4 shape : TEXCOORD1; // x = 시작 반지름, y = 끝 반지름, z = 가운데가 잘록한 정도 (퍼프는 무작위 값), w = 모양
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 world : TEXCOORD0;
                nointerpolation float4 ends : TEXCOORD1;
                nointerpolation float4 shape : TEXCOORD2;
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
                int kind = (int)(input.shape.w + 0.5);
                half3 color = input.color.rgb;

                if (kind == GOO)
                {
                    float2 axis = input.ends.zw - input.ends.xy;
                    float t = saturate(dot(d, axis) / max(dot(axis, axis), 1e-6));
                    // 가운데로 갈수록 잘록해져서 늘어난 치즈처럼 보인다.
                    float radius = lerp(input.shape.x, input.shape.y, t) * (1 - input.shape.z * 4 * t * (1 - t));
                    float2 offset = d - axis * t;
                    clip(radius - length(offset));
                    // 왼쪽 위는 젖은 듯 반짝이고 아래쪽은 어둡다.
                    float side = dot(offset, normalize(float2(-0.5, 1))) / max(radius, 1e-4);
                    if (radius > 3.5 / _PixelsPerUnit) color = side > 0.6 ? lerp(color, 1, 0.45) : side < -0.45 ? color * 0.72 : color;
                }
                else if (kind == PUFF)
                {
                    float radius = input.shape.x * (0.92 + 0.08 * sin(atan2(d.y, d.x) * 3 + input.shape.z * 40));
                    clip(radius - length(d));
                    if (length(d) > radius * 0.6 && d.y < input.shape.x * 0.1) color *= 0.78;
                }
                else
                {
                    clip(input.shape.x - max(abs(d.x), abs(d.y)));
                }
                return half4(color * input.color.a, input.color.a);
            }
            ENDHLSL
        }
    }
}
