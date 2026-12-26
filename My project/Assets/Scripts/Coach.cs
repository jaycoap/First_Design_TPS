using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>
/// 플레이 중의 안내. 게임을 멈추고 글을 읽히는 대신, 필요한 순간에 필요한 자리(적의 머리, 퍼즐, 내 옆)에
/// 눌러야 할 키를 띄우고 직접 해 보면 사라진다.
///  <see cref="Show"/> — 배울 때까지 상황마다 다시 뜨는 키 안내. 익힌 것은 <see cref="GuideBook"/>이 기억한다.
///  <see cref="Tag"/>  — 매 프레임 부르는 동안만 떠 있는 이름표(남은 시간, 순서 번호).
///  <see cref="Pop"/>  — 떠올랐다 사라지는 짧은 글(부위별 배율).
/// 처음으로 공격 예고 안에 들어선 순간에는 시간을 잠깐 늦춰 피할 틈을 준다(<see cref="Warn"/>).
/// </summary>
public class Coach : MonoBehaviour
{
    private static readonly Color Accent = new Color(0.55f, 0.9f, 1f), Good = new Color(0.6f, 1f, 0.7f), Dark = new Color(0.03f, 0.05f, 0.09f, 0.82f);

    private class Cue
    {
        public string id;
        public Func<Vector3?> at;
        public Func<bool> done;
        public float left, fade, learnedAt = -1f;
        public bool closing, seen;   // seen: 가리키는 것이 화면 안에 있다
        public RectTransform rt, mark;
        public CanvasGroup group;
        public readonly List<(string key, Image img)> caps = new List<(string, Image)>();
    }

    private class Label
    {
        public Vector3 at;
        public Text text;
        public RectTransform rt;
        public CanvasGroup group;
        public int frame;
        public float born, life;
    }

    private static Coach _instance;
    private static readonly Dictionary<string, float> Quiet = new Dictionary<string, float>();   // 못 익히고 지나간 안내가 다시 뜰 때
    private static readonly Dictionary<string, int> Missed = new Dictionary<string, int>();

    private readonly List<Cue> _cues = new List<Cue>();
    private readonly Dictionary<object, Label> _tags = new Dictionary<object, Label>();
    private readonly List<Label> _pops = new List<Label>();
    private Font _font;
    private bool _korean;
    private RectTransform _canvas;
    private PlayerController _player;
    private PlayerStats _stats;
    private ThirdPersonCamera _cam;
    private float _unit = 1f;

    /// <summary>안내를 띄워도 되는 때인가 — 직접 조작하고 있을 때만.</summary>
    private static bool Playing => !PauseMenu.IsPaused && !ScreenFader.Busy && !StoryController.StoryActive && !BossController.CutsceneActive
                                   && !TimeShiftController.RewindActive && !PlayerStats.Down && !UpgradeMenu.Open && !ChapterController.Locked;

    public static Coach Ensure()
    {
        if (_instance == null) _instance = new GameObject("Coach").AddComponent<Coach>();
        return _instance;
    }

    private void Awake()
    {
        _instance = this;
        _font = MenuParts.ResolveFont(out _korean);
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _canvas = (RectTransform)transform;
        _player = FindFirstObjectByType<PlayerController>();
        if (_player == null) return;
        _stats = _player.GetComponent<PlayerStats>();
        _unit = _player.GetComponent<CharacterController>().height * Mathf.Abs(_player.transform.lossyScale.y);
        if (Camera.main != null) _cam = Camera.main.GetComponent<ThirdPersonCamera>();
    }

    private void OnDestroy()
    {
        if (_slow) Time.timeScale = 1f;
        if (_instance == this) _instance = null;
    }

    // ---------- 키 안내 ----------

    /// <param name="keys">띄어 쓴 키 이름들(W A S D SHIFT SPACE LMB RMB …)</param>
    /// <param name="at">띄울 자리. null이면 플레이어 옆. 자리가 사라지면(null 반환) 안내도 걷는다</param>
    /// <param name="done">해 보았는가</param>
    /// <param name="always">이미 익힌 것이어도 띄운다(튜토리얼)</param>
    /// <returns>지금 떠 있으면 true</returns>
    public static bool Show(string id, string keys, string ko, string en, Func<Vector3?> at, Func<bool> done,
                            float seconds = 9f, bool always = false, bool mark = false)
    {
        var c = Ensure();
        if (c._cues.Exists(q => q.id == id && !q.closing)) return true;
        if (!always && (GuideBook.WasSeen(id) || !Playing || (Quiet.TryGetValue(id, out float until) && Time.unscaledTime < until))) return false;
        // 물건에 붙는 안내는 한 번에 하나씩만 — 겹쳐 뜨면 둘 다 읽히지 않는다
        if (at != null && !always && c._cues.Exists(q => q.at != null && q.fade > 0f)) return false;
        // 플레이어 옆자리는 하나뿐이다
        if (at == null && !always && c._cues.Exists(q => q.at == null)) return false;
        c.Add(id, keys, c._korean ? ko : en, at, done, seconds, mark);
        return true;
    }

    public static bool Showing(string id) => _instance != null && _instance._cues.Exists(q => q.id == id && !q.closing);

    private void Add(string id, string keys, string text, Func<Vector3?> at, Func<bool> done, float seconds, bool mark)
    {
        var cue = new Cue { id = id, at = at, done = done, left = seconds };
        var panel = HudUI.MakeAngled(transform, "Cue_" + id, Dark, cornerScale: 2f);
        cue.rt = panel.rectTransform;
        cue.group = panel.gameObject.AddComponent<CanvasGroup>();
        cue.group.alpha = 0f;
        var edge = HudUI.MakeAngled(panel.transform, "Edge", new Color(Accent.r, Accent.g, Accent.b, 0.6f), outline: true, cornerScale: 2f);
        HudUI.StretchFull(edge.rectTransform, 0f);

        float x = 14f;
        foreach (string key in keys.Split(' '))
        {
            bool mouse = key == "LMB" || key == "RMB";
            float w = mouse ? 30f : key.Length == 1 ? 40f : 26f + key.Length * 13f;
            var cap = HudUI.MakeAngled(panel.transform, "Key_" + key, mouse ? new Color(1f, 1f, 1f, 0.16f) : Accent, cornerScale: mouse ? 1.6f : 2.4f);
            Left(cap.rectTransform, x, new Vector2(w, 40f));
            Image lit = cap;
            if (mouse)
            {
                // 마우스 모양: 누를 쪽 단추만 밝다
                var rim = HudUI.MakeAngled(cap.transform, "Rim", Color.white, outline: true, cornerScale: 1.6f);
                HudUI.StretchFull(rim.rectTransform, 0f);
                lit = HudUI.MakeImage(cap.transform, "Button", Accent);
                var brt = lit.rectTransform;
                float side = key == "LMB" ? 0f : 0.5f;
                brt.anchorMin = new Vector2(side, 0.52f);
                brt.anchorMax = new Vector2(side + 0.5f, 1f);
                brt.offsetMin = new Vector2(side > 0f ? 1f : 4f, 0f);
                brt.offsetMax = new Vector2(side > 0f ? -4f : -1f, -4f);
            }
            else
            {
                var t = MenuParts.MakeLabel(cap.transform, "Text", _font, key.Length == 1 ? 22 : 17, TextAnchor.MiddleCenter);
                t.text = key;
                t.color = new Color(0.03f, 0.05f, 0.08f);
                HudUI.StretchFull(t.rectTransform, 0f);
            }
            cue.caps.Add((key, lit));
            x += w + 8f;
        }
        var label = MenuParts.MakeLabel(panel.transform, "Text", _font, 21, TextAnchor.MiddleLeft);
        label.text = text;
        float wide = label.preferredWidth;
        Left(label.rectTransform, x + 6f, new Vector2(wide, 40f));
        cue.rt.sizeDelta = new Vector2(x + 6f + wide + 20f, 60f);
        cue.rt.anchorMin = cue.rt.anchorMax = new Vector2(0.5f, 0.5f);
        cue.rt.pivot = new Vector2(at == null ? 0f : 0.5f, 0f);

        if (mark)
        {
            // 노려야 할 자리를 감싸는 꺾쇠
            cue.mark = new GameObject("Mark_" + id, typeof(RectTransform)).GetComponent<RectTransform>();
            cue.mark.SetParent(transform, false);
            cue.mark.sizeDelta = new Vector2(76f, 76f);
            HudUI.AddCornerBrackets(cue.mark, new Color(1f, 0.82f, 0.2f), 22f);
        }
        _cues.Add(cue);
        Move(cue, 0f);
        GameSfx.Play(Sfx.Reload, volume: 0.35f, pitch: 1.9f);
    }

    private static void Left(RectTransform rt, float x, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = size;
    }

    private static bool Pressed(string key)
    {
        var mouse = Mouse.current;
        if (key == "LMB") return mouse != null && mouse.leftButton.isPressed;
        if (key == "RMB") return mouse != null && mouse.rightButton.isPressed;
        var kb = Keyboard.current;
        if (kb == null) return false;
        KeyControl k = key == "SHIFT" ? kb.leftShiftKey : key == "SPACE" ? kb.spaceKey
                     : key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z' ? kb[Key.A + (key[0] - 'A')] : null;
        return k != null && k.isPressed;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool playing = Playing;
        for (int i = _cues.Count - 1; i >= 0; i--)
        {
            var c = _cues[i];
            if (!c.closing && !PauseMenu.IsPaused)
            {
                if (playing && c.seen) c.left -= dt;
                if (c.done()) Learn(c);
                else if (c.left <= 0f) Miss(c);
                else if (c.at != null && c.at() == null) { c.closing = true; Quiet[c.id] = Time.unscaledTime + 4f; }
            }
            // 익힌 순간 잠깐 초록으로 밝았다가 사라진다
            bool stay = !c.closing || (c.learnedAt > 0f && Time.unscaledTime - c.learnedAt < 0.45f);
            c.fade = Mathf.MoveTowards(c.fade, stay && (playing || c.closing) ? 1f : 0f, dt * 5f);
            if (c.closing && c.fade <= 0f && !stay)
            {
                Destroy(c.rt.gameObject);
                if (c.mark != null) Destroy(c.mark.gameObject);
                _cues.RemoveAt(i);
                continue;
            }
            float beat = Mathf.Repeat(Time.unscaledTime, 1.1f);
            foreach (var (key, img) in c.caps)
            {
                bool down = Pressed(key);
                img.color = c.learnedAt > 0f ? Good : down ? Color.white : Accent;
                float s = down || beat < 0.16f ? 0.88f : 1f;   // 눌러 보라는 듯 가볍게 눌린다
                img.rectTransform.localScale = Vector3.Lerp(img.rectTransform.localScale, new Vector3(s, s, 1f), dt * 22f);
            }
        }
        UpdateSlow();
        if (playing) Remind();
    }

    private static void Learn(Cue c)
    {
        c.closing = true;
        c.learnedAt = Time.unscaledTime;
        GuideBook.MarkSeen(c.id);
        GameSfx.Play(Sfx.Reload, volume: 0.45f, pitch: 2.3f);
    }

    /// <summary>해 보지 않고 지나갔다 — 조금 뒤 같은 상황이 오면 다시 알려 준다. 세 번이면 아는 것으로 친다.</summary>
    private static void Miss(Cue c)
    {
        c.closing = true;
        Missed.TryGetValue(c.id, out int n);
        Missed[c.id] = n + 1;
        Quiet[c.id] = Time.unscaledTime + 14f;
        if (n + 1 >= 3) GuideBook.MarkSeen(c.id);
    }

    // ---------- 자리 ----------

    private bool Project(Vector3 world, out Vector2 at)
    {
        at = default;
        var cam = Camera.main;
        if (cam == null) return false;
        Vector3 s = cam.WorldToScreenPoint(world);
        if (s.z <= 0f) return false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, s, null, out at);
        return true;
    }

    private Vector2 Inside(Vector2 at, Vector2 size, float pivotX)
    {
        Vector2 half = _canvas.rect.size * 0.5f;
        at.x = Mathf.Clamp(at.x, -half.x + 40f + size.x * pivotX, half.x - 40f - size.x * (1f - pivotX));
        at.y = Mathf.Clamp(at.y, -half.y + 325f, half.y - 170f);   // 아래쪽 체력 판과 무전을 비켜 간다
        return at;
    }

    private void Move(Cue c, float alpha)
    {
        Vector3? world = c.at != null ? c.at() : _player != null ? _player.transform.position + Vector3.up * _unit * 0.7f : (Vector3?)null;
        Vector2 p = default;
        bool seen = world.HasValue && Project(world.Value, out p);
        // 가리킬 것이 화면 밖이면 엉뚱한 자리에 붙들어 두지 않고 숨긴다
        if (seen && c.at != null)
        {
            Vector2 half = _canvas.rect.size * 0.5f;
            seen = Mathf.Abs(p.x) < half.x && Mathf.Abs(p.y) < half.y;
        }
        c.seen = seen;
        if (seen)
        {
            if (c.mark != null) c.mark.anchoredPosition = p;
            c.rt.anchoredPosition = Inside(c.at == null ? p + new Vector2(120f, 0f) : p + new Vector2(0f, c.mark != null ? 52f : 14f), c.rt.sizeDelta, c.rt.pivot.x);
        }
        c.group.alpha = seen || c.learnedAt > 0f ? alpha : 0f;
        if (c.mark != null)
        {
            c.mark.gameObject.SetActive(seen && alpha > 0.05f);
            c.mark.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f));
        }
    }

    private void LateUpdate()
    {
        foreach (var c in _cues) Move(c, c.fade);

        List<object> gone = null;
        foreach (var kv in _tags)
        {
            var l = kv.Value;
            bool on = Time.frameCount - l.frame <= 1 && Playing;
            l.group.alpha = Mathf.MoveTowards(l.group.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (Project(l.at, out Vector2 p)) l.rt.anchoredPosition = p;
            else l.group.alpha = 0f;
            if (Time.frameCount - l.frame > 1 && l.group.alpha <= 0f) (gone ??= new List<object>()).Add(kv.Key);
        }
        if (gone != null) foreach (var k in gone) { Destroy(_tags[k].rt.gameObject); _tags.Remove(k); }

        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            var l = _pops[i];
            float t = (Time.unscaledTime - l.born) / l.life;
            if (t >= 1f) { Destroy(l.rt.gameObject); _pops.RemoveAt(i); continue; }
            bool seen = Project(l.at, out Vector2 p);
            l.rt.anchoredPosition = p + Vector2.up * (24f + 60f * t);
            l.group.alpha = seen ? 1f - t * t : 0f;
        }
    }

    // ---------- 이름표와 떠오르는 글 ----------

    private Label MakeText(string name, int size, bool panel)
    {
        var l = new Label();
        var root = panel ? HudUI.MakeAngled(transform, name, Dark, cornerScale: 2f).rectTransform : new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        if (!panel) root.SetParent(transform, false);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        l.rt = root;
        l.group = root.gameObject.AddComponent<CanvasGroup>();
        l.group.alpha = 0f;
        l.text = MenuParts.MakeLabel(root, "Text", _font, size, TextAnchor.MiddleCenter);
        HudUI.StretchFull(l.text.rectTransform, 0f);
        var line = l.text.gameObject.AddComponent<Outline>();
        line.effectColor = new Color(0f, 0f, 0f, 0.8f);
        return l;
    }

    /// <summary>owner마다 하나. 매 프레임 부르는 동안만 보인다.</summary>
    public static void Tag(object owner, Vector3 at, string ko, string en, Color color, int size = 20)
    {
        var c = Ensure();
        if (!c._tags.TryGetValue(owner, out var l)) c._tags.Add(owner, l = c.MakeText("Tag", size, true));
        l.at = at;
        l.frame = Time.frameCount;
        l.text.color = color;
        string text = c._korean ? ko : en;
        if (l.text.text == text) return;
        l.text.text = text;
        l.rt.sizeDelta = new Vector2(l.text.preferredWidth + 30f, size + 18f);
    }

    public static void Pop(Vector3 at, string ko, string en, Color color, int size = 26, float life = 0.9f)
    {
        var c = Ensure();
        var l = c.MakeText("Pop", size, false);
        l.at = at;
        l.text.text = c._korean ? ko : en;
        l.text.color = color;
        l.rt.sizeDelta = new Vector2(l.text.preferredWidth + 8f, size + 12f);
        l.born = Time.unscaledTime;
        l.life = life;
        c._pops.Add(l);
    }

    private static int _hits;
    private static float _nextHitPop;

    /// <summary>맞힌 부위의 배율을 처음 몇 번 띄워, 어디를 쏴야 하는지 쏘면서 알게 한다.</summary>
    public static void Hit(Vector3 at, float scale)
    {
        if (scale > 1.001f) _lastWeak = Time.unscaledTime;
        if (_hits >= 16 || Mathf.Abs(scale - 1f) < 0.01f || Time.unscaledTime < _nextHitPop) return;
        _hits++;
        _nextHitPop = Time.unscaledTime + 0.45f;
        if (scale > 1f) Pop(at, $"약점 ×{scale:0.#}", $"WEAK ×{scale:0.#}", new Color(1f, 0.84f, 0.25f), 28);
        else Pop(at, $"×{scale:0.#}", $"×{scale:0.#}", new Color(0.72f, 0.78f, 0.85f), 22);
    }

    private static float _lastWeak = -1f;

    /// <summary>처음 마주친 적의 머리를 짚어 준다. 약점을 한 번 맞히면 끝난다.</summary>
    public static void Weak(EtherEnemy enemy, Collider head)
    {
        if (GuideBook.WasSeen("weak") || Showing("danger") || Camera.main == null) return;
        // 화면에 보이는 적만 짚는다
        Vector3 v = Camera.main.WorldToViewportPoint(head.bounds.center);
        if (v.z <= 0f || v.x < 0.1f || v.x > 0.75f || v.y < 0.25f || v.y > 0.85f) return;
        float from = Time.unscaledTime;
        Show("weak", "RMB LMB", "머리가 약점", "Aim for the head",
             () => enemy == null || enemy.IsDead ? (Vector3?)null : head.bounds.center, () => _lastWeak > from, 10f, mark: true);
    }

    private Collider _bossHead;

    private void WeakBoss()
    {
        var boss = BossController.Active;
        if (_bossHead == null || !_bossHead.transform.IsChildOf(boss.transform))
            foreach (var h in boss.GetComponentsInChildren<BossHitbox>()) if (h.IsWeakPoint) { _bossHead = h.Collider; break; }
        if (_bossHead == null) return;
        float from = Time.unscaledTime;
        Show("weak", "RMB LMB", "머리가 약점", "Aim for the head",
             () => boss == null || boss.IsDead || _bossHead == null ? (Vector3?)null : _bossHead.bounds.center, () => _lastWeak > from, 10f, mark: true);
    }

    // ---------- 첫 위기 ----------

    private bool _slow;
    private float _slowUntil, _insideAt, _escapedFor;

    /// <summary>공격 예고가 그려질 때마다 불린다. inside: 플레이어가 그 안에 있는가.</summary>
    public static void Warn(Vector3 center, Vector3 forward, float radius, float halfAngle, float progress)
    {
        if (_instance == null || GuideBook.WasSeen("danger") || _instance._player == null) return;
        Vector3 d = _instance._player.transform.position - center;
        d.y = 0f;
        if (d.magnitude < radius && (halfAngle > 179f || Vector3.Angle(forward, d) < halfAngle)) _instance.InDanger(progress);
    }

    public static void WarnLane(Vector3 from, Vector3 dir, float length, float halfWidth, float progress)
    {
        if (_instance == null || GuideBook.WasSeen("danger") || _instance._player == null) return;
        Vector3 d = _instance._player.transform.position - from;
        d.y = 0f;
        float along = Vector3.Dot(d, dir);
        if (along > 0f && along < length && (d - dir * along).magnitude < halfWidth) _instance.InDanger(progress);
    }

    private void InDanger(float progress)
    {
        _insideAt = Time.unscaledTime;
        if (_slow || progress < 0.15f || progress > 0.7f || !Playing || Showing("danger")) return;
        _escapedFor = 0f;
        foreach (var c in _cues) if (c.at == null) c.closing = true;   // 급한 것이 먼저다
        if (!Show("danger", "SHIFT", "붉은 자리에서 벗어나기", "Get out of the red",
                  null, () => _player.IsRolling || _escapedFor > 0.25f, 3f)) return;
        _slow = true;
        _slowUntil = Time.unscaledTime + 2.6f;
        GameSfx.Play(Sfx.TimeSupport, volume: 0.5f, pitch: 0.6f);
    }

    private void UpdateSlow()
    {
        _escapedFor = Time.unscaledTime - _insideAt > 0.08f ? _escapedFor + Time.unscaledDeltaTime : 0f;
        if (!_slow || PauseMenu.IsPaused) return;
        _slow = Showing("danger") && Time.unscaledTime < _slowUntil && Playing;
        Time.timeScale = _slow ? 0.22f : 1f;
    }

    // ---------- 시간 능력 ----------

    /// <summary>쓸 수 있고 쓸 만한 순간에 한 번씩 알려 준다.</summary>
    private void Remind()
    {
        var shift = TimeShiftController.Instance;
        if (_stats == null || shift == null || TutorialController.Running) return;
        bool boss = MinionBoss.Active != null || (BossController.Active != null && !BossController.Active.IsDead);
        bool fighting = boss || EtherEnemy.All.Exists(e => !e.IsDead);
        if (!fighting) return;
        if (BossController.Active != null && !BossController.Active.IsDead && !GuideBook.WasSeen("weak") && !Showing("danger")) WeakBoss();
        if (_stats.Health < _stats.MaxHealth * 0.45f && _stats.TimeForce >= shift.RewindCost && shift.RewindRemain <= 0f)
            Show("use_rewind", "T", "5초 전으로 되감기", "Rewind 5 seconds", null, () => TimeShiftController.RewindActive, 7f);
        else if (boss && _cam != null && _cam.IsAiming && _stats.TimeForce >= shift.SupportCost && shift.SupportRemain <= 0f)
            Show("use_support", "G", "과거의 나와 함께 쏘기", "Fire with your past self", null, () => TimeShiftController.SupportActive, 7f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _hits = 0;
        _nextHitPop = 0f;
        _lastWeak = -1f;
        Quiet.Clear();
        Missed.Clear();
    }
}
