using UnityEngine;
using UnityEngine.UI;

/// <summary>행성 장에서 쓰는 HUD — 무전 판, E 상호작용 안내, 하수인 체력 바의 공략 힌트, 시간 파편 충전 표시.</summary>
public partial class HudUI
{
    private CanvasGroup _radioRoot;
    private Text _radioWho, _radioText;
    private GameObject _promptRoot;
    private Text _promptText;
    private Text _bossLabel, _bossHint;
    private GameObject _volleyRoot;
    private Image _volleyFill;
    private Text _volleyText;

    private void BuildPlanetHud(Transform canvas, Transform combat)
    {
        var accent = new Color(0.55f, 0.85f, 1f);

        // 무전: 화면 아래 가운데의 얇은 판(대사창과 같은 자리지만 훨씬 낮다 — 둘이 함께 뜨는 일은 없다)
        var radio = MakeAngled(canvas, "Radio", new Color(0.02f, 0.03f, 0.06f, 0.72f));
        var rt = radio.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = new Vector2(760f, 92f);
        var edge = MakeAngled(radio.transform, "Edge", new Color(accent.r, accent.g, accent.b, 0.4f), outline: true);
        StretchFull(edge.rectTransform, 0f);
        _radioRoot = radio.gameObject.AddComponent<CanvasGroup>();
        _radioWho = MakeText(radio.transform, "Who", 15, FontStyle.Bold, TextAnchor.UpperLeft);
        _radioWho.color = accent;
        Fill(_radioWho.rectTransform, new Vector2(30f, 0f), new Vector2(-30f, -10f));
        _radioText = MakeText(radio.transform, "Text", 18, FontStyle.Normal, TextAnchor.UpperLeft);
        _radioText.color = new Color(0.92f, 0.96f, 1f);
        _radioText.horizontalOverflow = HorizontalWrapMode.Wrap;
        Fill(_radioText.rectTransform, new Vector2(30f, 6f), new Vector2(-30f, -32f));
        radio.gameObject.SetActive(false);

        // 상호작용 안내: 조준점 아래
        var prompt = MakeAngled(canvas, "Prompt", new Color(0.03f, 0.05f, 0.09f, 0.8f), cornerScale: 2f);
        _promptRoot = prompt.gameObject;
        PlaceCentered(prompt.rectTransform, -170f, new Vector2(300f, 46f));
        var key = MakeAngled(prompt.transform, "Key", accent, cornerScale: 2.4f);
        var krt = key.rectTransform;
        krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(0f, 0.5f);
        krt.anchoredPosition = new Vector2(10f, 0f);
        krt.sizeDelta = new Vector2(34f, 30f);
        var keyText = MakeText(key.transform, "E", 18, FontStyle.Bold, TextAnchor.MiddleCenter);
        keyText.text = "E";
        keyText.color = new Color(0.04f, 0.05f, 0.08f);
        StretchFull(keyText.rectTransform, 0f);
        _promptText = MakeText(prompt.transform, "Text", 19, FontStyle.Bold, TextAnchor.MiddleCenter);
        Fill(_promptText.rectTransform, new Vector2(50f, 0f), new Vector2(-14f, 0f));
        _promptRoot.SetActive(false);

        // 하수인 공략 힌트: 체력 바 바로 아래
        _bossHint = MakeText(canvas, "BossHint", 19, FontStyle.Bold, TextAnchor.UpperCenter);
        _bossHint.color = new Color(1f, 0.86f, 0.5f);
        var hrt = _bossHint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 1f);
        hrt.anchoredPosition = new Vector2(0f, -84f);
        hrt.sizeDelta = new Vector2(1040f, 30f);
        _bossHint.enabled = false;

        // 시간 파편: 탄약 판과 재장전 글자 위의 얇은 막대
        var track = MakeImage(combat, "Volley", new Color(1f, 1f, 1f, 0.12f));
        _volleyRoot = track.gameObject;
        var vrt = track.rectTransform;
        vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(1f, 0f);
        vrt.anchoredPosition = new Vector2(-46f, 190f);
        vrt.sizeDelta = new Vector2(190f, 6f);
        _volleyFill = MakeImage(track.transform, "Fill", new Color(0.55f, 0.9f, 1f));
        StretchFull(_volleyFill.rectTransform, 0f);
        _volleyFill.type = Image.Type.Filled;
        _volleyFill.fillMethod = Image.FillMethod.Horizontal;
        _volleyText = MakeText(track.transform, "Count", 13, FontStyle.Bold, TextAnchor.MiddleRight);
        _volleyText.color = new Color(0.55f, 0.9f, 1f, 0.9f);
        var trt = _volleyText.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 0.5f);
        trt.pivot = new Vector2(1f, 0.5f);
        trt.anchoredPosition = new Vector2(-8f, 0f);
        trt.sizeDelta = new Vector2(70f, 18f);
    }

    private static void Fill(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = min;
        rt.offsetMax = max;
    }

    private void UpdatePlanetHud()
    {
        bool quiet = CutsceneDialogue.Showing || StorySlides.Showing || UpgradeMenu.Open || (_stats != null && _stats.IsDead);

        bool radio = RadioLine.Showing && !quiet;
        if (_radioRoot.gameObject.activeSelf != radio) _radioRoot.gameObject.SetActive(radio);
        if (radio)
        {
            RadioLine.Get(_korean, out string who, out string text);
            _radioWho.text = who;
            _radioText.text = text;
            _radioRoot.alpha = Mathf.Clamp01((RadioLine.Until - Time.time) * 3f);
        }

        var target = Interactable.Current;
        bool prompt = target != null && !quiet && !PauseMenu.IsPaused;
        if (_promptRoot.activeSelf != prompt) _promptRoot.SetActive(prompt);
        if (prompt) _promptText.text = target.Prompt(_korean);

        var minion = MinionBoss.Active;
        string hint = minion != null && !minion.IsDead && !quiet ? minion.Hint(_korean) : null;
        _bossHint.enabled = !string.IsNullOrEmpty(hint);
        if (_bossHint.enabled) _bossHint.text = hint;

        bool volley = Upgrades.Level(Upgrade.Volley) > 0;
        if (_volleyRoot.activeSelf != volley) _volleyRoot.SetActive(volley);
        if (volley)
        {
            _volleyFill.fillAmount = (float)Upgrades.ShotsCharged / Upgrades.VolleyInterval;
            _volleyText.text = $"{Upgrades.ShotsCharged} / {Upgrades.VolleyInterval}";
        }
    }
}
