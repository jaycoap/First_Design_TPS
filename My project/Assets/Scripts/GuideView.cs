using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 게임 안내 책 — 일시정지 메뉴와 타이틀에서 모든 항목을 골라 다시 읽는다. ESC로 닫는다.
/// 플레이 중의 안내는 <see cref="Coach"/>가 맡는다.
/// </summary>
public class GuideView : MonoBehaviour
{
    public static bool Open => _current != null;

    private static GuideView _current;

    private Font _font;
    private bool _korean, _closing;
    private float _born;
    private Text _title, _body;
    private RawImage _picture;
    private RectTransform _frame;
    private readonly System.Collections.Generic.List<Text> _tabs = new System.Collections.Generic.List<Text>();
    private CanvasGroup _group;

    public static void OpenBook()
    {
        if (Open) return;
        _current = new GameObject("GuideView").AddComponent<GuideView>();
        _current._born = Time.unscaledTime;
        _current._font = MenuParts.ResolveFont(out _current._korean);
        _current.Build();
        _current.Pick(0);
    }

    // 닫는 키가 같은 프레임에 다른 일(메뉴 열기·물건 쓰기)을 하지 않도록, 닫기는 프레임 끝에 한다
    private void Update()
    {
        float age = Time.unscaledTime - _born;
        _group.alpha = Mathf.Clamp01(age / 0.15f);
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) _closing = true;
    }

    private void LateUpdate()
    {
        if (_closing) Close();
    }

    private void Close()
    {
        if (_current != this) return;
        _current = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_current == this) _current = null;
    }

    // ---------- 화면 구성 ----------

    private void Build()
    {
        MainMenu.EnsureEventSystem();
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31500;   // 일시정지 메뉴 위
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;

        var dim = HudUI.MakeImage(transform, "Dim", new Color(0f, 0.01f, 0.03f, 0.88f));
        dim.raycastTarget = true;
        HudUI.StretchFull(dim.rectTransform, 0f);

        Vector2 size = new Vector2(1320f, 790f);
        var accent = MenuParts.Accent;
        var panel = HudUI.MakeAngled(dim.transform, "Guide", new Color(0.02f, 0.035f, 0.07f, 0.96f));
        HudUI.PlaceCentered(panel.rectTransform, 0f, size);
        HudUI.AddScanlines(panel.transform, 0.04f);
        var edge = HudUI.MakeAngled(panel.transform, "Edge", new Color(accent.r, accent.g, accent.b, 0.55f), outline: true);
        HudUI.StretchFull(edge.rectTransform, 0f);
        HudUI.AddCornerBrackets(panel.transform, new Color(accent.r, accent.g, accent.b, 0.9f), 28f, HudUI.BracketInset);

        float left = 400f, width = size.x - left - 60f;
        var tag = Label(panel.transform, "Tag", 17, new Vector2(48f, -34f), new Vector2(400f, 26f), TextAnchor.UpperLeft);
        tag.text = HudUI.Spaced(_korean ? "게임 안내" : "GUIDE");
        tag.color = accent;

        _title = Label(panel.transform, "Title", 34, new Vector2(left, -34f), new Vector2(width, 48f), TextAnchor.UpperLeft);
        float top = -96f, tall = width * 9f / 16f;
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
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _current = null;
}
