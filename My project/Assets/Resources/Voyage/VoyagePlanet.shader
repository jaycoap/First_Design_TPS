// 항해 장면의 행성. 이음매 없는 지표 그림을 세 방향에서 입히고(극점이 뭉치지 않는다), 갈라진 틈·구름·대기를 얹는다.
// _Heal을 0에서 1로 올리면 정화된 물결이 행성을 훑고 지나가며 틈의 빛이 사라지고 지표가 되살아난다.
// HLSL 블록 안은 전부 ASCII로만 쓴다.
Shader "TPS/Voyage Planet"
{
    Properties
    {
        _Surf ("지표", 2D) = "gray" {}
        _Healed ("되살아난 지표", 2D) = "gray" {}
        _Tile ("지표 반복", Float) = 0.9
        _Tint ("지표 색", Color) = (1, 1, 1, 1)
        _CrackColor ("틈의 빛", Color) = (0.6, 0.2, 1, 1)
        _Crack ("틈 세기", Range(0, 4)) = 1.5
        _CloudColor ("구름", Color) = (0.8, 0.85, 0.9, 1)
        _Clouds ("구름 양", Range(0, 1)) = 0.3
        _AtmoColor ("대기", Color) = (0.4, 0.6, 1, 1)
        _WaveColor ("정화의 물결", Color) = (0.4, 1, 0.6, 1)
        _Heal ("정화", Range(0, 1)) = 0
        _SunDir ("태양 방향", Vector) = (0.5, 0.4, -0.75, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Surf, _Healed;
            float4 _Tint, _CrackColor, _CloudColor, _AtmoColor, _WaveColor, _SunDir;
            float _Tile, _Crack, _Clouds, _Heal;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 sp : TEXCOORD0; float3 nrm : TEXCOORD1; float3 wpos : TEXCOORD2; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.sp = v.normal;
                o.nrm = UnityObjectToWorldNormal(v.normal);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float vnoise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(hash13(i), hash13(i + float3(1,0,0)), hash13(i + float3(0,1,0)), hash13(i + float3(1,1,0)));
                float4 b = float4(hash13(i + float3(0,0,1)), hash13(i + float3(1,0,1)), hash13(i + float3(0,1,1)), hash13(i + float3(1,1,1)));
                float4 m = lerp(a, b, f.z);
                float2 n = lerp(m.xz, m.yw, f.x);
                return lerp(n.x, n.y, f.y);
            }
            float fbm(float3 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 6; k++) { s += a * vnoise(p); p = p * 2.07 + 1.3; a *= 0.5; }
                return s;
            }
            float3 tri(sampler2D t, float3 p, float3 w)
            {
                return tex2D(t, p.zy).rgb * w.x + tex2D(t, p.xz).rgb * w.y + tex2D(t, p.xy).rgb * w.z;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.nrm), V = normalize(_WorldSpaceCameraPos - i.wpos), L = normalize(_SunDir.xyz);
                float3 sp = normalize(i.sp);
                float3 w = pow(abs(sp), 6.0); w /= w.x + w.y + w.z;

                // two scales blended by noise so that the tile never reads as a grid
                float broad = fbm(sp * 2.6 + 4.1);
                float mixer = smoothstep(0.38, 0.6, broad);
                float3 p1 = sp * _Tile, p2 = sp.yzx * _Tile * 1.7 + 0.37;
                float3 sick = lerp(tri(_Surf, p1, w), tri(_Surf, p2, w.yzx), mixer) * _Tint.rgb;
                float3 good = lerp(tri(_Healed, p1, w), tri(_Healed, p2, w.yzx), mixer);

                float front = _Heal * 2.7 - 1.35 - dot(sp, normalize(float3(0.35, -0.45, -0.8))) + (broad - 0.5) * 0.6;
                float heal = smoothstep(-0.05, 0.12, front);
                float wave = exp(-front * front * 700.0) * step(0.001, _Heal) * step(_Heal, 0.999);
                float3 surf = lerp(sick, good, heal);
                surf *= 0.6 + 0.8 * broad;

                float cl = fbm(sp * float3(3.2, 5.5, 3.2) + float3(_Time.y * 0.006, 0, 0) + 17.0);
                float amount = lerp(_Clouds * 0.5, _Clouds, heal);
                float cloud = smoothstep(0.72 - amount * 0.45, 0.86 - amount * 0.25, cl);
                surf = lerp(surf, _CloudColor.rgb * 0.75, cloud * 0.85);

                float ridge = 1.0 - abs(fbm(sp * 3.3 - 5.2) * 2.0 - 1.0);
                float vein = smoothstep(0.945, 1.0, ridge) * smoothstep(0.40, 0.58, fbm(sp * 1.7 + 9.0));
                vein *= (1.0 - heal) * (1.0 - cloud * 0.7);

                // relief: tilt the light by the brightness slope of the ground
                float ndl = dot(N, L);
                float day = smoothstep(-0.06, 0.45, ndl);
                float3 col = surf * (0.018 + day * 1.05);
                col += _CrackColor.rgb * vein * _Crack * (0.5 + 0.5 * (1.0 - day));
                col += _WaveColor.rgb * wave * 1.1;

                float rim = pow(1.0 - saturate(dot(N, V)), 4.0);
                col += _AtmoColor.rgb * rim * (0.08 + 0.95 * saturate(ndl + 0.3));
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
