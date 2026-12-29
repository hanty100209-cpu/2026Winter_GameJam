// 노드 창의 도트와 빛을 한꺼번에 그린다. 도트는 덮어 그리고, 빛은 뒤 화면에 더한다.
// UV의 z가 0이면 도트, 1이면 둥근 빛, 2이면 테두리를 따라 번지는 빛(w = 테두리 반지름)이다.
Shader "Jun/NodeGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("안 씀", 2D) = "white" {}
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
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            float4 _ClipRect;

            struct A { float4 p : POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float2 w : TEXCOORD1; };

            V Vert(A i)
            {
                V o;
                o.w = i.p.xy;
                o.p = UnityObjectToClipPos(i.p);
                o.uv = i.uv;
                o.c = i.c;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float4 col;
                if (i.uv.z < 0.5) col = float4(i.c.rgb * i.c.a, i.c.a);
                else
                {
                    float d = length(i.uv.xy);
                    float g;
                    if (i.uv.z < 1.5) g = saturate(1 - d);
                    else
                    {
                        float x = d - i.uv.w;
                        g = x > 0 ? saturate(1 - x / (1 - i.uv.w)) : saturate(1 + x / min(i.uv.w * 0.35, 1 - i.uv.w));
                    }
                    col = float4(i.c.rgb * (g * g * i.c.a), 0);
                }
                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(i.w, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
