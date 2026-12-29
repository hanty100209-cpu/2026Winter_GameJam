// 이미 화면에 그려진 색에 곱해서 마우스 둘레를 밝힌다. MouseLight가 포스트프로세싱이 끝난 뒤에 그린다.
Shader "KTH/MouseLight"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        // 결과 = 원래 색 * (1 + 빛). 어두운 곳의 색을 살리면서 밝힌다.
        Blend DstColor One
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _Color;
            float _Strength;
            float4 _Area; // 화면을 0~1로 본 가운데(xy)와 반지름(zw)
            float _TargetIsFlipped;

            struct Varyings { float4 positionCS : SV_POSITION; float2 offset : TEXCOORD0; };

            Varyings Vert(uint id : SV_VertexID)
            {
                static const float2 Corners[6] = { float2(-1, -1), float2(-1, 1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(1, -1) };
                Varyings output;
                output.offset = Corners[id];
                output.positionCS = float4((_Area.xy + output.offset * _Area.zw) * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                if (_TargetIsFlipped > 0.5) output.positionCS.y = -output.positionCS.y;
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float falloff = saturate(1 - dot(input.offset, input.offset));
                return half4(_Color.rgb * (_Strength * falloff * falloff), 0);
            }
            ENDHLSL
        }
    }
}
