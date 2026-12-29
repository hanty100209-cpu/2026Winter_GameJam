// 수분 게이지. 칸마다 CRT 화면처럼 빛나고, 빛이 칸 밖으로 번진다.
// 색은 칸 그림(_MainTex)에서 가져온다. 막대 Image 하나에 쓰고, 남은 양은 JunTopBar가 _Fill에 넣는다.
Shader "Jun/MoistureGauge"
{
    Properties
    {
        [PerRendererData] _MainTex ("칸 그림", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Fill ("남은 수분", Range(0,1)) = 1
        [Toggle] _Flip ("좌우 뒤집기 (보라가 부족한 쪽)", Float) = 1

        [Header(Shape)]
        _Cells ("칸 수", Float) = 28
        _Size ("막대 크기 (RectTransform과 같게)", Vector) = (728,56,0,0)
        _Gap ("칸 사이 간격", Float) = 5
        _Round ("모서리 둥글기", Float) = 6
        _Soft ("가장자리 흐림", Range(0.5,8)) = 2.5

        [Header(Light)]
        _Opacity ("불투명도", Range(0,1)) = 0.96
        _Bright ("밝기", Range(0,3)) = 1.55
        _Saturation ("채도", Range(0,3)) = 1.35
        _Core ("가운데 하얗게 타는 정도", Range(0,1)) = 0.1
        _Glow ("번지는 빛 세기", Range(0,2)) = 1.0
        _GlowSize ("번지는 거리", Range(1,30)) = 12
        _Shade ("번진 빛이 배경을 덮는 정도", Range(0,1)) = 0.65
        _Empty ("빈 칸에 남는 빛", Range(0,1)) = 0.006

        [Header(CRT)]
        _Scanline ("가로줄 세기", Range(0,1)) = 0.6
        _ScanSize ("가로줄 간격", Float) = 4
        _Phosphor ("세로 RGB 무늬 세기", Range(0,1)) = 0.15
        _Fringe ("가장자리 색 번짐", Range(0,4)) = 0.8

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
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
        // 칸은 반투명하게 덮고, 번지는 빛은 뒤 화면에 더한다.
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect, _Size;
            float _Fill, _Flip, _Cells, _Gap, _Round, _Soft;
            float _Opacity, _Bright, _Saturation, _Core, _Glow, _GlowSize, _Shade, _Empty;
            float _Scanline, _ScanSize, _Phosphor, _Fringe;

            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; fixed4 c : COLOR; float2 at : TEXCOORD0; float4 w : TEXCOORD1; };

            V Vert(A i)
            {
                V o;
                // 빛이 번질 자리만큼 사각형을 사방으로 넓힌다.
                float2 grow = (i.uv * 2 - 1) * _GlowSize * 3;
                i.p.xy += grow;
                o.w = i.p;
                o.p = UnityObjectToClipPos(i.p);
                o.at = i.uv * _Size.xy + grow;
                o.c = i.c * _Color;
                return o;
            }

            // 둥근 칸까지의 거리. 안쪽은 음수.
            float Dist(float2 p, float2 halfSize)
            {
                float2 q = abs(p) - halfSize + _Round;
                return length(max(q, 0)) + min(max(q.x, q.y), 0) - _Round;
            }

            float3 CellColor(float cell, float v)
            {
                float u = (cell + 0.5) / _Cells;
                u = lerp(u, 1 - u, step(0.5, _Flip));
                float3 c = tex2Dlod(_MainTex, float4(u, clamp(v, 0.1, 0.9), 0, 0)).rgb;
                return max(0, lerp(dot(c, float3(0.2126, 0.7152, 0.0722)).xxx, c, _Saturation));
            }

            fixed4 Frag(V i) : SV_Target
            {
                float pitch = _Size.x / _Cells;
                float2 halfSize = float2(pitch - _Gap, _Size.y) * 0.5;
                float here = floor(i.at.x / pitch);
                float lit = ceil(_Fill * _Cells - 0.001);

                float3 light = 0;
                float cover = 0;
                float haze = 0;
                // 옆 칸에서 번져 온 빛까지 더한다.
                for (int k = -2; k <= 2; k++)
                {
                    float cell = here + k;
                    float exists = step(0, cell) * step(cell + 0.5, _Cells);
                    float on = exists * step(cell + 0.5, lit);
                    float2 p = i.at - float2((cell + 0.5) * pitch, _Size.y * 0.5);
                    float d = Dist(p, halfSize);

                    // 빨강과 파랑이 양옆으로 살짝 어긋난다.
                    float3 ds = float3(Dist(p + float2(_Fringe, 0), halfSize), d, Dist(p - float2(_Fringe, 0), halfSize));
                    float3 body = 1 - smoothstep(-_Soft, _Soft * 0.4, ds);

                    float2 n = p / halfSize;
                    float core = saturate(1 - dot(n * n, float2(0.9, 0.6)));
                    float3 c = CellColor(cell, i.at.y / _Size.y);
                    float3 hot = lerp(c, 1, _Core * core) * (0.75 + 0.5 * core) * _Bright;

                    light += hot * body * lerp(_Empty * exists, 1, on) * _Opacity;
                    cover += body.g * lerp(_Empty * exists, 1, on) * _Opacity;
                    float glow = exp(-max(d, 0) / _GlowSize * 2) * on * (1 - body.g);
                    light += c * glow * _Glow * 0.5;
                    haze += glow;
                }

                float scan = 0.5 + 0.5 * cos(i.at.y / _ScanSize * 6.2831853);
                light *= (1 - _Scanline * scan) / (1 - _Scanline * 0.5); // 줄 때문에 어두워진 만큼 되돌린다
                float3 stripe = 0.5 + 0.5 * cos((i.at.x / 3 - float3(0, 1, 2) / 3) * 6.2831853);
                light *= 1 + _Phosphor * (stripe * 2 - 1);

                // 넓힌 사각형의 끝에서 빛이 잘리지 않게 0으로 줄인다.
                float2 out2 = max(max(-i.at, i.at - _Size.xy), 0) / (_GlowSize * 3);
                float edge = saturate(1 - max(out2.x, out2.y));
                light *= edge;

                float4 col = float4(light * i.c.rgb, saturate(cover + haze * _Shade * edge)) * i.c.a;
                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(i.w.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
