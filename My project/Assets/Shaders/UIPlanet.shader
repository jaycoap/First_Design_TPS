// 타이틀 화면의 자전하는 행성(UI RawImage용).
// 사각형 안에 구를 그리고, 표면 지도(경위도 펼친 그림)를 경도 방향으로 돌려 붙인다.
// _MainTex = 표면 색, _GlowTex = 스스로 빛나는 부분(밤 쪽에서도 보인다, 0.5배로 저장돼 있다).
// 자전 각도(_Spin)는 스크립트가 매 프레임 넣는다 — 파괴 순간에 구멍이 보이는 쪽에 오도록 맞추기 위해서다.
Shader "ChronoBreak/UIPlanet"
{
    Properties
    {
        [PerRendererData] _MainTex ("Surface", 2D) = "white" {}
        _GlowTex ("Glow", 2D) = "black" {}
        _Atmo ("Atmosphere", Color) = (0.35, 0.65, 1, 1)
        _LightDir ("Light Direction", Vector) = (-0.6, 0.45, 0.66, 0)
        _Spin ("Spin (rad)", Float) = 0
        _Tilt ("Axial Tilt (rad)", Float) = 0.3

        // UI 마스크와 함께 쓸 수 있게 기본 UI 셰이더와 같은 스텐실 속성을 둔다
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            sampler2D _GlowTex;
            float4 _Atmo;
            float4 _LightDir;
            float _Spin;
            float _Tilt;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 d = i.uv * 2 - 1;
                float r2 = dot(d, d);
                float edge = saturate((1 - r2) / (fwidth(r2) * 1.5 + 1e-5));   // 가장자리 계단 없애기
                if (edge <= 0) return fixed4(0, 0, 0, 0);

                float3 n = float3(d, sqrt(saturate(1 - r2)));

                // 자전축을 기울인 좌표에서 경위도를 구한다
                float s = sin(_Tilt), c = cos(_Tilt);
                float3 m = float3(c * n.x - s * n.y, s * n.x + c * n.y, n.z);
                float lon = atan2(m.x, m.z) - _Spin;
                float lat = asin(clamp(m.y, -1, 1));
                float2 suv = float2(frac(lon / (2 * UNITY_PI) + 0.5), lat / UNITY_PI + 0.5);

                // 경도 이음매에서 밉맵이 튀지 않게 항상 가장 선명한 단계로 읽는다
                float3 albedo = tex2Dlod(_MainTex, float4(suv, 0, 0)).rgb;
                float3 glow = tex2Dlod(_GlowTex, float4(suv, 0, 0)).rgb * 2;

                float lit = saturate(dot(n, normalize(_LightDir.xyz)));
                float3 col = albedo * (0.04 + 0.96 * lit) + glow;
                col += _Atmo.rgb * pow(1 - n.z, 3) * (0.25 + 0.75 * lit);   // 가장자리 대기
                return fixed4(col, edge * i.color.a);
            }
            ENDCG
        }
    }
}
