using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 컷신용 전체 화면 그림. 대사창(HudUI) <b>뒤</b>에 깔리고, 그림이 바뀔 때는 서로 겹치며 넘어간다.
/// 그림은 <c>Assets/Resources/Chapter2/</c>에서 이름으로 불러온다. 멈춘 그림처럼 보이지 않게 아주 천천히 다가간다.
/// 떠 있는 동안 전투 HUD는 숨는다(<see cref="Showing"/>).
/// </summary>
public class StorySlides : MonoBehaviour
{
    private const string Folder = "Chapter2/";
    private const float ZoomPerSecond = 0.004f, MaxZoom = 1.12f;

    private static StorySlides _instance;
    public static bool Showing => _instance != null;

    private RawImage _current;

    /// <summary>그림을 띄운다(이미 떠 있으면 겹치며 바꾼다).</summary>
    public static void Show(string imageName, float fade = 1f)
    {
        var tex = Resources.Load<Texture2D>(Folder + imageName);
        if (tex == null)
            Debug.LogWarning($"[Slides] Resources/{Folder}{imageName} 그림을 찾지 못해 검은 화면으로 대신합니다.");

        if (_instance == null) _instance = new GameObject("StorySlides").AddComponent<StorySlides>();
        _instance.StartCoroutine(_instance.Swap(tex, fade));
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
        if (_current.texture != null && Screen.height > 0)
        {
            float screen = (float)Screen.width / Screen.height;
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
