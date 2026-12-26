using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 화면을 검게 덮었다가 다음 씬을 부르고, 새 씬에서 다시 밝힌다.
///
/// 씬을 넘어가는 동안 살아 있어야 하므로 DontDestroyOnLoad로 띄우고, 다 밝히면 스스로 사라진다.
/// HUD 위에 그려야 해서 캔버스 정렬 순서를 가장 높게 둔다.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    private static ScreenFader _active;

    private Image _cover;

    /// <summary>지금 페이드 중인가(두 번 겹쳐 부르지 않도록).</summary>
    public static bool Busy => _active != null;

    /// <summary>
    /// 어두워짐 → 씬 전환 → 밝아짐.
    /// 씬이 빌드 세팅에 없으면 불러올 수 없으므로 어두워지기 전에 확인하고 그만둔다 —
    /// 그냥 진행하면 화면이 검은 채로 멈춘다.
    /// </summary>
    public static void FadeToScene(string sceneName, float fadeOut = 1.4f, float hold = 0.4f, float fadeIn = 1.4f)
        => FadeToScene(sceneName, null, null, 0f, fadeOut, hold, fadeIn);

    /// <summary>
    /// 어두워진 검은 화면 가운데에 문구를 잠시 띄운 뒤 씬을 넘긴다(엔딩 인사 등).
    /// 한글 글꼴이 없는 환경이면 영어 문구를 쓴다.
    /// </summary>
    public static void FadeToScene(string sceneName, string messageKo, string messageEn, float messageTime,
                                   float fadeOut = 1.4f, float hold = 0.4f, float fadeIn = 1.4f)
    {
        if (Busy) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[Fade] '{sceneName}' 씬을 불러올 수 없습니다 — 빌드 세팅에 등록돼 있지 않습니다. " +
                           "Tools/TPS/게임 흐름/3. 빌드 세팅 순서 맞추기 를 실행하세요.");
            return;
        }

        var go = new GameObject("ScreenFader");
        DontDestroyOnLoad(go);
        _active = go.AddComponent<ScreenFader>();
        _active.Build();
        if (!string.IsNullOrEmpty(messageKo) || !string.IsNullOrEmpty(messageEn))
            _active.BuildMessage(messageKo, messageEn);
        _active._messageTime = messageTime;
        _active.StartCoroutine(_active.Run(sceneName, fadeOut, hold, fadeIn));
    }

    private Text _message;
    private float _messageTime;

    private void BuildMessage(string ko, string en)
    {
        Font font;
        try { font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 32); }
        catch { font = null; }
        bool korean = font != null && !string.IsNullOrEmpty(ko);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var go = new GameObject("Message");
        go.transform.SetParent(transform, false);
        _message = go.AddComponent<Text>();
        _message.font = font;
        _message.fontSize = 30;
        _message.alignment = TextAnchor.MiddleCenter;
        _message.lineSpacing = 1.4f;
        _message.horizontalOverflow = HorizontalWrapMode.Wrap;
        _message.verticalOverflow = VerticalWrapMode.Overflow;
        _message.raycastTarget = false;
        _message.supportRichText = true;
        _message.text = Titled(korean ? ko : (string.IsNullOrEmpty(en) ? ko : en));
        _message.color = new Color(0.75f, 0.9f, 1f, 0f);
        var rt = _message.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(80f, 0f);
        rt.offsetMax = new Vector2(-80f, 0f);

        // 캔버스가 화면 크기에 따라 글자 크기를 맞추게 한다
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    /// <summary>"3장\n\nVERDIA-3\n버려진 온실"처럼 빈 줄로 나뉜 문구는 장 번호·큰 제목·부제로 나눠 크기를 달리한다.</summary>
    private static string Titled(string text)
    {
        int gap = text.IndexOf("\n\n", System.StringComparison.Ordinal);
        if (gap < 0) return text;
        string rest = text.Substring(gap + 2);
        int line = rest.IndexOf('\n');
        string big = line < 0 ? rest : rest.Substring(0, line), small = line < 0 ? "" : rest.Substring(line);
        // 큰 글자로는 한 줄에 담기지 않는 문장(엔딩 인사)은 그대로 둔다
        if (big.Length > 22) return $"<size=64><b>{text.Substring(0, gap)}</b></size>\n\n{rest}";
        return $"<size=30>{text.Substring(0, gap)}</size>\n<size=84><b>{big}</b></size><size=34>{small}</size>";
    }

    private IEnumerator ShowMessage()
    {
        const float fade = 1f;
        var c = _message.color;
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            _message.color = new Color(c.r, c.g, c.b, t / fade);
            yield return null;
        }
        _message.color = new Color(c.r, c.g, c.b, 1f);
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, _messageTime));
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            _message.color = new Color(c.r, c.g, c.b, 1f - t / fade);
            yield return null;
        }
        _message.color = new Color(c.r, c.g, c.b, 0f);
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // HUD·대사창보다 위

        var cover = new GameObject("Cover");
        cover.transform.SetParent(transform, false);
        _cover = cover.AddComponent<Image>();
        _cover.color = new Color(0f, 0f, 0f, 0f);
        _cover.raycastTarget = false;
        var rt = _cover.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private IEnumerator Run(string sceneName, float fadeOut, float hold, float fadeIn)
    {
        // 게임 시간이 멈춰 있어도(일시정지 등) 전환은 진행돼야 하므로 unscaled 시간을 쓴다
        yield return Fade(0f, 1f, fadeOut);
        if (_message != null) yield return ShowMessage();   // 검은 화면 위 문구 — 끝나야 씬을 넘긴다

        var op = SceneManager.LoadSceneAsync(sceneName);
        while (op != null && !op.isDone) yield return null;

        // 새 씬의 Start들이 한 번 돌고 카메라가 자리를 잡은 뒤에 밝힌다 —
        // 바로 밝히면 카메라가 제자리로 날아가는 첫 프레임들이 보인다.
        yield return null;
        if (hold > 0f) yield return new WaitForSecondsRealtime(hold);

        yield return Fade(1f, 0f, fadeIn);

        _active = null;
        Destroy(gameObject);
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            // 부드럽게 들어가고 나오도록(시작·끝이 뚝 끊기지 않게)
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            _cover.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, k));
            yield return null;
        }
        _cover.color = new Color(0f, 0f, 0f, to);
    }
}
