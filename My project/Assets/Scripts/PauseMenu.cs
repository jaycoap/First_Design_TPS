using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 전투 씬의 일시정지 메뉴(ESC): 계속하기 / 저장하기 / 불러오기 / 지난 이야기 / 게임 안내 / 타이틀로 / 게임 종료.
/// 씬에 놓지 않아도 전투 씬이 열리면 스스로 생긴다. ESC로 장면을 건너뛰는 씬(스토리·튜토리얼·장 도입)에는 만들지 않는다.
///
/// 멈춤은 timeScale 0으로 건다. 시간이 멈춰도 입력은 들어오므로, 입력을 읽는 곳은 <see cref="IsPaused"/>를 함께 본다.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused => _paused;
    private static bool _paused;

    private static readonly string[] BattleScenes =
    {
        "Chapter1Scene", "Chapter2Scene", "Chapter3Scene",
        PlanetInfo.EchoDeck, PlanetInfo.Verdia, PlanetInfo.Ignis, PlanetInfo.Rubra, PlanetInfo.Glacia,
    };

    private Font _font;
    private bool _korean;
    private GameObject _root, _main, _slots;
    private RectTransform _slotList;
    private Text _slotTitle, _notice, _hint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        _paused = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (System.Array.IndexOf(BattleScenes, scene.name) >= 0) new GameObject("PauseMenu").AddComponent<PauseMenu>();
    }

    private void Start()
    {
        _font = MenuParts.ResolveFont(out _korean);
        MainMenu.EnsureEventSystem();
        Build();
        _root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (!_paused) return;
        _paused = false;
        Time.timeScale = 1f;
    }

    private void Update()
    {
        UpdateHint();
        if (GuideView.Open || StoryLog.Open || ScreenFader.Busy || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        if (!_paused) SetPaused(true);
        else if (_slots.activeSelf) ShowMain();
        else SetPaused(false);
    }

    private void SetPaused(bool paused)
    {
        _paused = paused;
        Time.timeScale = paused ? 0f : 1f;
        _root.SetActive(paused);
        if (paused) ShowMain();

        // 죽은 뒤라면 HUD가 커서를 풀어 둔 상태 그대로 둔다
        var stats = FindFirstObjectByType<PlayerStats>();
        bool free = paused || UpgradeMenu.Open || (stats != null && stats.IsDead);
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    /// <summary>왼쪽 위 안내: 평소엔 메뉴 키, 자동 저장 직후 잠깐은 저장 알림.</summary>
    private void UpdateHint()
    {
        bool saved = Time.unscaledTime - SaveGame.LastAutoSaveTime < 2.5f;
        _hint.enabled = !IsPaused && !StorySlides.Showing;
        _hint.text = saved ? (_korean ? "자동 저장됨" : "AUTOSAVED") : (_korean ? "ESC  메뉴" : "ESC  MENU");
        _hint.color = saved ? MenuParts.Accent : new Color(1f, 1f, 1f, 0.4f);
    }

    // ---------- 버튼 ----------

    private void ShowMain()
    {
        _slots.SetActive(false);
        _main.SetActive(true);
    }

    private void ShowSlots(bool saving)
    {
        _main.SetActive(false);
        _slots.SetActive(true);
        _notice.text = saving ? (_korean ? "불러오면 지금 단계의 처음부터 이어집니다" : "Loading resumes from the start of this step")
                              : (_korean ? "저장하지 않은 진행은 사라집니다" : "Unsaved progress will be lost");
        _notice.color = new Color(0.65f, 0.75f, 0.85f);
        _slotTitle.text = HudUI.Spaced(saving ? (_korean ? "저장하기" : "SAVE") : (_korean ? "불러오기" : "LOAD"));
        MenuParts.FillSlots(_slotList, _font, _korean, saving, slot => { if (saving) SaveTo(slot); else LoadFrom(slot); });
    }

    private void SaveTo(int slot)
    {
        bool ok = SaveGame.Write(slot);
        ShowSlots(true);
        _notice.text = ok ? (_korean ? $"저장 {slot}에 저장했습니다" : $"Saved to slot {slot}")
                          : (_korean ? "저장하지 못했습니다. 디스크 공간을 확인해 주세요" : "Could not save. Check your disk space");
        _notice.color = ok ? MenuParts.Accent : new Color(1f, 0.45f, 0.4f);
    }

    private void LoadFrom(int slot)
    {
        var data = SaveGame.Read(slot);
        if (data == null || ScreenFader.Busy) return;
        SaveGame.Load(data);
        Leave();
    }

    private void GoToTitle()
    {
        if (ScreenFader.Busy) return;
        SaveGame.ClearSceneState();
        ScreenFader.FadeToScene("TitleScene");
        Leave();
    }

    /// <summary>화면이 어두워지는 동안에도 게임은 멈춰 둔다 — 나가는 중에 맞아 죽지 않게. 씬이 바뀌면 풀린다.</summary>
    private void Leave()
    {
        Time.timeScale = 0f;
        _root.SetActive(false);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- 화면 구성 ----------

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;   // HUD·컷신 그림 위, 화면 전환 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        _hint = MenuParts.MakeLabel(transform, "Hint", _font, 16, TextAnchor.UpperLeft);
        var hrt = _hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0f, 1f);
        hrt.anchoredPosition = new Vector2(30f, -26f);
        hrt.sizeDelta = new Vector2(240f, 24f);

        var dim = HudUI.MakeImage(transform, "Dim", new Color(0f, 0.01f, 0.03f, 0.72f));
        dim.raycastTarget = true;
        HudUI.StretchFull(dim.rectTransform, 0f);
        _root = dim.gameObject;

        _main = MakePanel("Main", _korean ? "일시정지" : "PAUSED", new Vector2(520f, 724f), out _);
        float y = -110f;
        AddButton(_korean ? "계속하기" : "RESUME", ref y, () => SetPaused(false));
        AddButton(_korean ? "저장하기" : "SAVE", ref y, () => ShowSlots(true));
        AddButton(_korean ? "불러오기" : "LOAD", ref y, () => ShowSlots(false));
        AddButton(_korean ? "지난 이야기" : "STORY LOG", ref y, StoryLog.Show);
        AddButton(_korean ? "게임 안내" : "GUIDE", ref y, GuideView.OpenBook);
        AddButton(_korean ? "타이틀로" : "TITLE SCREEN", ref y, GoToTitle);
        AddButton(_korean ? "게임 종료" : "QUIT", ref y, Quit);

        _slots = MakePanel("Slots", "", new Vector2(900f, 640f), out _slotTitle);
        _slotList = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
        _slotList.SetParent(_slots.transform, false);
        _slotList.anchorMin = Vector2.zero;
        _slotList.anchorMax = Vector2.one;
        _slotList.offsetMin = new Vector2(40f, 120f);
        _slotList.offsetMax = new Vector2(-40f, -110f);

        _notice = MenuParts.MakeLabel(_slots.transform, "Notice", _font, 18, TextAnchor.MiddleLeft);
        PlaceBottom(_notice.rectTransform, new Vector2(40f, 36f), new Vector2(560f, 52f), 0f);

        var back = MenuParts.MakeButton(_slots.transform, _korean ? "뒤로  ESC" : "BACK  ESC", _font, ShowMain, out _, 20);
        PlaceBottom((RectTransform)back.transform, new Vector2(-40f, 36f), new Vector2(180f, 52f), 1f);
    }

    private static void PlaceBottom(RectTransform rt, Vector2 pos, Vector2 size, float side)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(side, 0f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private void AddButton(string text, ref float y, UnityEngine.Events.UnityAction onClick)
    {
        var rt = (RectTransform)MenuParts.MakeButton(_main.transform, text, _font, onClick, out _).transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(-80f, 64f);
        y -= 82f;
    }

    private GameObject MakePanel(string name, string titleText, Vector2 size, out Text title)
    {
        var accent = MenuParts.Accent;
        var panel = HudUI.MakeAngled(_root.transform, name, new Color(0.02f, 0.035f, 0.07f, 0.94f));
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        HudUI.AddScanlines(panel.transform, 0.05f);
        var edge = HudUI.MakeAngled(panel.transform, "Edge", new Color(accent.r, accent.g, accent.b, 0.55f), outline: true);
        HudUI.StretchFull(edge.rectTransform, 0f);
        HudUI.AddCornerBrackets(panel.transform, new Color(accent.r, accent.g, accent.b, 0.9f), 28f, HudUI.BracketInset);

        title = MenuParts.MakeLabel(panel.transform, "Title", _font, 30, TextAnchor.UpperLeft);
        title.text = HudUI.Spaced(titleText);
        title.color = accent;
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.offsetMin = new Vector2(40f, -76f);
        trt.offsetMax = new Vector2(-40f, -30f);
        return panel.gameObject;
    }
}
