// 음식 스프라이트의 테두리를 따라 빛난다. 음식보다 조금 큰 사각형에 그리며 음식 뒤에 놓인다.
Shader "HTY/Ingredient Glow"
{
    Properties
    {
        [HideInInspector] _MainTex ("Sprite", 2D) = "white" {}
        _LineWidth ("Line Width", Float) = 0.09
        _GlowWidth ("Glow Width", Float) = 0.45
        _GlowPower ("Glow Power", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest Always // 선반에 닿은 아래쪽 테두리도 보이게 한다.

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define DIRECTIONS 20
            #define GLOW_STEPS 5

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // 음식마다 다르므로 MaterialPropertyBlock으로 받는다. 그래서 CBUFFER에 넣지 않는다.
            float4 _SpriteUV; // xy = 텍스처 안의 시작 위치, zw = 크기
            float4 _Size;     // xy = 음식의 월드 크기, zw = 사각형의 월드 크기
            half4 _GlowColor;
            float _LineWidth, _GlowWidth, _GlowPower;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 pos : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.pos = (input.uv - 0.5) * _Size.zw;
                return output;
            }

            float SpriteAlpha(float2 pos)
            {
                float2 uv = pos / _Size.xy + 0.5;
                float inside = all(uv >= 0 && uv <= 1) ? 1 : 0;
                return inside * SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, _SpriteUV.xy + saturate(uv) * _SpriteUV.zw, 0).a;
            }

            // 주어진 거리 안에 음식이 얼마나 닿아 있는지
            float Ring(float2 pos, float radius)
            {
                float alpha = 0;
                for (int i = 0; i < DIRECTIONS; i++)
                {
                    float angle = i * (TWO_PI / DIRECTIONS);
                    alpha = max(alpha, SpriteAlpha(pos + float2(cos(angle), sin(angle)) * radius));
                }
                return alpha;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float outline = max(SpriteAlpha(input.pos), max(Ring(input.pos, _LineWidth), Ring(input.pos, _LineWidth * 0.5)));
                float glow = 0;
                for (int i = 1; i <= GLOW_STEPS; i++)
                {
                    float amount = (float)i / GLOW_STEPS;
                    float fade = 1 - (i - 1.0) / GLOW_STEPS;
                    glow = max(glow, Ring(input.pos, _LineWidth + _GlowWidth * amount) * fade * fade);
                }
                return half4(_GlowColor.rgb, max(outline, glow * _GlowPower) * _GlowColor.a);
            }
            ENDHLSL
        }
    }
}
