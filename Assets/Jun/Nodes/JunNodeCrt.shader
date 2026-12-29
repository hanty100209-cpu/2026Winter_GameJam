// 여러 색으로 된 도트 그림을 CRT 빛으로 그린다. 그림의 색이 그대로 번지고 빨강과 파랑이 살짝 어긋난다.
// 가로줄은 창 전체를 덮는 Jun/CrtScreen이 넣는다. 같은 오브젝트에 JunNodeCrt 컴포넌트가 있어야 한다.
Shader "Jun/NodeCrt"
{
    Properties
    {
        [PerRendererData] _MainTex ("그림", 2D) = "white" {}
        _Opacity ("불투명도", Range(0,1)) = 0.94
        _Bright ("밝기", Range(0,3)) = 1.45
        _Core ("하얗게 타는 정도", Range(0,1)) = 0.1
        _Glow ("번지는 빛 세기", Range(0,3)) = 1.1
        _GlowSize ("번지는 거리 (도트)", Range(0.5,3)) = 1.6
        _Fringe ("가장자리 색 번짐 (도트)", Range(0,1)) = 0.2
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
        ColorMask [_ColorMask]
        Blend One OneMinusSrcAlpha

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
            float4 _MainTex_TexelSize, _ClipRect;
            float _Opacity, _Bright, _Core, _Glow, _GlowSize, _Fringe;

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

            // 색에 알파를 곱한 값. 그림 밖은 빈 곳이다.
            float4 Take(float2 uv)
            {
                float2 inside = step(0, uv) * step(uv, 1);
                float4 c = tex2Dlod(_MainTex, float4(uv, 0, 0));
                return float4(c.rgb * c.a, c.a) * inside.x * inside.y;
            }

            float4 Frag(V i) : SV_Target
            {
                float2 texel = _MainTex_TexelSize.xy;
                float2 side = float2(_Fringe * texel.x, 0);
                float4 body = Take(i.uv);
                float3 split = float3(Take(i.uv + side).r, body.g, Take(i.uv - side).b);

                // 둘레 도트들의 색을 거리에 따라 모은다.
                float2 at = i.uv * _MainTex_TexelSize.zw;
                float2 cell = floor(at) + 0.5;
                float4 spread = 0;
                float total = 0.0001;
                [branch] if (_Glow > 0) for (int y = -2; y <= 2; y++) // 빛이 필요 없는 그림은 건너뛴다
                {
                    for (int x = -2; x <= 2; x++)
                    {
                        float2 near = cell + float2(x, y);
                        float2 gap = near - at;
                        float weight = exp(-dot(gap, gap) / (_GlowSize * _GlowSize)) * saturate(2.4 - length(gap));
                        spread += Take(near * texel) * weight;
                        total += weight;
                    }
                }
                spread /= total;

                float3 light = lerp(split, body.a, _Core * spread.a) * _Bright * _Opacity;
                light += spread.rgb * _Glow * (1 - body.a);
                float4 col = float4(light * i.c.rgb, saturate(body.a * _Opacity + spread.a * 0.5 * (1 - body.a))) * i.c.a;
                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(i.w, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
