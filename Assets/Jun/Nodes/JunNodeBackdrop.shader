// 노드 창의 배경. 짙은 바탕에 균사가 얽힌 무늬가 도트로 흐릿하게 깔리고 천천히 일렁인다.
Shader "Jun/NodeBackdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("안 씀", 2D) = "white" {}
        _Dark ("바탕 색", Color) = (0.018,0.032,0.043,1)
        _Vein ("균사 색", Color) = (0.075,0.17,0.13,1)
        _Haze ("뿌연 얼룩 색", Color) = (0.03,0.075,0.08,1)
        _Dot ("도트 크기", Float) = 4
        _Size ("무늬 크기", Float) = 190
        _Speed ("일렁이는 빠르기", Range(0,0.3)) = 0.035
        [HideInInspector] _UnscaledTime ("Time", Float) = 0
        [HideInInspector] _Offset ("Offset", Vector) = (0,0,0,0)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Dark, _Vein, _Haze, _Offset;
            float _Dot, _Size, _Speed, _UnscaledTime;

            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; };

            V Vert(A i)
            {
                V o;
                o.w = i.p.xy;
                o.p = UnityObjectToClipPos(i.p);
                o.uv = i.uv;
                o.c = i.c;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float4 Frag(V i) : SV_Target
            {
                float2 cell = floor((i.w - _Offset.xy) / _Dot);
                float2 p = cell * _Dot / _Size + 100;
                float t = _UnscaledTime * _Speed;
                float2 warp = float2(Noise(p * 1.3 + t), Noise(p * 1.3 + 7.7 - t)) - 0.5;
                float haze = Noise(p * 0.6 + warp + t * 0.5) * 0.65 + Noise(p * 1.7 - t) * 0.35;
                // 물결의 골을 따라가면 가늘게 갈라지는 줄기가 된다.
                float a = 1 - abs(Noise(p * 1.6 + warp * 1.6) * 2 - 1);
                float b = 1 - abs(Noise(p * 3.7 + warp * 2.4 + 31) * 2 - 1);
                float vein = smoothstep(0.93, 1, a) + smoothstep(0.92, 1, b) * 0.45;
                vein *= smoothstep(0.22, 0.6, haze);

                // 단계를 나누고 바둑판으로 섞어 도트 그림처럼 보이게 한다.
                float dither = fmod(abs(cell.x + cell.y), 2) * 0.5;
                haze = floor(smoothstep(0.35, 0.85, haze) * 5 + dither) / 5;
                vein = floor(saturate(vein) * 3 + dither) / 3;

                float2 edge = i.uv * 2 - 1;
                float shade = 1 - 0.6 * saturate(dot(edge, edge) * 0.55);
                float3 c = (_Dark.rgb + _Haze.rgb * haze + _Vein.rgb * vein) * shade;
                return float4(c, i.c.a);
            }
            ENDCG
        }
    }
}
