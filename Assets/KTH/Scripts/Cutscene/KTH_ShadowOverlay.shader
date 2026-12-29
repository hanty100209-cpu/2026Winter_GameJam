// 완성된 화면을 어둠과 빛줄기로 덮고 그 위에 사람 그림자를 새긴다.
// 화면의 깊이로 그 자리가 얼마나 안쪽인지 알아내어, 선반과 냉장고 틀에서 그림자가 꺾이게 한다.
Shader "Hidden/KTH/Shadow Overlay"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One SrcAlpha // 알파 = 원래 화면을 남기는 정도, 색 = 그 위에 더할 빛
            ZTest Always ZWrite Off Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BigShadow);
            float4 _ShadowArea;   // xy = 그림자 텍스처가 덮는 크기 (화면 높이가 1)
            float4 _FrameRect;    // xy = 컷신 화면의 가운데 (월드), z = 화면 높이 (월드), w = 뒷벽의 z
            float4 _LightSlope;   // xy = 안쪽으로 1유닛 들어갈 때 그림자가 밀리는 거리 (월드)
            float4 _Beam;         // x = 빛줄기 폭의 절반 (화면 높이가 1), y = 가운데, z = 기울기, w = 바깥의 밝기
            float4 _Door;         // x = 문 끝의 가로 자리 (화면 높이가 1), y = 틈에서 새는 빛, z = 냉장고 밖의 밝기, w = 이보다 안쪽이면 냉장고 속
            float4 _Inside;       // xy = 냉장고 속의 반쪽 크기 (월드), z = 그 안의 밝기, w = 가운데 높이 (월드)
            half4 _WashColor;     // 빛이 닿은 곳을 물들이는 색
            half4 _InkColor;
            float _Wash, _InsideWash, _Light, _BigStrength, _Amount;

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                output.positionCS = float4(float2((id << 1) & 2, id & 2) * 2 - 1, UNITY_NEAR_CLIP_VALUE, 1);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                // 아무것도 없는 곳은 뒷벽에 닿은 것으로 본다.
                float3 eye = GetCameraPositionWS();
                if (world.z > _FrameRect.w) world = eye + (world - eye) * ((_FrameRect.w - eye.z) / (world.z - eye.z));

                bool inside = world.z > _Door.w && all(abs(world.xy - float2(0, _Inside.w)) < _Inside.xy);
                // 앞으로 튀어나온 문 위에서도 그림자가 커지지 않고 그대로 이어지게 한다.
                if (world.z < _Door.w) world = eye + (world - eye) * ((_Door.w - eye.z) / (world.z - eye.z));
                float2 p = (world.xy - _FrameRect.xy + _LightSlope.xy * world.z) / _FrameRect.z;
                float2 shadowUV = p / _ShadowArea.xy + 0.5;
                half big = SAMPLE_TEXTURE2D_LOD(_BigShadow, sampler_LinearClamp, shadowUV, 0).r * _BigStrength;

                // 문틈으로 들어온 빛. 아래로 갈수록 넓어지고 가장자리가 곧게 잘린다.
                float across = abs(p.x - _Beam.y - p.y * _Beam.z) - _Beam.x * (1 - 0.22 * p.y);
                half beam = smoothstep(0.014, -0.014, across) * 0.86 + smoothstep(0.16, -0.05, across) * 0.14;
                half fall = lerp(0.30, 1, exp(-dot(p - float2(0, -0.12), p - float2(0, -0.12)) * 2.2));
                half light = lerp(_Beam.w, 1, beam) * fall * _Light;

                half leak = _Door.y * (exp(-abs(p.x - _Door.x) * 26) * 0.55 + exp(-abs(p.x - _Door.x) * 6) * 0.16);
                light *= inside ? _Inside.z : saturate(_Door.z + leak * _Inside.z);

                float wash = inside ? _InsideWash : _Wash;
                half3 color = lerp(_WashColor.rgb * wash * light, _InkColor.rgb * light, big);
                half keep = (1 - wash) * light * (1 - 0.90 * big);

                // 어두운 그러데이션에 띠가 생기지 않도록 고운 입자를 섞는다.
                float grain = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                color = max(0, color * (1 + grain * 0.10) + grain * 0.003);
                return half4(color * _Amount, lerp(1, keep, _Amount));
            }
            ENDHLSL
        }
    }
}
