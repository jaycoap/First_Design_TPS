using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 디지털 계기판(16분할 세그먼트 표시기) 글자. 글꼴 없이 끝이 뾰족한 막대를 직접 그려 조립한다.
/// 한 칸은 3×3 격자점(좌·중·우 / 아래·가운데·위)을 잇는 막대 16개로 이루어지고,
/// 글자마다 켜는 막대가 정해져 있다. 켜지지 않은 막대는 <see cref="offAlpha"/>로 흐리게 남겨
/// 실제 표시기처럼 보이게 한다.
///
/// 그리기는 같은 오브젝트의 <see cref="Image"/>에 얹는 메시 효과로 한다 — Image가 재질·텍스처·다시 그리기를
/// 맡고, 이 컴포넌트는 그 사각형을 막대 모양 메시로 바꿔치기만 한다(<see cref="UIGradient"/>와 같은 방식).
/// </summary>
[RequireComponent(typeof(Image))]
public class SegmentText : BaseMeshEffect
{
    [SerializeField] private string text = "";
    [Tooltip("글자 한 칸 크기(px)")]
    public Vector2 cell = new Vector2(78f, 120f);
    [Tooltip("글자 사이 간격(px)")]
    public float spacing = 26f;
    [Tooltip("막대 굵기(px)")]
    public float thickness = 11f;
    [Tooltip("막대끼리 떨어진 틈(px)")]
    public float gap = 2.5f;
    [Tooltip("꺼진 막대의 밝기(0이면 안 그린다)")]
    [Range(0f, 1f)] public float offAlpha = 0.07f;
    public Color top = Color.white;
    public Color bottom = Color.white;

    public string Text
    {
        get => text;
        set { if (text == value) return; text = value; Refresh(); }
    }

    /// <summary>전체 색(막대 색에 곱한다) — 깜빡임·글리치 연출용.</summary>
    public Color color
    {
        get => graphic != null ? graphic.color : Color.white;
        set { if (graphic != null) graphic.color = value; }
    }

    public RectTransform rectTransform => (RectTransform)transform;

    /// <summary>필드를 바꾼 뒤 다시 그리게 한다.</summary>
    public void Refresh()
    {
        if (graphic != null) graphic.SetVerticesDirty();
    }

    /// <summary>글자 전체 너비(px).</summary>
    public float Width => string.IsNullOrEmpty(text) ? 0f : text.Length * cell.x + (text.Length - 1) * spacing;

    /// <summary>
    /// 외계어 모드: 글자 대신 이 씨앗으로 막대를 무작위로 골라 '읽을 수 없는 기호'를 만든다.
    /// 글자 자리 수는 <see cref="Text"/>의 길이를 따르고, 빈칸은 그대로 띄어 쓴다. 0이면 끈다.
    /// </summary>
    public int AlienSeed
    {
        get => _alienSeed;
        set { if (_alienSeed == value) return; _alienSeed = value; Refresh(); }
    }
    private int _alienSeed;

    /// <summary>외계 기호 한 자 — 가장자리 막대 2~4개 + 대각/가운데 막대 1~3개(너무 비거나 꽉 차지 않게).</summary>
    private static void AlienGlyph(int seed, bool[] on)
    {
        var rng = new System.Random(seed);
        int outer = 2 + rng.Next(3), inner = 1 + rng.Next(3);
        for (int i = 0; i < outer; i++) on[rng.Next(0, 8)] = true;
        for (int i = 0; i < inner; i++) on[8 + rng.Next(0, 8)] = true;
    }

    // 격자점: x 0/1/2 = 좌/중/우, y 0/1/2 = 아래/가운데/위
    private static readonly (int x0, int y0, int x1, int y1)[] Segs =
    {
        (0, 2, 1, 2), (1, 2, 2, 2),   //  0 a1   1 a2   (위)
        (2, 2, 2, 1), (2, 1, 2, 0),   //  2 b    3 c    (오른쪽)
        (2, 0, 1, 0), (1, 0, 0, 0),   //  4 d2   5 d1   (아래)
        (0, 0, 0, 1), (0, 1, 0, 2),   //  6 e    7 f    (왼쪽)
        (0, 1, 1, 1), (1, 1, 2, 1),   //  8 g1   9 g2   (가운데)
        (1, 2, 1, 1), (1, 1, 1, 0),   // 10 i   11 l    (가운데 세로)
        (0, 2, 1, 1), (2, 2, 1, 1),   // 12 h   13 j    (위 대각선)
        (0, 0, 1, 1), (2, 0, 1, 1),   // 14 m   15 k    (아래 대각선)
    };

    private static readonly Dictionary<char, int[]> Glyphs = new()
    {
        ['A'] = new[] { 0, 1, 2, 3, 6, 7, 8, 9 },
        ['B'] = new[] { 0, 1, 2, 3, 4, 5, 10, 11, 9 },
        ['C'] = new[] { 0, 1, 7, 6, 5, 4 },
        ['D'] = new[] { 0, 1, 2, 3, 4, 5, 10, 11 },
        ['E'] = new[] { 0, 1, 7, 6, 5, 4, 8, 9 },
        ['F'] = new[] { 0, 1, 7, 6, 8, 9 },
        ['G'] = new[] { 0, 1, 7, 6, 5, 4, 3, 9 },
        ['H'] = new[] { 7, 6, 2, 3, 8, 9 },
        ['I'] = new[] { 0, 1, 10, 11, 5, 4 },
        ['J'] = new[] { 2, 3, 4, 5, 6 },
        ['K'] = new[] { 7, 6, 8, 13, 15 },
        ['L'] = new[] { 7, 6, 5, 4 },
        ['M'] = new[] { 7, 6, 2, 3, 12, 13 },
        ['N'] = new[] { 7, 6, 2, 3, 12, 15 },
        ['O'] = new[] { 0, 1, 2, 3, 4, 5, 6, 7 },
        ['P'] = new[] { 0, 1, 2, 7, 6, 8, 9 },
        ['Q'] = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 15 },
        ['R'] = new[] { 0, 1, 2, 7, 6, 8, 9, 15 },
        ['S'] = new[] { 0, 1, 7, 8, 9, 3, 4, 5 },
        ['T'] = new[] { 0, 1, 10, 11 },
        ['U'] = new[] { 7, 6, 5, 4, 3, 2 },
        ['V'] = new[] { 7, 6, 14, 13 },
        ['W'] = new[] { 7, 6, 2, 3, 14, 15 },
        ['X'] = new[] { 12, 13, 14, 15 },
        ['Y'] = new[] { 12, 13, 11 },
        ['Z'] = new[] { 0, 1, 13, 14, 5, 4 },
        ['0'] = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 13, 14 },
        ['1'] = new[] { 2, 3 },
        ['2'] = new[] { 0, 1, 2, 9, 8, 6, 5, 4 },
        ['3'] = new[] { 0, 1, 2, 3, 4, 5, 9 },
        ['4'] = new[] { 7, 8, 9, 2, 3 },
        ['5'] = new[] { 0, 1, 7, 8, 9, 3, 4, 5 },
        ['6'] = new[] { 0, 1, 7, 6, 5, 4, 3, 9, 8 },
        ['7'] = new[] { 0, 1, 2, 3 },
        ['8'] = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
        ['9'] = new[] { 0, 1, 2, 3, 4, 5, 7, 8, 9 },
        ['-'] = new[] { 8, 9 },
    };

    private readonly bool[] _on = new bool[16];

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        vh.Clear();   // Image가 만든 사각형은 버리고 막대만 남긴다
        if (string.IsNullOrEmpty(text)) return;

        var r = rectTransform.rect;
        float h = cell.y;
        for (int c = 0; c < text.Length; c++)
        {
            char ch = char.ToUpperInvariant(text[c]);
            if (ch == ' ') continue;
            System.Array.Clear(_on, 0, _on.Length);
            if (_alienSeed != 0) AlienGlyph(_alienSeed * 7919 + c * 104729 + ch, _on);
            else if (Glyphs.TryGetValue(ch, out var lit)) foreach (int s in lit) _on[s] = true;

            // 칸 왼쪽 아래 — 막대가 칸 밖으로 반 굵기만큼 나가지 않게 안쪽으로 물린다
            var origin = new Vector2(r.xMin + c * (cell.x + spacing) + thickness * 0.5f, r.yMin + thickness * 0.5f);
            var step = new Vector2((cell.x - thickness) * 0.5f, (h - thickness) * 0.5f);

            for (int s = 0; s < Segs.Length; s++)
            {
                if (!_on[s] && offAlpha <= 0f) continue;
                var (x0, y0, x1, y1) = Segs[s];
                var a = origin + new Vector2(x0 * step.x, y0 * step.y);
                var b = origin + new Vector2(x1 * step.x, y1 * step.y);
                AddSegment(vh, a, b, _on[s] ? 1f : offAlpha, r);
            }
        }
    }

    /// <summary>끝이 뾰족한 막대(육각형) 하나. 양 끝은 틈만큼 줄여 이웃 막대와 떨어뜨린다.</summary>
    private void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float alpha, Rect r)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 1e-3f) return;
        d /= len;
        var n = new Vector2(-d.y, d.x);
        float half = thickness * 0.5f;

        // 대각선은 모서리 막대와 부딪히지 않게 조금 더 줄인다
        bool diagonal = Mathf.Abs(d.x) > 0.01f && Mathf.Abs(d.y) > 0.01f;
        float trim = gap + (diagonal ? half * 1.2f : 0f);
        if (len <= trim * 2f + 1f) return;
        Vector2 p0 = a + d * trim, p1 = b - d * trim;
        // 뾰족한 끝 길이 — 굵은 막대(번짐)가 짧은 칸에 들어가도 끝끼리 뒤집히지 않게 막대 길이의 절반까지만
        float tip = Mathf.Min(half, (len - trim * 2f) * 0.5f);

        Vector2[] pts = diagonal
            ? new[] { p0 + n * half, p1 + n * half, p1 - n * half, p0 - n * half }   // 대각선은 평행사변형
            : new[] { p0, p0 + d * tip + n * half, p1 - d * tip + n * half, p1, p1 - d * tip - n * half, p0 + d * tip - n * half };

        int start = vh.currentVertCount;
        foreach (var p in pts)
        {
            float t = Mathf.InverseLerp(r.yMin, r.yMin + cell.y, p.y);
            Color c = Color.Lerp(bottom, top, t) * color;
            c.a *= alpha;
            vh.AddVert(p, c, Vector2.zero);
        }
        for (int i = 1; i + 1 < pts.Length; i++) vh.AddTriangle(start, start + i, start + i + 1);
    }
}
