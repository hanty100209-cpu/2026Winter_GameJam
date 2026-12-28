// 음식 스프라이트에서 감염 범위 안쪽만 곰팡이로 바꾼다.
// 감염 위치는 KTH_Food가, 색과 도트 크기는 KTH_FoodManager가 넣어 준다.
Shader "KTH/Food Infection"
{
    Properties
    {
        [HideInInspector] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _MoldDark ("Mold Dark", Color) = (0.18, 0.28, 0.22, 1)
        [HideInInspector] _MoldLight ("Mold Light", Color) = (0.66, 0.80, 0.58, 1)
        [HideInInspector] _MoldEdge ("Mold Edge", Color) = (0.95, 0.93, 0.85, 1)
        [HideInInspector] _PixelsPerUnit ("Pixels Per Unit", Float) = 32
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

            #define MAX_SPOTS 16

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // 감염 위치는 음식마다 다르므로 MaterialPropertyBlock으로 받는다. 그래서 CBUFFER에 넣지 않는다.
            float4 _Spots[MAX_SPOTS];
            float _SpotCount, _Full, _PixelsPerUnit;
            float4x4 _WorldToFood;
            half4 _MoldDark, _MoldLight, _MoldEdge;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 foodPos : TEXCOORD1; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.foodPos = mul(_WorldToFood, float4(positionWS, 1)).xy;
                output.uv = input.uv;
                output.color = input.color;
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
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
            }

            // 감염 경계까지의 거리. 음수면 감염된 곳이다.
            float InfectionDistance(float2 p)
            {
                float wobble = 0.85 + 0.3 * Noise(p * 5);
                float nearest = 1e5;
                for (int i = 0; i < (int)_SpotCount; i++)
                    nearest = min(nearest, distance(p, _Spots[i].xy) - _Spots[i].z * wobble);
                return nearest;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                float2 dot2 = floor(input.foodPos * _PixelsPerUnit);
                float2 p = (dot2 + 0.5) / _PixelsPerUnit;

                float dist = InfectionDistance(p);
                if (_Full < 0.5 && dist > 0) return color;

                half light = dot(color.rgb, half3(0.3, 0.6, 0.1));
                half pattern = Noise(p * 7) * 0.5 + Noise(p * 17) * 0.3 + Hash(dot2) * 0.2;
                half tone = floor(saturate(light * 0.4 + pattern * 0.8 - 0.1) * 4) / 3;
                half3 mold = lerp(_MoldDark.rgb, _MoldLight.rgb, saturate(tone));

                bool edge = _Full < 0.5 && dist > -2 / _PixelsPerUnit && Hash(dot2 + 7) > 0.35;
                return half4(edge ? _MoldEdge.rgb : mold, color.a);
            }
            ENDHLSL
        }
    }
}
