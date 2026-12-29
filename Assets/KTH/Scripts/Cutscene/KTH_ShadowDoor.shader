// 컷신에서 열리는 냉장고 문. 바깥은 매끈한 철판, 안쪽은 고무 패킹과 선반이 있는 면이다.
Shader "Hidden/KTH/Shadow Door"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        half4 _DoorColor;
        float4 _DoorSize; // xy = 너비와 높이 (월드)

        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; float3 normalWS : TEXCOORD3; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.local = input.positionOS;
            output.normal = input.normalOS;
            output.world = TransformObjectToWorld(input.positionOS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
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
                float2 edge = float2(min(input.local.x, _DoorSize.x - input.local.x), _DoorSize.y * 0.5 - abs(input.local.y));
                float border = min(edge.x, edge.y);
                half3 color = _DoorColor.rgb;
                if (input.normal.z > 0.5) // 안쪽
                {
                    color *= 1.08;
                    color *= lerp(0.45, 1, smoothstep(1.3, 1.7, abs(border - 1.6) + 0.9)); // 패킹
                    // 안으로 파인 면과 병을 세우는 선반
                    float inner = smoothstep(4.6, 5.4, border);
                    float shelf = frac((input.local.y + _DoorSize.y * 0.5) / 22.0) * 22.0;
                    float lip = smoothstep(4.4, 5.0, shelf) * smoothstep(12.2, 11.6, shelf);
                    float under = smoothstep(4.8, 1.0, shelf);
                    color *= lerp(1, lerp(0.74, 1.04, lip) * (1 - 0.30 * under), inner);
                }
                else if (input.normal.z < -0.5) color *= lerp(0.72, 1, smoothstep(0.1, 1.2, border));
                else color *= 0.62;

                // 냉장고 안에서 나오는 빛을 받는 만큼 밝다.
                float3 toLight = normalize(float3(0, input.world.y * 0.6, 2) - input.world);
                color *= 0.42 + 0.62 * saturate(dot(normalize(input.normalWS), toLight));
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
            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
