// KTH_FrostPattern이 만든 무늬로 화면 가장자리에 성에를 그린다. 화면 UI로 그리므로 장면과 같이 포스트프로세싱을 받는다.
Shader "KTH/Frost"
{
    Properties
    {
        [HideInInspector] _MainTex ("Pattern (R 어는 차례, G 밝기)", 2D) = "black" {}
        _Color ("Color", Color) = (0.78, 0.9, 1, 1)
        _Reach ("Reach", Range(0, 1)) = 0
        _Softness ("Softness", Range(0.01, 1)) = 0.12
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Reach, _Softness;

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 pattern = tex2D(_MainTex, input.uv).rg;
                float frozen = saturate((_Reach - pattern.r) / _Softness);
                return half4(_Color.rgb, _Color.a * frozen * pattern.g);
            }
            ENDCG
        }
    }
}
