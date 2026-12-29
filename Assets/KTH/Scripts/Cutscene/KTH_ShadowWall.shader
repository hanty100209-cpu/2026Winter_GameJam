// 컷신에서 냉장고 뒤에 보이는 부엌 벽. 타일 줄눈과 냉장고가 벽에 드리운 그림자를 함께 그린다.
Shader "Hidden/KTH/Shadow Wall"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        half4 _WallColor, _GroutColor;
        float4 _FridgeBox;  // xy = 가운데, zw = 반쪽 크기 (월드)
        float4 _FridgeCast; // xy = 그림자가 밀리는 거리, z = 번지는 폭
        float _TileSize;

        struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };

        Varyings Vert(float3 positionOS : POSITION)
        {
            Varyings output;
            output.world = TransformObjectToWorld(positionOS);
            output.positionCS = TransformWorldToHClip(output.world);
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                float2 tile = input.world.xy / float2(_TileSize * 1.9, _TileSize);
                tile.x += fmod(abs(floor(tile.y)), 2) * 0.5;
                float2 cell = floor(tile), f = frac(tile);
                float2 edge = min(f, 1 - f) * float2(_TileSize * 1.9, _TileSize);
                float width = fwidth(input.world.y);
                float grout = 1 - smoothstep(0.10, 0.16 + width, min(edge.x, edge.y));
                float shade = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453) * 0.10 - 0.05;
                half3 color = lerp(_WallColor.rgb * (1 + shade), _GroutColor.rgb, grout * 0.8);

                float2 d = abs(input.world.xy - _FridgeBox.xy - _FridgeCast.xy) - _FridgeBox.zw;
                float box = length(max(d, 0)) + min(max(d.x, d.y), 0);
                color *= lerp(0.38, 1, smoothstep(-_FridgeCast.z, _FridgeCast.z, box));
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return half4(0, 0, -1, 0); }
            ENDHLSL
        }
    }
}
