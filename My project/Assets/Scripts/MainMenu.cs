using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 타이틀 화면(게임 진입 씬). 이어하기 / 새 게임 / 불러오기 / 설정 / 제작자 / 종료.
///
/// HUD와 마찬가지로 에셋 없이 코드로 화면을 짜고, 같은 SF 부품(모서리 깎은 판·꺾쇠·주사선)을
/// 쓴다(<see cref="HudUI"/>의 부품을 그대로 빌려 쓴다 — 화면마다 모양이 달라지지 않게).
/// 배경은 에디터 도구가 그려 둔 외계 행성 그림이다.
///
/// 게임 제목·제작자·크레딧 문구는 아래 상수에 있다 — 여기만 고치면 된다.
/// </summary>
public class MainMenu : MonoBehaviour
{
    // ---------- 문구 ----------

    /// <summary>게임 제목. 띄어쓰기마다 한 줄씩 로고로 쌓인다.</summary>
    private const string GameTitle = "CHRONO BREAK";

    /// <summary>제작자 이름. 비워 두면 크레딧에 제작 줄이 나오지 않는다.</summary>
    private const string Developer = "권현철 (Jaycoap)";

    /// <summary>크레딧 한 항목: 무엇에 쓰였는지 / 원본 이름·제작자·출처(비우면 한 줄로만 나온다).</summary>
    private struct Credit
    {
        public string use, source;
        public Credit(string use, string source) { this.use = use; this.source = source; }
    }

    private struct CreditSection
    {
        public string korean, english;
        public Credit[] items;
        public CreditSection(string korean, string english, params Credit[] items)
        { this.korean = korean; this.english = english; this.items = items; }
    }

    /// <summary>
    /// 외부 에셋 크레딧(왼쪽 단 / 오른쪽 단). CC-BY 모델은 <b>표기가 라이선스 조건</b>이라 빠지면 안 된다.
    /// 원본 제작자를 알게 되면 source 칸에 채워 넣는다.
    /// </summary>
    private static readonly CreditSection[] CreditsLeft =
    {
        new CreditSection("맵 · 배경", "MAPS",
            new Credit("스토리 — 관제실(서버룸)", "\"A space ship server room (PBR)\" · agung.ihackstuff · Sketchfab (CC BY)"),
            new Credit("정비 구역 — SF 통로", "\"Sci-fi corridor\" · 3dhdscan · Sketchfab (CC BY)"),
            new Credit("보스 전장 — Plant Space", "AI 생성")),
        new CreditSection("캐릭터 · 모델", "CHARACTERS & MODELS",
            new Credit("플레이어 — 행성 관리자", "\"horror game Astronaut\" · JCastillo · Sketchfab (Free Standard)"),
            new Credit("보스 — Destroyer", "\"Alien Monster\" · Codersan · Unity Asset Store"),
            new Credit("무기 — 돌격소총", "\"Sci-Fi Weapon Automatic Rifle Gun Halo Inspired\" · BlackHawk0512 · Sketchfab (Free Standard)")),
    };

    private static readonly CreditSection[] CreditsRight =
    {
        new CreditSection("애니메이션", "ANIMATION",
            new Credit("플레이어 동작(이동·조준·사격·재장전·구르기)", "Mixamo (Adobe)"),
            new Credit("보스 동작", "\"Alien Monster\" · Codersan")),
        new CreditSection("사운드", "SOUND",
            new Credit("효과음", "Pixabay — sound-work, daviddumaisaudio, dragon-studio, rescopicsound, freesound_community"),
            new Credit("배경음악 (전체) — Suno AI 생성",
                       "Vast Space Looming · Calm Hum · Mechanical Readiness · Time-Warp Assault · Everything at Once")),
        new CreditSection("엔진 · 도구", "ENGINE & TOOLS",
            new Credit("Unity 6 (URP)", ""),
            new Credit("glTFast (.glb 불러오기)", ""),
            new Credit("코드 작성 보조", "Claude · Anthropic")),
    };

    [Tooltip("게임 시작 시 불러올 씬 — 오프닝 스토리")]
    [SerializeField] private string firstScene = "StoryScene";

    // 배경은 세 겹이다: 뒤(우주·고리 뒷부분) → 행성(표면 지도를 셰이더가 구에 감아 자전시킨다) → 앞(고리 앞부분·위성·파편).
    // 멀쩡한 것과 파괴된 것이 한 벌씩 있고, 전부 에디터 도구(0. 타이틀 씬 만들기)가 그려 연결한다.

    [Header("배경 — 멀쩡한 행성")]
    [Tooltip("뒤 겹: 우주 + 고리 뒷부분 + 대기 번짐")]
    [SerializeField] private Texture backdrop;
    [SerializeField] private Texture planetSurface;
    [SerializeField] private Texture planetGlow;
    [Tooltip("앞 겹: 고리 앞부분 + 위성(투명 배경)")]
    [SerializeField] private Texture planetFront;

    [Header("배경 — 파괴된 행성 (비우면 바뀌지 않는다)")]
    [SerializeField] private Texture backdropBroken;
    [SerializeField] private Texture planetSurfaceBroken;
    [SerializeField] private Texture planetGlowBroken;
    [SerializeField] private Texture planetFrontBroken;

    [Header("행성")]
    [SerializeField] private Shader planetShader;
    [Tooltip("배경 그림 안 행성 중심(0~1)")]
    [SerializeField] private Vector2 planetCenter = new Vector2(0.7f, 0.45f);
    [Tooltip("배경 그림 높이 대비 반지름")]
    [SerializeField] private float planetRadius = 0.38f;
    [SerializeField] private Color planetAtmosphere = new Color(0.35f, 0.65f, 1f);
    [Tooltip("한 바퀴 도는 데 걸리는 시간(초)")]
    [SerializeField] private float spinSeconds = 90f;

    [Tooltip("멀쩡한 행성이 보이는 시간(초). 이후 섬광과 함께 파괴된 행성으로 바뀐다.")]
    [SerializeField] private float intactSeconds = 8f;

    private static readonly Color Accent = new Color(0.45f, 0.85f, 1f);
    private static readonly Color TitleCyan = new Color(0.3f, 0.95f, 1f);
    private static readonly Color TitleBlue = new Color(0.15f, 0.35f, 1f);
    // 로고(세그먼트 글자) 크기
    private static readonly Vector2 TitleCell = new Vector2(80f, 124f);
    private const float TitleSpacing = 24f;
    private const float TitleStroke = 12f;

    [Tooltip("로고·캡션 글꼴(비우면 Windows의 Bahnschrift를 쓴다)")]
    [SerializeField] private Font titleFont;

    private Font _font, _titleFont;
    private bool _korean;
    /// <summary>배경 한 벌(뒤·행성·앞). 파괴된 벌은 멀쩡한 벌 위에 투명하게 겹쳐 두었다가 드러낸다.</summary>
    private class BackdropStack
    {
        public RawImage space, planet, front;
        public Material material;

        public void SetAlpha(float a)
        {
            var c = new Color(1f, 1f, 1f, a);
            if (space != null) space.color = c;
            if (planet != null) planet.color = c;
            if (front != null) front.color = c;
        }
    }

    private RectTransform _drift;
    private BackdropStack _intact, _broken;
    private Image _flash;
    private float _startTime, _spin0;
    private static readonly int SpinId = Shader.PropertyToID("_Spin");
    private GameObject _settingsPanel, _creditsPanel, _loadPanel;
    private Text _startLabel;
    private bool _hasAuto;
    private float _confirmUntil = -1f;   // 이 시각까지 한 번 더 눌러야 새로 시작한다

    private class TitleLine
    {
        public SegmentText main, ghostA, ghostB, halo;
        public Vector2 basePos;
    }
    private TitleLine[] _titleLines;
    private Image _scanBeam, _statusLight;
    private float _nextGlitch = 1.5f, _glitchUntil;

    // ---------- 시작 ----------

    private void Start()
    {
        // 게임 씬에서 잠가 둔 커서를 푼다(메뉴는 마우스로 누른다)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        try { _font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 24); }
        catch { _font = null; }
        _korean = _font != null;
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _titleFont = ResolveTitleFont();

        EnsureEventSystem();
        Build();
    }

    /// <summary>
    /// 로고 글꼴: 인스펙터에 넣은 글꼴 → 없으면 Windows의 각진 글꼴(Bahnschrift) → 그것도 없으면 본문 글꼴.
    /// 둥근 맑은 고딕은 SF 로고로는 너무 부드럽다.
    /// </summary>
    private Font ResolveTitleFont()
    {
        if (titleFont != null) return titleFont;
        foreach (var name in Font.GetOSInstalledFontNames())
        {
            if (name != "Bahnschrift") continue;
            try { return Font.CreateDynamicFontFromOSFont(name, 64); }
            catch { break; }
        }
        return _font;
    }

    /// <summary>버튼을 누르려면 EventSystem이 있어야 한다. 새 입력 시스템용 모듈로 만든다.</summary>
    internal static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    private void Update()
    {
        AnimateBackdrop();
        AnimateTitle();
        if (_confirmUntil > 0f && Time.unscaledTime > _confirmUntil)
        {
            _confirmUntil = -1f;
            _startLabel.text = StartText;
            _startLabel.color = Color.white;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) CloseSubPanels();
    }

    /// <summary>
    /// 배경을 아주 천천히 흘리고 행성을 자전시킨다. <see cref="intactSeconds"/>가 지나면 섬광·흔들림과 함께
    /// 파괴된 행성 벌이 겹쳐 올라온다(한 번만 — 이후로는 파괴된 채로 남는다).
    /// </summary>
    private void AnimateBackdrop()
    {
        if (_drift == null) return;
        float t = Time.unscaledTime;
        float elapsed = t - _startTime;
        var offset = new Vector2(14f * Mathf.Sin(t * 0.05f), 9f * Mathf.Sin(t * 0.037f));

        // 자전 — 두 벌이 같은 각도로 돌아야 바꿔치기할 때 무늬가 튀지 않는다
        float spin = _spin0 + elapsed * Mathf.PI * 2f / Mathf.Max(1f, spinSeconds);
        if (_intact?.material != null) _intact.material.SetFloat(SpinId, spin);
        if (_broken?.material != null) _broken.material.SetFloat(SpinId, spin);

        if (_broken != null)
        {
            float since = elapsed - intactSeconds;
            _broken.SetAlpha(Mathf.SmoothStep(0f, 1f, since / 1.4f));

            // 충격 순간 화면이 떨린다
            if (since > 0f && since < 1.2f)
                offset += Random.insideUnitCircle * 10f * (1f - since / 1.2f);

            // 섬광: 0.1초 만에 올라왔다 0.7초에 걸쳐 사그라든다
            float flash = since < 0f ? 0f : since < 0.1f ? since / 0.1f : Mathf.Clamp01(1f - (since - 0.1f) / 0.7f);
            _flash.color = new Color(1f, 0.78f, 0.55f, flash * 0.55f);
        }
        _drift.anchoredPosition = offset;
    }

    // ---------- 버튼 동작 ----------

    private string StartText => _hasAuto ? (_korean ? "새 게임" : "NEW GAME") : (_korean ? "게임 시작" : "START");

    private void StartGame()
    {
        // 새로 시작하면 자동 저장이 덮인다 — 이어 할 기록이 있으면 한 번 더 묻는다
        if (_hasAuto && Time.unscaledTime > _confirmUntil)
        {
            _confirmUntil = Time.unscaledTime + 4f;
            _startLabel.text = _korean ? "한 번 더 누르면 새로 시작" : "CLICK AGAIN TO RESTART";
            _startLabel.color = new Color(1f, 0.75f, 0.35f);
            return;
        }
        GameSettings.Save();
        SaveGame.BeginNew();
        ScreenFader.FadeToScene(firstScene);
    }

    private void QuitGame()
    {
        GameSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ShowPanel(GameObject panel)
    {
        CloseSubPanels();
        panel.SetActive(true);
    }

    private void CloseSubPanels()
    {
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_creditsPanel != null) _creditsPanel.SetActive(false);
        if (_loadPanel != null) _loadPanel.SetActive(false);
        GameSettings.Save();
    }

    // ---------- 화면 구성 ----------

    private void Build()
    {
        var canvasGo = new GameObject("MenuCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Transform root = canvasGo.transform;

        BuildBackdrop(root);

        // 왼쪽을 어둡게 — 메뉴 글자가 행성 그림 위에서도 읽히게
        var shade = HudUI.MakeImage(root, "Shade", new Color(0f, 0f, 0.02f, 0.55f));
        var shRt = shade.rectTransform;
        shRt.anchorMin = new Vector2(0f, 0f);
        shRt.anchorMax = new Vector2(0.55f, 1f);   // 로고 오른쪽 끝까지 덮는다
        shRt.offsetMin = shRt.offsetMax = Vector2.zero;
        HudUI.AddScanlines(root, 0.04f);

        BuildTitle(root);

        // 메뉴 버튼
        var auto = SaveGame.Read(SaveGame.Auto);
        _hasAuto = auto != null && !auto.cleared;   // 엔딩까지 본 기록은 이어 할 것이 없다
        bool hasAny = SaveGame.HasAny();
        float y = 470f;
        const float Step = 68f;
        if (_hasAuto) { MakeButton(root, _korean ? "이어하기" : "CONTINUE", y, () => SaveGame.Load(SaveGame.Read(SaveGame.Auto))); y -= Step; }
        _startLabel = MakeButton(root, StartText, y, StartGame); y -= Step;
        if (hasAny) { MakeButton(root, _korean ? "불러오기" : "LOAD", y, () => ShowPanel(_loadPanel)); y -= Step; }
        MakeButton(root, _korean ? "설정" : "SETTINGS", y, () => ShowPanel(_settingsPanel)); y -= Step;
        MakeButton(root, _korean ? "게임 안내" : "GUIDE", y, GuideView.OpenBook); y -= Step;
        MakeButton(root, _korean ? "제작자" : "CREDITS", y, () => ShowPanel(_creditsPanel)); y -= Step;
        MakeButton(root, _korean ? "종료" : "QUIT", y, QuitGame);

        _loadPanel = BuildLoad(root);
        _settingsPanel = BuildSettings(root);
        _creditsPanel = BuildCredits(root);
    }

    /// <summary>
    /// 배경: 그림 비율을 지키며 화면을 빈틈없이 덮는 틀 → 그 안에서 천천히 흐르는 판 → 멀쩡한 벌·파괴된 벌.
    /// 흐르는 만큼 가장자리가 비지 않게 판을 조금 키워 둔다.
    /// </summary>
    private void BuildBackdrop(Transform root)
    {
        var frameGo = new GameObject("Backdrop", typeof(RectTransform));
        frameGo.transform.SetParent(root, false);
        var frame = (RectTransform)frameGo.transform;
        HudUI.StretchFull(frame, 0f);
        if (backdrop != null)
        {
            var fit = frameGo.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)backdrop.width / Mathf.Max(1, backdrop.height);
        }

        var driftGo = new GameObject("Drift", typeof(RectTransform));
        driftGo.transform.SetParent(frame, false);
        _drift = (RectTransform)driftGo.transform;
        HudUI.StretchFull(_drift, 0f);
        _drift.localScale = Vector3.one * 1.04f;

        _intact = BuildStack(_drift, "Intact", backdrop, planetSurface, planetGlow, planetFront);
        if (backdrop == null) _intact.space.color = new Color(0.01f, 0.012f, 0.03f);

        if (backdropBroken != null)
        {
            _broken = BuildStack(_drift, "Broken", backdropBroken, planetSurfaceBroken, planetGlowBroken, planetFrontBroken);
            _broken.SetAlpha(0f);

            _flash = HudUI.MakeImage(root, "ImpactFlash", new Color(1f, 0.78f, 0.55f, 0f));
            HudUI.StretchFull(_flash.rectTransform, 0f);
        }

        // 자전 시작 각도: 파괴 섬광이 걷힐 즈음 뜯겨 나간 자리(표면 지도 경도 0)가 빛 받는 왼쪽(경도 -0.7)에
        // 막 들어와, 그 뒤로 천천히 가운데로 돌아 나오게 한다.
        const float holeScreenLongitude = -0.7f;
        _spin0 = holeScreenLongitude - (intactSeconds + 1.5f) * Mathf.PI * 2f / Mathf.Max(1f, spinSeconds);
        _startTime = Time.unscaledTime;
    }

    private BackdropStack BuildStack(Transform parent, string name, Texture space, Texture surface, Texture glow, Texture front)
    {
        var stack = new BackdropStack();
        stack.space = MakeRaw(parent, name + "_Space", space);
        HudUI.StretchFull(stack.space.rectTransform, 0f);

        if (surface != null && planetShader != null)
        {
            stack.planet = MakeRaw(parent, name + "_Planet", surface);
            stack.material = new Material(planetShader);
            stack.material.SetTexture("_GlowTex", glow);
            stack.material.SetColor("_Atmo", planetAtmosphere);
            stack.planet.material = stack.material;

            // 그림 안 행성 자리에 정사각형으로 맞춘다(틀이 그림 비율을 지키므로 가로 반지름은 비율로 나눈다)
            float aspect = backdrop != null ? (float)backdrop.width / Mathf.Max(1, backdrop.height) : 16f / 9f;
            var half = new Vector2(planetRadius / aspect, planetRadius);
            var rt = stack.planet.rectTransform;
            rt.anchorMin = planetCenter - half;
            rt.anchorMax = planetCenter + half;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        if (front != null)
        {
            stack.front = MakeRaw(parent, name + "_Front", front);
            HudUI.StretchFull(stack.front.rectTransform, 0f);
        }
        return stack;
    }

    private static RawImage MakeRaw(Transform parent, string name, Texture tex)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var raw = go.AddComponent<RawImage>();
        raw.texture = tex;
        raw.raycastTarget = false;
        return raw;
    }

    private void OnDestroy()
    {
        if (_intact?.material != null) Destroy(_intact.material);
        if (_broken?.material != null) Destroy(_broken.material);
    }

    /// <summary>
    /// 제목 블록. 두 줄 로고(CHRONO / BREAK)에 푸른 그라데이션 + 발광 테두리를 입히고,
    /// 뒤에 청록·파랑 잔상을 살짝 어긋나게 겹쳐 '시간이 어긋난' 색수차 느낌을 낸다.
    /// 둘레에는 꺾쇠 프레임·세로 바·시스템 캡션·눈금 막대를 둘러 SF 계기판처럼 보이게 한다.
    /// </summary>
    private void BuildTitle(Transform root)
    {
        // 제목 전체를 묶는 틀 — 꺾쇠와 스캔 빔이 이 안에서 움직인다
        var block = new GameObject("TitleBlock", typeof(RectTransform));
        block.transform.SetParent(root, false);
        var blockRt = (RectTransform)block.transform;
        Place(blockRt, new Vector2(106f, 584f), new Vector2(1060f, 392f));
        HudUI.AddCornerBrackets(block.transform, new Color(Accent.r, Accent.g, Accent.b, 0.7f), 26f);

        // 시스템 캡션 + 깜빡이는 상태 표시등
        _statusLight = HudUI.MakeImage(root, "StatusLight", TitleCyan);
        Place(_statusLight.rectTransform, new Vector2(146f, 914f), new Vector2(10f, 10f));
        var caption = MakeText(root, "Caption", 18, FontStyle.Bold, TextAnchor.MiddleLeft, _titleFont);
        caption.text = "TEMPORAL ETHER DEFENSE   //   REWIND LIMIT 5.0s   //   SYS.ONLINE";
        caption.color = new Color(Accent.r, Accent.g, Accent.b, 0.75f);
        Place(caption.rectTransform, new Vector2(168f, 904f), new Vector2(900f, 30f));

        // 왼쪽 세로 바 — 위는 밝고 아래로 사그라든다
        var bar = HudUI.MakeImage(root, "TitleBar", Color.white);
        var barGrad = bar.gameObject.AddComponent<UIGradient>();
        barGrad.top = TitleCyan;
        barGrad.bottom = new Color(TitleBlue.r, TitleBlue.g, TitleBlue.b, 0.1f);
        Place(bar.rectTransform, new Vector2(118f, 628f), new Vector2(5f, 264f));

        // 로고 두 줄 — BREAK는 한 칸 들여 써서 계단 같은 리듬을 준다
        string[] words = GameTitle.Split(' ');
        _titleLines = new TitleLine[words.Length];
        for (int i = 0; i < words.Length; i++)
            _titleLines[i] = MakeTitleLine(root, words[i],
                new Vector2(146f + i * (TitleCell.x + TitleSpacing), 768f - i * (TitleCell.y + 16f)));

        // 스캔 빔 — 로고 위를 주기적으로 훑고 지나간다
        _scanBeam = HudUI.MakeImage(block.transform, "ScanBeam", Color.white);
        var beamGrad = _scanBeam.gameObject.AddComponent<UIGradient>();
        beamGrad.top = new Color(TitleCyan.r, TitleCyan.g, TitleCyan.b, 0f);
        beamGrad.bottom = new Color(TitleCyan.r, TitleCyan.g, TitleCyan.b, 0.35f);
        var sbRt = _scanBeam.rectTransform;
        sbRt.anchorMin = new Vector2(0f, 0f);
        sbRt.anchorMax = new Vector2(1f, 0f);
        sbRt.pivot = new Vector2(0.5f, 0f);
        sbRt.sizeDelta = new Vector2(-40f, 26f);

        // 로고 아래 눈금 막대
        var rule = HudUI.MakeImage(root, "Rule", new Color(Accent.r, Accent.g, Accent.b, 0.7f));
        Place(rule.rectTransform, new Vector2(146f, 596f), new Vector2(420f, 2f));
        for (int i = 0; i < 6; i++)
        {
            var seg = HudUI.MakeImage(root, "RuleSeg" + i, new Color(Accent.r, Accent.g, Accent.b, 0.6f - i * 0.09f));
            Place(seg.rectTransform, new Vector2(576f + i * 24f, 595f), new Vector2(16f, 4f));
        }
    }

    private TitleLine MakeTitleLine(Transform root, string word, Vector2 pos)
    {
        var line = new TitleLine { basePos = pos };

        // 번짐 — 굵은 막대를 흐리게 깔아 표시기 빛이 새어 나오는 느낌을 준다
        line.halo = MakeSegments(root, "Title_" + word + "_Halo", word, pos,
                                 new Color(0.2f, 0.55f, 1f, 0.16f), new Color(0.1f, 0.3f, 1f, 0.12f),
                                 TitleStroke * 2.6f, 0f);

        // 색수차 잔상 — 청록은 왼쪽, 파랑은 오른쪽으로 어긋난다
        line.ghostA = MakeSegments(root, "Title_" + word + "_GhostA", word, pos,
                                   new Color(TitleCyan.r, TitleCyan.g, TitleCyan.b, 0.35f),
                                   new Color(TitleCyan.r, TitleCyan.g, TitleCyan.b, 0.35f), TitleStroke, 0f);
        line.ghostB = MakeSegments(root, "Title_" + word + "_GhostB", word, pos,
                                   new Color(TitleBlue.r, TitleBlue.g, TitleBlue.b, 0.5f),
                                   new Color(TitleBlue.r, TitleBlue.g, TitleBlue.b, 0.5f), TitleStroke, 0f);

        // 본 글자 — 위는 흰빛, 아래는 짙은 파랑. 꺼진 막대도 희미하게 보인다.
        line.main = MakeSegments(root, "Title_" + word, word, pos,
                                 new Color(0.85f, 0.97f, 1f), new Color(0.2f, 0.5f, 1f), TitleStroke, 0.07f);
        return line;
    }

    private static SegmentText MakeSegments(Transform root, string name, string word, Vector2 pos,
                                            Color top, Color bottom, float stroke, float offAlpha)
    {
        // 바탕은 흰 Image — 세그먼트 효과가 그 사각형을 막대 모양으로 바꿔 그린다
        var img = HudUI.MakeImage(root, name, Color.white);
        img.sprite = null;
        var seg = img.gameObject.AddComponent<SegmentText>();
        seg.cell = TitleCell;
        seg.spacing = TitleSpacing;
        seg.thickness = stroke;
        seg.gap = TitleStroke * 0.25f;
        seg.offAlpha = offAlpha;
        seg.top = top;
        seg.bottom = bottom;
        seg.Text = word;
        // 굵은 번짐은 칸 밖으로 번지므로 같은 자리에 두되 막대 중심선이 겹치게 한다
        float pad = (stroke - TitleStroke) * 0.5f;
        Place(seg.rectTransform, pos - new Vector2(pad, pad), new Vector2(seg.Width + pad * 2f, TitleCell.y + pad * 2f));
        if (pad > 0f)
        {
            seg.cell = TitleCell + new Vector2(pad * 2f, pad * 2f);
            seg.spacing = TitleSpacing - pad * 2f;
        }
        seg.Refresh();
        return seg;
    }

    /// <summary>제목 연출: 잔상이 숨 쉬듯 벌어졌다 모이고, 가끔 글리치로 튄다. 스캔 빔과 표시등도 여기서 움직인다.</summary>
    private void AnimateTitle()
    {
        if (_titleLines == null) return;
        float t = Time.unscaledTime;

        if (t >= _nextGlitch)
        {
            _glitchUntil = t + Random.Range(0.08f, 0.18f);
            _nextGlitch = t + Random.Range(3f, 6.5f);
        }
        bool glitch = t < _glitchUntil;

        for (int i = 0; i < _titleLines.Length; i++)
        {
            var l = _titleLines[i];
            float drift = 3f + 1.5f * Mathf.Sin(t * 1.3f + i * 1.7f);
            Vector2 jitter = glitch ? new Vector2(Random.Range(-16f, 16f), Random.Range(-3f, 3f)) : Vector2.zero;
            l.ghostA.rectTransform.anchoredPosition = l.basePos + new Vector2(-drift, 0.5f) + jitter;
            l.ghostB.rectTransform.anchoredPosition = l.basePos + new Vector2(drift, -0.5f) - jitter;
            l.main.rectTransform.anchoredPosition = l.basePos + (glitch ? new Vector2(Random.Range(-4f, 4f), 0f) : Vector2.zero);
            l.main.color = new Color(1f, 1f, 1f, glitch ? Random.Range(0.6f, 1f) : 1f);
        }

        if (_scanBeam != null)
        {
            // 3초 동안 아래→위로 훑고 2초 쉰다
            const float sweep = 3f, period = 5f;
            float p = (t % period) / sweep;
            _scanBeam.enabled = p <= 1f;
            if (p <= 1f)
                _scanBeam.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(40f, 340f, p));
        }

        if (_statusLight != null)
            _statusLight.color = new Color(TitleCyan.r, TitleCyan.g, TitleCyan.b, Mathf.Sin(t * 4f) > -0.2f ? 1f : 0.15f);
    }

    private Text MakeButton(Transform parent, string label, float y, UnityEngine.Events.UnityAction onClick)
    {
        var button = MenuParts.MakeButton(parent, label, _font, onClick, out var text);
        Place((RectTransform)button.transform, new Vector2(146f, y), new Vector2(420f, 64f));
        return text;
    }

    private GameObject BuildLoad(Transform parent)
    {
        var panel = MakePanel(parent, "Load", _korean ? "불러오기" : "LOAD", new Vector2(860f, 600f));
        var list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
        list.SetParent(panel.transform, false);
        list.anchorMin = Vector2.zero;
        list.anchorMax = Vector2.one;
        list.offsetMin = new Vector2(40f, 90f);
        list.offsetMax = new Vector2(-40f, -100f);
        MenuParts.FillSlots(list, _font, _korean, false, slot => SaveGame.Load(SaveGame.Read(slot)));
        panel.SetActive(false);
        return panel;
    }

    private GameObject BuildSettings(Transform parent)
    {
        var panel = MakePanel(parent, "Settings", _korean ? "설정" : "SETTINGS", new Vector2(760f, 470f));
        float y = 110f;

        MakeSlider(panel.transform, _korean ? "전체 음량" : "MASTER VOLUME", y, 0f, 1f, GameSettings.Volume,
                   v => GameSettings.Volume = v, v => $"{Mathf.RoundToInt(v * 100f)}%");
        y -= 100f;
        MakeSlider(panel.transform, _korean ? "마우스 감도" : "MOUSE SENSITIVITY", y,
                   GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.MouseSensitivity,
                   v => GameSettings.MouseSensitivity = v, v => $"x{v:0.00}");
        y -= 100f;
        MakeToggle(panel.transform, _korean ? "전체 화면" : "FULLSCREEN", y, GameSettings.Fullscreen,
                   on => GameSettings.Fullscreen = on);

        panel.SetActive(false);
        return panel;
    }

    private GameObject BuildCredits(Transform parent)
    {
        var panel = MakePanel(parent, "Credits", _korean ? "제작자" : "CREDITS", new Vector2(1100f, 680f));

        // 제작자 — 제목 아래 한 줄로 크게
        if (!string.IsNullOrEmpty(Developer))
        {
            var dev = MakeText(panel.transform, "Developer", 24, FontStyle.Bold, TextAnchor.MiddleLeft);
            dev.text = $"<color={AccentHex}>{(_korean ? "기획 · 개발" : "DESIGN & DEVELOPMENT")}</color>    {Developer}";
            var drt = dev.rectTransform;
            drt.anchorMin = new Vector2(0f, 1f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(0.5f, 1f);
            drt.offsetMin = new Vector2(40f, -124f);
            drt.offsetMax = new Vector2(-40f, -88f);

            var line = HudUI.MakeImage(panel.transform, "DeveloperRule", new Color(Accent.r, Accent.g, Accent.b, 0.35f));
            var lrt = line.rectTransform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.offsetMin = new Vector2(40f, -134f);
            lrt.offsetMax = new Vector2(-40f, -133f);
        }

        MakeCreditColumn(panel.transform, "Left", CreditsLeft, 0f, 0.5f);
        MakeCreditColumn(panel.transform, "Right", CreditsRight, 0.5f, 1f);

        panel.SetActive(false);
        return panel;
    }

    private const string AccentHex = "#73D9FF";
    private const string SourceHex = "#8FA6BF";

    /// <summary>크레딧 한 단. 섹션 제목(푸른색) → 쓰인 곳(흰색) → 원본·출처(흐린 색, 한 칸 들여) 순으로 쌓는다.</summary>
    private void MakeCreditColumn(Transform panel, string name, CreditSection[] sections, float xMin, float xMax)
    {
        var sb = new System.Text.StringBuilder();
        for (int s = 0; s < sections.Length; s++)
        {
            if (s > 0) sb.AppendLine();
            var sec = sections[s];
            sb.AppendLine($"<color={AccentHex}><b>{HudUI.Spaced(_korean ? sec.korean : sec.english)}</b></color>");
            foreach (var c in sec.items)
            {
                sb.AppendLine(c.use);
                if (!string.IsNullOrEmpty(c.source))
                    sb.AppendLine($"<size=16><color={SourceHex}>   {c.source}</color></size>");
            }
        }

        var body = MakeText(panel, "Credits" + name, 19, FontStyle.Normal, TextAnchor.UpperLeft);
        body.text = sb.ToString().TrimEnd();
        body.color = new Color(0.9f, 0.95f, 1f);
        body.supportRichText = true;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.lineSpacing = 1.1f;
        var brt = body.rectTransform;
        brt.anchorMin = new Vector2(xMin, 0f);
        brt.anchorMax = new Vector2(xMax, 1f);
        brt.offsetMin = new Vector2(xMin > 0f ? 16f : 40f, 80f);
        brt.offsetMax = new Vector2(xMax < 1f ? -16f : -40f, -150f);
    }

    /// <summary>화면 오른쪽 가운데에 뜨는 판(제목 + 닫기 버튼). 배경 행성을 조금 가리지만 메뉴는 가리지 않는다.</summary>
    private GameObject MakePanel(Transform parent, string name, string titleText, Vector2 size)
    {
        var panel = HudUI.MakeAngled(parent, name, new Color(0.02f, 0.035f, 0.07f, 0.92f));
        panel.raycastTarget = true;   // 판 뒤의 버튼이 눌리지 않게
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(330f, 0f);
        rt.sizeDelta = size;

        HudUI.AddScanlines(panel.transform, 0.05f);
        var edge = HudUI.MakeAngled(panel.transform, "Edge", new Color(Accent.r, Accent.g, Accent.b, 0.55f), outline: true);
        HudUI.StretchFull(edge.rectTransform, 0f);
        HudUI.AddCornerBrackets(panel.transform, new Color(Accent.r, Accent.g, Accent.b, 0.9f), 28f, HudUI.BracketInset);

        var title = MakeText(panel.transform, "Title", 30, FontStyle.Bold, TextAnchor.UpperLeft);
        title.text = HudUI.Spaced(titleText);
        title.color = Accent;
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.offsetMin = new Vector2(40f, -76f);
        trt.offsetMax = new Vector2(-40f, -30f);

        // 닫기
        var close = HudUI.MakeAngled(panel.transform, "Close", new Color(0.05f, 0.08f, 0.13f, 0.95f), cornerScale: 2f);
        close.raycastTarget = true;
        var crt = close.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 0f);
        crt.anchoredPosition = new Vector2(-30f, 24f);
        crt.sizeDelta = new Vector2(150f, 44f);
        var ct = MakeText(close.transform, "Label", 20, FontStyle.Bold, TextAnchor.MiddleCenter);
        ct.text = _korean ? "닫기  ESC" : "CLOSE  ESC";
        HudUI.StretchFull(ct.rectTransform, 0f);
        var cb = close.gameObject.AddComponent<Button>();
        cb.targetGraphic = close;
        cb.onClick.AddListener(CloseSubPanels);

        return panel.gameObject;
    }

    private void MakeSlider(Transform parent, string label, float y, float min, float max, float value,
                            System.Action<float> onChange, System.Func<float, string> format)
    {
        var lab = MakeText(parent, label, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
        lab.text = label;
        PlaceIn(lab.rectTransform, new Vector2(40f, y), new Vector2(300f, 40f));

        var valueText = MakeText(parent, label + "_Value", 22, FontStyle.Bold, TextAnchor.MiddleRight);
        valueText.color = Accent;
        PlaceIn(valueText.rectTransform, new Vector2(560f, y), new Vector2(150f, 40f));

        // 막대: 바탕 → 채움 → 손잡이
        var bg = HudUI.MakeImage(parent, label + "_Slider", new Color(1f, 1f, 1f, 0.12f));
        bg.raycastTarget = true;
        PlaceIn(bg.rectTransform, new Vector2(40f, y - 42f), new Vector2(670f, 10f));

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(bg.transform, false);
        HudUI.StretchFull((RectTransform)fillArea.transform, 0f);
        var fill = HudUI.MakeImage(fillArea.transform, "Fill", Accent);
        var frt = fill.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(0f, 1f);
        frt.offsetMin = frt.offsetMax = Vector2.zero;

        var handleArea = new GameObject("Handle Area", typeof(RectTransform));
        handleArea.transform.SetParent(bg.transform, false);
        HudUI.StretchFull((RectTransform)handleArea.transform, 0f);
        var handle = HudUI.MakeImage(handleArea.transform, "Handle", Color.white);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(14f, 28f);

        var slider = bg.gameObject.AddComponent<Slider>();
        slider.fillRect = frt;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        valueText.text = format(value);
        slider.onValueChanged.AddListener(v => { onChange(v); valueText.text = format(v); });
    }

    private void MakeToggle(Transform parent, string label, float y, bool value, System.Action<bool> onChange)
    {
        var lab = MakeText(parent, label, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
        lab.text = label;
        PlaceIn(lab.rectTransform, new Vector2(40f, y), new Vector2(300f, 40f));

        var box = HudUI.MakeAngled(parent, label + "_Box", new Color(0.05f, 0.09f, 0.14f, 0.95f), cornerScale: 3f);
        box.raycastTarget = true;
        PlaceIn(box.rectTransform, new Vector2(670f, y), new Vector2(40f, 40f));
        var edge = HudUI.MakeAngled(box.transform, "Edge", Accent, outline: true, cornerScale: 3f);
        HudUI.StretchFull(edge.rectTransform, 0f);

        var check = HudUI.MakeImage(box.transform, "Check", Accent);
        HudUI.StretchFull(check.rectTransform, 9f);

        var toggle = box.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = box;
        toggle.graphic = check;
        toggle.isOn = value;
        toggle.onValueChanged.AddListener(on => onChange(on));
    }

    // ---------- 도구 ----------

    private Text MakeText(Transform parent, string name, int size, FontStyle style, TextAnchor anchor, Font font = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.font = font != null ? font : _font;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.alignment = anchor;
        txt.color = Color.white;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    /// <summary>화면 왼쪽 아래 기준 좌표(1920×1080)에 놓는다.</summary>
    private static void Place(RectTransform rt, Vector2 bottomLeft, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = bottomLeft;
        rt.sizeDelta = size;
    }

    /// <summary>판 안에서 가운데 기준 좌표(왼쪽 x, 세로 y)에 놓는다.</summary>
    private static void PlaceIn(RectTransform rt, Vector2 leftCenter, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = leftCenter;
        rt.sizeDelta = size;
    }
}
