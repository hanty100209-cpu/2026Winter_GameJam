// 게임 배경을 오래된 도트 게임기 화면처럼 바꾼다. KTH_RetroFilter가 UI를 그리기 직전의 화면에 건다.
Shader "KTH/RetroFilter"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0
        _DotSize ("Dot Size", Float) = 3
        _Pixelate ("Pixelate", Range(0, 1)) = 0
        _Scanline ("Scanline", Range(0, 1)) = 0
        _ColorSplit ("Color Split", Float) = 0
        _ColorSteps ("Color Steps", Float) = 24
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Vignette ("Vignette", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "Retro Filter"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Strength, _DotSize, _Pixelate, _Scanline, _ColorSplit, _ColorSteps, _Vignette;
            half4 _Tint;

            static const float Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            float4 Screen(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float4 original = Screen(uv);

                // 도트 크기는 세로 1080 화면 기준이고, 줄 굵기가 들쭉날쭉하지 않게 정수 픽셀로 맞춘다.
                float2 dots = _ScreenParams.xy / max(2, round(_DotSize * _ScreenParams.y / 1080));
                float2 cell = floor(uv * dots);
                float2 dotUV = (cell + 0.5) / dots;

                // 빨강과 파랑을 양옆으로 살짝 어긋나게 한다.
                float2 split = float2(_ColorSplit / 1920, 0);
                float3 color = lerp(original.rgb, Screen(dotUV).rgb, _Pixelate);
                color.r = lerp(Screen(uv - split).r, Screen(dotUV - split).r, _Pixelate);
                color.b = lerp(Screen(uv + split).b, Screen(dotUV + split).b, _Pixelate);

                // 눈에 고르게 보이는 밝기로 바꿔서 색 단계를 줄이고, 단계 사이는 점무늬로 섞는다.
                color = sqrt(max(color, 0));
                uint2 at = (uint2)cell % 4;
                float dither = (Bayer[at.y * 4 + at.x] + 0.5) / 16;
                color = floor(color * _ColorSteps + dither) / _ColorSteps;
                color *= color;

                // 주사선: 도트 한 줄마다 아래쪽을 어둡게 한다.
                color *= 1 - _Scanline * step(0.6, frac(uv.y * dots.y));

                float2 fromCenter = uv - 0.5;
                color *= 1 - _Vignette * saturate(dot(fromCenter, fromCenter) * 2);
                color *= _Tint.rgb;

                return float4(lerp(original.rgb, color, _Strength), original.a);
            }
            ENDHLSL
        }
    }
}
