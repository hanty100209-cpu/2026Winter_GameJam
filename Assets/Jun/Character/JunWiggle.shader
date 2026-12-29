// WigglyPaint처럼 선이 꿈틀거리게 그린다. 그림 한 장이면 되고, SpriteRenderer와 UI Image에 모두 쓸 수 있다.
// 도트를 자르지 않고 그림 전체를 고무처럼 살짝 휜다. 그림 가장자리에는 빈 칸이 1도트쯤 있어야 잘리지 않는다.
Shader "Jun/Wiggle"
{
    Properties
    {
        [PerRendererData] _MainTex ("그림", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Wiggle)]
        _Amount ("흔들리는 폭 (도트)", Range(0,1)) = 0.25
        _Wave ("굽이 길이 (도트)", Range(3,40)) = 12
        _Speed ("초당 컷 수", Range(1,24)) = 7
        [IntRange] _Frames ("반복하는 컷 수", Range(2,8)) = 4

        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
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
            float4 _MainTex_TexelSize, _ClipRect, _Flip;
            fixed4 _Color, _RendererColor;
            float _Amount, _Wave, _Speed, _Frames;

            struct A { float4 p : POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; };

            V Vert(A i)
            {
                V o;
                i.p.xy *= _Flip.xy;
                o.w = i.p.xy;
                o.p = UnityObjectToClipPos(i.p);
                o.uv = i.uv;
                o.c = i.c * _Color * _RendererColor;
                return o;
            }

            // 도트 한 칸의 색. 투명한 칸의 색이 가장자리에 묻지 않게 알파를 곱해 둔다.
            float4 Dot(float2 cell)
            {
                float4 c = tex2Dlod(_MainTex, float4((cell + 0.5) * _MainTex_TexelSize.xy, 0, 0));
                c.rgb *= c.a;
                return c;
            }

            fixed4 Frag(V i) : SV_Target
            {
                float2 d = i.uv * _MainTex_TexelSize.zw;
                float2 edge = max(fwidth(d), 0.0001); // 화면 한 픽셀이 몇 도트인지

                // 컷마다 다른 모양으로 휜다.
                float cut = fmod(floor(_Time.y * _Speed), _Frames);
                float2 q = d * 6.2831853 / _Wave;
                float2 bend;
                bend.x = 0.6 * sin(q.y + cut * 2.4) + 0.4 * sin(q.y * 1.7 + q.x * 0.6 + cut * 4.1 + 1.3);
                bend.y = 0.6 * sin(q.x + cut * 2.9 + 0.8) + 0.4 * sin(q.x * 1.6 - q.y * 0.7 + cut * 3.7 + 2.6);
                d += bend * _Amount;

                // 도트 안은 또렷하게 두고, 경계만 화면 한 픽셀 폭으로 잇는다.
                d -= 0.5;
                float2 cell = floor(d);
                float2 f = saturate((d - cell - 0.5) / edge + 0.5);
                float4 col = lerp(lerp(Dot(cell), Dot(cell + float2(1, 0)), f.x),
                                  lerp(Dot(cell + float2(0, 1)), Dot(cell + 1), f.x), f.y);

                col *= float4(i.c.rgb * i.c.a, i.c.a);
                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(i.w, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
