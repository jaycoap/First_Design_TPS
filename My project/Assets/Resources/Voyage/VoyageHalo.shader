// 행성 바깥으로 번지는 대기. 조금 큰 구의 뒷면만 그려서 행성 가장자리 밖에만 보인다. HLSL 안은 ASCII로만 쓴다.
Shader "TPS/Voyage Halo"
{
    Properties
    {
        _Color ("색", Color) = (0.4, 0.6, 1, 1)
        _Edge ("행성 가장자리에서의 기울기", Float) = 0.38
        _SunDir ("태양 방향", Vector) = (0.5, 0.4, -0.75, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull Front ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color, _SunDir; float _Edge;
            struct v2f { float4 pos : SV_POSITION; float3 nrm : TEXCOORD0; float3 wpos : TEXCOORD1; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.nrm = UnityObjectToWorldNormal(v.normal);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.nrm), V = normalize(_WorldSpaceCameraPos - i.wpos);
                float a = saturate(abs(dot(N, V)) / _Edge);
                float sun = saturate(dot(N, normalize(_SunDir.xyz)) + 0.35);
                return float4(_Color.rgb * a * a * a * (0.03 + 0.55 * sun * sun), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
