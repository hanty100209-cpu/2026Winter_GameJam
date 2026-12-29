// 3D 음식 모델용 감염 셰이더. 빛을 받고, 감염된 곳은 입체 무늬의 곰팡이로 바뀐다.
// 감염 위치는 KTH_Food가 넣은 값을 KTH_FoodModel이 옮겨 주고, 곰팡이 색은 KTH_FoodManager가 전역 값으로 넣어 준다.
Shader "KTH/Food Infection 3D"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        [Header(Light)]
        _Ambient ("Ambient (빛이 없는 쪽 밝기)", Range(0, 1)) = 0.5
        _Highlight ("Highlight (빛을 가장 많이 받은 곳의 밝기)", Range(0.5, 2)) = 1.25
        _LightStrength ("Light Strength (조명 세기)", Range(0, 5)) = 1.8
        _Steps ("Steps (명암 단계 수)", Range(2, 8)) = 4
        _DitherWidth ("Dither Width (단계 사이에 점무늬가 끼는 폭)", Range(0, 1)) = 0.5
        _DitherSize ("Dither Size (점 크기, 세로 1080 화면 기준 픽셀)", Range(1, 8)) = 3
        [Header(Mold)]
        _MoldBump ("Mold Bump (곰팡이 울퉁불퉁함)", Range(0, 1)) = 0.45
        _DepthSpread ("Depth Spread (뒤쪽으로 늦게 번지는 정도)", Range(0, 1)) = 0.3
    }
    SubShader
    {
        // 균사와 연출이 스프라이트라서 같은 투명 순서에 그린다. 그래야 정렬 순서가 스프라이트일 때와 같다.
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #define MAX_SPOTS 16        // KTH_Food.MaxSpots와 같아야 한다.
            #define DEPTH_SQUASH 0.01   // 모델의 앞뒤 두께를 이만큼으로 줄여 깊이에 쓴다.

            TEXTURE2D(_BaseMap);
            SamplerState food_point_clamp_sampler;

            // 음식마다 다른 값은 MaterialPropertyBlock으로 받는다.
            float4 _Spots[MAX_SPOTS];
            float _SpotCount, _Full, _PixelsPerUnit, _FrontZ, _PlaneZ;
            float4x4 _WorldToFood;
            half4 _Tint;
            half4 _MoldDark, _MoldLight, _MoldEdge;
            half _Ambient, _Highlight, _LightStrength, _MoldBump, _DepthSpread;
            float _Steps, _DitherWidth, _DitherSize;

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 foodPos : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.foodPos = mul(_WorldToFood, float4(output.positionWS, 1)).xyz;
                output.uv = input.uv;

                // 화면 위치는 입체 그대로 두고, 깊이만 음식 평면 바로 뒤로 납작하게 만든다.
                // 음식 위로 자라는 균사 스프라이트가 모델 앞면에 가려지지 않는다.
                output.positionCS = TransformWorldToHClip(output.positionWS);
                float planeZ = _PlaneZ;
                float3 flatWS = float3(output.positionWS.xy, planeZ + 0.03 + clamp(output.positionWS.z - planeZ, -2.5, 2.5) * DEPTH_SQUASH);
                float4 flatCS = TransformWorldToHClip(flatWS);
                output.positionCS.z = flatCS.z / flatCS.w * output.positionCS.w;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(
                    lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // 감염 경계까지의 거리. 음수면 감염된 곳이다. 앞면에서 시작해 뒤쪽으로 갈수록 늦게 번진다.
            float InfectionDistance(float3 p)
            {
                float wobble = 0.85 + 0.3 * Noise(p * 5);
                float depth = max(0, p.z - _FrontZ) * _DepthSpread;
                float nearest = 1e5;
                for (int i = 0; i < (int)_SpotCount; i++)
                    nearest = min(nearest, length(float3(p.xy - _Spots[i].xy, depth)) - _Spots[i].z * wobble);
                return nearest;
            }

            // 명암을 몇 단계의 색면으로 끊고, 단계가 바뀌는 곳에만 PS1처럼 점무늬를 넣는다.
            half3 Posterize(half3 light, float2 pixel)
            {
                static const float Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                uint2 at = (uint2)(pixel / max(1, round(_DitherSize * _ScreenParams.y / 1080))) % 4;
                float threshold = (Bayer[at.y * 4 + at.x] + 0.5) / 16;
                float3 level = light * (_Steps - 1);
                float3 blend = saturate((frac(level) - 0.5) / max(_DitherWidth, 0.001) + 0.5);
                return saturate((floor(level) + step(threshold, blend)) / (_Steps - 1));
            }

            half3 Lighting(float3 positionWS, float3 normalWS, float4 positionCS)
            {
                Light mainLight = GetMainLight();
                half3 mainColor = mainLight.color;
                float3 mainDirection = mainLight.direction;
                if (dot(mainColor, 1) < 0.001) // 조명이 없는 씬에서도 모양이 보이게 한다.
                {
                    mainColor = 0.8;
                    mainDirection = normalize(float3(-0.4, 0.7, -0.6));
                }
                half3 sum = mainColor * saturate(dot(normalWS, mainDirection));

                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, positionWS);
                    sum += light.color * (light.distanceAttenuation * saturate(dot(normalWS, light.direction)));
                LIGHT_LOOP_END
                #endif
                // 조명이 세도 하얗게 날아가지 않게 밝은 쪽을 _Highlight에서 멈춘다.
                return lerp(_Ambient, _Highlight, Posterize(saturate(sum * _LightStrength), positionCS.xy));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, food_point_clamp_sampler, input.uv).rgb;
                float3 normal = normalize(input.normalWS);

                float3 dot3 = floor(input.foodPos * _PixelsPerUnit + 0.37);
                float3 p = (dot3 + 0.13) / _PixelsPerUnit;
                float dist = _Full > 0.5 ? -1 : _SpotCount > 0.5 ? InfectionDistance(p) : 1;
                if (dist <= 0)
                {
                    half light = dot(color, half3(0.3, 0.6, 0.1));
                    half grain = Hash(dot3);
                    half pattern = Noise(p * 7) * 0.5 + Noise(p * 17) * 0.3 + grain * 0.2;
                    half tone = floor(saturate(light * 0.4 + pattern * 0.8 - 0.1) * 4) / 3;
                    color = lerp(_MoldDark.rgb, _MoldLight.rgb, saturate(tone));
                    bool edge = _Full < 0.5 && dist > -2 / _PixelsPerUnit && Hash(dot3 + 7) > 0.35;
                    if (edge) color = _MoldEdge.rgb;

                    // 곰팡이 알갱이마다 면을 조금씩 틀어서 솜털처럼 빛을 받게 한다.
                    float3 tilt = float3(grain, Hash(dot3 + 3), Hash(dot3 + 11)) - 0.5;
                    normal = normalize(normal + tilt * (2 * _MoldBump));
                }

                color *= Lighting(input.positionWS, normal, input.positionCS) * _Tint.rgb;
                return half4(color, _Tint.a);
            }
            ENDHLSL
        }
    }
}
