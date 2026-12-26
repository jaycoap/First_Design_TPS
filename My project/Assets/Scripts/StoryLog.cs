using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 지난 이야기 — 지금까지 나온 대사와 무전을 모아 두었다가 일시정지 메뉴에서 다시 읽게 한다.
/// 싸우느라 놓친 무전도 여기 남는다. 게임을 끄면 비워진다.
/// </summary>
public class StoryLog : MonoBehaviour
{
    private const int Keep = 120;   // 글자 하나하나가 면이 되므로 한 화면에 담을 양을 제한한다
    private static readonly List<(string whoKo, string whoEn, string ko, string en)> Lines = new List<(string, string, string, string)>();
    private static StoryLog _current;

    public static bool Open => _current != null;
    public static int Count => Lines.Count;

    public static void Add(string whoKo, string whoEn, string ko, string en)
    {
        var line = (whoKo, whoEn, ko, en);
        if (Lines.Count > 0 && Lines[Lines.Count - 1] == line) return;
        Lines.Add(line);
        if (Lines.Count > Keep) Lines.RemoveAt(0);
    }

    public static void Show()
    {
        if (Open) return;
        _current = new GameObject("StoryLog").AddComponent<StoryLog>();
        _current.Build();
    }

    private ScrollRect _scroll;
    private bool _closing;

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) _closing = true;
        float key = (kb.upArrowKey.isPressed || kb.wKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed || kb.sKey.isPressed ? 1f : 0f);
        if (key != 0f) _scroll.velocity = Vector2.down * key * 900f;
    }

    // ESC가 같은 프레임에 일시정지까지 풀지 않도록 프레임 끝에 닫는다
    private void LateUpdate()
    {
        if (!_closing) return;
        _current = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_current == this) _current = null;
    }

    private void Build()
    {
        var font = MenuParts.ResolveFont(out bool korean);
        MainMenu.EnsureEventSystem();
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var accent = MenuParts.Accent;
        var dim = HudUI.MakeImage(transform, "Dim", new Color(0f, 0.01f, 0.03f, 0.88f));
        dim.raycastTarget = true;
        HudUI.StretchFull(dim.rectTransform, 0f);
        var size = new Vector2(1180f, 820f);
        var panel = HudUI.MakeAngled(dim.transform, "Log", new Color(0.02f, 0.035f, 0.07f, 0.96f));
        HudUI.PlaceCentered(panel.rectTransform, 0f, size);
        var edge = HudUI.MakeAngled(panel.transform, "Edge", new Color(accent.r, accent.g, accent.b, 0.55f), outline: true);
        HudUI.StretchFull(edge.rectTransform, 0f);
        HudUI.AddCornerBrackets(panel.transform, new Color(accent.r, accent.g, accent.b, 0.9f), 28f, HudUI.BracketInset);
        var title = MenuParts.MakeLabel(panel.transform, "Title", font, 30, TextAnchor.UpperLeft);
        title.text = korean ? "지난 이야기" : "STORY LOG";
        Place(title.rectTransform, new Vector2(48f, -34f), new Vector2(500f, 44f));

        var view = HudUI.MakeImage(panel.transform, "View", new Color(0f, 0f, 0f, 0.3f));
        view.raycastTarget = true;
        view.gameObject.AddComponent<RectMask2D>();
        Place(view.rectTransform, new Vector2(48f, -96f), new Vector2(size.x - 96f, size.y - 196f));
        var text = MenuParts.MakeLabel(view.transform, "Text", font, 21, TextAnchor.UpperLeft);
        text.fontStyle = FontStyle.Normal;
        text.supportRichText = true;
        text.lineSpacing = 1.2f;
        text.color = new Color(0.9f, 0.95f, 1f);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.text = Compose(korean);
        var rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(12f, 0f);
        rt.offsetMax = new Vector2(-12f, 0f);
        text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _scroll = view.gameObject.AddComponent<ScrollRect>();
        _scroll.viewport = view.rectTransform;
        _scroll.content = rt;
        _scroll.horizontal = false;
        _scroll.scrollSensitivity = 40f;
        Canvas.ForceUpdateCanvases();
        _scroll.verticalNormalizedPosition = 0f;   // 가장 최근 이야기부터

        var back = MenuParts.MakeButton(panel.transform, korean ? "뒤로  ESC" : "BACK  ESC", font, () => _closing = true, out _, 20);
        Place((RectTransform)back.transform, new Vector2(48f, -size.y + 82f), new Vector2(240f, 50f));
        var hint = MenuParts.MakeLabel(panel.transform, "Hint", font, 17, TextAnchor.MiddleRight);
        hint.text = korean ? "마우스 휠  ·  ↑ ↓" : "MOUSE WHEEL  ·  ↑ ↓";
        hint.color = new Color(1f, 1f, 1f, 0.45f);
        Place(hint.rectTransform, new Vector2(size.x - 448f, -size.y + 82f), new Vector2(400f, 50f));
    }

    private static string Compose(bool korean)
    {
        if (Lines.Count == 0) return korean ? "아직 나눈 이야기가 없습니다." : "Nothing has been said yet.";
        var sb = new StringBuilder();
        foreach (var l in Lines)
        {
            string who = korean ? l.whoKo : l.whoEn, body = (korean ? l.ko : l.en).Replace("\n", " ");
            if (string.IsNullOrEmpty(who)) sb.Append("<color=#9FB4C8><i>").Append(body).Append("</i></color>\n\n");
            else sb.Append("<color=#8CDFFF><b>").Append(who).Append("</b></color>\n").Append(body).Append("\n\n");
        }
        return sb.ToString().TrimEnd();
    }

    private static void Place(RectTransform rt, Vector2 at, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = at;
        rt.sizeDelta = size;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Lines.Clear();
        _current = null;
    }
}
