// 아이콘과 글자를 수분 게이지와 같은 CRT 빛으로 그린다. 알파 모양만 쓰고, 색은 Image나 Text의 Color를 따른다.
// 같은 오브젝트에 JunCrtLight 컴포넌트가 있어야 한다.
Shader "Jun/CrtLight"
{
    Properties
    {
        [PerRendererData] _MainTex ("그림 (알파만 사용)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Light)]
        _Opacity ("불투명도", Range(0,1)) = 0.98
        _Bright ("밝기", Range(0,3)) = 1.7
        _Core ("가운데 하얗게 타는 정도", Range(0,1)) = 0.15
        _Glow ("번지는 빛 세기", Range(0,2)) = 0.8
        _GlowSize ("번지는 거리", Range(1,30)) = 13
        _Shade ("번진 빛이 배경을 덮는 정도", Range(0,2)) = 2.0

        [Header(CRT)]
        _Scanline ("가로줄 세기", Range(0,1)) = 0.5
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
        // 그림은 반투명하게 덮고, 번지는 빛은 뒤 화면에 더한다.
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
            float4 _ClipRect, _MainTex_TexelSize;
            float _Opacity, _Bright, _Core, _Glow, _GlowSize, _Shade, _Scanline, _ScanSize, _Phosphor, _Fringe;

            struct A
            {
                float4 p : POSITION;
                float4 c : COLOR;
                float4 uv : TEXCOORD0;    // xy: UV, zw: 이 꼭짓점이 있는 쪽(-1 또는 1)
                float4 rect : TEXCOORD1;  // 이 글자(그림)의 UV 범위
                float4 axis : TEXCOORD2;  // 오른쪽, 위쪽으로 1만큼 갈 때 UV 변화
            };
            struct V
            {
                float4 p : SV_POSITION;
                fixed4 c : COLOR;
                float2 uv : TEXCOORD0;
                float4 w : TEXCOORD1;
                nointerpolation float4 rect : TEXCOORD2;
                nointerpolation float4 axis : TEXCOORD3;
            };

            V Vert(A i)
            {
                V o;
                // 빛이 번질 자리만큼 사각형을 사방으로 넓힌다.
                float2 grow = i.uv.zw * (_GlowSize + 2);
                i.p.xy += grow;
                o.w = i.p;
                o.p = UnityObjectToClipPos(i.p);
                o.uv = i.uv.xy + grow.x * i.axis.xy + grow.y * i.axis.zw;
                o.rect = i.rect;
                o.axis = i.axis;
                o.c = i.c * _Color;
                return o;
            }

            // move만큼 옆의 모양. 옆 글자가 섞이지 않게 범위 밖은 빈 곳으로 친다.
            float Shape(V i, float2 move, float lod)
            {
                float2 uv = i.uv + move.x * i.axis.xy + move.y * i.axis.zw;
                float2 inside = step(i.rect.xy, uv) * step(uv, i.rect.zw);
                return tex2Dlod(_MainTex, float4(uv, 0, lod)).a * inside.x * inside.y;
            }

            fixed4 Frag(V i) : SV_Target
            {
                // 빨강과 파랑이 양옆으로 살짝 어긋난다.
                float lod = max(0, log2(max(length(i.axis.xy * _MainTex_TexelSize.zw), 0.001)));
                float3 body = float3(Shape(i, float2(_Fringe, 0), lod), Shape(i, 0, lod), Shape(i, float2(-_Fringe, 0), lod));

                // 둘레 세 겹을 훑어 번지는 빛을 모은다.
                float spread = 0;
                for (int k = 0; k < 36; k++)
                {
                    float ring = floor(k / 12.0) + 1;
                    float angle = (k + ring * 0.33) * 0.5235988;
                    float2 dir = float2(cos(angle), sin(angle));
                    spread += Shape(i, dir * _GlowSize * ring / 3, lod + 1.5) * (4 - ring);
                }
                spread /= 72;

                float3 c = i.c.rgb;
                float core = body.g * smoothstep(0.35, 1, spread);
                float3 light = lerp(c, 1, _Core * core) * (0.85 + 0.4 * core) * _Bright * body * _Opacity;
                light += c * spread * _Glow * (1 - body.g);

                float scan = 0.5 + 0.5 * cos(i.w.y / _ScanSize * 6.2831853);
                light *= (1 - _Scanline * scan) / (1 - _Scanline * 0.5); // 줄 때문에 어두워진 만큼 되돌린다
                float3 stripe = 0.5 + 0.5 * cos((i.w.x / 3 - float3(0, 1, 2) / 3) * 6.2831853);
                light *= 1 + _Phosphor * (stripe * 2 - 1);

                float4 col = float4(light, saturate(body.g * _Opacity + spread * _Shade * (1 - body.g))) * i.c.a;
                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(i.w.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
