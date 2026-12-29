// 동그란 구멍만 남기고 화면을 검게 덮는다. 구멍의 자리와 크기는 JunDayTransition이 화면 픽셀로 넣는다.
Shader "Jun/Iris"
{
    Properties
    {
        [PerRendererData] _MainTex ("안 씀", 2D) = "white" {}
        _Center ("가운데 (픽셀)", Vector) = (0,0,0,0)
        _Radius ("반지름 (픽셀)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Center;
            float _Radius;

            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };

            V Vert(A i)
            {
                V o;
                o.p = UnityObjectToClipPos(i.p);
                o.c = i.c;
                o.uv = i.uv; // 화면 전체를 덮으므로 UV가 곧 화면 위치다
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float away = distance(i.uv * _ScreenParams.xy, _Center.xy);
                float hole = _Radius <= 0 ? 0 : saturate(_Radius - away + 0.5);
                return float4(i.c.rgb, i.c.a * (1 - hole));
            }
            ENDCG
        }
    }
}
