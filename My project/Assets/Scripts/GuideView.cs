using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 안내 화면. 두 가지로 쓴다.
///  카드 — 처음 겪는 순간에 게임을 멈추고 한 장을 보여 준다(<see cref="Show"/>). E·Space·클릭으로 닫는다.
///  책   — 일시정지 메뉴와 타이틀에서 모든 항목을 골라 읽는다(<see cref="OpenBook"/>). ESC로 닫는다.
/// </summary>
public class GuideView : MonoBehaviour
{
    /// <summary>카드나 책이 떠 있는가. 카드가 떠 있는 동안은 일시정지로 친다(<see cref="PauseMenu.IsPaused"/>).</summary>
    public static bool Open => _current != null;
    public static bool CardOpen => _current != null && !_current._book;

    private static GuideView _current;

    private Font _font;
    private bool _korean, _book, _closing;
    private float _born;
    private Text _title, _body;
    private RawImage _picture;
    private RectTransform _frame, _panel;
    private readonly System.Collections.Generic.List<Text> _tabs = new System.Collections.Generic.List<Text>();
    private CanvasGroup _group;

    /// <summary>처음 겪는 것이면 카드를 띄우고 닫힐 때까지 기다린다. 이미 본 것이면 바로 지나간다.</summary>
    public static IEnumerator Show(string id)
    {
        if (!TryShow(id)) yield break;
        while (CardOpen) yield return null;
    }

    /// <summary>기다리지 않고 띄운다. 띄웠으면 true.</summary>
    public static bool TryShow(string id)
    {
        if (GuideBook.WasSeen(id) || Open || PauseMenu.IsPaused || ScreenFader.Busy || PlayerStats.Down) return false;
        GuideBook.MarkSeen(id);
        var v = Create(false);
        v.Fill(GuideBook.Find(id));
        Time.timeScale = 0f;
        GameSfx.Play(Sfx.Reload, volume: 0.5f, pitch: 1.5f);
        return true;
    }

    public static void OpenBook()
    {
        if (Open) return;
        var v = Create(true);
        v.Pick(0);
    }

    private static GuideView Create(bool book)
    {
        _current = new GameObject("GuideView").AddComponent<GuideView>();
        _current._book = book;
        _current._born = Time.unscaledTime;
        _current._font = MenuParts.ResolveFont(out _current._korean);
        _current.Build();
        return _current;
    }

    // 닫는 키가 같은 프레임에 다른 일(메뉴 열기·물건 쓰기)을 하지 않도록, 닫기는 프레임 끝에 한다
    private void Update()
    {
        float age = Time.unscaledTime - _born;
        _group.alpha = Mathf.Clamp01(age / 0.15f);
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) _closing = true;
        if (_book || age < 0.35f) return;
        if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
            || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) _closing = true;
    }

    private void LateUpdate()
    {
        if (_closing) Close();
    }

    private void Close()
    {
        if (_current != this) return;
        if (!_book) Time.timeScale = 1f;
        _current = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_current == this) { if (!_book) Time.timeScale = 1f; _current = null; }
    }

    // ---------- 화면 구성 ----------

    private void Build()
    {
        MainMenu.EnsureEventSystem();
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = _book ? 31500 : 30500;   // 책은 일시정지 메뉴 위, 카드는 그 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;

        var dim = HudUI.MakeImage(transform, "Dim", new Color(0f, 0.01f, 0.03f, _book ? 0.88f : 0.62f));
        dim.raycastTarget = true;
        HudUI.StretchFull(dim.rectTransform, 0f);

        Vector2 size = _book ? new Vector2(1320f, 790f) : new Vector2(860f, 770f);
        var accent = MenuParts.Accent;
        var panel = HudUI.MakeAngled(dim.transform, "Guide", new Color(0.02f, 0.035f, 0.07f, 0.96f));
        HudUI.PlaceCentered(panel.rectTransform, 0f, size);
        _panel = panel.rectTransform;
        HudUI.AddScanlines(panel.transform, 0.04f);
        var edge = HudUI.MakeAngled(panel.transform, "Edge", new Color(accent.r, accent.g, accent.b, 0.55f), outline: true);
        HudUI.StretchFull(edge.rectTransform, 0f);
        HudUI.AddCornerBrackets(panel.transform, new Color(accent.r, accent.g, accent.b, 0.9f), 28f, HudUI.BracketInset);

        float left = _book ? 400f : 60f, width = size.x - left - 60f;
        var tag = Label(panel.transform, "Tag", 17, new Vector2(_book ? 48f : left, -34f), new Vector2(400f, 26f), TextAnchor.UpperLeft);
        tag.text = HudUI.Spaced(_korean ? "게임 안내" : "GUIDE");
        tag.color = accent;

        _title = Label(panel.transform, "Title", 34, new Vector2(left, _book ? -34f : -64f), new Vector2(width, 48f), TextAnchor.UpperLeft);
        float top = _book ? -96f : -126f, tall = width * 9f / 16f;
        var frame = HudUI.MakeImage(panel.transform, "Frame", new Color(accent.r, accent.g, accent.b, 0.35f));
        _frame = frame.rectTransform;
        Place(_frame, new Vector2(left, top), new Vector2(width, tall));
        var go = new GameObject("Picture", typeof(RectTransform));
        go.transform.SetParent(frame.transform, false);
        _picture = go.AddComponent<RawImage>();
        _picture.raycastTarget = false;
        HudUI.StretchFull((RectTransform)go.transform, 2f);

        _body = Label(panel.transform, "Body", 21, new Vector2(left, top - tall - 22f), new Vector2(width, 160f), TextAnchor.UpperLeft);
        _body.fontStyle = FontStyle.Normal;
        _body.supportRichText = true;
        _body.lineSpacing = 1.18f;
        _body.color = new Color(0.9f, 0.95f, 1f);
        _body.horizontalOverflow = HorizontalWrapMode.Wrap;

        if (!_book)
        {
            var hint = Label(panel.transform, "Hint", 19, new Vector2(left, 0f), new Vector2(width, 30f), TextAnchor.MiddleRight);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = Vector2.zero;
            hint.rectTransform.anchoredPosition = new Vector2(left, 26f);
            hint.text = _korean ? "E  계속" : "E  CONTINUE";
            hint.color = accent;
            return;
        }

        float y = -92f;
        for (int i = 0; i < GuideBook.Topics.Length; i++)
        {
            int index = i;
            var b = MenuParts.MakeButton(panel.transform, GuideBook.Topics[i].Title(_korean), _font, () => Pick(index), out var label, 21);
            Place((RectTransform)b.transform, new Vector2(48f, y), new Vector2(304f, 50f));
            _tabs.Add(label);
            y -= 57f;
        }
        var back = MenuParts.MakeButton(panel.transform, _korean ? "뒤로  ESC" : "BACK  ESC", _font, () => _closing = true, out _, 20);
        Place((RectTransform)back.transform, new Vector2(48f, -size.y + 86f), new Vector2(304f, 50f));
    }

    private Text Label(Transform parent, string name, int size, Vector2 at, Vector2 box, TextAnchor anchor)
    {
        var t = MenuParts.MakeLabel(parent, name, _font, size, anchor);
        Place(t.rectTransform, at, box);
        return t;
    }

    private static void Place(RectTransform rt, Vector2 at, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = at;
        rt.sizeDelta = size;
    }

    private void Pick(int index)
    {
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].color = i == index ? MenuParts.Accent : Color.white;
        Fill(GuideBook.Topics[index]);
    }

    private void Fill(GuideBook.Topic topic)
    {
        _title.text = topic.Title(_korean);
        _body.text = topic.Body(_korean);
        var pic = topic.Picture;
        _frame.gameObject.SetActive(pic != null);
        if (pic != null) _picture.texture = pic;
        // 그림이 없으면 글을 제목 바로 아래로 올린다
        var rt = _body.rectTransform;
        float y = pic != null ? _frame.anchoredPosition.y - _frame.sizeDelta.y - 22f : _frame.anchoredPosition.y;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        // 그림 없는 카드는 글 크기에 맞춰 줄인다
        if (!_book && pic == null) _panel.sizeDelta = new Vector2(_panel.sizeDelta.x, -y + 160f + 70f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _current = null;
}
