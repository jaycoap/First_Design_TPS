using System.Collections.Generic;
using UnityEngine;

/// <summary>탐험하는 행성 하나의 겉모습 — 씬 이름, 재질·그림을 찾는 열쇠, 색과 공기.</summary>
public class PlanetInfo
{
    public const string EchoDeck = "EchoDeckScene", Verdia = "VerdiaScene", Ignis = "IgnisScene",
                        Rubra = "RubraScene", Glacia = "GlaciaScene";

    public string scene, key, title;
    public Color accent;      // 조명 띠·문·안내선
    public Color ambient;     // 그림자 속의 색
    public Color fog;
    public float fogMeters;   // 이 거리쯤에서 형체만 남는다
    public Color lamp;        // 천장 등
    public Color lamp2;       // 사이사이 섞이는 등 — 행성마다 다른 공기를 만든다
    public string[] map;
    public string doors;
    public string pits = "";   // 바닥이 꺼진 방(점프 구간)
    public Dictionary<char, float> heights;

    public static readonly PlanetInfo[] All =
    {
        new PlanetInfo
        {
            scene = EchoDeck, key = "echo", title = "ECHO-7", accent = new Color(0.2f, 0.9f, 1f),
            ambient = new Color(0.10f, 0.13f, 0.17f), fog = new Color(0.02f, 0.035f, 0.05f), fogMeters = 34f, lamp = new Color(0.65f, 0.88f, 1f), lamp2 = new Color(0.25f, 0.75f, 1f),
            map = new[]
            {
                ".EEEEE...",
                ".EEEEE...",
                ".EEEEE...",
                "...D.....",
                "CC.DFFFF.",
                "CCGDFFFF.",
                "CC.DFFFF.",
                ".....B...",
                "....AAA..",
                "....AAA..",
            },
            doors = "AB BF FD DG GC DE", heights = new Dictionary<char, float> { ['E'] = 6f, ['F'] = 5f, ['A'] = 5f },
        },
        new PlanetInfo
        {
            scene = Verdia, key = "verdia", title = "VERDIA-3", accent = new Color(0.45f, 1f, 0.35f),
            ambient = new Color(0.10f, 0.15f, 0.10f), fog = new Color(0.02f, 0.05f, 0.03f), fogMeters = 36f, lamp = new Color(0.8f, 1f, 0.72f), lamp2 = new Color(1f, 0.42f, 0.85f),   // 식물을 키우던 자홍색 생장등
            map = new[]
            {
                "....IIIIIIIII",
                "....IIIIIIIII",
                "....IIIIIIIII",
                "....IIIIIIIII",
                "....IIIIIIIII",
                "JJJ.IIIIIIIII",
                "JJJ.IIIIIIIII",
                "JJJ.IIIIIIIII",
                ".K....H......",
                "FFF.GGGGG.EEE",
                "FFFCGGGGGDEEE",
                "FFF.GGGGG.EEE",
                "....GGGGG..M.",
                "......B...LLL",
                ".....AAA..LLL",
                ".....AAA..LLL",
            },
            doors = "AB BG GC CF FK KJ GD DE EM ML GH HI",
            heights = new Dictionary<char, float> { ['I'] = 11f, ['G'] = 7f, ['J'] = 5f, ['L'] = 5f, ['A'] = 5f },
        },
        new PlanetInfo
        {
            scene = Ignis, key = "ignis", title = "IGNIS-4", accent = new Color(1f, 0.5f, 0.12f),
            ambient = new Color(0.17f, 0.11f, 0.08f), fog = new Color(0.07f, 0.03f, 0.015f), fogMeters = 38f, lamp = new Color(1f, 0.72f, 0.45f), lamp2 = new Color(1f, 0.32f, 0.06f),
            map = new[]
            {
                "AAA.CCCCC....",
                "AAABCCCCC....",
                "AAA.CCCCC....",
                "......D......",
                "EEEE..D.FFFF.",
                "EEEEGGGGFFFF.",
                "EEEE..H.FFFF.",
                "......H......",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
                "..KKKKKKKKK..",
            },
            doors = "AB BC CD DG GE GF GH HK", pits = "C",
            heights = new Dictionary<char, float> { ['K'] = 12f, ['C'] = 7f, ['E'] = 5f, ['F'] = 6f, ['A'] = 5f },
        },
        new PlanetInfo
        {
            scene = Rubra, key = "rubra", title = "RUBRA-5", accent = new Color(1f, 0.22f, 0.18f),
            ambient = new Color(0.16f, 0.09f, 0.09f), fog = new Color(0.06f, 0.02f, 0.02f), fogMeters = 30f, lamp = new Color(1f, 0.7f, 0.58f), lamp2 = new Color(1f, 0.16f, 0.12f),
            map = new[]
            {
                "AA..CCC..EEEE",
                "AABBCCCDDEEEE",
                "AA..CCC..EEEE",
                "...........F.",
                "IIII.HHHH..F.",
                "IIIIJHHHHGGG.",
                "IIII.HHHH....",
                ".K...........",
                ".K...........",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
                "LLLLLLLLL....",
            },
            doors = "AB BC CD DE EF FG GH HJ JI IK KL", pits = "C",
            heights = new Dictionary<char, float> { ['L'] = 11f, ['E'] = 6f, ['H'] = 6f, ['I'] = 5f, ['C'] = 5f, ['A'] = 5f },
        },
        new PlanetInfo
        {
            scene = Glacia, key = "glacia", title = "GLACIA-6", accent = new Color(0.4f, 0.65f, 1f),
            ambient = new Color(0.11f, 0.14f, 0.19f), fog = new Color(0.03f, 0.05f, 0.09f), fogMeters = 36f, lamp = new Color(0.72f, 0.85f, 1f), lamp2 = new Color(0.30f, 0.50f, 1f),
            map = new[]
            {
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                ".....LLLLLLLLL.",
                "EEE.....K......",
                "EEED.GGGGGG....",
                "EEEDFGGGGGG....",
                "...D.GGGGGG.HHH",
                "CCCC.GGGGGGJHHH",
                "CCCC........HHH",
                "CCCC...........",
                ".B.............",
                "AAA............",
                "AAA............",
            },
            doors = "AB BC CD DE DF FG GJ JH GK KL",
            heights = new Dictionary<char, float> { ['L'] = 12f, ['G'] = 7f, ['C'] = 5f, ['E'] = 5f, ['H'] = 5f, ['A'] = 5f },
        },
    };

    public static int IndexOf(string scene) => System.Array.FindIndex(All, p => p.scene == scene);
}
