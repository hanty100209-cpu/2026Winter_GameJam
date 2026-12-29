// 냉장고 안을 천천히 도는 한기. 평소에는 거의 안 보이고, 조명이 닿는 곳과 냉장고 맨 아래에서 드러난다.
Shader "KTH/ColdMist"
{
    Properties
    {
        _Color ("Color", Color) = (0.72, 0.86, 1, 1)
        _Base ("Base (평소)", Range(0, 1)) = 0.06
        _Lit ("Lit (빛을 받을 때)", Range(0, 1)) = 0.5
        _Bottom ("Bottom (맨 아래)", Range(0, 1)) = 0.5
        _Size ("Size (덩어리 크기, 월드 단위)", Float) = 5
        _Speed ("Speed", Float) = 0.12
        _Seed ("Seed", Float) = 0
        _Area ("Area (왼쪽 아래 xy, 크기 zw)", Vector) = (-26, -50, 52, 102)
        _BottomTop ("Bottom Top (맨 아래 한기가 시작되는 높이)", Float) = -25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #define MAX_SHELVES 32 // KTH_ColdMist.MaxShelves와 같아야 한다.

            half4 _Color;
            float _Base, _Lit, _Bottom, _Size, _Speed, _Seed, _BottomTop;
            float4 _Area;
            float _Shelves[MAX_SHELVES];
            int _ShelfCount;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = p - cell;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
            }

            float Cloud(float2 p)
            {
                float sum = 0, weight = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += Noise(p) * weight;
                    p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.03 + 17.3;
                    weight *= 0.5;
                }
                return sum / 0.9375;
            }

            // 구름 무늬를 다른 구름 무늬로 휘어서 연기처럼 감기게 한다.
            float Wisps(float2 position)
            {
                float2 p = position / _Size + _Seed;
                float t = _Time.y * _Speed;
                float2 bend = float2(Cloud(p + float2(t, 0.3 * t)), Cloud(p + float2(5.2 - 0.6 * t, 1.3 - 0.8 * t)));
                return smoothstep(0.42, 0.7, Cloud(p * float2(0.8, 1.35) + bend * 2.4 + float2(0.5 * t, 0.2 * t)));
            }

            // 찬 공기는 가라앉으므로 선반 바로 위에 더 짙게 깔린다.
            float Settled(float y)
            {
                float settled = 0;
                for (int i = 0; i < _ShelfCount; i++)
                {
                    float above = y - _Shelves[i];
                    // 선반 아래쪽도 서서히 옅어지게 해서, 선반이 없는 틈에 가로줄이 생기지 않게 한다.
                    settled = max(settled, above < 0 ? smoothstep(-1.5, 0, above) : exp(-above * 0.9));
                }
                return settled;
            }

            float LightAmount(float3 positionWS, float4 positionCS)
            {
                float amount = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, positionWS);
                    amount += dot(light.color, 0.333) * light.distanceAttenuation;
                LIGHT_LOOP_END
                #endif
                return amount / (1 + amount);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 position = input.positionWS.xy;
                float density = Wisps(position) * (0.6 + 0.8 * Settled(position.y));
                float lit = LightAmount(input.positionWS, input.positionCS);
                float bottom = smoothstep(_BottomTop, _Area.y, position.y);
                float alpha = saturate(density * (_Base + _Lit * lit * lit + _Bottom * bottom));

                float2 toEdge = min(position - _Area.xy, _Area.xy + _Area.zw - position);
                alpha *= smoothstep(0, 1.5, toEdge.x) * smoothstep(0, 0.5, toEdge.y);
                return half4(_Color.rgb * (0.45 + 0.55 * max(lit, bottom)), alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
