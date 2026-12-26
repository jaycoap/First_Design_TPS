using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 강화 선택 화면. 행성을 정화한 직후 회수한 에테르로 여섯 갈래 가운데 하나를 올린다(마우스 또는 숫자 1~6).
/// 고르기 전에 게임을 끄거나 강화가 없던 시절의 저장을 불러왔으면, 다음 장이 시작될 때 밀린 만큼 다시 묻는다.
/// 이 화면이 떠 있는 동안은 부르는 쪽(엔딩·장 시작)이 이미 조작을 잠가 두고 있다.
/// </summary>
public class UpgradeMenu : MonoBehaviour
{
    public static bool Open { get; private set; }

    private Font _font;
    private bool _korean, _picked;

    /// <summary>강화가 모두 expected개가 될 때까지 차례로 묻는다.</summary>
    public static IEnumerator Offer(int expected)
    {
        while (Upgrades.Total < Mathf.Min(expected, Upgrades.Count * Upgrades.MaxLevel))
        {
            CutsceneDialogue.Hide();
            var menu = new GameObject("UpgradeMenu").AddComponent<UpgradeMenu>();
            menu.Build(expected - Upgrades.Total);
            Open = true;
            yield return GuideView.Show("upgrade");
            while (!menu._picked) yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
            Destroy(menu.gameObject);
            yield return null;
        }
    }

    private void OnDestroy()
    {
        Open = false;
        if (PauseMenu.IsPaused || PlayerStats.Down) return;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (PauseMenu.IsPaused) return;
        Cursor.lockState = CursorLockMode.None;   // 일시정지에서 돌아오면 다시 잠겨 있다
        Cursor.visible = true;
        if (Keyboard.current == null) return;
        for (int i = 0; i < Upgrades.Count; i++)
            if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame) Pick((Upgrade)i);
    }

    private void Pick(Upgrade u)
    {
        if (_picked || PauseMenu.IsPaused || !Upgrades.CanTake(u)) return;
        _picked = true;
        Upgrades.Take(u);
        SaveGame.SaveProgress();
        FindFirstObjectByType<PlayerStats>()?.RefillAll();
        GameSfx.Play(Sfx.TimeSupport);
    }

    private void Build(int left)
    {
        _font = MenuParts.ResolveFont(out _korean);
        MainMenu.EnsureEventSystem();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;   // HUD 위, 일시정지 메뉴 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var dim = HudUI.MakeImage(transform, "Dim", new Color(0f, 0.01f, 0.03f, 0.86f));
        dim.raycastTarget = true;
        HudUI.StretchFull(dim.rectTransform, 0f);

        var title = MenuParts.MakeLabel(dim.transform, "Title", _font, 40, TextAnchor.MiddleCenter);
        title.text = HudUI.Spaced(_korean ? "에테르 강화" : "ETHER UPGRADE");
        title.color = MenuParts.Accent;
        HudUI.PlaceCentered(title.rectTransform, 380f, new Vector2(1200f, 60f));

        var sub = MenuParts.MakeLabel(dim.transform, "Sub", _font, 22, TextAnchor.MiddleCenter);
        sub.fontStyle = FontStyle.Normal;
        sub.color = new Color(0.75f, 0.85f, 0.95f);
        sub.text = _korean ? $"회수한 에테르로 하나를 강화합니다. 남은 선택 {left}회" : $"Choose one upgrade. Picks left: {left}";
        HudUI.PlaceCentered(sub.rectTransform, 326f, new Vector2(1200f, 40f));

        const float W = 470f, H = 250f, Gap = 26f;
        for (int i = 0; i < Upgrades.Count; i++)
        {
            float x = (i % 3 - 1) * (W + Gap), y = 140f - (i / 3) * (H + Gap);
            BuildCard((Upgrade)i, i + 1, dim.transform, new Vector2(x, y), new Vector2(W, H));
        }
    }

    private void BuildCard(Upgrade u, int number, Transform parent, Vector2 at, Vector2 size)
    {
        int level = Upgrades.Level(u);
        bool open = Upgrades.CanTake(u);
        var button = MenuParts.MakeButton(parent, Upgrades.Name(u, _korean), _font, () => Pick(u), out var name, 26);
        button.name = "Card" + number;
        button.interactable = open;
        var rt = (RectTransform)button.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = at;
        rt.sizeDelta = size;

        name.alignment = TextAnchor.UpperLeft;
        name.rectTransform.offsetMin = new Vector2(80f, 0f);
        name.rectTransform.offsetMax = new Vector2(-20f, -26f);
        name.color = open ? Color.white : new Color(1f, 1f, 1f, 0.45f);

        var key = MenuParts.MakeLabel(button.transform, "Number", _font, 26, TextAnchor.UpperLeft);
        key.text = number.ToString();
        key.color = MenuParts.Accent;
        Inside(key.rectTransform, new Vector2(34f, 0f), new Vector2(-20f, -26f));

        for (int i = 0; i < Upgrades.MaxLevel; i++)
        {
            Color c = i < level ? MenuParts.Accent : i == level ? new Color(1f, 0.8f, 0.35f, 0.9f) : new Color(1f, 1f, 1f, 0.16f);
            var pip = HudUI.MakeImage(button.transform, "Level" + i, c);
            var prt = pip.rectTransform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(34f + i * 60f, -78f);
            prt.sizeDelta = new Vector2(52f, 6f);
        }

        var now = MenuParts.MakeLabel(button.transform, "Now", _font, 17, TextAnchor.UpperLeft);
        now.fontStyle = FontStyle.Normal;
        now.color = new Color(0.62f, 0.72f, 0.82f);
        now.text = !open ? (_korean ? "최대 단계" : "MAX LEVEL")
                 : level == 0 ? (_korean ? "아직 강화하지 않음" : "Not upgraded yet")
                 : (_korean ? "지금: " : "Now: ") + Upgrades.Describe(u, level, _korean).Replace("\n", ", ");
        now.horizontalOverflow = HorizontalWrapMode.Wrap;
        Inside(now.rectTransform, new Vector2(34f, 100f), new Vector2(-28f, -98f));

        var next = MenuParts.MakeLabel(button.transform, "Next", _font, 21, TextAnchor.LowerLeft);
        next.color = open ? new Color(1f, 0.88f, 0.55f) : new Color(0.62f, 0.72f, 0.82f);
        next.text = Upgrades.Describe(u, Mathf.Min(level + 1, Upgrades.MaxLevel), _korean);
        next.horizontalOverflow = HorizontalWrapMode.Wrap;
        Inside(next.rectTransform, new Vector2(34f, 26f), new Vector2(-24f, -160f));
    }

    private static void Inside(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = min;
        rt.offsetMax = max;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Open = false;
}
