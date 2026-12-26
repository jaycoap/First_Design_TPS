using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 컷신용 전체 화면 그림. 대사창(HudUI) <b>뒤</b>에 깔리고, 그림이 바뀔 때는 서로 겹치며 넘어간다.
/// 그림은 <c>Assets/Resources/</c>에서 경로로 불러온다(예: "Chapter2/ch2_nest"). 멈춘 그림처럼 보이지 않게 아주 천천히 다가간다.
/// 떠 있는 동안 전투 HUD는 숨는다(<see cref="Showing"/>).
/// </summary>
public class StorySlides : MonoBehaviour
{
    private const float ZoomPerSecond = 0.004f, MaxZoom = 1.12f;

    private static StorySlides _instance;
    /// <summary>그림이나 항해 장면이 화면 전체를 덮고 있는가.</summary>
    public static bool Showing => _instance != null || Voyage.Playing;

    private RawImage _current;

    /// <summary>그림을 띄운다(이미 떠 있으면 겹치며 바꾼다).</summary>
    public static void Show(string path, float fade = 1f)
    {
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null)
            Debug.LogWarning($"[Slides] Resources/{path} 그림을 찾지 못해 검은 화면으로 대신합니다.");

        if (_instance == null) _instance = new GameObject("StorySlides").AddComponent<StorySlides>();
        _instance.StartCoroutine(_instance.Swap(tex, fade));
    }

    /// <summary>그림을 걷고 3D 화면으로 돌아간다.</summary>
    public static IEnumerator Hide(float fade = 0.8f)
    {
        if (_instance == null) yield break;
        var slides = _instance;
        var group = slides.gameObject.AddComponent<CanvasGroup>();
        for (float t = 0f; t < fade && group != null; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / fade);
            yield return null;
        }
        if (slides != null) Destroy(slides.gameObject);
        yield return null;
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;   // HUD(0) 뒤, 3D 화면 앞
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private IEnumerator Swap(Texture2D tex, float fade)
    {
        var old = _current;
        var go = new GameObject(tex != null ? tex.name : "Black");
        go.transform.SetParent(transform, false);
        var img = go.AddComponent<RawImage>();
        img.raycastTarget = false;
        img.texture = tex;
        Color full = tex != null ? Color.white : Color.black;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        _current = img;

        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            img.color = new Color(full.r, full.g, full.b, Mathf.SmoothStep(0f, 1f, t / fade));
            yield return null;
        }
        img.color = full;
        if (old != null) Destroy(old.gameObject);
    }

    private void Update()
    {
        if (_current == null) return;

        // 화면 비율이 그림과 달라도 늘어나지 않게, 넘치는 쪽을 잘라 채운다
        var area = ((RectTransform)transform).rect;
        if (_current.texture != null && area.height > 0f)
        {
            float screen = area.width / area.height;
            float image = (float)_current.texture.width / _current.texture.height;
            float w = Mathf.Min(1f, screen / image), h = Mathf.Min(1f, image / screen);
            _current.uvRect = new Rect((1f - w) * 0.5f, (1f - h) * 0.5f, w, h);
        }
        float s = Mathf.Min(MaxZoom, _current.rectTransform.localScale.x + ZoomPerSecond * Time.unscaledDeltaTime);
        _current.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _instance = null;
}
