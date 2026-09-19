using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

/// <summary>
/// 외계 행성 그림을 코드로 그린다 — 관제실 모니터 화면과 타이틀 화면 배경에 쓴다.
///
/// 서버실 모델의 원래 화면 그림은 도시 사진·비행 시뮬레이터 캡처라 행성 관제실 이야기와 맞지
/// 않는다. 에셋을 구하지 않고 직접 그리며, <b>시드 하나가 행성 하나</b>다 — 형태·색 조합·고리·위성·
/// 구도가 모두 시드에서 정해지므로 화면마다 시드를 달리 주면 전부 다른 행성이 된다.
///
/// 태양계 행성처럼 보이지 않게 한다: 파란 바다 + 초록 대륙 같은 지구형 조합은 쓰지 않고,
/// 형태도 수정 결정 행성 / 생물 발광 행성 / 거대 폭풍 행성 / 조석 고정(반쪽이 타오르는) 행성 중에서
/// 고른다. 색은 자홍·청록, 형광 연두·보라처럼 지구에서 볼 수 없는 짝으로 정한다.
///
/// ALPHAZIA-1(이야기 속 붕괴 직전 행성)은 따로 그린다 — 지각이 갈라져 틈으로 빛이 새고 UI가 붉다.
/// </summary>
public static class PlanetScreens
{
    private const int ScreenHeight = 384;   // 모니터는 화면에서 작게 보인다 — 이 정도면 충분하고 저장소도 가볍다

    private enum Style { Crystal, Biolume, Storm, Tidal, Shattered }

    /// <summary>행성 하나의 생김새(시드에서 전부 정해진다).</summary>
    private class Look
    {
        public Style style;
        public Color a, b, glow, atmo, ui;
        public bool alert;
        public bool ring;
        public Color ringColor;
        public float ringTilt, ringAngle;
        public readonly List<(Vector2 offset, float radius, Color color)> moons = new();
        public float radius = 0.33f;          // 화면 높이 대비
        public float centerX = 0.54f;         // 가로 비율
        public float centerY = 0.5f;
        public Vector3 axis;                  // 조석 고정·폭풍 눈의 방향
        public int seed;
        public bool broken;                   // 파괴된 모습(뜯겨 나간 자리 + 용암 균열 + 파편)
    }

    /// <summary>
    /// 타이틀 행성의 뜯겨 나간 자리 — 표면 지도 좌표(경도 0, 북위 약 26도) 쪽.
    /// MainMenu가 자전 시작 각도를 경도 0 기준으로 맞춰, 파괴 순간 이 자리가 보이는 쪽에 오게 한다.
    /// </summary>
    private static readonly Vector3 HoleDir = new Vector3(0f, Mathf.Sin(0.45f), Mathf.Cos(0.45f));

    /// <summary>파편·먼지가 조금 더 몰리는 쪽(화면 기준 왼쪽 위 — 빛을 받는 쪽).</summary>
    private static readonly Vector2 DebrisBias = new Vector2(-0.62f, 0.5f).normalized;

    /// <summary>타이틀 배경 한 벌(멀쩡한 것 / 파괴된 것) — 겹(뒤·행성 표면·앞)마다 텍스처가 따로 있다.</summary>
    public class TitleSet
    {
        public Texture2D space, spaceBroken;        // 우주 + 고리 뒷부분 + 대기 번짐
        public Texture2D front, frontBroken;        // 고리 앞부분 + 위성 (+ 파편) — 투명 배경
        public Texture2D surface, surfaceBroken;    // 행성 표면 지도(경위도 펼침)
        public Texture2D glow, glowBroken;          // 스스로 빛나는 부분(0.5배로 저장)
        public Vector2 center;                      // 그림 안 행성 중심(0~1)
        public float radius;                        // 그림 높이 대비 반지름
        public Color atmosphere;
    }

    private static readonly Color Lava = new Color(1f, 0.42f, 0.1f);
    private static readonly Color Core = new Color(1f, 0.85f, 0.45f);

    /// <summary>지구에서 볼 수 없는 색 짝(색상값 A, B, 발광).</summary>
    private static readonly (float a, float b, float glow)[] Palettes =
    {
        (0.83f, 0.47f, 0.52f),   // 자홍 / 청록 / 시안 빛
        (0.25f, 0.76f, 0.30f),   // 형광 연두 / 보라
        (0.98f, 0.52f, 0.55f),   // 진홍 / 청록
        (0.13f, 0.69f, 0.12f),   // 금색 / 남보라 / 호박 빛
        (0.93f, 0.40f, 0.45f),   // 장미 / 박하
        (0.07f, 0.79f, 0.08f),   // 주황 / 짙은 보라
        (0.58f, 0.10f, 0.12f),   // 전기 파랑 / 호박
        (0.72f, 0.16f, 0.95f),   // 제비꽃 / 황토 / 분홍 빛
    };

    // ---------- 공개 ----------

    /// <summary>관제실 모니터 화면 한 장(관측 UI 포함). 저장한 텍스처를 돌려준다.</summary>
    public static Texture2D WriteScreen(string folder, string name, int seed, bool alphazia, float aspect)
    {
        int h = ScreenHeight;
        int w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 128, 1024);
        var look = alphazia ? Alphazia(seed) : Random(seed);
        return Save(Render(w, h, look, overlay: true), folder, name, 512);
    }

    /// <summary>
    /// 타이틀 화면 배경 — 오른쪽에 큰 푸른 행성, 왼쪽은 메뉴가 놓이도록 비워 둔다.
    /// 행성이 자전하도록 겹을 나눠 그린다: 뒤(우주·고리 뒷부분) / 행성(표면 지도, 셰이더가 구에 감아 돌린다) /
    /// 앞(고리 앞부분·위성·파편). 멀쩡한 것과 파괴된 것을 <b>같은 시드·같은 구도</b>로 한 벌씩 만든다.
    /// </summary>
    public static TitleSet WriteTitleSet(string folder, int w, int h, int seed)
    {
        var look = TitleLook(seed);
        var set = new TitleSet
        {
            center = new Vector2(look.centerX, look.centerY),
            radius = look.radius,
            atmosphere = look.atmo,
        };

        for (int pass = 0; pass < 2; pass++)
        {
            look.broken = pass == 1;
            string tag = look.broken ? "_broken" : "";

            var space = Save(RenderTitleLayer(w, h, look, front: false), folder, "title_space" + tag, 2048);
            var front = Save(RenderTitleLayer(w, h, look, front: true), folder, "title_front" + tag, 2048, alpha: true);
            RenderSurface(1024, 512, look, out var albedo, out var glow);
            var surf = Save(albedo, folder, "title_surface" + tag, 1024, repeat: true);
            var glw = Save(glow, folder, "title_glow" + tag, 1024, repeat: true);

            if (look.broken) { set.spaceBroken = space; set.frontBroken = front; set.surfaceBroken = surf; set.glowBroken = glw; }
            else { set.space = space; set.front = front; set.surface = surf; set.glow = glw; }
        }
        return set;
    }

    /// <summary>타이틀 행성: 푸른 폭풍 행성 + 고리. 시드는 고리 기울기·위성·무늬에만 쓴다.</summary>
    private static Look TitleLook(int seed)
    {
        var look = Random(seed);
        look.style = Style.Storm;
        look.a = new Color(0.3f, 0.62f, 1f);        // 밝은 하늘빛 띠
        look.b = new Color(0.03f, 0.1f, 0.34f);     // 짙은 남색 띠
        look.glow = new Color(0.45f, 0.92f, 1f);    // 폭풍의 눈 — 청록 빛
        look.atmo = new Color(0.35f, 0.65f, 1f);
        look.ring = true;
        look.ringColor = new Color(0.62f, 0.82f, 1f);
        look.radius = 0.38f;
        look.centerX = 0.7f;
        look.centerY = 0.45f;
        for (int i = 0; i < look.moons.Count; i++)
            look.moons[i] = (look.moons[i].offset, look.moons[i].radius, new Color(0.35f, 0.4f, 0.5f));
        return look;
    }

    // ---------- 생김새 정하기 ----------

    private static Look Random(int seed)
    {
        var rng = new System.Random(seed * 7919 + 17);
        var look = new Look { seed = seed };

        var styles = new[] { Style.Crystal, Style.Biolume, Style.Storm, Style.Tidal };
        look.style = styles[Mathf.Abs(seed) % styles.Length];     // 이웃한 화면끼리 형태가 겹치지 않게 차례로

        var pal = Palettes[rng.Next(Palettes.Length)];
        float j() => (float)(rng.NextDouble() - 0.5) * 0.06f;    // 같은 팔레트라도 조금씩 다르게
        look.a = Color.HSVToRGB(Mathf.Repeat(pal.a + j(), 1f), 0.6f + 0.25f * (float)rng.NextDouble(), 0.7f);
        look.b = Color.HSVToRGB(Mathf.Repeat(pal.b + j(), 1f), 0.55f + 0.3f * (float)rng.NextDouble(), 0.38f);
        look.glow = Color.HSVToRGB(Mathf.Repeat(pal.glow + j(), 1f), 0.75f, 1f);
        look.atmo = Color.Lerp(look.glow, look.a, 0.4f);
        look.ui = new Color(0.35f, 0.85f, 1f);

        look.ring = rng.NextDouble() < 0.45;
        look.ringColor = Color.Lerp(look.a, Color.white, 0.35f);
        look.ringTilt = 0.18f + 0.22f * (float)rng.NextDouble();
        look.ringAngle = (float)(rng.NextDouble() - 0.5) * 0.9f;

        int moons = rng.Next(0, 3);
        for (int i = 0; i < moons; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = 1.55f + 0.8f * (float)rng.NextDouble();
            look.moons.Add((new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist,
                            0.07f + 0.08f * (float)rng.NextDouble(),
                            Color.Lerp(look.b, Color.gray, 0.5f)));
        }

        look.radius = 0.28f + 0.08f * (float)rng.NextDouble();
        look.centerX = 0.5f + 0.08f * (float)rng.NextDouble();
        look.centerY = 0.46f + 0.08f * (float)rng.NextDouble();
        look.axis = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, 0.6f).normalized;
        return look;
    }

    private static Look Alphazia(int seed)
    {
        return new Look
        {
            seed = seed,
            style = Style.Shattered,
            a = new Color(0.32f, 0.16f, 0.1f),
            b = new Color(0.08f, 0.05f, 0.05f),
            glow = new Color(1f, 0.45f, 0.1f),
            atmo = new Color(1f, 0.32f, 0.12f),
            ui = new Color(1f, 0.28f, 0.2f),
            alert = true,
            radius = 0.34f,
            axis = Vector3.forward,
        };
    }

    // ---------- 그리기 ----------

    private static readonly Vector3 Light = new Vector3(-0.6f, 0.45f, 0.66f).normalized;

    /// <summary>관제실 모니터 화면(행성 + 고리 + 위성 + 관측 UI)을 한 장으로 그린다.</summary>
    private static Texture2D Render(int w, int h, Look look, bool overlay)
    {
        float aspect = (float)w / h;
        var center = new Vector2(aspect * look.centerX, look.centerY);
        float R = look.radius;
        var cPx = center * h;

        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2((x + 0.5f) / h, (y + 0.5f) / h);
                Color col = Space(p, x, y, look.seed);
                Vector2 d = (p - center) / R;
                float r2 = d.sqrMagnitude;

                // 고리 — 뒤쪽 절반은 행성에 가려지고, 앞쪽 절반은 행성 위로 지나간다
                float ringA = Ring(d, look, out bool ringFront);
                if (ringA > 0f && !ringFront) col = Color.Lerp(col, look.ringColor * 0.85f, ringA);

                if (r2 < 1f)
                {
                    var n = new Vector3(d.x, d.y, Mathf.Sqrt(1f - r2));
                    float lit = Mathf.Max(0f, Vector3.Dot(n, Light));
                    Color surf = Surface(look, n, out Color selfGlow);
                    col = surf * (0.04f + 0.96f * lit) + selfGlow;
                    col += look.atmo * Mathf.Pow(1f - n.z, 3f) * (0.25f + 0.75f * lit);
                }
                else col += Halo(d, r2, look);

                if (ringA > 0f && ringFront) col = Color.Lerp(col, look.ringColor, ringA);
                if (Moon(d, look, out Color moon)) col = moon;

                if (overlay)
                {
                    col = Overlay(col, x, y, w, h, cPx, R * 1.2f * h, look.ui, look.alert, look.seed);
                    if ((y / 2) % 2 == 0) col *= 0.9f;   // 모니터 주사선
                }

                col.a = 1f;
                px[y * w + x] = col;
            }
        }
        return ToTexture(w, h, px);
    }

    /// <summary>
    /// 타이틀 배경의 한 겹. front=false면 뒤(우주·고리 뒷부분·대기 번짐, 불투명),
    /// front=true면 앞(고리 앞부분·위성·파편, 투명 배경). 행성 원판 자체는 셰이더가 그리므로 비워 둔다.
    /// </summary>
    private static Texture2D RenderTitleLayer(int w, int h, Look look, bool front)
    {
        float aspect = (float)w / h;
        var center = new Vector2(aspect * look.centerX, look.centerY);
        float R = look.radius;

        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2((x + 0.5f) / h, (y + 0.5f) / h);
                Vector2 d = (p - center) / R;
                float r2 = d.sqrMagnitude;
                float ringA = Ring(d, look, out bool ringFront);
                Color col;

                if (!front)
                {
                    col = Space(p, x, y, look.seed);
                    if (ringA > 0f && !ringFront) col = Color.Lerp(col, look.ringColor * 0.85f, ringA);
                    if (r2 >= 1f) col += Halo(d, r2, look);
                    // 행성 원판 자리 — 셰이더 행성이 덮지만 가장자리 한두 픽셀은 비쳐 보이므로
                    // 어두운 우주 대신 행성 테두리(대기)와 비슷한 색으로 채워 검은 테가 생기지 않게 한다.
                    else col = look.atmo * 0.45f;
                    col.a = 1f;
                }
                else
                {
                    col = Color.clear;
                    if (ringA > 0f && ringFront) col = new Color(look.ringColor.r, look.ringColor.g, look.ringColor.b, ringA);
                    if (look.broken && Debris(d, look, out Color rock)) col = rock;
                    if (Moon(d, look, out Color moon)) col = moon;
                }
                px[y * w + x] = col;
            }
        }
        return ToTexture(w, h, px);
    }

    /// <summary>
    /// 행성 표면 지도(경위도로 펼친 그림, 가로 = 경도 360도, 세로 = 위도 180도). 셰이더가 이걸 구에 감아 돌린다.
    /// 무늬는 구면 위 3D 잡음으로 계산하므로 극지방이 찌그러지지 않는다.
    /// </summary>
    private static void RenderSurface(int w, int h, Look look, out Texture2D albedo, out Texture2D glow)
    {
        var ap = new Color[w * h];
        var gp = new Color[w * h];
        var s2 = new Vector3(look.seed * 3.1f, look.seed * 1.3f, 7f);

        // 구멍 둘레를 재기 위한 접평면 축
        Vector3 e1 = Vector3.Cross(Vector3.up, HoleDir).normalized;
        Vector3 e2 = Vector3.Cross(HoleDir, e1);

        for (int y = 0; y < h; y++)
        {
            float lat = ((y + 0.5f) / h - 0.5f) * Mathf.PI;
            for (int x = 0; x < w; x++)
            {
                float lon = (x + 0.5f) / w * Mathf.PI * 2f - Mathf.PI;
                var n = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                Color surf = Surface(look, n, out Color selfGlow);

                if (look.broken)
                {
                    // 뜯겨 나간 자리까지의 상대 거리(1 미만이면 구멍 안). 둘레는 잡음으로 들쭉날쭉하다.
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(n, HoleDir), -1f, 1f));
                    float az = Mathf.Atan2(Vector3.Dot(n, e2), Vector3.Dot(n, e1));
                    float jag = Fbm(new Vector3(Mathf.Cos(az) * 2.2f, Mathf.Sin(az) * 2.2f, look.seed * 0.7f), 4);
                    float holeD = ang / (0.5f * (0.7f + 0.65f * jag));

                    if (holeD < 1f)
                    {
                        // 녹은 핵이 드러난다 — 가운데일수록 뜨겁고 밝다
                        float k = 1f - holeD;
                        float churn = 0.65f + 0.55f * Fbm(n * 9f + s2, 4);
                        surf = new Color(0.02f, 0.01f, 0.01f);
                        selfGlow = Color.Lerp(Lava * 0.45f, Core * 1.35f, Mathf.Pow(k, 0.7f)) * churn;
                        selfGlow += Lava * Mathf.Pow(Mathf.InverseLerp(0.8f, 1f, holeD), 2f) * 0.8f;   // 찢긴 가장자리
                    }
                    else
                    {
                        // 그을린 표면 + 용암 균열 — 구멍에 가까울수록 굵고 밝다
                        surf *= 0.7f;
                        float crack = Mathf.Pow(1f - Mathf.Abs(Fbm(n * 3.2f + s2, 5) * 2f - 1f), 12f);
                        float near = Mathf.Exp(-(holeD - 1f) * 1.5f);
                        selfGlow += Lava * crack * (0.7f + 1.6f * near);
                        selfGlow += Lava * Mathf.Exp(-(holeD - 1f) * 9f) * 0.9f;   // 구멍 둘레가 달아올랐다
                    }
                }

                surf.a = 1f;
                ap[y * w + x] = surf;
                var g = selfGlow * 0.5f;   // 밝기 2까지 담으려고 절반으로 저장한다(셰이더가 2배)
                g.a = 1f;
                gp[y * w + x] = g;
            }
        }
        albedo = ToTexture(w, h, ap);
        glow = ToTexture(w, h, gp);
    }

    private static Texture2D ToTexture(int w, int h, Color[] px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    /// <summary>고리의 불투명도(0이면 고리 밖). front는 행성 앞을 지나는 절반인지.</summary>
    private static float Ring(Vector2 d, Look look, out bool front)
    {
        front = false;
        if (!look.ring) return 0f;
        float cosA = Mathf.Cos(look.ringAngle), sinA = Mathf.Sin(look.ringAngle);
        float u = d.x * cosA + d.y * sinA;
        float v = -d.x * sinA + d.y * cosA;
        float q = Mathf.Sqrt(u * u + (v / look.ringTilt) * (v / look.ringTilt));
        if (q <= 1.3f || q >= 2.25f) return 0f;

        float edge = Mathf.Min(Mathf.InverseLerp(1.3f, 1.4f, q), Mathf.InverseLerp(2.25f, 2.1f, q));
        float bands = 0.45f + 0.55f * Mathf.PerlinNoise(q * 14f, look.seed * 0.13f);
        float a = edge * bands * 0.8f;
        front = v < 0f;

        if (look.broken)
        {
            // 파괴된 고리 — 군데군데 끊겨 나갔다
            float rAng = Mathf.Atan2(v / look.ringTilt, u);
            float keep = Mathf.PerlinNoise(rAng * 2.2f + look.seed, q * 2.5f);
            a *= Mathf.SmoothStep(0.4f, 0.58f, keep);
        }
        return a;
    }

    /// <summary>행성 바깥으로 번지는 대기 빛.</summary>
    private static Color Halo(Vector2 d, float r2, Look look)
    {
        float out1 = Mathf.Sqrt(r2) - 1f;
        float side = Mathf.Max(0f, Vector2.Dot(d.normalized, new Vector2(Light.x, Light.y)));
        return look.atmo * Mathf.Exp(-out1 * 14f) * (0.15f + 0.45f * side);
    }

    private static bool Moon(Vector2 d, Look look, out Color col)
    {
        col = Color.clear;
        foreach (var m in look.moons)
        {
            Vector2 md = (d - m.offset) / m.radius;
            float m2 = md.sqrMagnitude;
            if (m2 >= 1f) continue;
            var mn = new Vector3(md.x, md.y, Mathf.Sqrt(1f - m2));
            float ml = Mathf.Max(0f, Vector3.Dot(mn, Light));
            float crater = 0.8f + 0.2f * Fbm(mn * 6f + Vector3.one * look.seed, 3);
            col = m.color * crater * (0.05f + 0.95f * ml);
            col.a = 1f;
            return true;
        }
        return false;
    }

    /// <summary>행성 표면 색. selfGlow는 조명과 무관하게 빛나는 부분(밤 쪽에서도 보인다).</summary>
    private static Color Surface(Look look, Vector3 n, out Color selfGlow)
    {
        selfGlow = Color.black;
        var s = new Vector3(look.seed * 1.7f, look.seed * 0.9f, look.seed * 2.3f);

        switch (look.style)
        {
            case Style.Crystal:
            {
                // 결정 면 — 칸마다 색이 다르고, 면과 면 사이 모서리가 빛난다
                Cells(n * 3.2f + s, out float f1, out float f2, out float id);
                Color c = Color.Lerp(look.b, look.a, id) * (0.75f + 0.35f * id);
                float edge = 1f - Mathf.SmoothStep(0f, 0.07f, f2 - f1);
                selfGlow = look.glow * edge * 0.8f;
                return c;
            }
            case Style.Biolume:
            {
                // 어두운 표면에 빛나는 혈관 같은 무늬 — 밤 쪽에서 더 또렷하다
                Color c = Color.Lerp(look.b * 0.5f, look.a * 0.45f, Fbm(n * 2.5f + s, 4));
                float vein = Mathf.Pow(1f - Mathf.Abs(Fbm(n * 5f + s, 5) * 2f - 1f), 16f);
                float spots = Mathf.Pow(Fbm(n * 11f + s + Vector3.one * 3f, 3), 6f) * 3f;
                selfGlow = look.glow * (vein * 1.3f + spots * 0.4f);
                return c;
            }
            case Style.Storm:
            {
                // 거대한 소용돌이가 띠를 비튼다
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(n, look.axis), -1f, 1f));
                float twist = 260f * Mathf.Exp(-ang * ang * 9f);
                Vector3 m = Quaternion.AngleAxis(twist, look.axis) * n;
                float band = m.y * 6f + (Fbm(m * 3f + s, 4) - 0.5f) * 2.2f;
                float t = 0.5f + 0.5f * Mathf.Sin(band * Mathf.PI);
                Color c = Color.Lerp(look.b, look.a, t);
                if (ang < 0.09f) selfGlow = look.glow * (1f - ang / 0.09f) * 0.6f;   // 폭풍의 눈
                return c;
            }
            case Style.Tidal:
            {
                // 한쪽은 얼어붙고 한쪽은 타오른다 — 경계가 선명하다
                float side = Vector3.Dot(n, look.axis);
                float hot = Mathf.SmoothStep(-0.05f, 0.2f, side);
                Color cold = Color.Lerp(look.a, Color.white, 0.25f) * (0.7f + 0.3f * Fbm(n * 4f + s, 4));
                Color crust = look.b * 0.6f;
                float crack = Mathf.Pow(1f - Mathf.Abs(Fbm(n * 4.5f + s, 5) * 2f - 1f), 10f);
                selfGlow = look.glow * crack * hot * 1.5f;
                return Color.Lerp(cold, crust, hot);
            }
            default: // Shattered — ALPHAZIA-1
            {
                float f = Fbm(n * 2.8f + s, 5);
                Color crust = Color.Lerp(look.b, look.a, f);
                float ridge = 1f - Mathf.Abs(Fbm(n * 4.2f + s + Vector3.one * 5f, 5) * 2f - 1f);
                selfGlow = look.glow * Mathf.Pow(ridge, 14f) * 1.6f;
                return crust;
            }
        }
    }

    /// <summary>
    /// 행성 주변에 떠 있는 파편. 격자 칸마다 돌 하나를 둘지 말지를 정한다 — 행성 가장자리 바로 바깥에 가장
    /// 촘촘하고, 멀어질수록 빠르게 드물어진다(행성 반지름의 2배 밖에는 없다). 빛 받는 쪽(왼쪽 위)에 조금 더 몰린다.
    /// 행성 원판 앞에도 드문드문 떠 있어 앞뒤 깊이가 생긴다. 행성을 향한 면은 달아올라 빛난다.
    /// </summary>
    private static bool Debris(Vector2 d, Look look, out Color rock)
    {
        const float cell = 0.07f, reach = 2f;
        rock = Color.clear;
        int bx = Mathf.FloorToInt(d.x / cell), by = Mathf.FloorToInt(d.y / cell);

        for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int ix = bx + ox, iy = by + oy;
                float h1 = Hash(ix, iy, look.seed + 11), h2 = Hash(iy, ix, look.seed + 23);
                float h3 = Hash(ix * 7, iy * 3, look.seed + 5), h4 = Hash(ix * 3, iy * 11, look.seed + 9);
                var ctr = new Vector2((ix + h1) * cell, (iy + h2) * cell);

                float r = ctr.magnitude;
                if (r > reach) continue;
                float bias = 0.5f + 0.5f * Vector2.Dot(ctr / (r + 1e-4f), DebrisBias);
                float density = r < 1.04f
                    ? 0.06f                                              // 원판 앞 — 드문드문
                    : Mathf.Exp(-(r - 1.04f) * 3.2f) * (0.45f + 0.55f * bias);
                if (h3 > density * 0.8f) continue;

                float close = Mathf.Clamp01(1f - (r - 1f) / (reach - 1f));
                float size = cell * (0.12f + 0.4f * h4 * h4) * (0.6f + 0.5f * close);
                Vector2 pd = (d - ctr) / size;
                float ang = Mathf.Atan2(pd.y, pd.x);
                float edge = 0.7f + 0.4f * Noise(new Vector3(Mathf.Cos(ang) * 1.6f + ix, Mathf.Sin(ang) * 1.6f + iy, look.seed));
                float m = pd.magnitude / edge;
                if (m >= 1f) continue;

                var n = new Vector3(pd.x, pd.y, Mathf.Sqrt(1f - m * m) * edge).normalized;
                float lit = Mathf.Max(0f, Vector3.Dot(n, Light));
                rock = Color.Lerp(look.b, look.a, h1) * 0.5f * (0.08f + 0.92f * lit);
                float hot = Mathf.Max(0f, Vector2.Dot(-ctr.normalized, pd.normalized)) * m * m;
                rock += Lava * hot * 1.1f * close;
                rock.a = 1f;
                return true;
            }
        return false;
    }

    /// <summary>우주 배경 — 짙은 남색 + 옅은 성운 + 별.</summary>
    private static Color Space(Vector2 p, int x, int y, int seed)
    {
        Color c = Color.Lerp(new Color(0.005f, 0.008f, 0.025f), new Color(0.02f, 0.02f, 0.06f), p.y);
        float neb = Fbm(new Vector3(p.x * 3f, p.y * 3f, seed * 0.37f), 4);
        c += new Color(0.12f, 0.05f, 0.2f) * Mathf.Clamp01((neb - 0.5f) * 2.5f) * 0.5f;

        float hs = Hash(x, y, seed);
        if (hs > 0.9982f) c += Color.white * Mathf.InverseLerp(0.9982f, 1f, hs) * 1.2f;
        return c;
    }

    /// <summary>관측 UI — 점선 조준 링, 사방 눈금, 모서리 꺾쇠, 왼쪽 수치 막대. 경보면 테두리가 붉다.</summary>
    private static Color Overlay(Color col, int x, int y, int w, int h, Vector2 c, float ringR,
                                 Color ui, bool alert, int seed)
    {
        float s = h / 640f;   // 해상도에 맞춰 선 굵기·크기를 줄인다
        float dx = x - c.x, dy = y - c.y;
        float dist = Mathf.Sqrt(dx * dx + dy * dy);

        if (Mathf.Abs(dist - ringR) < 1.3f)
        {
            float ang = Mathf.Atan2(dy, dx);
            if (((int)((ang + Mathf.PI) / (Mathf.PI / 36f))) % 2 == 0) col = Color.Lerp(col, ui, 0.75f);
        }
        float tick0 = ringR + 6f * s, tick1 = ringR + 24f * s;
        if ((Mathf.Abs(dx) < 1.2f || Mathf.Abs(dy) < 1.2f) && dist > tick0 && dist < tick1)
            col = Color.Lerp(col, ui, 0.8f);

        int m = Mathf.RoundToInt(14 * s), len = Mathf.RoundToInt(46 * s), th = Mathf.Max(2, Mathf.RoundToInt(3 * s));
        for (int cx = 0; cx < 2; cx++)
            for (int cy = 0; cy < 2; cy++)
            {
                int ex = cx == 0 ? x - m : (w - 1 - m) - x;
                int ey = cy == 0 ? y - m : (h - 1 - m) - y;
                if (ex < 0 || ey < 0) continue;
                if ((ex < th && ey < len) || (ey < th && ex < len)) col = Color.Lerp(col, ui, 0.9f);
            }

        // 에테르 수치처럼 보이는 계기. 경보 화면은 거의 바닥이다.
        int bx = Mathf.RoundToInt(30 * s), bw = Mathf.RoundToInt(16 * s), gap = Mathf.RoundToInt(8 * s);
        int baseY = Mathf.RoundToInt(60 * s), span = Mathf.RoundToInt(h * 0.3f);
        for (int i = 0; i < 6; i++)
        {
            int x0 = bx + i * (bw + gap);
            if (x < x0 || x >= x0 + bw || y < baseY) continue;
            float level = alert ? 0.08f + 0.06f * Hash(i, 3, seed) : 0.35f + 0.55f * Hash(i, 7, seed);
            int top = baseY + Mathf.RoundToInt(level * span);
            if (y < top) col = Color.Lerp(col, ui, 0.7f);
        }

        int border = Mathf.Max(3, Mathf.RoundToInt(5 * s));
        if (alert && (x < border || y < border || x >= w - border || y >= h - border)) col = Color.Lerp(col, ui, 0.85f);
        return col;
    }

    /// <param name="alpha">투명 배경을 쓰는 겹(앞 레이어)</param>
    /// <param name="repeat">표면 지도 — 경도 360도가 이어지도록 가로로 반복(이음매가 안 보이게)</param>
    private static Texture2D Save(Texture2D tex, string folder, string name, int maxSize,
                                  bool alpha = false, bool repeat = false)
    {
        string path = $"{folder}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(path) is TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            if (repeat)
            {
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.mipmapEnabled = false;
            }
            ti.alphaIsTransparency = alpha;
            // 2의 거듭제곱으로 늘리지 않는다 — 1600×900이 2048×1024로 늘면 가로세로 비율이 바뀌어,
            // 따로 그리는 행성(셰이더)과 배경 속 행성 자리가 어긋나 둘레에 어두운 테가 생긴다.
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = maxSize;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- 잡음 ----------

    private static float Hash(int x, int y, int z)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }
    }

    private static float Noise(Vector3 p)
    {
        int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
        float xf = p.x - xi, yf = p.y - yi, zf = p.z - zi;
        float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf), t = zf * zf * (3f - 2f * zf);

        float Layer(int dz)
        {
            float a = Mathf.Lerp(Hash(xi, yi, zi + dz), Hash(xi + 1, yi, zi + dz), u);
            float b = Mathf.Lerp(Hash(xi, yi + 1, zi + dz), Hash(xi + 1, yi + 1, zi + dz), u);
            return Mathf.Lerp(a, b, v);
        }
        return Mathf.Lerp(Layer(0), Layer(1), t);
    }

    private static float Fbm(Vector3 p, int octaves)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Noise(p);
            norm += amp;
            p = p * 2.03f + new Vector3(17.1f, 9.2f, 3.7f);
            amp *= 0.5f;
        }
        return sum / norm;
    }

    /// <summary>3D 세포 잡음 — 가장 가까운/두 번째로 가까운 점까지의 거리와, 가장 가까운 칸의 고유값.</summary>
    private static void Cells(Vector3 p, out float f1, out float f2, out float id)
    {
        int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
        f1 = f2 = float.MaxValue;
        id = 0f;
        for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = xi + dx, cy = yi + dy, cz = zi + dz;
                    var pt = new Vector3(cx + Hash(cx, cy, cz), cy + Hash(cy, cz, cx), cz + Hash(cz, cx, cy));
                    float dd = (pt - p).sqrMagnitude;
                    if (dd < f1) { f2 = f1; f1 = dd; id = Hash(cx * 3, cy * 5, cz * 7); }
                    else if (dd < f2) f2 = dd;
                }
        f1 = Mathf.Sqrt(f1);
        f2 = Mathf.Sqrt(f2);
    }
}
