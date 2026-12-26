// 더해지는 빛 — 별빛 줄기, 엔진 불꽃, 신호선. uv 가운데가 밝고 가장자리로 갈수록 스러진다. HLSL 안은 ASCII로만 쓴다.
Shader "TPS/Voyage Glow"
{
    Properties { _Color ("색", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv * 2.0 - 1.0;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float f = saturate(1.0 - length(i.uv));
                return float4(i.color.rgb * i.color.a * f * f, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
