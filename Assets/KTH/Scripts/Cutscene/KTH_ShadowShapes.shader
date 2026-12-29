// 큰 사람 그림자의 윤곽을 그림자 텍스처에 그린다. 모든 뼈를 부드럽게 이어 붙인다.
Shader "Hidden/KTH/Shadow Shapes"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

        float4 _ShadowArea; // xy = 텍스처가 덮는 크기 (화면 높이가 1)

        // 양 끝의 굵기가 다른 캡슐까지의 거리. 음수면 안쪽이다.
        float BoneDistance(float2 p, float2 a, float2 b, float ra, float rb)
        {
            float2 ba = b - a, pa = p - a;
            float l2 = dot(ba, ba), rr = ra - rb, a2 = l2 - rr * rr;
            if (a2 <= 1e-7) return ra > rb ? length(pa) - ra : length(p - b) - rb; // 한쪽 끝이 다른 쪽을 삼켰다
            float il2 = 1.0 / l2, y = dot(pa, ba), z = y - l2;
            float2 q = pa * l2 - ba * y;
            float x2 = dot(q, q), y2 = y * y * l2, z2 = z * z * l2;
            float k = sign(rr) * rr * rr * x2;
            if (sign(z) * a2 * z2 > k) return sqrt(x2 + z2) * il2 - rb;
            if (sign(y) * a2 * y2 < k) return sqrt(x2 + y2) * il2 - ra;
            return (sqrt(x2 * a2 * il2) + y * rr) * il2 - ra;
        }
        ENDHLSL

        Pass
        {
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #define MAX_BONES 48
            float4 _BoneEnds[MAX_BONES];  // xy = 한쪽 끝, zw = 다른 쪽 끝
            float4 _BoneSizes[MAX_BONES]; // x, y = 양 끝의 반지름, z = 머리면 1
            float4 _Figure; // x = 뼈의 수, y = 가장자리가 번지는 폭, z = 크기, w = 짙기
            #define _BoneCount _Figure.x
            #define _Softness _Figure.y
            #define _BodyScale _Figure.z

            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                float2 uv = float2((id << 1) & 2, id & 2);
                output.positionCS = float4(uv * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                output.p = (uv - 0.5) * _ShadowArea.xy;
                return output;
            }

            float SmoothMin(float a, float b, float k)
            {
                float h = max(k - abs(a - b), 0) / k;
                return min(a, b) - h * h * k * 0.25;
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

            half4 Frag(Varyings input) : SV_Target
            {
                float body = 1e3, head = 1e3;
                float2 skull = 0;
                for (int i = 0; i < (int)_BoneCount; i++)
                {
                    float d = BoneDistance(input.p, _BoneEnds[i].xy, _BoneEnds[i].zw, _BoneSizes[i].x, _BoneSizes[i].y);
                    if (_BoneSizes[i].z > 0.5)
                    {
                        head = SmoothMin(head, d, 0.020 * _BodyScale);
                        if (_BoneSizes[i].z > 1.5) skull = _BoneEnds[i].xy;
                    }
                    else body = SmoothMin(body, d, 0.055 * _BodyScale);
                }
                // 머리카락과 옷자락이 매끈한 도형으로 보이지 않게 몸을 따라다니는 잔결을 준다.
                float2 local = (input.p - skull) / _BodyScale;
                float top = smoothstep(0.02, 0.08, local.y);
                head -= top * (Noise(local * 30) * 0.012 + Noise(local * 80) * 0.007 - 0.008) * _BodyScale;
                body -= (Noise(local * 13 + 7) - 0.5) * 0.013 * _BodyScale;
                float d = SmoothMin(head, body, 0.03 * _BodyScale);
                // 짙은 속그림자와 옅게 번지는 겉그림자를 겹쳐 실제 조명처럼 보이게 한다.
                float core = smoothstep(_Softness, -_Softness, d);
                float halo = smoothstep(_Softness * 4, -_Softness * 2, d);
                return half4((core * 0.8 + halo * 0.2) * _Figure.w, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
