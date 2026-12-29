// 창 전체를 덮어 뒤에 그려진 모든 것에 CRT 가로줄과 RGB 무늬를 넣는다. 줄 간격은 수분 게이지와 같다.
Shader "Jun/CrtScreen"
{
    Properties
    {
        [PerRendererData] _MainTex ("안 씀", 2D) = "white" {}
        _Scanline ("가로줄 세기", Range(0,1)) = 0.5
        _ScanSize ("가로줄 간격", Float) = 4
        _Phosphor ("세로 RGB 무늬 세기", Range(0,1)) = 0.15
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
        // 결과 = 뒤 화면 x 이 색 x 2
        Blend DstColor SrcColor

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Scanline, _ScanSize, _Phosphor;

            struct A { float4 p : POSITION; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 w : TEXCOORD0; };

            V Vert(A i)
            {
                V o;
                o.w = i.p.xy;
                o.p = UnityObjectToClipPos(i.p);
                o.c = i.c;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float scan = 0.5 + 0.5 * cos(i.w.y / _ScanSize * 6.2831853);
                float3 light = (1 - _Scanline * scan) / (1 - _Scanline * 0.5); // 줄 때문에 어두워진 만큼 되돌린다
                float3 stripe = 0.5 + 0.5 * cos((i.w.x / 3 - float3(0, 1, 2) / 3) * 6.2831853);
                light *= 1 + _Phosphor * (stripe * 2 - 1);
                return float4(lerp(1, light, i.c.a) * 0.5, 1);
            }
            ENDCG
        }
    }
}
