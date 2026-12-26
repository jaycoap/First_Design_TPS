using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>타이틀(<see cref="MainMenu"/>)과 일시정지 메뉴(<see cref="PauseMenu"/>)가 함께 쓰는 버튼·저장 칸 목록.</summary>
public static class MenuParts
{
    public static readonly Color Accent = new Color(0.45f, 0.85f, 1f);

    public static Text MakeLabel(Transform parent, string name, Font font, int size, TextAnchor anchor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = size;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = anchor;
        txt.color = Color.white;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    /// <summary>모서리를 깎은 버튼. 자리는 부르는 쪽이 정한다. 글자는 label로 돌려준다.</summary>
    public static Button MakeButton(Transform parent, string text, Font font, UnityAction onClick, out Text label, int size = 28)
    {
        // 판 색은 흰색으로 두고 실제 색은 버튼 색 설정에 넣는다 — 버튼은 판 색에 '곱해서' 물들이므로
        // 판이 어두우면 마우스를 올려도 밝아질 수가 없다.
        var img = HudUI.MakeAngled(parent, "Button_" + text, Color.white, cornerScale: 1.6f);
        img.raycastTarget = true;   // HUD 부품은 기본으로 클릭을 막아 두므로 버튼만 다시 켠다

        var edge = HudUI.MakeAngled(img.transform, "Edge", new Color(Accent.r, Accent.g, Accent.b, 0.55f),
                                    outline: true, cornerScale: 1.6f);
        HudUI.StretchFull(edge.rectTransform, 0f);

        label = MakeLabel(img.transform, "Label", font, size, TextAnchor.MiddleLeft);
        label.text = text;
        var trt = label.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(28f, 0f);
        trt.offsetMax = new Vector2(-20f, 0f);

        var button = img.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => GameSfx.Play(Sfx.UiMove));
        button.targetGraphic = img;
        button.navigation = new Navigation { mode = Navigation.Mode.None };   // SPACE·방향키가 버튼을 누르지 않게
        var colors = button.colors;
        colors.normalColor = new Color(0.03f, 0.06f, 0.1f, 0.8f);
        colors.highlightedColor = new Color(0.1f, 0.32f, 0.48f, 0.95f);   // 마우스를 올리면 푸르게 밝아진다
        colors.pressedColor = new Color(0.2f, 0.5f, 0.7f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.disabledColor = new Color(0.03f, 0.05f, 0.08f, 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        return button;
    }

    public const float SlotHeight = 84f, SlotGap = 12f;

    /// <summary>
    /// 저장 칸 목록을 root 안에 (다시) 그린다. saving이면 수동 칸만 보이고, 찬 칸은 한 번 더 눌러야 덮어쓴다.
    /// 아니면 자동 저장까지 보이고, 빈 칸은 눌리지 않는다.
    /// </summary>
    public static void FillSlots(RectTransform root, Font font, bool korean, bool saving, Action<int> onPick)
    {
        for (int i = root.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(root.GetChild(i).gameObject);

        float y = 0f;
        for (int slot = saving ? 1 : SaveGame.Auto; slot <= SaveGame.ManualSlots; slot++)
        {
            int picked = slot;
            var data = SaveGame.Read(slot);
            bool armed = false;
            Text main = null;
            string name = slot == SaveGame.Auto ? (korean ? "자동 저장" : "AUTOSAVE") : (korean ? $"저장 {slot}" : $"SLOT {slot}");
            string full = data != null ? SaveGame.Describe(data, korean) : (korean ? "비어 있음" : "EMPTY");

            var button = MakeButton(root, "", font, () =>
            {
                if (saving && data != null && !armed)
                {
                    armed = true;
                    main.text = korean ? "한 번 더 누르면 덮어씁니다" : "Click again to overwrite";
                    main.color = new Color(1f, 0.75f, 0.35f);
                    return;
                }
                onPick(picked);
            }, out main, 22);
            button.name = "Slot" + slot;
            button.interactable = saving || data != null;

            var rt = (RectTransform)button.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(0f, SlotHeight);
            y += SlotHeight + SlotGap;

            var tag = MakeLabel(button.transform, "Name", font, 19, TextAnchor.MiddleLeft);
            tag.text = name;
            tag.color = Accent;
            tag.rectTransform.anchorMin = Vector2.zero;
            tag.rectTransform.anchorMax = Vector2.one;
            tag.rectTransform.offsetMin = new Vector2(28f, 0f);
            tag.rectTransform.offsetMax = Vector2.zero;

            main.text = full;
            main.rectTransform.offsetMin = new Vector2(170f, data != null ? 30f : 0f);
            if (data == null) { main.color = new Color(1f, 1f, 1f, 0.35f); continue; }

            var time = MakeLabel(button.transform, "Time", font, 16, TextAnchor.MiddleLeft);
            time.text = SaveGame.DescribeTime(data, korean);
            time.fontStyle = FontStyle.Normal;
            time.color = new Color(0.65f, 0.75f, 0.85f);
            time.rectTransform.anchorMin = Vector2.zero;
            time.rectTransform.anchorMax = Vector2.one;
            time.rectTransform.offsetMin = new Vector2(170f, 0f);
            time.rectTransform.offsetMax = new Vector2(-20f, -44f);
        }
    }

    /// <summary>한글 글꼴을 찾는다. 없으면 기본 글꼴을 주고 korean을 false로 돌린다.</summary>
    public static Font ResolveFont(out bool korean)
    {
        Font font;
        try { font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 24); }
        catch { font = null; }
        korean = font != null;
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
